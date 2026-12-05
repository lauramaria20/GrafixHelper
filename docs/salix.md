# Salix — personnel records and payroll

Salix stores personnel and employment information, calculates monthly payroll, produces payment and employer reporting outputs, and prepares payroll accounting notes for Contix.

This walkthrough describes the shipped help and version history. The [help index](../evidence/help-index.json) records their source paths, member names, and hashes. Screen labels refer to the historical help, and runtime behavior for the supplied build is unverified.

## Company and configuration

The startup selector creates or opens a company data file, distinguishes the filename from the actual company name, and exposes archival functions such as backup and compaction. The documented delete action removes the selected data file. A company needs an operating year and at least one organizational department. Company identity and user administration are on the general/configuration page. The help describes an access-history view and administrator, secretary, and operator roles.

The employee form separates personnel information into tabs and supports search through a personnel list. It represents employee contract status, advances, dependants and deductible details among other information. Historical help distinguishes an inactive contract from removal. Inactive personnel are skipped by future payroll generation and earlier calculations stay in the database. Personnel deletion requires removing the related payroll records across periods and the employee's dependants first.

Configurable rule screens include basic and supplemental allowances, other deductions, employee contributions, employer contributions, and income-tax brackets. The help distinguishes numeric zero from a null value for optional monetary and rate fields used by the calculation.

Sources `salix.chm` → `PrimiiPasi.htm`, `Structura.htm`, `PrivGen.htm`.

## Monthly payroll processing

1. Select the company and operating month, complete personnel and contract inputs, then invoke payroll generation. Salix proposes a working-day count, and the historical form lets the operator override it before generating payroll.
2. The generator prepares the active employees' rights and obligations for that month. The help describes replacement of existing generated figures when running the same month's generation again.
3. Inspect the generated rows through a separate per-employee view. Edits to inputs such as a bonus recalculate dependent gross income, taxes, and income tax. The help describes explanatory tooltips/status text with details for individual calculated fields.
4. A generated payroll row can be removed for an individual employee. A separate command removes generated payroll for the whole selected month. Historical reports draw from the selected month and may distinguish employees from collaborators.
5. For accounting, Salix previews and exports notes for the active month. A configuration form defines which accounts and journal will be used. Contix imports the resulting notes into the selected company's current period. The historical import help describes manual handling of temporary incapacity indemnity notes. See [Contix imports](contix.md#imports-from-the-other-applications).

Sources `salix.chm` → `Structura.htm`, `PrimiiPasi.htm`, `Rapoarte.htm`. `contix.chm` → `Import.htm`.

## Outputs

- Advance and bonus registers, gross and net income calculation, payroll register and salary slips, payroll summary, meal voucher statement, and employee card-transfer lists for advance or settlement.
- Single-person or complete personnel profiles, personnel lists, historical insurer attachments and tax documents.
- Report preview, selective printing, and editable Word output in the historical workflow when Word is installed.
- The release history adds timesheets in 3.1, lists D205 and D112 changes in later entries, and reports D112 updates as recently as 6.5 in July 2026. It also records payroll-rule changes specific to periods or sectors such as agriculture and construction.

Sources `salix.chm` → `PrivGen.htm`, `Rapoarte.htm`. `SalixIstoric.txt` records the later versions.

## Open implementation questions

The available help explains payroll inputs, intermediate fields and application behavior when recalculating. The exact period-specific calculation tables, exemptions, precedence, rounding, D112 serialization and any workflow after declaration generation remain unverified. Historical texts describe their period rather than current filing requirements.
