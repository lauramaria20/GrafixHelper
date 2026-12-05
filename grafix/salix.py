"""Salix-style period payroll using explicit educational assumptions."""

import json
from typing import NamedTuple

from . import contix
from .common import calendar_day, entries, label, month, month_end, optional_label, records, rounded_ratio, scaled


class Payslip(NamedTuple):
    gross: int
    contributions: int
    tax: int
    net: int
    advance: int
    payable: int
    employer: int
    worked: int
    extras: int
    relief: int


def employee(db, data):
    identifier = label(data["id"])
    starts = calendar_day(data["starts"])
    finalized = db.execute(
        "SELECT period FROM payroll_run WHERE period >= ? ORDER BY period LIMIT 1", (starts[:7],)
    ).fetchone()
    if finalized:
        raise ValueError(f"The start date overlaps finalized payroll for {finalized['period']}.")
    db.execute("INSERT INTO employee VALUES (?, ?, ?, ?)",
               (identifier, label(data["name"]), starts, scaled(data["gross"], 100, 1)))
    return {"employee": identifier}


def percentage(value):
    points = scaled(value, 100)
    if points > 10000:
        raise ValueError("Percentages must be between 0 and 100.")
    return points


def portion(cents, points):
    return rounded_ratio(cents * points, 10000)


def calculate(base, row, rates):
    worked = percentage(row["worked_percent"])
    extras = scaled(row.get("extras", 0), 100)
    gross = portion(base, worked) + extras
    if not gross:
        raise ValueError("Reference payroll requires positive gross pay for each included employee.")
    contributions = portion(gross, rates["employee_percent"])
    relief = scaled(row.get("relief", 0), 100)
    taxable = max(0, gross - contributions - relief)
    tax = portion(taxable, rates["tax_percent"])
    net = gross - contributions - tax
    advance = scaled(row.get("advance", 0), 100)
    if advance > net:
        raise ValueError("The advance exceeds the employee's net pay.")
    employer = portion(gross, rates["employer_percent"])
    return Payslip(gross, contributions, tax, net, advance, net - advance, employer, worked, extras, relief)


def payroll(db, data):
    period = month(data["period"])
    last = month_end(period)
    rates = {key: percentage(data["rates"][key]) for key in ("employee_percent", "tax_percent", "employer_percent")}
    employees = {row["id"]: row["gross_cents"] for row in db.execute(
        "SELECT id, gross_cents FROM employee WHERE starts <= ?", (last,))}
    inputs = entries(data["employees"])
    identifiers = [label(row["id"]) for row in inputs]
    if len(set(identifiers)) != len(identifiers) or set(identifiers) != set(employees):
        raise ValueError("Provide one time input for each employee who started by the end of the payroll period.")
    slips = [calculate(employees[identifier], row, rates) for identifier, row in zip(identifiers, inputs)]
    accounts = data["accounts"]
    notes = []
    for debit, credit, component, description in (
        ("wages", "payable", "gross", "Gross payroll"),
        ("payable", "contributions", "contributions", "Employee contributions"),
        ("payable", "tax", "tax", "Withheld tax"),
        ("payable", "advances", "advance", "Clearing of advances"),
        ("employer_expense", "contributions", "employer", "Employer contribution"),
    ):
        cents = sum(getattr(slip, component) for slip in slips)
        if cents:
            notes.append(contix.line(accounts[debit], accounts[credit], cents, description))
    note = contix.post(db, "Salix", period, last, notes, staged=True)
    db.execute("INSERT INTO payroll_run VALUES (?, ?, ?)", (period, note, json.dumps(rates, sort_keys=True)))
    db.executemany("""INSERT INTO payslip (period, employee_id, gross_cents, contributions_cents,
        tax_cents, net_cents, advance_cents, payable_cents, employer_cents, worked_basis_points, extras_cents, relief_cents)
        VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)""",
                   ((period, identifier, *slip) for identifier, slip in zip(identifiers, slips)))
    return {"period": period, "employees": len(slips), "net_cents": sum(slip.net for slip in slips),
            "rates_basis_points": rates, "accounting_note": note}


def payslips(db, data):
    employee_id = optional_label(data.get("employee"))
    return records(db, """SELECT p.*, e.name FROM payslip p JOIN employee e ON e.id = p.employee_id
        WHERE period = ? AND (? IS NULL OR employee_id = ?) ORDER BY employee_id""",
        (month(data["period"]), employee_id, employee_id))
