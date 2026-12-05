# Reference application commands

Run these commands from the project folder. Supply a new `.sqlite3` path or a database created by this code with `--db`. Each database represents one company. Application actions use a single transaction. An invalid input, missing account or rejected document rolls back the operation. Reports return JSON. Money inputs are decimal amounts with up to two places and report amounts ending in `_cents` are integer cents. Stock quantities have up to three places, so an output of `6000` thousandths represents six units. Dates use `YYYY-MM-DD` and periods use `YYYY-MM`.

Any command can read a JSON object through `--input path.json` or via standard input with `--input -`. Both accept UTF-8 with an optional byte order mark. The `--period` flag can supply the `period` field when no payload file is needed. The example output and test fixtures are synthetic.

## Contix

| Action | Input | Effect |
| --- | --- | --- |
| `accounts` | `accounts` array of `code` and `name` objects | Adds the chart accounts used by all four modules. |
| `entry` | `reference`, `day`, `lines` with `debit`, `credit`, `amount`, `description` | Posts an entry directly to the period. Each line specifies an equal debit and credit amount. A starting balance can be entered as a dated journal. |
| `pending` | `period` | Lists the accounting notes staged by sibling modules. |
| `import` | `period`, `origin` equal to `Gestix`, `Imobix` or `Salix` | Posts all pending notes from that source and period. Repeating a successful import picks up previously unimported notes only. |
| `journal` | `period` | Shows posted documents, sources and their paired lines. |
| `balance` | `period` | Shows opening and closing net balances and separate debit and credit turnover by account. Positive net is debit. |
| `lock` | `period` | Blocks Contix posting and imports to that period. Operational modules can still produce notes. |

Example after the demo. This enters a simple operational expense.

```powershell
@'
{"reference":"C-001","day":"2025-02-01","lines":[
  {"debit":"cost","credit":"cash","amount":"25.00","description":"Sample expense"}
]}
'@ | python -m grafix --db demo.sqlite3 contix entry --input -
```

The stored legacy trial balance distinguishes beginning debit and credit sides and uses account-type functions. This code presents signed opening and closing totals. Its period locks operate on calendar months. It leaves account hierarchies, year-end and VAT closing, currency, statutory reports and period overrides to the investigation documentation. [Legacy query traces](internals.md#contix-ledger-and-work-periods)

## Gestix

| Action | Input | Effect |
| --- | --- | --- |
| `movement` | `reference`, `day`, `warehouse`, `partner`, `direction` (`in` or `out`), an `accounts` object and `lines` | Records a purchase/receipt or a sale/issue, updates stock, and stages an accounting note. Warehouse movements must arrive in date order. |
| `stock` | Optional `warehouse` | Shows on-hand quantity and cost by warehouse and item. |
| `documents` | `warehouse` | Shows document lines and cost, net, VAT and note identity. |
| `settle` | `reference`, `document`, `day`, `amount`, `bank_account` | Applies a customer receipt or supplier payment using the source document's party account, and stages a note. Partial settlement is supported. |
| `balances` | Optional `partner` | Shows billed, paid and outstanding amounts by document. |

Each movement line uses an `item` label, `quantity`, total line `net`, and optional total line `vat`. The accounts object uses `inventory` and `party` on both sides, `vat` when VAT is nonzero, and `sales` and `cost` for outgoing movements. On issue, inventory cost is prorated from the current warehouse-item value using moving average. The outgoing document reduces stock at cost and records the sale separately. This reference method is a design choice. The legacy stock queries group by price dimensions and the help describes other valuation modes. [Legacy stock traces](internals.md#gestix-stock-and-transaction-handling)

```powershell
@'
{"reference":"R-002","day":"2025-02-02","warehouse":"Main","partner":"Supplier A","direction":"in",
 "accounts":{"inventory":"stock","party":"apy","vat":"vi"},
 "lines":[{"item":"PAPER","quantity":"8.500","net":"85.00","vat":"10.20"}]}
'@ | python -m grafix --db demo.sqlite3 gestix movement --input -

'{"reference":"PAY-1","document":"R-002","day":"2025-02-03","amount":"20.00","bank_account":"cash"}' |
  python -m grafix --db demo.sqlite3 gestix settle --input -

'{"origin":"Gestix"}' | python -m grafix --db demo.sqlite3 contix import --period 2025-02 --input -
```

## Imobix

| Action | Input | Effect |
| --- | --- | --- |
| `acquire` | `id`, `kind` (`fixed` or `inventory`), `name`, `day`, `starts`, `cost`, optional `residual`, `life_months` and `accounts` (`asset`, `payable`) | Registers an acquisition and stages its accounting note. |
| `depreciation` | `period`, account mapping under `accounts.fixed` and `accounts.inventory`, each with `expense` and `accumulated` | Records the next charge for each eligible item and stages a note for each positive charge. Repeating the period leaves previously processed assets alone. |
| `dispose` | `id`, `day` | Records a disposal date. Charges end before the disposal month. Any disposal accounting can be entered in Contix. |
| `register` | None | Reports cost, residual value, accumulated charge, remaining balance and disposal date. |

Charges use `(cost − residual) / life` with rounding on the cumulative amount and close to the exact depreciable base. Complete eligible periods in order. The legacy system also uses annual-depreciation, utilization and override fields, in addition to separate workflows for leasing, inventory adjustments and depreciation variants. [Legacy depreciation trace](internals.md#imobix-fixed-assets-wear-and-accounting-notes)

```powershell
@'
{"accounts":{"fixed":{"expense":"dep","accumulated":"accdep"},
             "inventory":{"expense":"wear","accumulated":"accwear"}}}
'@ | python -m grafix --db demo.sqlite3 imobix depreciation --period 2025-02 --input -
```

## Salix

| Action | Input | Effect |
| --- | --- | --- |
| `employee` | `id`, `name`, `starts`, monthly `gross` | Adds a personnel record with the pay terms used by the reference model. The start month must follow any finalized payroll. |
| `payroll` | `period`, `employees` time inputs, `rates`, `accounts` | Calculates and stores each payslip and stages one payroll note. One result is stored per month. |
| `payslips` | `period` and optional `employee` ID | Reports the stored gross, contribution, tax, net, advance, payable and employer totals, along with the inputs used for that person. |

Time input requires each employee's `id` and `worked_percent`. `extras`, `relief` and `advance` default to zero. JSON `rates` requires `employee_percent`, `tax_percent`, and `employer_percent`. Accounts require `wages`, `payable`, `contributions`, `tax`, `advances` and `employer_expense` when the corresponding amounts apply. Gross equals prorated base plus extras. Employee contributions and employer contributions are computed separately from gross. Tax applies to gross after contributions and relief, floored at zero. Net pay is gross minus contributions and tax, and payable subtracts the advance. The sample rates below are fictional. The documented legacy path contains additional contract, allowance, sickness, reporting and statutory branches. [Legacy payroll trace](internals.md#salix-personnel-payroll-and-accounting-notes)

```powershell
@'
{"employees":[{"id":"E-1","worked_percent":90,"extras":"100.00","advance":"50.00"}],
 "rates":{"employee_percent":11,"tax_percent":8,"employer_percent":4},
 "accounts":{"wages":"wages","payable":"pay","contributions":"contrib","tax":"tax",
             "advances":"advance","employer_expense":"er"}}
'@ | python -m grafix --db demo.sqlite3 salix payroll --period 2025-02 --input -
```

## Connecting the four workflows

`Gestix`, `Imobix` and `Salix` write pending accounting notes into the shared reference database, and the origin, business reference and paired account entries remain visible after Contix imports them. This represents the export/import boundary in the legacy workflow. The reference stores that boundary in SQLite. The legacy physical transport, separate database layouts and duplicate-handling rules require their own evidence.

The [schema](../grafix/schema.sql) shows which application owns each record and how journal lines retain the debit and credit relationship. The [demo code](../grafix/demo.py) shows the user-level sequence in one file, and the [workflow tests](../tests/test_workflows.py) exercise it through the same CLI used above.
