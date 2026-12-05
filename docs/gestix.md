# Gestix — stock, billing and settlement

Gestix tracks stock quantities and values, purchase and sales documents, customer receipts and supplier payments. The historical help describes both wholesale/retail inventory and service operations, with transaction values in local or foreign currency.

This walkthrough describes the shipped help and version history. The [help index](../evidence/help-index.json) records their source paths, member names, and hashes. Screen labels refer to the historical help, and runtime behavior for the supplied build is unverified.

## Company, catalog and opening stock

| Area | Documented behavior |
| --- | --- |
| Company database | The application selects a backend file distinct from the front-end application. The selector documents creation and deletion, backup, compaction, and a shared network path. Company legal details are entered after opening. The vendor describes a shared local-network deployment with a frontend on each workstation. |
| Roles | Administrator can add, modify and delete inbound and outbound documents. Operator can add these documents, and the help states that other operations such as partner creation and reporting remain available. The administrator role can have a password. |
| Opening stock | Enter a dated opening stock position when adopting the app for an existing operation. Warehouse and item master records can be created directly or from within the transaction form. |
| Catalog | Warehouses and articles use distinct names and codes. Supplier and customer names are unique within their respective catalog. The help blocks deletion when the catalog record has relevant dependent transactions. Article data supplies unit, VAT regime, commercial markup and account mappings. |
| Options | Configure stock issue-pricing behavior, foreign currency, barcode support, reception note options, and invoice/delivery/receipt print positions. Customer and supplier orders are separate operations listed under the general page. |

Sources `gestix.chm` → `prigen.html`, `struct.html`, `pripas.html`, `ppgest.html`, `ppart.html`, `ppfurniz.html`, `ppcli.html`.

## Receiving stock and recording supplier invoices

1. Open `Documente de intrare`. Enter number, document date, operation date, supplier, and due date. A repeated document number raises a message referencing the existing entry. The due date drives settlement reports, including when payment is immediate.
2. Add each line with warehouse, article, quantity and unit price. The article supplies unit of measure and a VAT default. Line net amount is derived from quantity and price, VAT from the net amount and rate, and gross from net plus VAT. The form recalculates associated fields on changes and displays document-level net, VAT, and gross.
3. Add a payment when applicable and save. Payment subrecords capture type, document number, date and amount. Additional payments can be entered from the document or the outstanding-invoices view.
4. Preview/print the reception note (`Notă de intrare recepție`). A date range can reprint all reception notes, grouped by supplier with each note on a separate page.

The historical form has a document-date filter, search by the selected field, and a dated list of documents. To delete an inbound document, the help requires removing its lines and payments first. Adding a warehouse/article combination that differs from earlier activity raises a warning and can proceed. A separate historical correction called `Transfer între gestiuni` reassigns all recorded inbound and outbound activity for the selected article from one warehouse to another.

Sources `gestix.chm` → `introdate.html`, `ppdocint.html`, `rapdiv.html`.

## Issuing stock, invoicing and collecting receipts

1. Open `Documente de ieșire`. Enter the document dates and number, customer, explanation and due date. Choose a warehouse and article in the stock picker (`F12` in the documented interface). This populates item, warehouse, unit, acquisition and sales-price values, and VAT rate for the line.
2. Enter quantity and sales price. The help requires quantity within available stock and describes a warning that keeps the quantity field active when availability is exceeded. Quantity, price, and VAT changes recalculate line amounts. The line discount action applies a signed percentage to the selected sales price, with a negative number reducing it and a positive number raising it.
3. Save and record customer receipts immediately or later. Receipt subrecords capture type, number, date and amount. A receipt can be printed for a chosen settlement entry. The outgoing document can be printed as a large or small invoice or delivery note, with an optional footer comment and configurable preprinted form layout.
4. The outstanding view groups outgoing documents by customer, with filters for time, paid status, and due date. It can add a later receipt against the selected document. Before deleting an outgoing document, the documented workflow removes its lines and receipts.

Sources `gestix.chm` → `ppdocies.html`, `introdate.html`, `rapdiv.html`.

## Reports and integration

| Report group | Documented outputs |
| --- | --- |
| Stock | Current opening quantity plus receipts minus issues, stock as of a date, separate acquisition-price layers in stock views, stock movement balance over a period, and inventory count lists. Reports can be by warehouse or across warehouses where applicable. |
| Procurement | Inbound documents and item receipts by supplier, and detail by item. |
| Sales | Outbound documents and item issues by customer, item totals/filtering, quarterly sales rankings based on quantities, and value charts. |
| Settlement | Cash register, supplier and customer document drill-down, actual payments/receipts in a period, and outstanding receivables/payables. |
| Accounting | Accounting notes over a date interval and VAT purchase/sales journals. Export to [Contix](contix.md#imports-from-the-other-applications) supports inbound and outbound stock operations, receipts/payments, and cash journals. |

Sources `gestix.chm` → `prigen.html`, `struct.html`, `introdate.html`, `rapgest.html`, `rapdiv.html`. `contix.chm` → `Import.htm`.

## Later capabilities and open questions

The `GestixIstoric.txt` history attributes production tracking to 3.4, in-line fiscal cash-register printing to 3.7, multiple receipts/payments to 4.0, and vehicle expenses and trip/delegation records to 5.6. It cites RO e-Factura and e-Transport changes from 5.7 onward, SAF-T D406 work in 5.9, e-invoice validation and submission improvements in 6.0, incoming SPV invoice import in 6.1, and ANAF web-service/SPV transfers in the latest listed version 6.4 (May 2025).

The CHM leaves open the exact valuation method, stock-layer allocation order, VAT rounding, storage semantics for orders and stock transfers, fiscal device protocol, and current e-invoice/e-transport serialization and network state machine. The release history establishes that those capabilities were described by the vendor for those releases. Runtime behavior requires additional evidence.
