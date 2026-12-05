# How to read the Grafix help evidence

The four shipped CHM files describe the application's historical workflows from an operator's perspective. The local text histories supply descriptions of later work. Together they explain the suite's division of responsibility and the operator-facing paths below. The original code, formulas, exact file formats, and matching behavior of newer binaries require separate evidence.

| Application | Responsibility | Walkthrough |
| --- | --- | --- |
| Contix | General ledger, fiscal periods, month-end and trial balance, imports from all three siblings. | [Contix](contix.md) |
| Gestix | Commercial operations, stock and stock valuation, invoices, customer receipts and supplier payments. | [Gestix](gestix.md) |
| Imobix | Asset and inventory-item registers, monthly depreciation and export of asset-accounting notes. | [Imobix](imobix.md) |
| Salix | Personnel records, monthly payroll, reporting and export of payroll accounting notes. | [Salix](salix.md) |

## Common operating model

The historical applications start with company/database selection. Company profile and fiscal year belong inside the selected company file, while the selected filename identifies its physical data file. Each frontend supplies forms to configure master data, enter operational records, and select/report over dates. Gestix and Imobix document a shared company data file with a local frontend per workstation. Historical backup, compact and delete actions operate on physical databases under the conditions described by the vendor.

The operator selects the working month or a report period. Forms in the older help describe locked existing records, an explicit command to add or edit, save and confirmation, and status hints. Report controls preview before print and vary as to additional export formats. For routine accounting exchange, the source module generates accounting entries, and Contix imports them after the operator selects a company and period. Company mapping, accounts, and period selection govern that handoff. Sources `PrimiiPasi.htm`, `pripas.html` and `Import.htm` within the indexed CHMs.

## DUKIntegrator companion

The separately shipped `ajutor.chm` and `CITESTE-MA.TXT` document a Java declaration companion. The package includes Java launcher materials and a configurable library pattern. Its historical modes accept declaration XML for validation, for creating a PDF only after successful XML validation, or for creating and digitally signing a PDF. Reports and financial statements can carry a ZIP attachment where the declaration permits it. The output may include an `.err.txt` diagnostic file as well as a PDF. The reverse path revalidates a PDF's structure and signature, checks its attached XML, and compares field values in both representations.

The help also describes GUI and command-line modes, a Java `Integrator` class, smart-card configuration, and an optional version-download mechanism. These are companion capabilities described by its own documentation. Which wrappers the supplied Grafix builds invoke, signing side effects, and submission behavior require distinct evidence. No declarations were filed, PDFs signed, or vendor endpoints contacted during this help analysis. Sources `ajutor.chm` → `pornire.html`, `setari.html`, `validareXML.html`, `validareXMLP.html`, `validareXMLPS.html`, `validarePDF.html`, `validarePDFP.html`, `ValidarePDFPS.html`, and `CITESTE-MA.TXT`.

## Provenance and reproduction

The [help index](../evidence/help-index.json) records the absolute input paths, SHA-256 of each `D:/Grafix` source, extracted HTML member digests, and CHM table of contents. The index covers 6 Contix, 13 Gestix, 5 Imobix, 5 Salix, and 12 DUKIntegrator HTML topics. The four application help files have matching SHA-256 digests in the root and the `GRAFIX BULK INSTALL` folder. The root CHMs were extracted offline using the machine's installed 7-Zip. [Indexing code](../tools/index_help.py) reads the extracted text without executing HTML or app code. It accepts a directory with the supplied CHM/history files and an extraction directory with a subdirectory per CHM basename.

Examples and historical version statements are paraphrased evidence. Setup commands, path examples, and other imperative wording inside the source documents describe the original products' workflows. This investigation treated them as document contents.
