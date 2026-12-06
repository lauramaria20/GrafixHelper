using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;
using GrafixHelper;

if (OperatingSystem.IsWindows() && args is ["--windows-jet"])
{
    WindowsJetChecks.Run();
    return;
}

if (args is ["--live-ai"])
{
    Environment.ExitCode = await LiveAiChecks.Run();
    return;
}

if (OperatingSystem.IsWindows() && args.Length is 3 or 4 && args[0] == "--database-probe")
{
    try
    {
        var company = CompanyDatabases.Read(args[1], args[2], args.Length == 4 ? args[3] : null);
        Check(company == CompanyDatabases.Verify(company), "company metadata can be read twice with read-only DAO");
        Check(Rejects(() => CompanyDatabases.Verify(company with { Cui = company.Cui + "9" })), "DAO rejects a stale company identity");
        Console.WriteLine(JsonSerializer.Serialize(company));
    }
    catch (InvalidDataException ex)
    {
        Console.Error.WriteLine(ex);
        Environment.ExitCode = 1;
    }
    return;
}
if (OperatingSystem.IsWindows() && args is ["--discovery-probe", var product, var shortcut])
{
    Console.WriteLine(JsonSerializer.Serialize(CompanyDatabases.Discover(product, shortcut).Companies));
    return;
}

static void Check(bool result, string reason)
{
    if (!result) throw new InvalidOperationException(reason);
    Console.WriteLine("PASS " + reason);
}

static bool Rejects(Action action)
{
    try { action(); return false; }
    catch (InvalidDataException) { return true; }
    catch (System.Xml.XmlException) { return true; }
}

[SupportedOSPlatform("windows")]
static void CheckGrafixShortcuts(Workspace work, bool launchShortcut)
{
    var shortcuts = Directory.CreateDirectory(Path.Combine(work.Folder, "desktop de test")).FullName;
    var start = Directory.CreateDirectory(Path.Combine(work.Folder, "meniu de test", "Programe locale")).FullName;
    var install = Directory.CreateDirectory(Path.Combine(work.Folder, "instalare pe alt disc", "Gestix")).FullName;
    var cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
    var access = Path.Combine(install, "MSACCESS.EXE");
    var frontEnd = Path.Combine(install, "Contix10.mde");
    var marker = Path.Combine(install, "launched.txt");
    File.WriteAllText(access, "synthetic target");
    File.WriteAllText(frontEnd, "synthetic Access front end");
    File.WriteAllText(Path.Combine(install, "launch-check.cmd"), "@echo %1>launched.tmp\r\n@ren launched.tmp launched.txt\r\n");

    var shellType = Type.GetTypeFromProgID("WScript.Shell", throwOnError: true)!;
    var shell = Activator.CreateInstance(shellType)!;
    string Link(string location, string name, string target, string arguments = "")
    {
        var path = Path.Combine(location, name + ".lnk");
        object shortcut = ((dynamic)shell).CreateShortcut(path);
        try
        {
            ((dynamic)shortcut).TargetPath = target;
            ((dynamic)shortcut).Arguments = arguments;
            ((dynamic)shortcut).WorkingDirectory = install;
            ((dynamic)shortcut).Save();
            return path;
        }
        finally { Marshal.ReleaseComObject(shortcut); }
    }
    try
    {
        var gestix = Link(shortcuts, "Gestix 10", cmd, "/d /c launch-check.cmd selected-version");
        var contix = Link(start, "Contabilitate", access, $"\"{frontEnd}\" /runtime");
        Link(start, "Contix 2025", cmd);
        var imobix = Link(start, "Imobix", cmd);
        var salix = Path.Combine(shortcuts, "Salix salarizare și pontaj.lnk");
        File.Move(Link(shortcuts, "Salix local", cmd), salix);
        Link(start, "Salix_actualizare", cmd);
        Link(start, "Gestix vechi", Path.Combine(install, "missing.exe"));
        Link(start, "Imobix vechi", access, $"\"{Path.Combine(install, "Imobix7.mde")}\" /runtime");
        Link(start, "Gestix - Salix", cmd);

        var found = GrafixShortcuts.Find([shortcuts, Path.GetDirectoryName(start)!]);
        Check(found["Gestix"].SequenceEqual([gestix]) && found["Imobix"].SequenceEqual([imobix]) &&
            found["Salix"].SequenceEqual([salix]), "Windows discovers product shortcuts and excludes broken, update and ambiguous entries");
        Check(found["Contix"].Length == 2 && found["Contix"].Contains(contix),
            "Access arguments identify Contix and multiple installations remain selectable");
        Check(GrafixShortcuts.Installation("Contix", access, [start]).Folders.SequenceEqual([install]) &&
            GrafixShortcuts.Installation("Gestix", access, [start]).Folders.Length == 0,
            "selecting MSACCESS.EXE finds only shortcuts for the chosen product");
        Check(GrafixShortcuts.IsAvailable(frontEnd) &&
            GrafixShortcuts.Installation("Contix", frontEnd).Folders.SequenceEqual([install]),
            "selecting the Access frontend locates its installation directly");
        var bin = Directory.CreateDirectory(Path.Combine(install, "bin")).FullName;
        var launcher = Path.Combine(bin, "Contix.exe");
        File.WriteAllText(launcher, "synthetic product launcher");
        Directory.CreateDirectory(Path.Combine(install, "ContixDB"));
        Check(GrafixShortcuts.Installation("Contix", launcher).Folders.SequenceEqual([bin, install]),
            "a product executable also locates the database directory beside its bin folder");
        Check(CompanyDatabases.Discover("Contix", launcher) is { Companies.Length: 0, Unverified: 0 },
            "an installation without MDB files returns an empty list for manual selection");

        work.Settings = work.Settings with { Gestix = gestix, Contix = contix, Imobix = imobix, Salix = salix };
        work.Save();
        var reopened = new Workspace(work.Folder);
        Check(Routes.Applications.All(product => reopened.Settings.GrafixPath(product) == work.Settings.GrafixPath(product)),
            "all Grafix links persist for their respective document route");
        object storedShortcut = ((dynamic)shell).CreateShortcut(reopened.Settings.GrafixPath("Gestix"));
        try
        {
            string target = ((dynamic)storedShortcut).TargetPath;
            string arguments = ((dynamic)storedShortcut).Arguments;
            string workingDirectory = ((dynamic)storedShortcut).WorkingDirectory;
            Check(string.Equals(target, cmd, StringComparison.OrdinalIgnoreCase) &&
                arguments == "/d /c launch-check.cmd selected-version" &&
                string.Equals(Path.TrimEndingDirectorySeparator(workingDirectory), install, StringComparison.OrdinalIgnoreCase),
                "the selected shortcut preserves its target, arguments and working directory");
        }
        finally { Marshal.ReleaseComObject(storedShortcut); }
        if (!launchShortcut) return;

        Workspace.Open(reopened.Settings.GrafixPath("Gestix"));
        var timeout = System.Diagnostics.Stopwatch.StartNew();
        while (!File.Exists(marker) && timeout.Elapsed.TotalSeconds < 10) Thread.Sleep(75);
        Check(File.Exists(marker) && File.ReadAllText(marker).Trim() == "selected-version",
            "opening the selected shortcut preserves its arguments and working directory");
    }
    finally { Marshal.ReleaseComObject(shell); }
}

var xml = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Factura-demo.xml"));
var (invoice, _) = InvoiceReader.ReadMany(xml, ".xml").Single();
Check(invoice.Number == "LAB-FACT-001" && invoice.Lines[0].Price == 40m && invoice.Gross == 119m &&
    invoice.Lines[0].Quantity == 2.5m, "UBL invoice identity, quantities, unit basis and totals");
using var bytes = new MemoryStream();
using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create, true))
{
    using var original = zip.CreateEntry("nested/FACTURA.xml").Open();
    original.Write(xml);
    original.Dispose();
    using var sig = zip.CreateEntry("sigiliu.xml").Open();
    sig.Write("<signature/>"u8);
}
var (fromZip, extracted) = InvoiceReader.ReadMany(bytes.ToArray(), ".zip").Single();
Check(fromZip.Supplier == invoice.Supplier && xml.SequenceEqual(extracted), "ZIP keeps exact invoice payload");
Check(Rejects(() => InvoiceReader.ReadMany(Encoding.UTF8.GetBytes("<!DOCTYPE x [<!ENTITY y 'z'>]><x>&y;</x>"), ".xml")),
    "DTD rejected before reading invoice data");
using var ambiguous = new MemoryStream();
var secondXml = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(xml).Replace("LAB-FACT-001", "LAB-FACT-002"));
using (var zip = new ZipArchive(ambiguous, ZipArchiveMode.Create, true))
{
    using (var item = zip.CreateEntry("one.xml").Open()) item.Write(xml);
    using (var item = zip.CreateEntry("two.xml").Open()) item.Write(secondXml);
}
Check(InvoiceReader.ReadMany(ambiguous.ToArray(), ".zip").Count == 2, "ZIP containing multiple invoices is split");
var launchShortcut = args is ["--launch-shortcut"];
var folder = args.Length == 1 && !launchShortcut ? args[0] : Path.Combine(Path.GetTempPath(), "grafix-check-" + Guid.NewGuid().ToString("N"));
var work = new Workspace(folder)
{
    Settings = new Preferences { Company = "Restaurant demonstrativ", CompanyId = "980000016", Warehouse = "Materii prime" }
};
var doc = work.Add("Factura-demo.xml", xml).Single();
Check(Rejects(() => work.Add("a-copy.xml", xml)), "duplicate document bytes refused");
Check(InvoiceReader.Validate(doc, work.Documents).Count() == 2, "missing actual receipt data stays incomplete");
doc.ReceiptDate = doc.Invoice.Date;
doc.Invoice.Lines[0].Received = 2.5m;
doc.Invoice.Lines[0].Item = "Făină albă";
Check(!InvoiceReader.Validate(doc, work.Documents).Any(), "complete synthetic receipt passes validation");
var output = work.Prepare(doc);
Check(File.ReadAllBytes(Path.Combine(output, "Factura-import-Gestix.xml")).SequenceEqual(xml), "native handoff preserves original XML");
Check(Workspace.IsCurrent(doc), "prepared review identifies current draft");
doc.Invoice.Lines[0].Received = 2m;
Check(!Workspace.IsCurrent(doc), "editing invalidates prepared draft");
output = work.Prepare(doc);
Check(!File.Exists(Path.Combine(output, "Factura-import-Gestix.xml")), "changed receipt produces guided worksheet only");
doc.CompanyId = "000999";
Check(InvoiceReader.Validate(doc, work.Documents).Any(error => error.Contains("Cumpărătorul")), "destination CUI mismatch detected");
doc.CompanyId = "980000016";
var duplicate = new Document { CompanyId = "RO980000016", Invoice = invoice };
Check(InvoiceReader.Validate(doc, [doc, duplicate]).Any(error => error.Contains("deja")), "duplicates across sources detected");
work.Save();
var reopened = new Workspace(folder);
Check(reopened.Documents.Count == 1 && reopened.Documents[0].Invoice.Lines[0].Received == 2m &&
    Workspace.IsCurrent(reopened.Documents[0]), "workspace survives reopening");

var nativeWork = new Workspace(Path.Combine(folder, "native-only"));
var purchase = Routes.Find(Routes.Purchase);
var nativeCompany = new CompanyDatabase("Gestix", Path.Combine(folder, "native.mdb"), "Restaurant demonstrativ", "980000016", null);
Check(Rejects(() => nativeWork.Add("factura.pdf", "%PDF"u8.ToArray(), purchase, nativeCompany, requireNativeImport: true)) &&
    Rejects(() => nativeWork.Add("invalid.xml", "<other/>"u8.ToArray(), purchase, nativeCompany, requireNativeImport: true)) &&
    Rejects(() => nativeWork.Add("old.xml", xml, Routes.Find(Routes.Receipt), nativeCompany, requireNativeImport: true)) &&
    nativeWork.Documents.Count == 0, "native-only intake rejects scans, invalid XML and legacy routes without creating drafts");
var nativeBatch = nativeWork.Add("facturi.zip", ambiguous.ToArray(), purchase, nativeCompany, requireNativeImport: true);
Check(nativeBatch.Count == 2, "native-only intake stages both XML invoices from a ZIP");
var nativePath = nativeWork.Prepare(nativeBatch[1], requireNativeImport: true);
Check(Directory.GetFiles(nativePath).Select(Path.GetFileName).SequenceEqual(["Factura-import-Gestix.xml"]) &&
    File.ReadAllBytes(Path.Combine(nativePath, "Factura-import-Gestix.xml")).SequenceEqual(secondXml),
    "native-only preparation writes the selected original XML without a manual worksheet");
nativeBatch[0].Invoice.Lines[0].Name = "Changed line";
Check(Rejects(() => nativeWork.Prepare(nativeBatch[0], requireNativeImport: true)) && nativeBatch[0].ExportPath == null &&
    Directory.GetDirectories(Path.Combine(nativeWork.Folder, "pregatite")).Length == 1,
    "editing a native-only invoice fails preparation without creating an export folder");

var freshPreferences = new Preferences();
using var request = JsonDocument.Parse(OpenAiReader.RequestBody("sample"u8.ToArray(), ".pdf", freshPreferences.Model));
Check(request.RootElement.GetProperty("model").GetString() == "gpt-6.1-terra",
    "fresh installations use GPT-6.1 Terra for OpenAI requests");
Check(request.RootElement.GetProperty("store").GetBoolean() == false &&
    request.RootElement.GetProperty("input")[0].GetProperty("content")[1].GetProperty("file_data").GetString()!.StartsWith("data:application/pdf;base64,") &&
    request.RootElement.GetProperty("text").GetProperty("format").GetProperty("strict").GetBoolean(), "AI PDF request uses inline content and strict fields");
var fakePayload = """{"documents":[{"location":"1–2","supplier":"Demo","number":"AI-1","date":"2025-02-03","gross":119.0,"lines":[{"name":"Făină","quantity":2.5}]},{"location":"3","supplier":"Demo","number":"AI-2","date":"2025-02-03","lines":[]}]}""";
var fakeResponse = JsonSerializer.Serialize(new
{
    status = "completed", output = new[] { new { content = new[] { new { type = "output_text", text = fakePayload } } } }
});
var parsed = OpenAiReader.ReadResponse(fakeResponse);
Check(parsed.Count == 2 && parsed[0].Location == "1–2" && parsed[0].Invoice!.Lines[0].Received is null && parsed[0].Invoice!.Vat is null,
    "AI mock separates two invoices and leaves unknown values blank");
Check(Rejects(() => OpenAiReader.ReadResponse("""{"status":"incomplete","output":[]}""")), "incomplete AI responses rejected");
var guidedPayload = """{"documents":[{"location":"1","fields":[{"name":"Ore lucrate","value":"160","source":"p. 1, total"}]}]}""";
var guidedResponse = JsonSerializer.Serialize(new
{
    status = "completed", output = new[] { new { content = new[] { new { type = "output_text", text = guidedPayload } } } }
});
var guidedDraft = OpenAiReader.ReadResponse(guidedResponse, invoice: false).Single();
Check(guidedDraft.Invoice is null && guidedDraft.Fields.Single().Value == "160", "non-invoice AI draft retains extracted field and source");
AiTransportChecks.Run(guidedResponse).GetAwaiter().GetResult();
using var sheetRequest = JsonDocument.Parse(OpenAiReader.RequestBody("name,hours"u8.ToArray(), ".csv", "test",
    Routes.Find("Salix · Pontaj")));
Check(sheetRequest.RootElement.GetProperty("input")[0].GetProperty("content")[1].GetProperty("filename").GetString() == "document.csv" &&
    sheetRequest.RootElement.GetProperty("text").GetProperty("format").GetProperty("schema").GetProperty("properties")
        .GetProperty("documents").GetProperty("items").GetProperty("properties").TryGetProperty("fields", out _),
    "spreadsheet guidance uses typed file input and the selected operation schema");
var children = work.Add("Factura-lot.zip", ambiguous.ToArray());
Check(children.Count == 2 && children[1].Invoice.Number == "LAB-FACT-002" && work.Original(children[0]) == work.Original(children[1]),
    "multi-invoice ZIP creates two review items with one preserved source");
children[1].Route = Routes.Purchase;
var readyXml = work.Prepare(children[1]);
Check(File.ReadAllBytes(Path.Combine(readyXml, "Factura-import-Gestix.xml")).SequenceEqual(secondXml),
    "second ZIP invoice exports its own exact XML member");
var pdf = "%PDF-test-only"u8.ToArray();
var photoDoc = work.Add("raport.pdf", pdf).Single();
work.ApplyAi(photoDoc, parsed, pdf);
Check(work.Documents.Count(d => d.Name == "raport.pdf") == 2 &&
    work.Documents.Single(d => d.Name == "raport.pdf" && d.SourceIndex == 2).SourceLocation == "3", "PDF AI drafts have separate page locators");
var aiRetry = new Workspace(Path.Combine(folder, "ai-retry")) { Settings = work.Settings };
var aiRoute = Routes.Find("Salix · Pontaj");
var successfulBytes = "%PDF-synthetic first source"u8.ToArray();
var pendingBytes = "angajat,ore"u8.ToArray();
var successfulSource = aiRetry.Add("primul.pdf", successfulBytes, aiRoute).Single();
var pendingSource = aiRetry.Add("al-doilea.csv", pendingBytes, aiRoute).Single();
var successfulDraft = aiRetry.ApplyAi(successfulSource, [guidedDraft], successfulBytes);
successfulDraft.Fields[0] = new EntryField { Name = "Ore lucrate", Value = "164" };
aiRetry.Save();
Check(Rejects(() => aiRetry.ApplyAi(pendingSource, [], pendingBytes)), "failed AI extraction leaves its original pending");
var reopenedAi = new Workspace(aiRetry.Folder);
var retainedDraft = reopenedAi.Documents.Single(d => d.Id == successfulDraft.Id);
var retryDraft = reopenedAi.Documents.Single(d => d.Id == pendingSource.Id);
Check(!Workspace.CanReadWithAi(retainedDraft) && Workspace.CanReadWithAi(retryDraft) &&
    Rejects(() => reopenedAi.ApplyAi(retainedDraft, [guidedDraft], successfulBytes)) &&
    retainedDraft.Fields.Single().Value == "164",
    "AI retry preserves prior successful edits and leaves unread sources eligible after restart");
Check(reopenedAi.ApplyAi(retryDraft, [guidedDraft], pendingBytes).Read, "an unread source can be retried after a partial failure");
var preparedBytes = "%PDF-manual preparation"u8.ToArray();
var preparedAi = reopenedAi.Add("pregatit.pdf", preparedBytes, aiRoute).Single();
foreach (var field in aiRoute.Required)
    preparedAi.Fields.Add(new EntryField { Name = field, Value = "Valoare demonstrativă" });
var preparedAiPath = reopenedAi.Prepare(preparedAi);
Check(!Workspace.CanReadWithAi(preparedAi) && Rejects(() => reopenedAi.ApplyAi(preparedAi, [guidedDraft], preparedBytes)) &&
    Workspace.IsCurrent(preparedAi) && Directory.Exists(preparedAiPath), "AI cannot replace a manually prepared draft");
var manual = work.Add("scan.png", "synthetic"u8.ToArray()).Single();
var split = work.Split(manual);
Check(split.SourceCount == 2 && split.Invoice.Lines.Count == 0 && manual.SourceCount == 2,
    "manual splitting preserves source and makes a blank second draft");
manual.SourceLocation = split.SourceLocation = "1";
Check(InvoiceReader.Validate(split, work.Documents).Any(error => error.Contains("aceeași zonă")), "ambiguous source locations require correction");
doc.PreparedVersion = 1;
doc.PreparedRevision = InvoiceReader.Hash(JsonSerializer.SerializeToUtf8Bytes(new
{
    doc.Id, doc.Hash, doc.Company, doc.CompanyId, doc.Warehouse, doc.Route, doc.ReceiptDate, doc.Invoice
}));
Check(Workspace.IsCurrent(doc), "a prepared revision from version 0.1 still opens");
foreach (var route in Routes.Applications.SelectMany(Routes.ForApp))
{
    var routeWork = new Workspace(Path.Combine(folder, "route-checks", Guid.NewGuid().ToString("N")))
        { Settings = work.Settings };
    var extension = route.Invoice || route.NativeSource ? ".xml" : ".txt";
    var source = route.Invoice ? xml : "<fixture/>"u8.ToArray();
    var draft = routeWork.Add("input" + extension, source, route).Single();
    if (route.Name == Routes.Receipt)
    {
        draft.ReceiptDate = draft.Invoice.Date;
        foreach (var line in draft.Invoice.Lines)
        {
            line.Received = line.Quantity;
            line.Item = "Articol demonstrativ";
        }
    }
    if (route.Required.Length > 0)
    {
        if (!Rejects(() => routeWork.Prepare(draft)))
            throw new Exception($"Missing required fields accepted for {route.Name}");
        foreach (var field in route.Required)
            draft.Fields.Add(new EntryField { Name = field, Value = "<test>" });
    }
    var path = routeWork.Prepare(draft);
    var sheet = File.ReadAllText(Path.Combine(path, "Verificare.html"));
    var nativeInvoice = Path.Combine(path, "Factura-import-Gestix.xml");
    var expectedNativeInvoice = route.Name is Routes.Receipt or Routes.Purchase;
    Check(draft.Route == route.Name && Workspace.IsCurrent(draft) &&
        sheet.Contains(System.Net.WebUtility.HtmlEncode(expectedNativeInvoice ? Routes.EInvoiceImport : route.Screen)) &&
        (expectedNativeInvoice ? File.ReadAllBytes(nativeInvoice).SequenceEqual(source) : !File.Exists(nativeInvoice)) &&
        (route.Invoice || File.ReadAllBytes(Path.Combine(path, "Sursa" + extension)).SequenceEqual(source)) &&
        (route.Required.Length == 0 || sheet.Contains("&lt;test&gt;")), $"handoff to {route.Name}");
}
if (OperatingSystem.IsWindows()) CheckGrafixShortcuts(work, launchShortcut);

var intake = new Workspace(Path.Combine(folder, "destination-first")) { Settings = work.Settings };
var receiptRoute = Routes.Find(Routes.Receipt);
var paymentRoute = Routes.Find(Routes.Payment);
var receiptDraft = intake.Add("NIR.xml", xml, receiptRoute).Single();
Check(receiptDraft.Route == Routes.Receipt && receiptDraft.Read && receiptDraft.Invoice.Lines.Count == 1 &&
    !Workspace.CanReadWithAi(receiptDraft) && receiptRoute.Help.Contains(Routes.Incoming),
    "selected NIR reads the XML and preserves the invoice rows and receiving path");
var payments = intake.Add("Facturi.zip", ambiguous.ToArray(), paymentRoute);
Check(payments.Count == 2 && payments.All(doc => doc.Route == Routes.Payment && doc.Invoice.Lines.Count == 0 &&
    doc.Fields.All(field => field.Name is "Furnizor" or "Factura")) &&
    payments[1].Fields.Any(field => field.Name == "Factura" && field.Value == "LAB-FACT-002"),
    "selected payment reads only safe references from each invoice in a multi-invoice ZIP");
var nativeRoute = Routes.Find("Gestix · Transfer XML între fișiere");
var transferred = intake.Add("Transfer.xml", "<TransferGestix/>"u8.ToArray(), nativeRoute).Single();
Check(transferred.Route == nativeRoute.Name && !Workspace.CanReadWithAi(transferred) &&
    Rejects(() => intake.Add("Foto.png", "just a photo"u8.ToArray(), nativeRoute)),
    "native import retains its destination and requires an import file");
var paymentPhoto = intake.Add("Plata.pdf", "%PDF-synthetic payment"u8.ToArray(), paymentRoute).Single();
Check(Workspace.CanReadWithAi(paymentPhoto) && new Workspace(intake.Folder).Documents[0].Route == Routes.Payment,
    "selected route persists before reading a batch source");
using var nirRequest = JsonDocument.Parse(OpenAiReader.RequestBody(pdf, ".pdf", "test", receiptRoute));
using var paymentRequest = JsonDocument.Parse(OpenAiReader.RequestBody(pdf, ".pdf", "test", paymentRoute));
static JsonElement ExtractionProperties(JsonDocument request) => request.RootElement.GetProperty("text").GetProperty("format")
    .GetProperty("schema").GetProperty("properties").GetProperty("documents").GetProperty("items").GetProperty("properties");
var paymentProperties = ExtractionProperties(paymentRequest);
var allowedLabels = paymentProperties.GetProperty("fields").GetProperty("items").GetProperty("properties")
    .GetProperty("name").GetProperty("enum").EnumerateArray().Select(label => label.GetString()).ToArray();
Check(ExtractionProperties(nirRequest).TryGetProperty("lines", out _) && !paymentProperties.TryGetProperty("lines", out _) &&
    allowedLabels.SequenceEqual(paymentRoute.Extract) && !allowedLabels.Contains("Registru") && allowedLabels.Contains("Sumă"),
    "NIR requests every product while payment extraction is restricted to the payment fields");
Check(OpenAiReader.ReadResponse(guidedResponse, invoice: false, allowedFields: paymentRoute.Extract).Single().Fields.Count == 0 &&
    OpenAiReader.ReadResponse(guidedResponse, invoice: false, allowedFields: Routes.Find("Salix · Pontaj").Extract)
        .Single().Fields.Single().Name == "Ore lucrate",
    "response parsing discards out-of-destination fields");

var targets = new Workspace(Path.Combine(folder, "targets")) { Settings = work.Settings };
var target = new CompanyDatabase("Gestix", Path.Combine(folder, "firma A.mdb"), "Restaurant demonstrativ", "980000016", null);
var anotherFile = target with { Path = Path.Combine(folder, "firma A alt an.mdb") };
var wrongCompany = target with { Cui = "980000033" };
Check(!target.SameFile(anotherFile) && target.SameFile(target with { Company = "Updated display label" }),
    "companies with the same CUI keep separate database paths");
Check(Rejects(() => targets.Add("Factură.xml", xml, receiptRoute, wrongCompany)) && targets.Documents.Count == 0,
    "a buyer CUI mismatch is rejected before staging XML");
Check(Rejects(() => targets.Add("Factură.xml", xml, receiptRoute, target with { App = "Contix" })),
    "a database from another Grafix application cannot be used for the route");
var bound = targets.Add("Factură.xml", xml, receiptRoute, target).Single();
Check(bound.TargetDatabase == target && bound.CompanyId == target.Cui &&
    new Workspace(targets.Folder).Documents.Single().TargetDatabase == target, "the exact database target is saved per document");
bound.Route = Routes.Purchase;
var boundPrepared = targets.Prepare(bound);
Check(File.ReadAllText(Path.Combine(boundPrepared, "Verificare.html")).Contains("firma A.mdb"), "prepared worksheet records the company file");
bound.TargetDatabase = anotherFile;
Check(!Workspace.IsCurrent(bound), "changing the database invalidates a prepared revision");

var shared = new Workspace(Path.Combine(folder, "shared-intake"));
var payment = Routes.Find(Routes.Payment);
var receiptSession = shared.BeginIntake(receiptRoute, target);
var paymentSession = shared.BeginIntake(payment, target);
var separateBookSession = shared.BeginIntake(receiptRoute, anotherFile);
var receiptItems = shared.Add("Facturi.zip", ambiguous.ToArray(), receiptRoute, target, receiptSession);
var paymentItems = shared.Add("Facturi.zip", ambiguous.ToArray(), payment, target, paymentSession);
var separateBookItems = shared.Add("Facturi.zip", ambiguous.ToArray(), receiptRoute, anotherFile, separateBookSession);
Check(receiptItems.Count == 2 && paymentItems.Count == 2 && separateBookItems.Count == 2 &&
    shared.Documents.Select(shared.Original).Distinct().Count() == 1,
    "different routes and company files can use one unchanged source");
Check(Rejects(() => shared.Add("Copie.zip", ambiguous.ToArray(), receiptRoute,
    target with { Company = "Updated label" })) && shared.Documents.Count == 6,
    "same upload is rejected for the same route and database");
Check(!InvoiceReader.Validate(receiptItems[0], shared.Documents).Any(error =>
    error.Contains("aceeași zonă") || error.Contains("deja")),
    "other destinations do not interfere with page labels or invoice matching");

var sharedPdf = "%PDF synthetic shared source"u8.ToArray();
var otherReceipt = shared.Add("Comun.pdf", sharedPdf, receiptRoute, target, receiptSession).Single();
var otherPayment = shared.Add("Comun.pdf", sharedPdf, payment, target, paymentSession).Single();
shared = new Workspace(shared.Folder);
otherReceipt = shared.Documents.Single(doc => doc.Id == otherReceipt.Id);
otherPayment = shared.Documents.Single(doc => doc.Id == otherPayment.Id);
var splitReceipt = shared.Split(otherReceipt);
Check(splitReceipt.SourceCount == 2 && otherReceipt.SourceCount == 2 &&
    otherPayment.SourceCount == 1 && otherPayment.SourceIndex == 1,
    "splitting a reopened upload leaves drafts for a different destination unchanged");
otherPayment.Route = Routes.Receipt;
Check(InvoiceReader.Validate(otherPayment, shared.Documents).Any(error =>
    error == "Fișierul se află deja în dosar pentru această destinație."),
    "changing a route cannot prepare a second copy for the same destination");
otherPayment.Route = Routes.Payment;
shared.RevertIntake(receiptSession);
Check(shared.Documents.All(doc => doc.IntakeSessionId != receiptSession) &&
    shared.VerifiedOriginal(otherPayment).SequenceEqual(sharedPdf) &&
    shared.VerifiedOriginal(separateBookItems[0]).SequenceEqual(ambiguous.ToArray()),
    "reverting one session preserves shared originals used by other destinations");
shared.RevertIntake(paymentSession);
Check(!File.Exists(shared.Original(otherPayment)) &&
    File.Exists(shared.Original(separateBookItems[0])),
    "rollback deletes shared originals only after their last destination is removed");

var auditFolder = Path.Combine(folder, "audit");
var audit = new Workspace(auditFolder);
var sessionId = audit.BeginIntake(receiptRoute, target);
var discarded = Enumerable.Range(1, 100).Select(number => audit.Add($"lot-{number}.txt",
    System.Text.Encoding.UTF8.GetBytes($"Test lot {number}"), receiptRoute, target, sessionId).Single()).ToArray();
var originals = discarded.Select(audit.Original).ToArray();
var retainedSession = audit.BeginIntake(receiptRoute, target);
var retained = audit.Add("Factură.xml", xml, receiptRoute, target, retainedSession).Single();
retained.Warehouse = "Magazie";
audit.Settings = audit.Settings with { Theme = "Întunecată", Accent = "Violet" };
audit.Save();
audit = new Workspace(auditFolder);
Check(audit.History.Any(entry => entry.SessionId == retainedSession && entry.Fields?.Contains(nameof(Document.Warehouse)) == true) &&
    audit.Settings.Theme == "Întunecată" && audit.Settings.Accent == "Violet", "history and appearance persist across restarts");
audit.RevertIntake(sessionId);
audit = new Workspace(auditFolder);
Check(audit.Documents.Single().Id == retained.Id && originals.All(path => !File.Exists(path)) &&
    audit.Sessions.Single(session => session.Id == sessionId).CleanupComplete,
    "reverting 100 files deletes only the selected session and keeps its history");
audit.Add("lot-1.txt", System.Text.Encoding.UTF8.GetBytes("Test lot 1"), receiptRoute, target, retainedSession);
audit.RevertIntake(sessionId);
Check(File.Exists(originals[0]), "repeating a completed rollback preserves a source added again later");

var preparedSession = audit.BeginIntake(Routes.Find(Routes.Purchase), target);
var preparedDraft = audit.Add("Altă factură.xml", secondXml, Routes.Find(Routes.Purchase), target, preparedSession).Single();
var firstPackage = audit.Prepare(preparedDraft);
var secondPackage = audit.Prepare(preparedDraft);
Check(Rejects(() => audit.RevertIntake(preparedSession)) && Directory.Exists(firstPackage) && Directory.Exists(secondPackage),
    "a prepared batch requires confirmation of its external import status before rollback");
audit.RevertIntake(preparedSession, externalImportResolved: true);
Check(!Directory.Exists(firstPackage) && !Directory.Exists(secondPackage),
    "rollback removes every locally generated package revision");

var confirmedSession = audit.BeginIntake(Routes.Find(Routes.Purchase), target);
var postedDraft = audit.Add("Înregistrată.xml", secondXml, Routes.Find(Routes.Purchase), target, confirmedSession).Single();
postedDraft.TargetReference = "Grafix-test";
audit.Save();
Check(Rejects(() => audit.RevertIntake(confirmedSession, externalImportResolved: true)) && audit.Documents.Contains(postedDraft),
    "rollback leaves externally confirmed sessions available for reconciliation");
