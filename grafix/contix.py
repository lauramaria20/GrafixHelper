"""Contix-style double-entry journals and account reporting."""

from .common import calendar_day, entries, label, month, records, require_open, scaled


def accounts(db, data):
    rows = [(label(row["code"]), label(row["name"])) for row in entries(data["accounts"])]
    db.executemany("INSERT INTO account VALUES (?, ?)", rows)
    return {"accounts_added": len(rows)}


def line(debit, credit, cents, description):
    debit, credit = label(debit), label(credit)
    if debit == credit or isinstance(cents, bool) or not isinstance(cents, int) or cents <= 0:
        raise ValueError("Journal lines require distinct accounts and a positive amount.")
    return debit, credit, cents, label(description)


def post(db, origin, reference, day, lines, *, staged=False):
    day = calendar_day(day)
    if not staged:
        require_open(db, day[:7])
    if not lines:
        raise ValueError("The journal requires a debit and credit pair.")
    journal = db.execute("INSERT INTO journal(day, origin, reference, posted) VALUES (?, ?, ?, ?)",
                         (day, label(origin), label(reference), int(not staged))).lastrowid
    db.executemany("INSERT INTO journal_line VALUES (?, ?, ?, ?, ?, ?)",
                   ((journal, position, *row) for position, row in enumerate(lines, 1)))
    return journal


def entry(db, data):
    lines = [line(row["debit"], row["credit"], scaled(row["amount"], 100, 1), row["description"])
             for row in entries(data["lines"])]
    journal = post(db, "Contix", data["reference"], data["day"], lines)
    return {"journal_id": journal}


def lock(db, data):
    period = month(data["period"])
    db.execute("INSERT OR IGNORE INTO locked_period VALUES (?)", (period,))
    return {"locked_period": period}


def pending(db, data):
    return records(db, """SELECT id, day, origin, reference FROM journal
        WHERE posted = 0 AND substr(day, 1, 7) = ? ORDER BY day, id""", (month(data["period"]),))


def import_notes(db, data):
    period = month(data["period"])
    require_open(db, period)
    origin = label(data["origin"])
    if origin not in {"Gestix", "Imobix", "Salix"}:
        raise ValueError("Choose Gestix, Imobix, or Salix as the origin.")
    cursor = db.execute("""UPDATE journal SET posted = 1 WHERE posted = 0
        AND substr(day, 1, 7) = ? AND origin = ?""", (period, origin))
    return {"period": period, "origin": origin, "imported": cursor.rowcount}


def journal(db, data):
    return records(db, """SELECT j.id, j.day, j.origin, j.reference, l.position,
        l.debit, l.credit, l.cents, l.description
        FROM journal j JOIN journal_line l ON j.id = l.journal_id
        WHERE j.posted = 1 AND substr(j.day, 1, 7) = ? ORDER BY j.day, j.id, l.position""", (month(data["period"]),))


def trial_balance(db, data):
    period = month(data["period"])
    return records(db, """WITH turnover AS (
        SELECT l.debit AS code, j.day, l.cents AS debit, 0 AS credit
            FROM journal_line l JOIN journal j ON j.id = l.journal_id WHERE j.posted = 1
        UNION ALL
        SELECT l.credit, j.day, 0, l.cents
            FROM journal_line l JOIN journal j ON j.id = l.journal_id WHERE j.posted = 1
    ), totals AS (
        SELECT a.code, a.name,
            SUM(CASE WHEN t.day < :start THEN t.debit - t.credit ELSE 0 END) AS opening_cents,
            SUM(CASE WHEN substr(t.day, 1, 7) = :period THEN t.debit ELSE 0 END) AS debit_cents,
            SUM(CASE WHEN substr(t.day, 1, 7) = :period THEN t.credit ELSE 0 END) AS credit_cents
        FROM account a LEFT JOIN turnover t ON a.code = t.code GROUP BY a.code, a.name
    ) SELECT *, opening_cents + debit_cents - credit_cents AS closing_cents
      FROM totals ORDER BY code""", {"period": period, "start": period + "-01"})
