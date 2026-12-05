# Grafix investigation and reference implementation

This project documents the four Grafix Windows applications supplied in `D:/Grafix` and contains runnable Python reference implementations of their central workflows. The legacy products are Microsoft Access applications with separate company databases. Gestix, Imobix and Salix prepare accounting notes that Contix can import into its general ledger.

## Documentation

- [System internals](docs/internals.md) follows startup configuration, data ownership, stored SQL, accounting transfers, integrations and migrations.
- [Contix](docs/contix.md), [Gestix](docs/gestix.md), [Imobix](docs/imobix.md) and [Salix](docs/salix.md) cover the shipped help, reports and version histories for each application.
- [Back-end data dictionary](docs/schema.md) lists the distributed Access tables and readable field and primary index definitions.
- [Installation, archives and external helpers](docs/packaging.md) traces legacy MSI packages, historical updates, the two large snapshots, DUKIntegrator and the ANAF OAuth helper.
- [Help workflows](docs/help-workflows.md) explains the shared company, fiscal-period and accounting-note workflow.
- [Evidence](evidence/) includes the full selected Jet catalogs, exact saved SQL for representative traces, archive manifests, and the CHM topic index. Each evidence file gives source identities. [Inspection tools](tools/) can regenerate the records.

The evidence comes from static inspection of 48 selected Access databases, five compiled help files, the installer packages and update archives. The shipped help and histories were treated as source documents. The compiled applications, installers, update databases and portal helpers were inspected without running them or reading company transaction rows. The internals report records remaining gaps, including compiled VBA and macro bodies, legacy migration order and runtime behavior.

## Run the reference applications

Use Python 3.10 or later. The project uses the standard library and SQLite. From this project folder, create a fresh synthetic workspace and inspect its results.

```powershell
python -m grafix --db demo.sqlite3 demo
python -m grafix --db demo.sqlite3 gestix stock
python -m grafix --db demo.sqlite3 gestix balances
python -m grafix --db demo.sqlite3 imobix register
python -m grafix --db demo.sqlite3 salix payslips --period 2025-01
python -m grafix --db demo.sqlite3 contix journal --period 2025-01
python -m grafix --db demo.sqlite3 contix balance --period 2025-01
python -m unittest discover -s tests -v
```

The demo stages seven notes, imports all seven into Contix and shows matching debit and credit totals. `demo` requires a fresh workspace path. [Reference command guide](docs/reference-apps.md) explains every entry point and provides sample inputs.

| Module | Reference behavior | Source |
| --- | --- | --- |
| Contix | Chart of accounts, journal entries, period locks, explicit sibling imports and trial balance. | [contix.py](grafix/contix.py) |
| Gestix | Receipts and issues by warehouse, stock value, customer and supplier balances, settlements and accounting notes. | [gestix.py](grafix/gestix.py) |
| Imobix | Fixed assets and inventory items, acquisitions, monthly depreciation or wear, a disposal register and accounting notes. | [imobix.py](grafix/imobix.py) |
| Salix | Personnel, time inputs, period payroll, payslips and accounting notes with caller-supplied rates. | [salix.py](grafix/salix.py) |

The implementation uses an original CLI, one SQLite file per company and educational accounting and payroll rules. Its purpose is to make the data flow and state changes inspectable with synthetic records. Production parity, legacy file compatibility, statutory filing and live portal behavior remain outside the reference implementation. [Reference design and boundaries](docs/reference-apps.md)
