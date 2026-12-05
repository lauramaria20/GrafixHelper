# Imobix — fixed assets and inventory items

Imobix keeps two registers: fixed assets (`Imobilizări`) and inventory items in use (`Obiecte de inventar`). It tracks company assets by profit center and physical location, calculates monthly depreciation for fixed assets, and prepares accounting notes for Contix.

This walkthrough describes the shipped help and version history. The [help index](../evidence/help-index.json) records their source paths, member names, and hashes. Screen labels refer to the historical help, and runtime behavior for the supplied build is unverified.

## Company and configuration

The company selector creates or connects a backend `.mdb`, selects an existing company file, and can connect to a shared path on a local network. It also describes file deletion and backup. The formal company identity printed on reports is completed separately from the physical filename. Select the operating year and month from the main screen.

Configuration includes profit centers, locations, account chart, utilization grades, fixed-asset classification codes, inflation coefficients, and partner records. The help describes a default headquarters value for both profit center and location. Missing master records may be added while editing an asset or inventory item.

An account-correspondence screen maps asset accounts to depreciation accounts for export into Contix. The help describes access history and three roles: administrator, operator, and secretary. Administrators can maintain users, operators can enter and change records and view reports, and secretaries can view and print reports. The documented operator cannot delete records. The help describes account selection when a user has been configured.

Sources `Imobix.chm` → `Structura.htm`, `PrimiiPasi.htm`.

## Asset register and monthly processing

1. Open the appropriate register for a fixed asset or an inventory item. Fixed assets can be browsed by a list or searched by a field such as inventory number. The editor begins with existing fields locked. The operator explicitly adds or unlocks a record for edit and then saves it.
2. Associate the register entry with the relevant profit center, location, partner and account information. The fixed-asset form can generate its reception note and depreciation plan for the active record.
3. Select the operating month and invoke the fixed-asset depreciation calculation. Open the separate monthly values form to review generated amounts and make permitted adjustments. The version history attributes user-set monthly depreciation to 1.3 and leased-asset tracking to 1.7.
4. Use the accounting-note form to preview or export fixed-asset acquisitions, inventory-item acquisitions, fixed-asset depreciation, inventory-item wear, or all four categories. The Contix help documents an arbitrary export period and configured account mappings as inputs to this process. It states that accounting notes for fixed-asset sale/removal require manual entry in Contix. See [Contix imports](contix.md#imports-from-the-other-applications).

Sources `Imobix.chm` → `Structura.htm`, `PrimiiPasi.htm`, `GenRap.htm`. `contix.chm` → `Import.htm`.

## Outputs

| Report group | Documented outputs |
| --- | --- |
| Individual records | Fixed-asset card, inventory-items-in-use card, labels, reception note, depreciation plan. |
| Registers and summaries | Inventory list, inventory-number register, general journal, fixed-asset balance, accounting notes, and other analyses. |
| Disposals | Removal-from-service report (`Proces verbal de scoatere din funcțiune`). |
| Presentation | A4 preview/print, page selection, and report export in HTML, XML, or RTF according to the help. |

Sources `Imobix.chm` → `PrivireGenerala.htm`, `Structura.htm`, `GenRap.htm`. `ImobixIstoric.txt` records residual-value and depreciation-balance reports in 1.1 and has a latest listed entry of 1.7 in December 2017. The history date establishes the age of the text, while the executable version requires independent identification.

## Open implementation questions

The help does not establish depreciation methods by classification, convention for starting or stopping depreciation, treatment of purchase changes or inflation, rounding and residual-value rules, lease schedules, and the representation or correction of generated accounting notes. The documented monthly adjustment function alone cannot establish the underlying calculation.
