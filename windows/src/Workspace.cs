using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GrafixHelper;

public sealed class Workspace
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    public string Folder { get; }
    string Index => Path.Combine(Folder, "dosar.json");
    public List<Document> Documents { get; set; } = [];
    public Preferences Settings { get; set; } = new();
    public IReadOnlyList<HistoryEntry> History { get; private set; } = [];
    public IReadOnlyList<IntakeSession> Sessions { get; private set; } = [];
    Dictionary<Guid, JsonObject> savedDocuments = [];
    JsonObject savedSettings = Snapshot(new Preferences());

    public Workspace(string folder)
    {
        Folder = folder;
        Directory.CreateDirectory(folder);
        if (!File.Exists(Index)) return;
        var stored = JsonSerializer.Deserialize<Stored>(File.ReadAllText(Index))
            ?? throw new InvalidDataException("Dosarul local nu a putut fi citit.");
        Documents = stored.Documents;
        Settings = stored.Settings;
        History = stored.History ?? [];
        Sessions = stored.Sessions ?? [];
        savedDocuments = Documents.ToDictionary(doc => doc.Id, Snapshot);
        savedSettings = Snapshot(Settings);
    }

    sealed record Stored(List<Document> Documents, Preferences Settings, IReadOnlyList<HistoryEntry>? History,
        IReadOnlyList<IntakeSession>? Sessions);

    static JsonObject Snapshot<T>(T value) => JsonSerializer.SerializeToNode(value)!.AsObject();
    static string[] ChangedFields(JsonObject before, JsonObject after) => after
        .Where(field => !JsonNode.DeepEquals(before[field.Key], field.Value)).Select(field => field.Key).ToArray();

    public void Save() => SaveChanges();

    void SaveChanges(string? action = null, Guid? sessionId = null, IReadOnlyList<IntakeSession>? sessions = null)
    {
        var now = DateTimeOffset.UtcNow;
        var documents = Documents.ToDictionary(doc => doc.Id, Snapshot);
        var settings = Snapshot(Settings);
        var changes = new List<HistoryEntry>();
        foreach (var doc in Documents)
        {
            if (!savedDocuments.TryGetValue(doc.Id, out var before))
                changes.Add(new(now, "Document adăugat", doc.Name, doc.IntakeSessionId));
            else if (ChangedFields(before, documents[doc.Id]) is { Length: > 0 } fields)
                changes.Add(new(now, action ?? "Document actualizat", doc.Name, doc.IntakeSessionId, fields));
        }
        foreach (var removed in savedDocuments.Where(item => !documents.ContainsKey(item.Key)))
            changes.Add(new(now, "Document scos din dosar", removed.Value[nameof(Document.Name)]?.GetValue<string>() ?? "",
                removed.Value[nameof(Document.IntakeSessionId)]?.GetValue<Guid>()));

        if (ChangedFields(savedSettings, settings) is { Length: > 0 } settingsFields)
            changes.Add(new(now, "Setări actualizate", "", null, settingsFields));
        if (action != null && (changes.Count == 0 || sessionId != null || changes.Any(change => change.Action == "Setări actualizate")))
            changes.Add(new(now, action, "", sessionId));
        if (changes.Count == 0) return;

        var nextSessions = (sessions ?? Sessions).Select(session =>
        {
            var members = Documents.Where(doc => doc.IntakeSessionId == session.Id);
            return session with
            {
                Sources = [.. session.Sources.Union(members.Select(doc => Path.GetFileName(Original(doc))))],
                Exports = [.. session.Exports.Union(members.Select(doc => doc.ExportPath)
                    .OfType<string>().Select(path => Path.GetFileName(path)))],
                Confirmed = session.Confirmed || members.Any(doc => doc.Confirmed)
            };
        }).ToArray();
        HistoryEntry[] history = [.. History, .. changes];
        var temporary = Index + ".pending";
        File.WriteAllText(temporary, JsonSerializer.Serialize(new Stored(Documents, Settings, history, nextSessions), Json));
        File.Move(temporary, Index, overwrite: true);
        savedDocuments = documents;
        savedSettings = settings;
        History = history;
        Sessions = nextSessions;
    }

    public Guid BeginIntake(EntryRoute route, CompanyDatabase target)
    {
        var session = new IntakeSession(Guid.NewGuid(), DateTimeOffset.UtcNow, route.App, route.Label, target.Display, [], []);
        SaveChanges("Sesiune începută", session.Id, [.. Sessions, session]);
        return session.Id;
    }

    public void Log(string action, Guid? sessionId = null) => SaveChanges(action, sessionId);

    public void RevertIntake(Guid id, bool externalImportResolved = false)
    {
        var session = Sessions.Single(item => item.Id == id);
        if (session.CleanupComplete) return;
        if (session.Confirmed || Documents.Any(doc => doc.IntakeSessionId == id && doc.Confirmed))
            throw new InvalidDataException("Sesiunea are înregistrări confirmate în Grafix. Verificați și corectați înregistrările în aplicația Grafix.");
        if (session.Exports.Length > 0 && !externalImportResolved)
            throw new InvalidDataException("Confirmați că fișierele pregătite nu au fost importate sau că importul a fost anulat în Grafix.");
        if (session.RevertedAt == null)
        {
            var previous = Documents;
            Documents = Documents.Where(doc => doc.IntakeSessionId != id).ToList();
            try
            {
                SaveChanges("Sesiune anulată", id, Sessions.Select(item => item.Id == id
                    ? item with { RevertedAt = DateTimeOffset.UtcNow } : item).ToArray());
            }
            catch { Documents = previous; throw; }
        }

        // The index commits first. A failed cleanup can be retried from History.
        var retained = Documents.Where(doc => doc.SharedSource).Select(doc => Path.GetFileName(Original(doc)))
            .Concat(Sessions.Where(item => item.RevertedAt == null).SelectMany(item => item.Sources))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var folder in new[] { "surse", "pregatite" })
        {
            var directory = Path.Combine(Folder, folder);
            if (Directory.Exists(directory) && File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("Folderul local a fost înlocuit cu o legătură.");
        }
        foreach (var source in session.Sources.Where(source => !retained.Contains(source)))
        {
            if (source.Length > 64 && source[..64].All(Uri.IsHexDigit) && IsSupported(source[64..]))
                File.Delete(Path.Combine(Folder, "surse", source));
        }
        foreach (var export in session.Exports)
        {
            var parts = export.Split('-');
            if (parts.Length != 4 || parts[0].Length != 8 || parts[1].Length != 6 ||
                !parts[0].All(char.IsAsciiDigit) || !parts[1].All(char.IsAsciiDigit) ||
                !Guid.TryParseExact(parts[2], "N", out _) || !Guid.TryParseExact(parts[3], "N", out _)) continue;
            var path = Path.Combine(Folder, "pregatite", export);
            if (!Directory.Exists(path)) continue;
            if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("Folderul pregătit a fost înlocuit cu o legătură.");
            foreach (var name in new[] { "Verificare.html", "Factura-import-Gestix.xml" }
                .Concat(Directory.EnumerateFiles(path, "Sursa.*").Select(file => Path.GetFileName(file))
                    .Where(file => IsSupported(Path.GetExtension(file)))))
                File.Delete(Path.Combine(path, name));
            if (!Directory.EnumerateFileSystemEntries(path).Any()) Directory.Delete(path);
        }
        if (!session.CleanupComplete)
            SaveChanges("Fișierele locale ale sesiunii au fost eliminate", id, Sessions.Select(item => item.Id == id
                ? item with { CleanupComplete = true } : item).ToArray());
    }

    static bool IsScan(string extension) => extension is ".pdf" or ".jpg" or ".jpeg" or ".png" or ".webp";
    public static bool IsSpreadsheet(string extension) => extension is ".xls" or ".xlsx" or ".csv";
    public static bool IsAiFile(string extension) => IsScan(extension) || IsSpreadsheet(extension) || extension == ".txt";
    public static bool IsSupported(string extension) => IsAiFile(extension) ||
        extension is ".xml" or ".zip" or ".mdb" or ".accdb" or ".dbf" or ".tif" or ".tiff";
    public static bool CanReadWithAi(Document doc)
    {
        var route = Routes.Find(doc.Route);
        return !doc.Read && !doc.Confirmed && doc.ExportPath == null && doc.SourceCount == 1 && IsAiFile(doc.Extension) &&
            !route.NativeSource && (route.Invoice || route.Extract.Length > 0);
    }

    public string Original(Document doc)
    {
        if (!IsSupported(doc.Extension)) throw new InvalidDataException("Extensia sursei nu este acceptată.");
        if (!doc.SharedSource) return Path.Combine(Folder, "documente", doc.Id.ToString("N"), "original" + doc.Extension);
        if (doc.Hash.Length != 64 || !doc.Hash.All(Uri.IsHexDigit)) throw new InvalidDataException("Identificator sursă nevalid.");
        return Path.Combine(Folder, "surse", doc.Hash + doc.Extension);
    }

    void StoreShared(Document doc, byte[] bytes)
    {
        var path = Original(doc);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (!File.Exists(path)) File.WriteAllBytes(path, bytes);
        else if (InvoiceReader.Hash(InvoiceReader.ReadFile(path)) != doc.Hash)
            throw new InvalidDataException("Copia locală a sursei a fost modificată.");
    }

    public IReadOnlyList<Document> Add(string path, byte[] bytes, EntryRoute? destination = null, CompanyDatabase? target = null,
        Guid? sessionId = null, bool requireNativeImport = false)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        if (requireNativeImport && (destination == null || !Routes.CanImport(destination.Name) || extension is not (".xml" or ".zip")))
            throw new InvalidDataException("Importul de facturi Gestix cere un XML e-Factura sau o arhivă ZIP cu facturi XML.");
        if (sessionId != null && !Sessions.Any(session => session.Id == sessionId && session.RevertedAt == null))
            throw new InvalidDataException("Sesiunea de încărcare nu este activă.");
        if (target != null && target.App != destination?.App)
            throw new InvalidDataException("Selectați baza de date pentru aplicația Grafix aleasă.");
        if (!IsSupported(extension)) throw new InvalidDataException("Acest tip de fișier nu este pregătit pentru import.");
        if (destination?.NativeSource == true && (IsScan(extension) || extension is ".tif" or ".tiff"))
            throw new InvalidDataException("Această opțiune cere fișierul de import Grafix. Pentru poze sau PDF alegeți ecranul de introducere.");
        var digest = InvoiceReader.Hash(bytes);
        var doc = new Document
        {
            Extension = extension, Name = Path.GetFileName(path), Hash = digest,
            SharedSource = true, IntakeSessionId = sessionId, SourceGroupId = Guid.NewGuid(),
            Company = target?.Company ?? Settings.Company, CompanyId = target?.Cui ?? Settings.CompanyId,
            TargetDatabase = target,
            Warehouse = target == null ? Settings.Warehouse : "",
            Route = destination?.Name ?? Routes.Receipt
        };
        IReadOnlyList<Document> added = [doc];
        var route = Routes.Find(doc.Route);
        if ((extension is ".xml" or ".zip") && (route.Invoice || Routes.CanProjectInvoice(route.Name)))
        {
            try
            {
                var parsed = InvoiceReader.ReadMany(bytes, extension);
                added = parsed.Select((entry, i) =>
                {
                    var item = Child(doc, i + 1, parsed.Count);
                    if (route.Invoice)
                    {
                        item.Invoice = entry.Invoice;
                        item.XmlHash = InvoiceReader.Hash(entry.Xml);
                    }
                    else
                    {
                        item.Fields = new(Routes.ProjectInvoice(route.Name, entry.Invoice, $"XML {i + 1} din {parsed.Count}"));
                        if (route.Name == Routes.Payment) item.Invoice.BuyerId = entry.Invoice.BuyerId;
                    }
                    item.Read = true;
                    item.SourceLocation = $"XML {i + 1} din {parsed.Count}";
                    item.Information = route.Invoice ? "Citit local. Verificați factura și datele de recepție." :
                        "Citit local. Completați câmpurile cerute de destinație care lipsesc din factură.";
                    return item;
                }).ToArray();
            }
            catch (InvalidDataException ex) when (!requireNativeImport)
            {
                if (destination == null) doc.Route = "Gestix · Alt ecran";
                doc.Information = $"Sursa a fost păstrată în dosar. {ex.Message}";
            }
        }
        else if (destination == null && !IsScan(extension))
        {
            doc.Route = "Gestix · Alt ecran";
            doc.Information = "Sursa este disponibilă pentru un traseu Grafix ales manual.";
        }
        else if (route.NativeSource)
            doc.Information = "Sursa de import a fost păstrată. Verificați formatul și urmați pașii din Grafix.";
        else if (!CanReadWithAi(doc))
            doc.Information = "Fișier păstrat pentru această destinație. Completați datele care se pot verifica în original.";
        if (target != null && added.Any(item => InvoiceReader.Fiscal(item.Invoice.BuyerId) is { Length: > 0 } buyer && buyer != target.Cui))
            throw new InvalidDataException($"CUI-ul cumpărătorului din XML nu corespunde destinației {target.Display}.");
        if (Documents.Any(existing => existing.Hash == digest && doc.MatchesDestination(existing)))
            throw new InvalidDataException("Fișierul se află deja în dosar pentru această destinație.");
        StoreShared(doc, bytes);
        Documents.InsertRange(0, added);
        try { Save(); }
        catch { Documents.RemoveRange(0, added.Count); throw; }
        return added;
    }

    static Document Child(Document source, int index, int count) => new()
    {
        Extension = source.Extension, Name = source.Name, Hash = source.Hash, SharedSource = true,
        IntakeSessionId = source.IntakeSessionId, SourceGroupId = source.SourceGroupId,
        SourceIndex = index, SourceCount = count, Company = source.Company, CompanyId = source.CompanyId,
        Warehouse = source.Warehouse, Route = source.Route, TargetDatabase = source.TargetDatabase
    };

    public Document ApplyAi(Document source, IReadOnlyList<ReadDraft> readings, byte[] bytes)
    {
        if (!CanReadWithAi(source) || readings.Count == 0)
            throw new InvalidDataException("Citirea nu poate înlocui acest document.");
        if (InvoiceReader.Hash(bytes) != source.Hash) throw new InvalidDataException("Originalul s-a schimbat.");
        var index = Documents.IndexOf(source);
        if (index < 0) throw new InvalidDataException("Documentul nu mai există în listă.");
        var drafts = readings.Select((read, i) =>
        {
            var doc = Child(source, i + 1, readings.Count);
            doc.Invoice = read.Invoice ?? new Invoice();
            doc.Fields = new(read.Fields);
            doc.SourceLocation = read.Location;
            doc.Read = true;
            doc.Information = "Propunere OpenAI. Verificați paginile și valorile în documentul original.";
            return doc;
        }).ToArray();
        StoreShared(drafts[0], bytes);
        Documents.RemoveAt(index);
        Documents.InsertRange(index, drafts);
        try { SaveChanges("Citire AI aplicată", source.IntakeSessionId); }
        catch
        {
            Documents.RemoveRange(index, drafts.Length);
            Documents.Insert(index, source);
            throw;
        }
        return drafts[0];
    }

    public Document Split(Document source)
    {
        if (!IsAiFile(source.Extension)) throw new InvalidDataException("Separarea manuală este disponibilă pentru PDF, imagini, foi de calcul și text.");
        var group = Documents.Where(source.SameUpload).ToArray();
        if (group.Length == 0 || group.Length >= 40 || group.Any(doc => doc.Confirmed || doc.ExportPath != null))
            throw new InvalidDataException("Separarea este disponibilă înainte de pregătirea documentelor.");
        var extra = Child(source, group.Length + 1, group.Length + 1);
        extra.Information = "Precizați paginile sau zona din fișier și completați datele documentului.";
        StoreShared(extra, VerifiedOriginal(source));
        var previous = group.Select(doc => (doc.SourceIndex, doc.SourceCount, doc.SharedSource)).ToArray();
        for (var i = 0; i < group.Length; i++)
        {
            group[i].SourceIndex = i + 1;
            group[i].SourceCount = group.Length + 1;
            group[i].SharedSource = true;
        }
        Documents.Insert(Documents.IndexOf(group[^1]) + 1, extra);
        try { SaveChanges("Document separat"); }
        catch
        {
            Documents.Remove(extra);
            for (var i = 0; i < group.Length; i++)
                (group[i].SourceIndex, group[i].SourceCount, group[i].SharedSource) = previous[i];
            throw;
        }
        return extra;
    }

    public byte[] VerifiedOriginal(Document doc)
    {
        var bytes = InvoiceReader.ReadFile(Original(doc));
        if (InvoiceReader.Hash(bytes) != doc.Hash)
            throw new InvalidDataException("Fișierul original a fost modificat. Verificați documentul.");
        return bytes;
    }

    public string Prepare(Document doc, bool requireNativeImport = false)
    {
        if (requireNativeImport && !Routes.CanImport(doc.Route))
            throw new InvalidDataException("Acest document nu are un import verificat în Grafix.");
        var errors = InvoiceReader.Validate(doc, Documents).ToArray();
        if (errors.Length != 0) throw new InvalidDataException(string.Join("\n", errors));
        if (doc.Confirmed)
            throw new InvalidDataException("Importul a fost confirmat deja în istoric.");
        var original = VerifiedOriginal(doc);
        var nativeXml = MatchOriginalInvoice(doc, original);
        if (requireNativeImport && nativeXml == null)
            throw new InvalidDataException("Factura nu mai corespunde XML-ului original. Pentru import, restabilește valorile din e-Factura.");
        var parent = Path.Combine(Folder, "pregatite");
        Directory.CreateDirectory(parent);
        var path = Path.Combine(parent, $"{DateTime.Now:yyyyMMdd-HHmmss}-{doc.Id:N}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        if (!requireNativeImport)
            File.WriteAllText(Path.Combine(path, "Verificare.html"), Worksheet(doc, nativeXml != null), Encoding.UTF8);
        if (nativeXml != null) File.WriteAllBytes(Path.Combine(path, "Factura-import-Gestix.xml"), nativeXml);
        if (!Routes.Find(doc.Route).Invoice) File.WriteAllBytes(Path.Combine(path, "Sursa" + doc.Extension), original);
        var previousPath = doc.ExportPath;
        var previousRevision = doc.PreparedRevision;
        var previousVersion = doc.PreparedVersion;
        doc.ExportPath = path;
        doc.PreparedVersion = doc.TargetDatabase == null ? 2 : 3;
        doc.PreparedRevision = Revision(doc);
        try { SaveChanges("Document pregătit pentru Grafix"); }
        catch
        {
            doc.ExportPath = previousPath;
            doc.PreparedRevision = previousRevision;
            doc.PreparedVersion = previousVersion;
            throw;
        }
        return path;
    }

    static string Revision(Document doc)
    {
        if (doc.PreparedVersion >= 3)
            return InvoiceReader.Hash(JsonSerializer.SerializeToUtf8Bytes(new
            {
                doc.Id, doc.Hash, doc.SourceLocation, doc.Company, doc.CompanyId, doc.Warehouse, doc.Route, doc.ReceiptDate, doc.Invoice, doc.Fields, doc.TargetDatabase
            }));
        return doc.PreparedVersion == 1
            ? InvoiceReader.Hash(JsonSerializer.SerializeToUtf8Bytes(new
            {
                doc.Id, doc.Hash, doc.Company, doc.CompanyId, doc.Warehouse, doc.Route, doc.ReceiptDate, doc.Invoice
            }))
            : InvoiceReader.Hash(JsonSerializer.SerializeToUtf8Bytes(new
        {
            doc.Id, doc.Hash, doc.SourceLocation, doc.Company, doc.CompanyId, doc.Warehouse, doc.Route, doc.ReceiptDate, doc.Invoice, doc.Fields
        }));
    }

    public static bool IsCurrent(Document doc) => doc.ExportPath != null && doc.PreparedRevision == Revision(doc);

    static byte[]? MatchOriginalInvoice(Document doc, byte[] bytes)
    {
        if (!doc.Read || doc.Route is not (Routes.Purchase or Routes.Receipt) || doc.Extension is not (".xml" or ".zip")) return null;
        var entries = InvoiceReader.ReadMany(bytes, doc.Extension);
        var entry = doc.XmlHash == null && entries.Count == 1 ? entries[0] :
            entries.FirstOrDefault(x => InvoiceReader.Hash(x.Xml) == doc.XmlHash);
        if (entry.Invoice == null) return null;
        var (original, xml) = entry;
        var draft = doc.Invoice;
        if (original.Supplier != draft.Supplier || InvoiceReader.Fiscal(original.SupplierId) != InvoiceReader.Fiscal(draft.SupplierId) ||
            InvoiceReader.Fiscal(original.BuyerId) != InvoiceReader.Fiscal(draft.BuyerId) ||
            original.Number != draft.Number || original.Date != draft.Date || original.Due != draft.Due ||
            original.Currency != draft.Currency || original.Net != draft.Net || original.Vat != draft.Vat || original.Gross != draft.Gross ||
            original.Lines.Count != draft.Lines.Count) return null;
        if (doc.Route == Routes.Receipt && (doc.ReceiptDate != draft.Date || draft.Lines.Any(x => x.Received != x.Quantity))) return null;
        for (var i = 0; i < original.Lines.Count; i++)
        {
            var a = original.Lines[i];
            var b = draft.Lines[i];
            if (a.Name != b.Name || a.Unit != b.Unit || a.Quantity != b.Quantity || a.Price != b.Price ||
                a.VatRate != b.VatRate || a.Net != b.Net) return null;
        }
        return xml;
    }

    static string Worksheet(Document doc, bool nativeXml)
    {
        static string E(string? value) => WebUtility.HtmlEncode(value ?? "");
        static string D(decimal? value) => value?.ToString("0.####", CultureInfo.GetCultureInfo("ro-RO")) ?? "";
        var invoice = doc.Invoice;
        var destination = Routes.Find(doc.Route);
        var target = doc.TargetDatabase is { } company ? $"<p>Baza de date <strong>{E(company.Path)}</strong></p>" : "";
        var rows = string.Concat(invoice.Lines.Select(line =>
            $"<tr><td>{E(line.Name)}</td><td>{E(line.Item)}</td><td>{E(line.Unit)}</td><td>{D(line.Quantity)}</td>" +
            $"<td>{D(line.Received)}</td><td>{D(line.Price)}</td><td>{D(line.VatRate)}</td><td>{D(line.Net)}</td></tr>"));
        var screen = nativeXml ? Routes.EInvoiceImport : destination.Screen;
        var route = nativeXml
            ? "Selectați Factura-import-Gestix.xml. Verificați gestiunea, articolele, scadența și totalurile înainte de salvare. "
              + (doc.Route == Routes.Receipt ? "După salvare, listați Nota de intrare recepție." : "")
            : destination.Instructions;
        var fields = string.Concat(doc.Fields.Where(field => field.Value.Trim().Length > 0)
            .Select(field => $"<tr><td>{E(field.Name)}</td><td>{E(field.Value)}</td><td>{E(field.Source)}</td></tr>"));
        var details = destination.Invoice ? $"""
            <p>Furnizor <strong>{E(invoice.Supplier)}</strong> · {E(invoice.SupplierId)}<br>
            Factura {E(invoice.Number)} · {invoice.Date:dd.MM.yyyy} · Scadență {invoice.Due:dd.MM.yyyy}<br>
            Gestiune {E(doc.Warehouse)} · Data recepției {doc.ReceiptDate:dd.MM.yyyy}</p>
            <table><thead><tr><th>Descriere</th><th>Articol Gestix</th><th>UM</th><th>Facturat</th><th>Primit</th>
            <th>Preț unitar</th><th>TVA %</th><th>Bază</th></tr></thead><tbody>{rows}</tbody></table>
            <p><strong>Total {D(invoice.Gross)} {E(invoice.Currency)}</strong> · Bază {D(invoice.Net)} · TVA {D(invoice.Vat)}</p>
            """ : $"""
            <p>Fișierul original este disponibil lângă această fișă. Pentru surse cu mai multe documente, folosiți doar zona indicată.</p>
            <table><thead><tr><th>Câmp</th><th>Valoare</th><th>Sursă</th></tr></thead><tbody>{fields}</tbody></table>
            """;
        const string css = "body{font:16px system-ui;margin:32px;max-width:1050px;color:#112f36}small{color:#426369}" +
            "table{border-collapse:collapse;width:100%}td,th{padding:9px;border-bottom:1px solid #ccdada;text-align:left}td{white-space:pre-wrap}" +
            "h1{margin-bottom:6px}.note{padding:12px;background:#eff7f3}";
        return $"""
            <!doctype html><html lang="ro"><meta charset="utf-8"><title>Verificare pentru Grafix</title>
            <style>{css}</style>
            <h1>Fișă de verificare</h1><small>Document de lucru pentru introducere în Grafix</small>
            <p><strong>{E(doc.Company)}</strong> · {E(doc.CompanyId)} · {E(doc.Route)}</p>
            {target}
            <p><strong>{E(screen)}</strong></p>
            <p class="note">{E(route)}</p>
            {details}
            <p><small>Sursă {E(doc.DisplayName)} · {E(doc.SourceLocation)} · {E(doc.Hash)}</small></p></html>
            """;
    }

    public static void Open(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path)) throw new FileNotFoundException("Fișierul sau folderul nu mai există.");
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
}

public sealed record HistoryEntry(DateTimeOffset Time, string Action, string Document, Guid? SessionId, string[]? Fields = null);

public sealed record IntakeSession(Guid Id, DateTimeOffset StartedAt, string App, string Area, string Company,
    string[] Sources, string[] Exports, bool Confirmed = false, DateTimeOffset? RevertedAt = null, bool CleanupComplete = false);

public sealed record Preferences
{
    public string Company { get; set; } = "";
    public string CompanyId { get; set; } = "";
    public string Warehouse { get; set; } = "";
    public string Gestix { get; set; } = "";
    public string Contix { get; set; } = "";
    public string Imobix { get; set; } = "";
    public string Salix { get; set; } = "";
    public List<CompanyDatabase> Databases { get; set; } = [];
    public string Model { get; set; } = OpenAiReader.DefaultModel;
    public string Theme { get; set; } = "Deschisă";
    public string Accent { get; set; } = "Verde";

    public string GrafixPath(string product) => product switch
    {
        "Gestix" => Gestix, "Contix" => Contix, "Imobix" => Imobix, "Salix" => Salix,
        _ => throw new ArgumentOutOfRangeException(nameof(product))
    };
}
