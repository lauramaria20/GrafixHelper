# Grafix internals

The four products pair a Microsoft Access front end with a separate company database. Operational applications can produce accounting notes that the operator imports into Contix. The supplied files also include historical front ends, database updaters, shared utilities, and external helpers for statutory declarations and portal workflows.

This report uses three kinds of evidence. **Observed** identifies a catalog entry, stored SQL expression, package member, or declaration read from a supplied artifact. **Documented** identifies behavior described in the vendor's help or history. **Derived** identifies a conclusion drawn by matching those sources. Where VBA or runtime information is missing, a control or module name establishes its existence only. The [Jet catalog](../evidence/jet-catalog.json) and [query traces](../evidence/query-traces.json) identify the underlying files by SHA-256.

## Startup and storage

1. The legacy installer declares an Access Runtime and Sagekey launcher. The descriptive shortcuts select per-product `Software\GrafixSoft\…` configuration. The short shortcuts point directly at `C:\Grafix\<Product>10.mde`. [Installation evidence](packaging.md)
2. The root front ends report Jet `4.0`, Access metadata `09.50`, and `MDE=T`. All four declare `Form.frmCopy` as the startup form and hide the default database window. They each contain a macro named `AutoExec` and one named `AutoKeys`. The catalog does not establish the order or body of the startup events. `StartUpMenuBar` is `Contabilitate`, `Gestiune`, `Imobix`, and `Salarii` respectively. [Jet catalog](../evidence/jet-catalog.json)
3. Linked aliases point to databases under the corresponding `ContixDB`, `GestixDB`, `ImobixDB`, or `SalixDB` directory. The path stored in each front end reflects a selected company on its original installation. Imobix's selected path names the example `ex_imo.mdb`. The included `*BE.mdb` files provide readable schema evidence for the distributed back-end shapes. The legacy help describes company selection and links to a company file. Local front-end tables support staging, settings, reports, and declarations. [Jet catalog](../evidence/jet-catalog.json) · [Help workflows](help-workflows.md)
4. Contix and Gestix each link `Istoric` from `Utils.mde`. That utility database carries `Agenti`, `Istoric`, and `tblParteneri`, with forms `frmCUI`, `frmRTVAI`, and `frmVerificareParteneri`. This is direct evidence of a shared data dependency. The app versions and call paths that populate those tables are unresolved. [Jet catalog](../evidence/jet-catalog.json)

## Root build inventory

Counts come from DAO's catalog. Table counts drop `MSys…` objects; query counts include internal queries with names beginning `~`.

| Root front end | Tables | Linked tables | Queries | Forms | Reports | Modules | Macros |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| `Contix10.mde` | 141 | 18 | 799 | 110 | 102 | 44 | 4 |
| `Gestix10.mde` | 136 | 37 | 926 | 172 | 190 | 43 | 4 |
| `Imobix10.mde` | 24 | 15 | 138 | 50 | 47 | 25 | 4 |
| `Salix10.mde` | 103 | 13 | 401 | 65 | 54 | 38 | 3 |

The four root back ends expose 17, 36, 15, and 13 table definitions respectively. For protected Gestix and Imobix tables, DAO exposed names but withheld some field and index definitions. The evidence retains the coverage gap. The data dictionary gives their available fields and primary indexes. [Back-end data dictionary](schema.md)

## Stored-query traces

### Contix ledger and work periods

The persistent `tblNC` schema has paired debit and credit symbols, the journal and period, document and partner information, currency and amounts, and source flags `ImpGest`, `ImpImo`, and `ImpSal`. `PLANCont` stores account descriptions and account type; `tblSoldInit` stores distinct debit and credit opening amounts and turnovers. `tblLockLuna` has dedicated period fields, and the front end has `frmLockLuna` and `basLockLuna`. The app's year-close conventions include period numbers above 12 in the saved import filters.

The trial balance chain is `u_qryBalanta` → `qryPreBalanta` → `qryBalanta`. The intermediate query adds opening amounts to cumulative debit and credit turnovers and filters symbols matching `8*` out of this particular report path. `qryBalanta` joins to `PLANCont`, groups by symbol and account type, calculates prior turnover by subtracting the month from the cumulative amount, and calls `fSFDebit` and `fSFCredit` for final balances. Those function bodies were unavailable. Alternative statements such as `repBalantaClase` and `Balanta2_Cumulata` have separate catalog entries. [Saved SQL](../evidence/query-traces.json) · [Contix walkthrough](contix.md)

### Gestix stock and transaction handling

`tblIntrari` and `tblIntDet` join on `IntrariID`. `tblIesiri` and `tblIesDet` join on `IesiriID`. `qrySitStocuriIntrari` creates `tmp_SitStocuri` from receipts at or before the operator's cutoff date, with a supplier filter. `qrySitStocuriIesiri` appends issues up to the same date. `qrySitStocuri2` groups receipts and issues by warehouse, article, unit and price dimensions, sums quantity in minus quantity out, filters out `Servicii` and balances within ±0.001, and calculates separate purchase- and sale-price valuations. `Pre_RegistrulStocurilor` projects the stock-register columns. These stored queries establish the report math for this path and leave item allocation and valuation selection open.

`qryExportIncasari` appends collection notes to `NCExp`, linking receipts to the sales document, the customer account and the cash or bank account. It carries the original document number, type and date as follow-up fields. `qryExportPlati` provides the supplier-side path. Newer modules are visible as `basEFactura` and `basETransport`, with distinct SQL for invoice headers, lines, staging and transport records. Their call paths to the separate Java or .NET helpers were not observed. [Saved SQL](../evidence/query-traces.json) · [Gestix walkthrough](gestix.md)

### Imobix fixed assets, wear and accounting notes

The catalog distinguishes `tblImobilizari` (fixed assets) and `tblObInv` (inventory items), with `tblCalculImo`, `tblCalculAmoLunara`, utilization indexes in `tblGradUtil`, and `tblLeasingDetalii`. `qryCalcAmoLunara` writes a dated amount to `tblCalculAmoLunara` for eligible assets. It uses a positive monthly override when present. Otherwise it uses annual depreciation divided by 12 and multiplied by the utilization index divided by 100, wrapped in `CCur`. The date must fall inside the asset-year interval and the asset must be active under the disposal, conservation, and block flags checked by that query. This is one saved calculation branch. The source of all annual depreciation values and the full override policy remain open.

`qry_u_NC` is a union of export branches. Its acquisition branches link the asset or item to its partner and chart of accounts and include separate VAT lines for eligible records. `qryNC_Export` removes zero amounts and attaches company and journal fields, while `qryNC_Export_Oper` also filters by operation type. `qryImportDateImo` in Contix confirms the receiving fields and preserves `ImpImo`. [Saved SQL](../evidence/query-traces.json) · [Imobix walkthrough](imobix.md)

### Salix personnel, payroll and accounting notes

`tblPersonal` stores personnel and employment attributes, `tblPontaj` stores employee-period time entries, `tblSal` stores the period payroll result, and `tblNcSal` maps operations to debit, credit, journal and description. `qryGenState1` gathers personnel settings for the selected month and year. The visible `qryGenState2_2018` branch inserts calculated rows into `tblSal` and derives working hours from hours per day and working days. Its gross calculation adds selected allowances and bonuses to base pay. Subsequent calculations use contribution parameters, deductions, and tax with functions including `fRoundN`, `fPlafonCASAng`, `fDed2023`, and `fImpSal2008`. The query name identifies a branch. Its precedence over other branches and the VBA functions remain unknown.

`u_mtqryExportNC` creates `tmp_ExportNC` from `tblNcSal`, stamps the selected payroll period's last day, marks the note `ImpSal`, and calls `fExportNC` for each mapped operation's amount. `qryImportDateSal` in Contix reads the Salix staging table into `tblNC`. [Saved SQL](../evidence/query-traces.json) · [Salix walkthrough](salix.md)

## Cross-application contract

| Producer | Compiled receiving query | Contix staging source | Persistent result |
| --- | --- | --- | --- |
| Gestix | `qryImportDate` | `NCImp` | `tblNC` with `ImpGest`, original follow-up document fields and VAT status |
| Imobix | `qryImportDateImo` | `tmp_ImpDateImo` | `tblNC` with `ImpImo`, selected positive amounts, description shortened to 50 characters by the query |
| Salix | `qryImportDateSal` | `tmp_ImpDateSal` | `tblNC` with `ImpSal`, selected positive amounts, currency fields populated by this query |

All three use the form's current period and fiscal year. Separate routines handle other files, companies and currency cases. The stored SQL shows the append mappings after staging, and the vendor help provides the export/import operator sequence. Physical exchange file formats, workbook templates, duplicate policy and failure rollback remain unverified. [Saved SQL](../evidence/query-traces.json) · [Help workflows](help-workflows.md)

### Statutory and portal integrations

Contix has D394 and D406/SAF-T local staging tables and query families. Gestix has e-Factura and e-Transport staging queries and modules, plus stored SPV-related tables in its back end. Salix has a D112 employee and employer data model and release-history coverage. The supplied DUKIntegrator Java packages show declaration validation, PDF creation and optional signing modes. The separate `OAuth2-Anaf.exe` contains an OAuth token model and certificate-related methods. Together those sources identify supported-looking operation surfaces and shared components. The evidence leaves submission and authorization call paths, transport failures, and live versions of the statutory schemas unresolved. [Installation and helpers](packaging.md)

### Schema migrations

The updaters have their own forms and modules. `Update_Gestix.mde` includes `BackendVersion`, linked records, and saved update queries for articles, cash journal, receipts, payments and configuration. `Update_Imobix.mde` has saved updates for classification and inventory. `Update_Salix.mde` carries alternate `…Nou` tables and named migration queries for company, personnel and payroll structures. `Update_Contix.mde` has alternate tables and two forms, but DAO exposed zero saved queries. The evidence does not resolve the order of checks or VBA-driven work in any updater. [Jet catalog](../evidence/jet-catalog.json) · [Selected migration SQL](../evidence/query-traces.json)

## Coverage and repeatability

- DAO 3.6 opened 47 of 48 selected, SHA-256-verified scratch copies read-only, including the active front ends, shipped back-end templates, historical variants, examples, and updater databases. `Contix10 - Copy.mde` returned an unrecognized format error. The database catalogue scripts never launched the vendor applications or ran saved SQL.
- The help analysis indexed 41 topics from five CHMs. Archive work covered the two large snapshots, release and historical archives, and the four legacy installer bundles. Large archives are represented by file counts and selected component identities in the evidence. [Help workflows](help-workflows.md) · [Installation and updates](packaging.md)
- Compiled VBA, macro bodies, AutoExec order, form event handlers, exact runtime file and registry effects, and effective portal interactions remain unverified. The two older `.mdb` front-end backups contain cataloged modules. Matching source exports from the appropriate build or controlled runtime observations would be needed to prove full branch behavior. The reference code models selected business workflows and its computations have their own documented rules.
- The host exposed no connected REA tool. The local REA launcher rejected the installed Node.js 24.16.0, and this checkout had no built CLI. Jet facts come from DAO, help facts from offline HTML Help extraction, and package facts from format-aware archive, MSI and JVM metadata readers. The delivered evidence identifies the method and source for each result.

To reproduce the Jet inventory on Windows with 32-bit DAO 3.6 installed, use a scratch output path for the SQL-bearing capture. The build script keeps the selected traces and strips the rest of the SQL from the deliverable catalog.

```powershell
$reader = (Resolve-Path tools/Inspect-JetCatalog.ps1).Path
$capture = Join-Path ([IO.Path]::GetTempPath()) 'grafix-local-catalog.json'
& "$env:windir/SysWOW64/WindowsPowerShell/v1.0/powershell.exe" -NoProfile -NonInteractive -File $reader -Source D:/Grafix -OutputFile $capture -IncludeQuerySql
python tools/build_jet_views.py $capture .
```
