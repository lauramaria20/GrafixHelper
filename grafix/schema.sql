CREATE TABLE IF NOT EXISTS account (
    code TEXT PRIMARY KEY,
    name TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS locked_period (
    period TEXT PRIMARY KEY
);
CREATE TABLE IF NOT EXISTS journal (
    id INTEGER PRIMARY KEY,
    day TEXT NOT NULL,
    origin TEXT NOT NULL,
    reference TEXT NOT NULL,
    posted INTEGER NOT NULL CHECK (posted IN (0, 1)),
    UNIQUE (origin, reference)
);
CREATE TABLE IF NOT EXISTS journal_line (
    journal_id INTEGER NOT NULL REFERENCES journal(id),
    position INTEGER NOT NULL,
    debit TEXT NOT NULL REFERENCES account(code),
    credit TEXT NOT NULL REFERENCES account(code),
    cents INTEGER NOT NULL CHECK (cents > 0),
    description TEXT NOT NULL,
    PRIMARY KEY (journal_id, position),
    CHECK (debit <> credit)
);
CREATE TABLE IF NOT EXISTS stock (
    warehouse TEXT NOT NULL,
    item TEXT NOT NULL,
    units INTEGER NOT NULL CHECK (units >= 0),
    cents INTEGER NOT NULL CHECK (cents >= 0),
    PRIMARY KEY (warehouse, item)
);
CREATE TABLE IF NOT EXISTS stock_document (
    reference TEXT PRIMARY KEY,
    day TEXT NOT NULL,
    direction TEXT NOT NULL CHECK (direction IN ('in', 'out')),
    warehouse TEXT NOT NULL,
    partner TEXT NOT NULL,
    party_account TEXT NOT NULL REFERENCES account(code),
    journal_id INTEGER NOT NULL REFERENCES journal(id)
);
CREATE TABLE IF NOT EXISTS stock_line (
    reference TEXT NOT NULL REFERENCES stock_document(reference),
    position INTEGER NOT NULL,
    item TEXT NOT NULL,
    units INTEGER NOT NULL CHECK (units > 0),
    inventory_cents INTEGER NOT NULL CHECK (inventory_cents >= 0),
    net_cents INTEGER NOT NULL CHECK (net_cents > 0),
    vat_cents INTEGER NOT NULL CHECK (vat_cents >= 0),
    PRIMARY KEY (reference, position)
);
CREATE TABLE IF NOT EXISTS settlement (
    reference TEXT PRIMARY KEY,
    document TEXT NOT NULL REFERENCES stock_document(reference),
    day TEXT NOT NULL,
    cents INTEGER NOT NULL CHECK (cents > 0),
    journal_id INTEGER NOT NULL REFERENCES journal(id)
);
CREATE TABLE IF NOT EXISTS asset (
    id TEXT PRIMARY KEY,
    kind TEXT NOT NULL CHECK (kind IN ('fixed', 'inventory')),
    name TEXT NOT NULL,
    acquired TEXT NOT NULL,
    starts TEXT NOT NULL,
    cost_cents INTEGER NOT NULL CHECK (cost_cents > 0),
    residual_cents INTEGER NOT NULL CHECK (residual_cents >= 0 AND residual_cents <= cost_cents),
    life INTEGER NOT NULL CHECK (life > 0),
    disposed TEXT,
    acquisition_journal INTEGER NOT NULL REFERENCES journal(id)
);
CREATE TABLE IF NOT EXISTS depreciation (
    asset_id TEXT NOT NULL REFERENCES asset(id),
    period TEXT NOT NULL,
    cents INTEGER NOT NULL CHECK (cents >= 0),
    journal_id INTEGER REFERENCES journal(id),
    PRIMARY KEY (asset_id, period)
);
CREATE TABLE IF NOT EXISTS employee (
    id TEXT PRIMARY KEY,
    name TEXT NOT NULL,
    starts TEXT NOT NULL,
    gross_cents INTEGER NOT NULL CHECK (gross_cents > 0)
);
CREATE TABLE IF NOT EXISTS payroll_run (
    period TEXT PRIMARY KEY,
    journal_id INTEGER NOT NULL REFERENCES journal(id),
    assumptions TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS payslip (
    period TEXT NOT NULL REFERENCES payroll_run(period),
    employee_id TEXT NOT NULL REFERENCES employee(id),
    worked_basis_points INTEGER NOT NULL CHECK (worked_basis_points BETWEEN 0 AND 10000),
    extras_cents INTEGER NOT NULL CHECK (extras_cents >= 0),
    relief_cents INTEGER NOT NULL CHECK (relief_cents >= 0),
    gross_cents INTEGER NOT NULL CHECK (gross_cents > 0),
    contributions_cents INTEGER NOT NULL CHECK (contributions_cents >= 0),
    tax_cents INTEGER NOT NULL CHECK (tax_cents >= 0),
    net_cents INTEGER NOT NULL CHECK (net_cents >= 0),
    advance_cents INTEGER NOT NULL CHECK (advance_cents >= 0),
    payable_cents INTEGER NOT NULL CHECK (payable_cents >= 0),
    employer_cents INTEGER NOT NULL CHECK (employer_cents >= 0),
    PRIMARY KEY (period, employee_id)
);
