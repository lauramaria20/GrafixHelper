"""Gestix-style warehouse movements and accounting notes."""

from . import contix
from .common import calendar_day, entries, label, optional_label, records, rounded_ratio, scaled


def movement(db, data):
    reference = label(data["reference"])
    day = calendar_day(data["day"])
    warehouse = label(data["warehouse"])
    partner = label(data["partner"])
    direction = data["direction"]
    accounts = data["accounts"]
    party_account = label(accounts["party"])
    if direction not in ("in", "out"):
        raise ValueError("Stock direction must be in or out.")
    latest = db.execute("SELECT MAX(day) FROM stock_document WHERE warehouse = ?", (warehouse,)).fetchone()[0]
    if latest is not None and day < latest:
        raise ValueError(f"Movements for {warehouse} must follow date order. Latest date is {latest}.")
    rows = []
    notes = []
    for position, row in enumerate(entries(data["lines"]), 1):
        item = label(row["item"])
        units = scaled(row["quantity"], 1000, 1)
        net = scaled(row["net"], 100, 1)
        vat = scaled(row.get("vat", 0), 100)
        stock = db.execute("SELECT units, cents FROM stock WHERE warehouse = ? AND item = ?",
                           (warehouse, item)).fetchone()
        prior_units, prior_cost = stock if stock is not None else (0, 0)
        if direction == "in":
            cost = net
            current = prior_units + units, prior_cost + cost
            notes.append(contix.line(accounts["inventory"], party_account, net, f"Receipt {item}"))
            if vat:
                notes.append(contix.line(accounts["vat"], party_account, vat, f"Input VAT {item}"))
        else:
            if units > prior_units:
                raise ValueError(f"Insufficient stock for {item} at {warehouse}.")
            cost = rounded_ratio(prior_cost * units, prior_units)
            current = prior_units - units, prior_cost - cost
            notes.append(contix.line(party_account, accounts["sales"], net, f"Sale {item}"))
            if vat:
                notes.append(contix.line(party_account, accounts["vat"], vat, f"Output VAT {item}"))
            if cost:
                notes.append(contix.line(accounts["cost"], accounts["inventory"], cost, f"Inventory issue {item}"))
        db.execute("""INSERT INTO stock VALUES (?, ?, ?, ?) ON CONFLICT (warehouse, item)
            DO UPDATE SET units = excluded.units, cents = excluded.cents""", (warehouse, item, *current))
        rows.append((reference, position, item, units, cost, net, vat))
    journal = contix.post(db, "Gestix", f"movement:{reference}", day, notes, staged=True)
    db.execute("INSERT INTO stock_document VALUES (?, ?, ?, ?, ?, ?, ?)",
               (reference, day, direction, warehouse, partner, party_account, journal))
    db.executemany("INSERT INTO stock_line VALUES (?, ?, ?, ?, ?, ?, ?)", rows)
    return {"reference": reference, "accounting_note": journal, "lines": len(rows)}


def stock(db, data):
    warehouse = optional_label(data.get("warehouse"))
    return records(db, """SELECT warehouse, item, units AS quantity_thousandths, cents FROM stock
        WHERE (? IS NULL OR warehouse = ?) ORDER BY warehouse, item""", (warehouse, warehouse))


def documents(db, data):
    return records(db, """SELECT d.reference, d.day, d.direction, d.warehouse, d.partner, d.party_account,
        d.journal_id, l.position, l.item, l.units AS quantity_thousandths,
        l.inventory_cents, l.net_cents, l.vat_cents FROM stock_document d
        JOIN stock_line l USING (reference) WHERE d.warehouse = ? ORDER BY d.day, d.reference, l.position""",
        (label(data["warehouse"]),))


def balances(db, data):
    partner = optional_label(data.get("partner"))
    return records(db, """WITH totals AS (
        SELECT reference AS document, SUM(net_cents + vat_cents) AS billed_cents FROM stock_line GROUP BY reference
    ), payments AS (
        SELECT document, SUM(cents) AS paid_cents FROM settlement GROUP BY document
    ) SELECT d.reference, d.day, d.partner, d.direction, t.billed_cents, COALESCE(p.paid_cents, 0) AS paid_cents,
        t.billed_cents - COALESCE(p.paid_cents, 0) AS outstanding_cents
      FROM stock_document d JOIN totals t ON d.reference = t.document
      LEFT JOIN payments p ON d.reference = p.document WHERE (? IS NULL OR d.partner = ?)
      ORDER BY d.day, d.reference""", (partner, partner))


def settle(db, data):
    reference = label(data["reference"])
    document = label(data["document"])
    day = calendar_day(data["day"])
    cents = scaled(data["amount"], 100, 1)
    row = db.execute("""SELECT d.day, d.direction, d.party_account,
        (SELECT SUM(net_cents + vat_cents) FROM stock_line WHERE reference = d.reference) -
        COALESCE((SELECT SUM(cents) FROM settlement WHERE document = d.reference), 0) AS outstanding
        FROM stock_document d WHERE d.reference = ?""", (document,)).fetchone()
    if row is None or day < row["day"]:
        raise ValueError("Select an existing stock document and settle on or after its date.")
    if cents > row["outstanding"]:
        raise ValueError("Settlement amount exceeds the outstanding balance.")
    bank, party = data["bank_account"], row["party_account"]
    debit, credit = (bank, party) if row["direction"] == "out" else (party, bank)
    line = contix.line(debit, credit, cents, f"Settlement for {document}")
    journal = contix.post(db, "Gestix", f"settlement:{reference}", day, [line], staged=True)
    db.execute("INSERT INTO settlement VALUES (?, ?, ?, ?, ?)", (reference, document, day, cents, journal))
    return {"reference": reference, "document": document, "accounting_note": journal,
            "outstanding_cents": row["outstanding"] - cents}
