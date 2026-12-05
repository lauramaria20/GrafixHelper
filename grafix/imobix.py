"""Imobix-style fixed asset and inventory records."""

from . import contix
from .common import calendar_day, label, month, month_end, month_number, records, rounded_ratio, scaled


def acquire(db, data):
    asset = label(data["id"])
    name = label(data["name"])
    day = calendar_day(data["day"])
    start = month(data["starts"])
    cost = scaled(data["cost"], 100, 1)
    residual = scaled(data.get("residual", 0), 100)
    life = scaled(data["life_months"], 1, 1)
    kind = data["kind"]
    accounts = data["accounts"]
    if kind not in ("fixed", "inventory") or start < day[:7] or residual > cost or life > 1200:
        raise ValueError("Check asset category, starting period, residual value, and useful life (1–1200 months).")
    note = contix.post(db, "Imobix", f"acquire:{asset}", day,
                       [contix.line(accounts["asset"], accounts["payable"], cost, f"Acquisition {name}")], staged=True)
    db.execute("INSERT INTO asset VALUES (?, ?, ?, ?, ?, ?, ?, ?, NULL, ?)",
               (asset, kind, name, day, start, cost, residual, life, note))
    return {"asset": asset, "accounting_note": note}


def depreciation(db, data):
    period = month(data["period"])
    number = month_number(period)
    day = month_end(period)
    accounts = data["accounts"]
    eligible = records(db, """SELECT a.*, COUNT(d.period) AS prior_months
        FROM asset a LEFT JOIN depreciation d ON a.id = d.asset_id AND d.period < ?
        WHERE a.starts <= ? AND (a.disposed IS NULL OR substr(a.disposed, 1, 7) > ?)
            AND NOT EXISTS (SELECT 1 FROM depreciation x WHERE x.asset_id = a.id AND x.period = ?)
        GROUP BY a.id ORDER BY a.id""", (period, period, period, period))
    movements = []
    for row in eligible:
        age = number - month_number(row["starts"])
        life = row["life"]
        if age >= life:
            if row["prior_months"] < life:
                raise ValueError(f"Complete prior depreciation periods for {row['id']}.")
            continue
        if age != row["prior_months"]:
            raise ValueError(f"Complete prior depreciation periods for {row['id']}.")
        base = row["cost_cents"] - row["residual_cents"]
        cents = rounded_ratio(base * (age + 1), life) - rounded_ratio(base * age, life)
        note = None
        if cents:
            pair = accounts[row["kind"]]
            note = contix.post(db, "Imobix", f"depreciation:{row['id']}:{period}", day,
                               [contix.line(pair["expense"], pair["accumulated"], cents, f"Monthly charge {row['id']}")],
                               staged=True)
        db.execute("INSERT INTO depreciation VALUES (?, ?, ?, ?)", (row["id"], period, cents, note))
        movements.append({"asset": row["id"], "cents": cents, "accounting_note": note})
    return movements


def dispose(db, data):
    identifier = label(data["id"])
    day = calendar_day(data["day"])
    row = db.execute("SELECT * FROM asset WHERE id = ?", (identifier,)).fetchone()
    if row is None or row["disposed"] or day < row["acquired"]:
        raise ValueError("Select an active asset and a date on or after acquisition.")
    period = day[:7]
    posted = db.execute("SELECT COUNT(*), MAX(period) FROM depreciation WHERE asset_id = ?", (identifier,)).fetchone()
    expected = min(row["life"], max(0, month_number(period) - month_number(row["starts"])))
    if posted[0] != expected or (posted[1] is not None and posted[1] >= period):
        raise ValueError("The reference workflow requires all charges through the prior month and none from disposal month onward.")
    db.execute("UPDATE asset SET disposed = ? WHERE id = ?", (day, identifier))
    return {"asset": identifier, "disposed": day}


def register(db, data):
    return records(db, """SELECT a.id, a.kind, a.name, a.acquired, a.starts, a.life, a.disposed,
        a.cost_cents, a.residual_cents, COALESCE(SUM(d.cents), 0) AS accumulated_cents,
        a.cost_cents - COALESCE(SUM(d.cents), 0) AS remaining_cents
        FROM asset a LEFT JOIN depreciation d ON a.id = d.asset_id GROUP BY a.id ORDER BY a.id""")
