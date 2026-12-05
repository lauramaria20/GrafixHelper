"""Synthetic scenario that exercises all four workflows."""

from . import contix, gestix, imobix, salix


ACCOUNT_NAMES = {
    "stock": "Inventory", "apy": "Supplier payables", "ar": "Customer receivables", "vi": "Input VAT",
    "vo": "Output VAT", "sales": "Sales", "cost": "Cost of sales", "asset": "Fixed assets",
    "tools": "Inventory items in use", "dep": "Depreciation expense", "accdep": "Accumulated depreciation",
    "wear": "Inventory wear expense", "accwear": "Accumulated inventory wear", "cash": "Cash",
    "capital": "Capital", "wages": "Wage expense", "pay": "Wages payable", "contrib": "Contributions payable",
    "tax": "Tax payable", "advance": "Staff advances", "er": "Employer contribution expense",
}
IMOBIX_CHARGES = {"fixed": {"expense": "dep", "accumulated": "accdep"},
                  "inventory": {"expense": "wear", "accumulated": "accwear"}}
SALIX_ACCOUNTS = {"wages": "wages", "payable": "pay", "contributions": "contrib", "tax": "tax",
                  "advances": "advance", "employer_expense": "er"}


def run(db, data):
    period = "2025-01"
    # All other business records depend on at least one of these tables.
    if db.execute("""SELECT 1 WHERE EXISTS (SELECT 1 FROM account)
        OR EXISTS (SELECT 1 FROM employee) OR EXISTS (SELECT 1 FROM locked_period)""").fetchone():
        raise ValueError("Choose a fresh database for the demo.")
    contix.accounts(db, {"accounts": [{"code": code, "name": name} for code, name in ACCOUNT_NAMES.items()]})
    contix.entry(db, {"reference": "OPEN", "day": "2024-12-31", "lines": [
        {"debit": "cash", "credit": "capital", "amount": "10000.00", "description": "Opening capital"}]})

    gestix.movement(db, {"reference": "R-001", "day": "2025-01-02", "warehouse": "Main", "partner": "Supplier A",
        "direction": "in", "accounts": {"inventory": "stock", "party": "apy", "vat": "vi"},
        "lines": [{"item": "PAPER", "quantity": "10", "net": "100.00", "vat": "12.00"}]})
    gestix.movement(db, {"reference": "S-001", "day": "2025-01-07", "warehouse": "Main", "partner": "Customer A",
        "direction": "out", "accounts": {"inventory": "stock", "party": "ar", "vat": "vo", "sales": "sales", "cost": "cost"},
        "lines": [{"item": "PAPER", "quantity": "4", "net": "80.00", "vat": "9.60"}]})

    imobix.acquire(db, {"id": "A-1", "kind": "fixed", "name": "Workshop press", "day": "2025-01-02",
        "starts": period, "cost": "1200.00", "residual": "120.00", "life_months": 12,
        "accounts": {"asset": "asset", "payable": "apy"}})
    imobix.acquire(db, {"id": "T-1", "kind": "inventory", "name": "Tool kit", "day": "2025-01-02",
        "starts": period, "cost": "90.00", "life_months": 3, "accounts": {"asset": "tools", "payable": "apy"}})
    charges = imobix.depreciation(db, {"period": period, "accounts": IMOBIX_CHARGES})

    salix.employee(db, {"id": "E-1", "name": "Example Employee", "starts": "2025-01-01", "gross": "3000.00"})
    payroll = salix.payroll(db, {"period": period, "employees": [{"id": "E-1", "worked_percent": 100, "extras": "100.00"}],
        "accounts": SALIX_ACCOUNTS, "rates": {"employee_percent": 11, "tax_percent": 8, "employer_percent": 4}})

    pending = contix.pending(db, {"period": period})
    imported = [contix.import_notes(db, {"period": period, "origin": module}) for module in ("Gestix", "Imobix", "Salix")]
    balance = contix.trial_balance(db, {"period": period})
    return {"period": period, "staged_notes": pending, "imported": imported,
            "stock": gestix.stock(db, {}), "charges": charges, "payroll": payroll,
            "debits_cents": sum(row["debit_cents"] for row in balance),
            "credits_cents": sum(row["credit_cents"] for row in balance)}
