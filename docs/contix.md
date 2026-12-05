# Contix — general ledger and financial reporting

Contix is the suite's general ledger. An operator selects a company and fiscal month, records debit and credit account pairs in specialized journals, runs month-end closing operations, and reads financial statements derived from the posted entries. It also imports accounting notes prepared by Gestix, Imobix, and Salix.

This walkthrough describes the shipped help and version history. The [help index](../evidence/help-index.json) records their source paths, member names, and hashes. Screen labels refer to the historical help, and runtime behavior for the supplied build is unverified.

## Company and chart of accounts

| Operation | Documented behavior |
| --- | --- |
| Create or connect a company | The file selector opens a register of companies. A new company has a short file identifier, a display name, and a location. The help describes a file identifier of up to eight alphanumeric characters and a resulting company `.mdb`. The company profile has a separate formal name and fiscal details. |
| Set the starting period | Choose the operating year and first month of entry. An established company carries opening debit or credit balances and cumulative turnover through the month preceding the first live month. The help puts those values on the same opening row per account. |
| Configure posting | Edit chart of accounts, journal types, reusable transaction explanations, partners, and configured VAT/profit-tax parameters. The example for adding a child account deactivates the parent for direct posting, and an account used during the year cannot be deleted through the documented workflow. |
| Manage company files | The documented deletion action removes the associated database file. The data-save action creates a database archive. |

Sources `contix.chm` → `PrimiiPasi.htm`, `PrivireGenerala.htm`.

## Daily entry, VAT and month-end

1. Select a month and journal. The help distinguishes cash in local currency, bank in local currency, their foreign-currency counterparts, supplier journals for merchandise or goods, and miscellaneous transactions. It documents families such as `CL`, `BL`, `CV`, `BV`, `FM`, and `FB` for additional journals. Proper classification determines which entries feed report categories.
2. Add or edit individual accounting entries. The help shows document date and number, debit/credit accounts, amount, an explanation, a VAT selection, and a partner where applicable. Explanations can be defaulted from predefined entries. If a partner is missing, the operator can add it from the journal form. The current-month/current-journal list navigates between entries.
3. When a taxable entry uses the configured normal VAT option, the next entry can be prefilled as a separate VAT line using the original base and tax-account mapping. The operator can override the proposed values. The VAT-excluded selection omits the line from VAT journals. The cash/bank journal forms show recalculated balance and turnover, and the entry form aggregates the current document's displayed total.
4. Once entries are ready, close VAT accounts and income/expense accounts. These generate lines in the `TVA` and `IVC` journals. If a relevant entry changes later, the help directs the operator to run the applicable closure again.
5. Run the optional coefficient K calculation for merchandise markup and suggested inventory-discharge entries. The help says the resulting entries are recommendations entered by the operator if needed. Current-month search spans journals, then the operator returns to the originating journal to edit a matching entry.
6. At year transition, the historical workflow permits temporary entries for January through March of the following fiscal year. Starting a new year carries those entries into their ordinary January–March periods.

Sources `contix.chm` → `PrimiiPasi.htm`, `IntroDate.htm`, `PrivireGenerala.htm`.

## Imports from the other applications

The sending application prepares an accounting-note batch. Contix selects the destination company and target month and runs the corresponding import. The help describes a confirmation for adjusting imported dates or period representation when using the next-year January–March slots. Imported entries can be deleted from the selected month and imported again.

| Source | Preparation and handoff |
| --- | --- |
| [Gestix](gestix.md) | Select a period and operations such as stock receipts/issues, cash in local currency, receipts from customers and payments to suppliers. In Contix, the preprocessing step can create missing partners. A missing account produces a warning and blocks the actual import until the account is configured. After preprocessing, the operator invokes import. |
| [Imobix](imobix.md) | Select a period and one or more classes of asset acquisitions, inventory-item acquisitions, asset depreciation, and inventory-item wear. The sender previews the notes and exports them using configured account correspondences. The historical help leaves asset sale/disposal accounting to manual entry. |
| [Salix](salix.md) | Generate and preview payroll accounting notes for the sending module's active month. Accounts and journal mappings are configurable. The historical help leaves certain temporary incapacity indemnity accounting entries to manual entry. |

Source `contix.chm` → `Import.htm`.

## Outputs

- Trial balance in four- and five-column variants, account detail for a month or year to date, and general ledger (`Cartea mare`).
- Monthly journals, accounting notes, VAT purchase/sales journals, cash/bank register, and general journal. The help describes local- and foreign-currency versions for several journal reports.
- Analytical turnover by account and year-to-date supplier/customer positions. For some reports the operator selects an account or parameters before previewing or printing.
- Release history cites D390, D394, affiliated-entity support, accounting-entry templates, and SAF-T changes. Those features were developed beyond the CHM workflow coverage.

Sources `contix.chm` → `GenRap.htm`, `PrivireGenerala.htm`. `ContixIstoric.txt` records Gestix, Salix, and Imobix import appearing in versions 1.5, 2.2, and 2.5 respectively. Its latest listed entry is 4.9 in May 2025, citing SAF-T changes, features, reports, and performance work.

## Open implementation questions

The help describes inputs and outputs for month-end closing and complex reports. It leaves exact posting order, rounding, account-dependent exceptions, audit and rollback behavior, binary export format, SAF-T serialization, and version-specific differences to schema, code, or runtime evidence. Historical examples explain the flow and should be read in their original accounting period.
