using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Xml;
using System.Xml.Linq;

namespace GrafixHelper;

public sealed class Invoice
{
    public string Supplier { get; set; } = "";
    public string SupplierId { get; set; } = "";
    public string BuyerId { get; set; } = "";
    public string Number { get; set; } = "";
    public DateTime? Date { get; set; }
    public DateTime? Due { get; set; }
    public string Currency { get; set; } = "";
    public decimal? Net { get; set; }
    public decimal? Vat { get; set; }
    public decimal? Gross { get; set; }
    public ObservableCollection<Line> Lines { get; set; } = [];
}

public sealed class Line
{
    public string Name { get; set; } = "";
    public string Item { get; set; } = "";
    public string Unit { get; set; } = "";
    public decimal? Quantity { get; set; }
    public decimal? Received { get; set; }
    public decimal? Price { get; set; }
    public decimal? VatRate { get; set; }
    public decimal? Net { get; set; }
    public string Source { get; set; } = "";
}

public sealed class Document
{
    public Guid? IntakeSessionId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Extension { get; set; } = "";
    public string Hash { get; set; } = "";
    public Guid? SourceGroupId { get; set; }
    public bool SharedSource { get; set; }
    public string? XmlHash { get; set; }
    public int SourceIndex { get; set; } = 1;
    public int SourceCount { get; set; } = 1;
    public string SourceLocation { get; set; } = "";
    public string Company { get; set; } = "";
    public string CompanyId { get; set; } = "";
    public CompanyDatabase? TargetDatabase { get; set; }
    public string Warehouse { get; set; } = "";
    public string Route { get; set; } = Routes.Receipt;
    public DateTime? ReceiptDate { get; set; }
    public Invoice Invoice { get; set; } = new();
    public string Information { get; set; } = "";
    public bool Read { get; set; }
    public string? ExportPath { get; set; }
    public string? PreparedRevision { get; set; }
    public int PreparedVersion { get; set; } = 1;
    public string GestixReference { get; set; } = "";
    public string ContixReference { get; set; } = "";
    public string TargetReference { get; set; } = "";
    public ObservableCollection<EntryField> Fields { get; set; } = [];
    // Older workspaces did not allow the same hash in multiple uploads.
    internal bool SameUpload(Document other) => SourceGroupId == other.SourceGroupId && Hash == other.Hash;
    internal bool MatchesTarget(Document other) =>
        TargetDatabase == null || other.TargetDatabase == null || TargetDatabase.SameFile(other.TargetDatabase);
    internal bool MatchesDestination(Document other) => Route == other.Route && MatchesTarget(other);

    [System.Text.Json.Serialization.JsonIgnore]
    public string DisplayName => SourceCount > 1 ? $"{Name} · {SourceIndex}/{SourceCount}" : Name;
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Confirmed => TargetReference.Length > 0 || GestixReference.Length > 0 || ContixReference.Length > 0;
    [System.Text.Json.Serialization.JsonIgnore]
    public string Status => TargetReference.Length > 0 ? $"Confirmat în {Routes.Find(Route).App}" :
        ContixReference.Length > 0 ? "Confirmat în Contix" :
        GestixReference.Length > 0 ? "Confirmat în Gestix" :
        Workspace.IsCurrent(this) ? "Pregătit pentru Grafix" : Read ? "De verificat" : "De completat";
}

public sealed class EntryField
{
    public string Name { get; set; } = "";
    public string Value { get; set; } = "";
    public string Source { get; set; } = "";
}

public static class InvoiceReader
{
    static readonly XNamespace InvoiceNs = "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2";
    static readonly XNamespace Basic = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
    static readonly XNamespace Agg = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    public const int MaxBytes = 20 * 1024 * 1024;
    const int MaxXml = 8 * 1024 * 1024;

    public static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    public static byte[] ReadFile(string path, int limit = MaxBytes)
    {
        using var stream = File.OpenRead(path);
        return ReadBounded(stream, limit);
    }

    static byte[] ReadBounded(Stream stream, int limit)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[65536];
        int count;
        while ((count = stream.Read(chunk)) > 0)
        {
            if (buffer.Length + count > limit) throw new InvalidDataException("Fișierul este prea mare.");
            buffer.Write(chunk, 0, count);
        }
        return buffer.ToArray();
    }

    static XElement Root(byte[] bytes)
    {
        if (bytes.Length > MaxXml) throw new InvalidDataException("Fișierul XML este prea mare.");
        using var stream = new MemoryStream(bytes);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxXml
        });
        return XDocument.Load(reader).Root ?? throw new InvalidDataException("XML gol.");
    }

    public static IReadOnlyList<(Invoice Invoice, byte[] Xml)> ReadMany(byte[] bytes, string extension)
    {
        if (extension == ".xml") return [(Parse(Root(bytes)), bytes)];
        using var zip = new ZipArchive(new MemoryStream(bytes));
        if (zip.Entries.Count > 40) throw new InvalidDataException("Arhiva are prea multe fișiere.");
        var invoices = new List<(Invoice, byte[])>();
        long expanded = 0;
        foreach (var entry in zip.Entries)
        {
            if (!entry.Name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)) continue;
            expanded += entry.Length;
            if (expanded > MaxBytes) throw new InvalidDataException("Fișierele XML din arhivă sunt prea mari.");
            using var stream = entry.Open();
            var xml = ReadBounded(stream, MaxXml);
            var root = Root(xml);
            if (root.Name == InvoiceNs + "Invoice") invoices.Add((Parse(root), xml));
            else if (root.Name.LocalName is "CreditNote" or "CrossIndustryInvoice")
                throw new InvalidDataException("Arhiva include documente cu un format diferit de factura UBL de furnizor.");
        }
        if (invoices.Count == 0) throw new InvalidDataException("Arhiva nu conține facturi UBL de furnizor.");
        return invoices;
    }

    static string Value(XElement? node, string name) => node?.Element(Basic + name)?.Value.Trim() ?? "";
    static decimal? Amount(XElement? node) =>
        decimal.TryParse(node?.Value, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign |
            NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out var value) ? value : null;
    static DateTime? Date(string value) => DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
        DateTimeStyles.None, out var date) ? date : null;
    static string FiscalId(XElement? party) => party?.Elements(Agg + "PartyTaxScheme").Select(x => Value(x, "CompanyID"))
        .FirstOrDefault(x => x.Length > 0) ?? Value(party?.Element(Agg + "PartyLegalEntity"), "CompanyID");

    static Invoice Parse(XElement root)
    {
        if (root.Name != InvoiceNs + "Invoice" || Value(root, "InvoiceTypeCode") is not ("" or "380"))
            throw new InvalidDataException("Sunt acceptate facturile UBL de furnizor (tip 380).");
        var seller = root.Element(Agg + "AccountingSupplierParty")?.Element(Agg + "Party");
        var buyer = root.Element(Agg + "AccountingCustomerParty")?.Element(Agg + "Party");
        var totals = root.Element(Agg + "LegalMonetaryTotal");
        var currency = Value(root, "DocumentCurrencyCode");
        var tax = root.Elements(Agg + "TaxTotal").Select(x => x.Element(Basic + "TaxAmount"))
            .FirstOrDefault(x => x?.Attribute("currencyID")?.Value == currency);
        var name = Value(seller?.Element(Agg + "PartyLegalEntity"), "RegistrationName");
        var invoice = new Invoice
        {
            Supplier = name.Length == 0 ? Value(seller?.Element(Agg + "PartyName"), "Name") : name,
            SupplierId = FiscalId(seller), BuyerId = FiscalId(buyer), Number = Value(root, "ID"),
            Date = Date(Value(root, "IssueDate")), Due = Date(Value(root, "DueDate")), Currency = currency,
            Net = Amount(totals?.Element(Basic + "TaxExclusiveAmount")), Vat = Amount(tax),
            Gross = Amount(totals?.Element(Basic + "TaxInclusiveAmount"))
        };
        foreach (var row in root.Elements(Agg + "InvoiceLine"))
        {
            var item = row.Element(Agg + "Item");
            var quantity = row.Element(Basic + "InvoicedQuantity");
            var price = row.Element(Agg + "Price");
            var priceAmount = Amount(price?.Element(Basic + "PriceAmount"));
            var priceBase = Amount(price?.Element(Basic + "BaseQuantity"));
            invoice.Lines.Add(new Line
            {
                Name = Value(item, "Name"), Unit = quantity?.Attribute("unitCode")?.Value ?? "",
                Quantity = Amount(quantity), Price = priceBase > 0 ? priceAmount / priceBase : priceAmount,
                VatRate = Amount(item?.Element(Agg + "ClassifiedTaxCategory")?.Element(Basic + "Percent")),
                Net = Amount(row.Element(Basic + "LineExtensionAmount")), Source = $"XML · linia {Value(row, "ID")}"
            });
        }
        return invoice;
    }

    public static string Fiscal(string value)
    {
        var clean = new string(value.ToUpperInvariant().Where(char.IsAsciiLetterOrDigit).ToArray());
        return clean.StartsWith("RO") && clean.Length > 2 && clean[2..].All(char.IsAsciiDigit) ? clean[2..] : clean;
    }

    public static string? Identity(Document doc)
    {
        if (!Routes.Find(doc.Route).Invoice) return null;
        var inv = doc.Invoice;
        var company = Fiscal(doc.CompanyId);
        var supplier = Fiscal(inv.SupplierId);
        if (company.Length == 0 || supplier.Length == 0 || string.IsNullOrWhiteSpace(inv.Number) || inv.Date is null) return null;
        return $"{company}|{supplier}|{inv.Number.Trim().ToUpperInvariant()}|{inv.Date:yyyy-MM-dd}";
    }

    public static IEnumerable<string> Validate(Document doc, IEnumerable<Document> inbox)
    {
        var inv = doc.Invoice;
        if (string.IsNullOrWhiteSpace(doc.Company) || Fiscal(doc.CompanyId).Length == 0) yield return "Completați firma și CUI-ul ei.";
        if (Fiscal(inv.BuyerId).Length > 0 && Fiscal(inv.BuyerId) != Fiscal(doc.CompanyId))
            yield return "Cumpărătorul din factură diferă de firma selectată.";
        if (doc.SourceCount > 1)
        {
            var location = doc.SourceLocation.Trim();
            if (location.Length == 0) yield return "Precizați paginile sau locul documentului în sursă.";
            else if (inbox.Any(other => other.Id != doc.Id && doc.SameUpload(other) &&
                other.SourceLocation.Trim().Equals(location, StringComparison.OrdinalIgnoreCase)))
                yield return "Mai multe documente indică aceeași zonă. Precizați zona fiecărui document.";
        }
        var route = Routes.Find(doc.Route);
        if (doc.TargetDatabase is { } target && (target.App != route.App || target.Cui != Fiscal(doc.CompanyId)))
            yield return "Destinația documentului diferă de firma sau aplicația confirmată.";
        if (doc.Hash.Length > 0 && inbox.Any(other => other.Id != doc.Id && other.Hash == doc.Hash &&
            !doc.SameUpload(other) && doc.MatchesDestination(other)))
            yield return "Fișierul se află deja în dosar pentru această destinație.";
        if (!route.Invoice)
        {
            foreach (var name in route.Required)
                if (!doc.Fields.Any(field => field.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase) && field.Value.Trim().Length > 0))
                    yield return $"Completați câmpul „{name}”.";
            yield break;
        }
        if (string.IsNullOrWhiteSpace(inv.Supplier) || Fiscal(inv.SupplierId).Length == 0) yield return "Completați furnizorul și CUI-ul.";
        if (string.IsNullOrWhiteSpace(inv.Number) || inv.Date is null || inv.Due is null) yield return "Completați numărul, data și scadența facturii.";
        if (inv.Currency.Trim().Length != 3 || inv.Net is null || inv.Vat is null || inv.Gross is null)
            yield return "Completați moneda, baza, TVA și totalul.";
        if (inv.Net is decimal net && inv.Vat is decimal vat && inv.Gross is decimal gross &&
            Math.Abs(net + vat - gross) > .01m) yield return "Baza plus TVA nu corespund cu totalul.";
        if (inv.Lines.Count > 0 && inv.Net is decimal basis && inv.Lines.All(x => x.Net.HasValue) &&
            Math.Abs(inv.Lines.Sum(x => x.Net!.Value) - basis) > .01m)
            yield return "Suma pozițiilor diferă de bază. Verificați reducerile, taxele sau rotunjirea pe document.";
        var receipt = doc.Route == Routes.Receipt;
        if (receipt && (doc.ReceiptDate is null || string.IsNullOrWhiteSpace(doc.Warehouse))) yield return "Alegeți gestiunea și data recepției.";
        if (inv.Lines.Count == 0) yield return "Adăugați cel puțin o poziție.";
        for (var i = 0; i < inv.Lines.Count; i++)
        {
            var line = inv.Lines[i];
            if (string.IsNullOrWhiteSpace(line.Name) || string.IsNullOrWhiteSpace(line.Unit) ||
                line.Quantity is null or <= 0 || line.Price is null or < 0 || line.Net is null or < 0 || line.VatRate is null or < 0 or > 100)
                yield return $"Poziția {i + 1} are câmpuri lipsă sau valori neacceptate.";
            if (receipt && (line.Received is null or < 0 || string.IsNullOrWhiteSpace(line.Item)))
                yield return $"Poziția {i + 1} necesită articolul Gestix și cantitatea primită.";
        }
        var id = Identity(doc);
        if (id is not null && inbox.Any(other => other.Id != doc.Id && doc.MatchesTarget(other) && Identity(other) == id))
            yield return "Factura apare deja în lista locală pentru această firmă.";
    }
}
