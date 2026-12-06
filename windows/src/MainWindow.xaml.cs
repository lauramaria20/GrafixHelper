using Microsoft.Win32;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GrafixHelper;

public partial class MainWindow : Window
{
    readonly Workspace workspace;
    readonly Func<CompanyDatabase, CompanyDatabase> verifyDatabase;
    readonly Dictionary<string, Task<(CompanyDatabase[] Companies, int Unverified)>> discoveries = new();
    Document? current;
    EntryRoute? intake;
    CompanyDatabase? intakeDatabase;
    CancellationTokenSource? reading;
    bool adding;
    bool refreshing;
    bool choosingRoute;
    bool showingDocuments;

    bool Busy => adding || reading != null;
    const string Ready = "Alege programul, operațiunea și firma înainte de a adăuga documente.";

    public MainWindow(Workspace workspace) : this(workspace, CompanyDatabases.Verify)
    {
    }

    internal MainWindow(Workspace workspace, Func<CompanyDatabase, CompanyDatabase> verifyDatabase)
    {
        this.workspace = workspace;
        this.verifyDatabase = verifyDatabase;
        InitializeComponent();
        Appearance.Apply(workspace.Settings);
        TargetApp.ItemsSource = Routes.Applications;
        DestinationApps.ItemsSource = Routes.Applications;
        DestinationApps.SelectedIndex = 0;
        Refresh(workspace.Documents.FirstOrDefault());
        StatusText.Text = Ready;
        UpdateAvailability();
    }

    void DestinationAppChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DestinationApps.SelectedItem is not string app) return;
        intakeDatabase = null;
        var imports = Routes.ImportFor(app).ToArray();
        DestinationRoutes.ItemsSource = imports;
        DestinationRoutes.Visibility = imports.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        ImportUnavailable.Text = $"Importul din Asistent pentru {app} este încă în verificare.";
        ImportUnavailable.Visibility = imports.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        DestinationRoutes.SelectedIndex = imports.Length == 0 ? -1 : 0;
        if (imports.Length == 0)
        {
            intake = null;
            StatusText.Text = "Alege un program cu import disponibil.";
            UpdateAvailability();
        }
    }

    void DestinationRouteChanged(object sender, SelectionChangedEventArgs e)
    {
        intake = DestinationRoutes.SelectedItem as EntryRoute;
        if (intake is not { } destination) return;
        DestinationFields.Text = destination.Invoice
            ? "Furnizor, CUI furnizor, număr și dată factură, scadență, bază, TVA, total, monedă și poziții (articol, UM, cantitate, preț și TVA)." +
                (destination.Name == Routes.Receipt ? " Pentru NIR se completează și gestiunea, data recepției și cantitatea primită." : "")
            : string.Join(", ", destination.Required.Union(destination.Extract));
        DestinationPath.Text = Routes.EInvoiceImport;
        DestinationInstructions.Text = "Selectează XML-ul pregătit în Asistent și verifică factura înainte de salvare.";
        StatusText.Text = intakeDatabase == null ? "Alege firma pentru documentele noi." : "Poți continua la documente.";
        UpdateAvailability();
    }

    void ContinueToDocuments(object sender, RoutedEventArgs e)
    {
        if (Busy || intake == null || intakeDatabase == null) return;
        ShowIntakeView(true);
    }

    void OpenExistingDocuments(object sender, RoutedEventArgs e)
    {
        if (!Busy) ShowIntakeView(true);
    }

    void ChangeDestination(object sender, RoutedEventArgs e)
    {
        if (!Busy) ShowIntakeView(false);
    }

    void ShowIntakeView(bool documents)
    {
        showingDocuments = documents;
        StatusText.Text = documents ? DocumentStatus(current) : Ready;
        UpdateAvailability();
        if (documents && AddButton.IsEnabled) AddButton.Focus();
        if (!documents) DestinationApps.Focus();
    }

    void Refresh(Document? select)
    {
        refreshing = true;
        Queue.ItemsSource = null;
        Queue.ItemsSource = workspace.Documents;
        Queue.SelectedItem = select;
        refreshing = false;
        BatchButton.Visibility = workspace.Documents.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        ShowDocument(select);
    }

    void ShowDocument(Document? doc)
    {
        current = doc;
        Form.DataContext = doc;
        if (doc != null)
        {
            choosingRoute = true;
            var destination = Routes.Find(doc.Route);
            TargetApp.SelectedItem = destination.App;
            Route.ItemsSource = new[] { destination };
            Route.SelectedItem = destination;
            choosingRoute = false;
        }
        Empty.Visibility = doc == null ? Visibility.Visible : Visibility.Collapsed;
        Detail.Visibility = doc == null ? Visibility.Collapsed : Visibility.Visible;
        var locked = doc?.Confirmed == true;
        Company.IsReadOnly = CompanyCui.IsReadOnly = doc?.TargetDatabase != null;
        TargetApp.IsEnabled = Route.IsEnabled = false;
        DocumentDatabase.Text = doc?.TargetDatabase is { } target ? $"Baza de date · {target.Path}" : "";
        Editor.IsEnabled = !locked && doc != null && Routes.CanImport(doc.Route);
        PrepareButton.IsEnabled = doc != null && !locked && Routes.CanImport(doc.Route);
        SplitButton.Visibility = Visibility.Collapsed;
        ApplyRoute();
        Photo.Source = null;
        Preview.Visibility = Visibility.Collapsed;
        if (doc?.Extension is not (".jpg" or ".jpeg" or ".png")) return;
        try
        {
            using var stream = new MemoryStream(workspace.VerifiedOriginal(doc));
            var picture = new BitmapImage();
            picture.BeginInit();
            picture.CacheOption = BitmapCacheOption.OnLoad;
            picture.DecodePixelWidth = 900;
            picture.StreamSource = stream;
            picture.EndInit();
            Photo.Source = picture;
            Preview.Visibility = Visibility.Visible;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or FormatException or NotSupportedException)
        {
            StatusText.Text = "Previzualizarea nu este disponibilă. Verificați fișierul original.";
        }
    }

    void RouteChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!choosingRoute && current != null && Route.SelectedItem is EntryRoute selected)
        {
            current.Route = selected.Name;
            ApplyRoute();
        }
    }

    void AppChanged(object sender, SelectionChangedEventArgs e)
    {
        if (choosingRoute || current is not { } doc || TargetApp.SelectedItem is not string app) return;
        choosingRoute = true;
        var options = Routes.ForApp(app);
        Route.ItemsSource = options;
        doc.Route = options[0].Name;
        Route.SelectedItem = options[0];
        choosingRoute = false;
        ApplyRoute();
    }

    void ApplyRoute()
    {
        if (current is not { } doc) return;
        var route = Routes.Find(doc.Route);
        OpenAppButton.Content = $"Deschide {route.App}";
        InvoiceFields.Visibility = route.Invoice ? Visibility.Visible : Visibility.Collapsed;
        GuidedFields.Visibility = route.Invoice ? Visibility.Collapsed : Visibility.Visible;
        WarehouseFields.Visibility = route.App == "Gestix" && route.Invoice ? Visibility.Visible : Visibility.Collapsed;
        ReceiptFields.Visibility = doc.Route == Routes.Receipt ? Visibility.Visible : Visibility.Collapsed;
        SourceFields.Visibility = doc.SourceCount > 1 || Workspace.IsAiFile(doc.Extension) ? Visibility.Visible : Visibility.Collapsed;
        RouteHelp.Text = Routes.CanImport(doc.Route) ? Routes.EInvoiceImport : route.Screen;
        HandoffInstructions.Text = Routes.CanImport(doc.Route)
            ? "Deschide dosarul pregătit și importă XML-ul în Gestix. Confirmă aici după ce ai salvat factura în Gestix."
            : "Poți consulta dosarul pregătit anterior și confirmările din Istoric.";
        ReadButton.Visibility = Visibility.Collapsed;
        if (!route.Invoice)
        {
            foreach (var name in route.Required)
                if (!doc.Fields.Any(field => field.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase)))
                    doc.Fields.Add(new EntryField { Name = name });
        }
    }

    void Fail(Exception ex) => MessageBox.Show(this, ex.Message, "Asistent Grafix", MessageBoxButton.OK, MessageBoxImage.Warning);

    string DocumentStatus(Document? doc)
    {
        if (doc == null) return intakeDatabase != null ? "Adaugă fișierele pentru firma aleasă." : Ready;
        if (doc.Confirmed) return $"{doc.Status}. Confirmarea este salvată în Istoric.";
        if (Workspace.IsCurrent(doc))
            return Routes.CanImport(doc.Route) ? "XML-ul este pregătit. Importă factura în Gestix și confirmă înregistrarea aici." :
                "Acest dosar a fost pregătit într-o versiune anterioară.";
        if (!Routes.CanImport(doc.Route)) return "Dosar anterior. Importul pentru această operațiune este încă în verificare.";
        return "Compară datele cu originalul, apoi pregătește documentul pentru Grafix.";
    }

    void SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (refreshing) return;
        try
        {
            Commit();
            workspace.Save();
            var selected = Queue.SelectedItem as Document;
            StatusText.Text = DocumentStatus(selected);
            ShowDocument(selected);
        }
        catch (Exception ex)
        {
            refreshing = true;
            Queue.SelectedItem = current;
            refreshing = false;
            Fail(ex);
        }
    }

    static bool HasErrors(DependencyObject node)
    {
        if (Validation.GetHasError(node)) return true;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            if (HasErrors(VisualTreeHelper.GetChild(node, i))) return true;
        return false;
    }

    void Commit()
    {
        var grid = current != null && !Routes.Find(current.Route).Invoice ? GuidedGrid : Lines;
        if (!grid.CommitEdit(DataGridEditingUnit.Cell, true) || !grid.CommitEdit(DataGridEditingUnit.Row, true) || HasErrors(Editor))
            throw new InvalidDataException("Corectați câmpurile marcate înainte de a continua.");
    }

    void WindowClosing(object? sender, CancelEventArgs e)
    {
        if (Busy)
        {
            reading?.Cancel();
            e.Cancel = true;
            return;
        }
        try { Commit(); workspace.Save(); }
        catch (Exception ex) { e.Cancel = true; Fail(ex); }
    }

    void PickFiles(object sender, RoutedEventArgs e)
    {
        if (!showingDocuments || intake is not { } destination || intakeDatabase is not { } target || Busy) return;
        var picker = new OpenFileDialog
        {
            Multiselect = true, Title = $"Alegeți fișierele · {destination.Label}",
            Filter = "Facturi e-Factura XML sau ZIP|*.xml;*.zip"
        };
        if (picker.ShowDialog(this) == true) Add(picker.FileNames, destination, target);
    }

    void DropFiles(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop) || Busy) return;
        e.Handled = true;
        if (!showingDocuments || intake is not { } destination || intakeDatabase is not { } target)
        {
            StatusText.Text = Ready;
            return;
        }
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files) Add(files, destination, target);
    }

    void UpdateAvailability()
    {
        CompanyButton.IsEnabled = !Busy && intake != null;
        var targetConfirmed = intake != null && intakeDatabase != null;
        ContinueButton.IsEnabled = !Busy && targetConfirmed;
        ExistingDocumentsButton.Visibility = !showingDocuments && workspace.Documents.Count > 0
            ? Visibility.Visible : Visibility.Collapsed;
        AddButton.IsEnabled = !Busy && showingDocuments && targetConfirmed;
        AddButton.Visibility = showingDocuments ? Visibility.Visible : Visibility.Collapsed;
        DestinationSummary.Visibility = AddButton.Visibility;
        DocumentsView.Visibility = AddButton.Visibility;
        DocumentActions.Visibility = AddButton.Visibility;
        DestinationView.Visibility = showingDocuments ? Visibility.Collapsed : Visibility.Visible;
        ContinueButton.Visibility = DestinationView.Visibility;
        ConfirmedDestination.Text = targetConfirmed
            ? $"Documente noi pentru {intakeDatabase!.Display} · {intake!.App} · {intake.Label}"
            : "Alege o destinație pentru a adăuga documente noi.";
        IntakeCompany.Text = intakeDatabase is { } target ? $"{target.Display} · {Path.GetFileName(target.Path)}" :
            "Selectați firma pentru fișierele noi.";
        IntakeCompany.ToolTip = intakeDatabase?.Path;
        DestinationApps.IsEnabled = !Busy;
        DestinationRoutes.IsEnabled = !Busy;
        Queue.IsEnabled = !Busy;
        Detail.IsEnabled = !Busy;
        PrepareButton.IsEnabled = !Busy && current is { Confirmed: false } doc && Routes.CanImport(doc.Route);
        DestinationHelp.Visibility = intake != null ? Visibility.Visible : Visibility.Collapsed;
        BatchButton.IsEnabled = !Busy;
        CancelReadButton.Visibility = reading != null ? Visibility.Visible : Visibility.Collapsed;
    }

    async void Add(IEnumerable<string> paths, EntryRoute destination, CompanyDatabase target)
    {
        if (Busy) return;
        try { Commit(); }
        catch (Exception ex) { Fail(ex); return; }
        adding = true;
        UpdateAvailability();
        StatusText.Text = "Se adaugă documentele…";
        var added = new List<Document>();
        var errors = new List<string>();
        try
        {
            try { target = await Task.Run(() => verifyDatabase(target)); }
            catch
            {
                intakeDatabase = null;
                StatusText.Text = "Verificați din nou firma și baza de date.";
                throw;
            }
            var session = workspace.BeginIntake(destination, target);
            foreach (var path in paths)
            {
                try
                {
                    var bytes = await Task.Run(() => InvoiceReader.ReadFile(path));
                    added.AddRange(workspace.Add(path, bytes, destination, target, session, requireNativeImport: true));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Xml.XmlException or InvalidDataException or OverflowException)
                {
                    errors.Add($"{Path.GetFileName(path)} — {ex.Message}");
                }
            }
            workspace.Log($"Încărcare terminată · {added.Count} documente adăugate, {errors.Count} fișiere respinse", session);
            Refresh(added.FirstOrDefault() ?? current);
            StatusText.Text = $"{added.Count} document(e) adăugate. Verificați câmpurile înainte de pregătire.";
            if (errors.Count > 0) Fail(new InvalidDataException(string.Join("\n", errors.Take(8))));
            var scans = added.Where(Workspace.CanReadWithAi).ToArray();
            if (scans.Length > 0) await ReadFilesWithAi(scans);
        }
        catch (Exception ex) { Fail(ex); }
        finally
        {
            adding = false;
            UpdateAvailability();
        }
    }

    async void ReadWithAi(object sender, RoutedEventArgs e)
    {
        if (current is not { } doc || Busy || !Workspace.CanReadWithAi(doc)) return;
        try
        {
            Commit();
            await ReadFilesWithAi([doc]);
        }
        catch (Exception ex) { Fail(ex); }
    }

    async Task ReadFilesWithAi(IReadOnlyList<Document> documents)
    {
        var key = Credentials.Read();
        if (string.IsNullOrWhiteSpace(key))
        {
            StatusText.Text = "Documentele sunt în dosar. Adăugați cheia OpenAI în Setări pentru citire sau completați câmpurile manual.";
            return;
        }
        var model = workspace.Settings.Model;
        var destination = Routes.Find(documents[0].Route);
        var spreadsheetLimit = documents.Any(doc => Workspace.IsSpreadsheet(doc.Extension))
            ? "\nPentru foi de calcul, citirea acoperă până la primele 1.000 de rânduri pe foaie." : "";
        var confirm = MessageBox.Show(this,
            $"Trimiteți {documents.Count} fișier(e) complete către OpenAI pentru {destination.Label}? " +
            "Citirea poate consuma credit API." + spreadsheetLimit,
            "Citire cu AI", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (confirm != MessageBoxResult.Yes) return;

        using var cancel = new CancellationTokenSource();
        reading = cancel;
        UpdateAvailability();
        var pending = new Queue<Document>(documents);
        var errors = new List<string>();
        var completed = 0;
        var extracted = 0;
        var selected = current;
        StatusText.Text = $"Se citesc {documents.Count} fișiere…";
        async Task Worker()
        {
            while (!cancel.IsCancellationRequested && pending.TryDequeue(out var doc))
            {
                try
                {
                    var bytes = await Task.Run(() => workspace.VerifiedOriginal(doc), cancel.Token);
                    var drafts = await OpenAiReader.ReadAsync(bytes, doc.Extension, key, model,
                        Routes.Find(doc.Route), cancel.Token);
                    cancel.Token.ThrowIfCancellationRequested();
                    var first = workspace.ApplyAi(doc, drafts, bytes);
                    if (selected == doc) selected = first;
                    completed++;
                    extracted += drafts.Count;
                }
                catch (OperationCanceledException) when (cancel.IsCancellationRequested) { return; }
                catch (OperationCanceledException) { errors.Add($"{doc.Name} · Timpul de citire a expirat."); }
                catch (Exception ex) { errors.Add($"{doc.Name} · {ex.Message}"); }
                StatusText.Text = $"Citite {completed} din {documents.Count} fișiere. Erori {errors.Count}.";
            }
        }
        try
        {
            await Task.WhenAll(Enumerable.Range(0, Math.Min(3, documents.Count)).Select(_ => Worker()));
            Refresh(selected);
            var result = $"{completed}/{documents.Count} fișiere citite, {extracted} înregistrări propuse.";
            StatusText.Text = cancel.IsCancellationRequested ? $"Citire oprită. {result}" : result + " Verificați datele și originalele.";
            if (errors.Count > 0) Fail(new InvalidDataException(string.Join("\n", errors.Take(8))));
        }
        finally
        {
            reading = null;
            UpdateAvailability();
        }
    }

    void CancelRead(object sender, RoutedEventArgs e) => reading?.Cancel();
    void OpenOriginal(object sender, RoutedEventArgs e) => Do(doc =>
    {
        _ = workspace.VerifiedOriginal(doc);
        Workspace.Open(workspace.Original(doc));
    });

    void AddLine(object sender, RoutedEventArgs e) => Do(doc => doc.Invoice.Lines.Add(new Line()));
    void AddField(object sender, RoutedEventArgs e) => Do(doc => doc.Fields.Add(new EntryField()));
    void SplitDocument(object sender, RoutedEventArgs e) => Do(doc =>
    {
        Commit();
        Refresh(workspace.Split(doc));
        StatusText.Text = "Completați paginile sau zona documentului adăugat.";
    });

    void PrepareDocument(object sender, RoutedEventArgs e) => Do(doc =>
    {
        Commit();
        var problems = InvoiceReader.Validate(doc, workspace.Documents).ToArray();
        if (problems.Length > 0) throw new InvalidDataException(string.Join("\n", problems));
        if (doc.TargetDatabase is { } database) _ = CompanyDatabases.Verify(database);
        var dbHint = doc.TargetDatabase == null ? "" : $"\n{doc.TargetDatabase.Path}\n";
        var confirm = MessageBox.Show(this, $"Pregătiți documentul pentru {doc.Company} în {Routes.Find(doc.Route).App}? " +
            dbHint + "Verificați originalul și valorile corectate înainte de confirmare.",
            "Pregătește pentru Grafix", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (confirm != MessageBoxResult.Yes) return;
        var path = workspace.Prepare(doc, requireNativeImport: true);
        Refresh(doc);
        StatusText.Text = DocumentStatus(doc);
        OpenAppButton.BringIntoView();
        OpenAppButton.Focus();
        Workspace.Open(path);
    });

    void OpenPrepared(object sender, RoutedEventArgs e) => Do(doc =>
    {
        Commit();
        if (!Workspace.IsCurrent(doc)) throw new InvalidDataException("Pregătiți versiunea curentă a documentului.");
        Workspace.Open(doc.ExportPath!);
    });

    void PrepareBatch(object sender, RoutedEventArgs e)
    {
        if (Busy) return;
        try
        {
            Commit();
            var eligible = workspace.Documents.Where(doc => Routes.CanImport(doc.Route) && !doc.Confirmed && !Workspace.IsCurrent(doc) &&
                !InvoiceReader.Validate(doc, workspace.Documents).Any()).ToArray();
            if (eligible.Length == 0) throw new InvalidDataException("Verificați datele documentelor înainte de a pregăti lotul.");
            var choice = new BatchWindow(eligible) { Owner = this };
            if (choice.ShowDialog() != true) return;
            if (choice.Documents[0].TargetDatabase is { } database) _ = CompanyDatabases.Verify(database);
            var completed = 0;
            try
            {
                foreach (var doc in choice.Documents)
                {
                    workspace.Prepare(doc, requireNativeImport: true);
                    completed++;
                }
            }
            finally
            {
                Refresh(current);
                StatusText.Text = $"Pregătite {completed} din {choice.Documents.Count} documente ale lotului.";
            }
            Workspace.Open(Path.Combine(workspace.Folder, "pregatite"));
        }
        catch (Exception ex) { Fail(ex); }
    }

    void OpenTargetApp(object sender, RoutedEventArgs e) => Do(doc =>
    {
        var product = Routes.Find(doc.Route).App;
        var path = workspace.Settings.GrafixPath(product);
        if (!GrafixShortcuts.IsAvailable(path))
        {
            if (!ConfigureGrafix()) return;
            path = workspace.Settings.GrafixPath(product);
            if (!GrafixShortcuts.IsAvailable(path))
                throw new InvalidDataException($"Folosiți «Conectează Grafix» pentru a alege lansatorul {product}.");
        }
        Workspace.Open(path);
    });

    void ConnectGrafix(object sender, RoutedEventArgs e)
    {
        if (Busy) return;
        try { ConfigureGrafix(); }
        catch (Exception ex) { Fail(ex); }
    }

    bool ConfigureGrafix()
    {
        Commit();
        var previous = workspace.Settings;
        var dialog = new GrafixConnectionsWindow(previous) { Owner = this };
        if (dialog.ShowDialog() != true) return false;
        workspace.Settings = dialog.Saved;
        try { workspace.Save(); }
        catch { workspace.Settings = previous; throw; }
        discoveries.Clear();
        foreach (var app in Routes.Applications)
        {
            var shortcut = workspace.Settings.GrafixPath(app);
            if (shortcut.Length > 0) discoveries[app] = Task.Run(() => CompanyDatabases.Discover(app, shortcut));
        }
        StatusText.Text = "Conexiunile Grafix au fost salvate. Alegeți destinația și firma pentru documentele noi.";
        return true;
    }

    async void ChooseCompany(object sender, RoutedEventArgs e)
    {
        if (Busy || intake is not { } destination) return;
        try
        {
            Commit();
            var shortcut = workspace.Settings.GrafixPath(destination.App);
            if (!discoveries.TryGetValue(destination.App, out var discovery))
                discovery = discoveries[destination.App] = Task.Run(() => CompanyDatabases.Discover(destination.App, shortcut));
            var dialog = new CompanyDatabaseWindow(destination.App, shortcut,
                workspace.Settings.Databases.Where(database => database.App == destination.App), discovery) { Owner = this };
            if (dialog.ShowDialog() != true || dialog.Selected is not { } candidate) return;
            intakeDatabase = null;
            adding = true;
            UpdateAvailability();
            StatusText.Text = "Se confirmă baza de date…";
            var validated = await Task.Run(() => verifyDatabase(candidate));
            var previous = workspace.Settings;
            workspace.Settings = previous with
            {
                Databases = [.. previous.Databases.Where(database => !database.SameFile(validated)), validated]
            };
            try { workspace.Save(); }
            catch { workspace.Settings = previous; throw; }
            intakeDatabase = validated;
            StatusText.Text = "Firma a fost confirmată. Continuați la documente.";
        }
        catch (Exception ex) { Fail(ex); }
        finally
        {
            adding = false;
            UpdateAvailability();
        }
    }

    void RecordImport(object sender, RoutedEventArgs e) => Do(doc =>
    {
        Commit();
        if (!Workspace.IsCurrent(doc)) throw new InvalidDataException("Pregătiți versiunea curentă înainte de confirmare.");
        var dialog = new ConfirmationWindow(doc) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        doc.GestixReference = dialog.Gestix;
        doc.ContixReference = dialog.Contix;
        doc.TargetReference = dialog.Target;
        workspace.Log("Înregistrare confirmată de operator");
        Refresh(doc);
        StatusText.Text = "Confirmarea operatorului a fost salvată în istoric.";
    });

    void RemoveDraft(object sender, RoutedEventArgs e) => Do(doc =>
    {
        if (doc.ExportPath != null || doc.Confirmed)
            throw new InvalidDataException("Documentul pregătit sau confirmat se păstrează în istoric.");
        if (MessageBox.Show(this, $"Scoateți „{doc.Name}” din lista de lucru?", "Dosar local",
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        workspace.Documents.Remove(doc);
        workspace.Save();
        Refresh(workspace.Documents.FirstOrDefault());
    });

    void OpenSettings(object sender, RoutedEventArgs e)
    {
        if (Busy) return;
        try
        {
            Commit();
            var dialog = new SettingsWindow(workspace.Settings) { Owner = this };
            if (dialog.ShowDialog() != true) return;
            var previous = workspace.Settings;
            workspace.Settings = dialog.Saved;
            try
            {
                if (dialog.CredentialAction is { } action) workspace.Log(action);
                else workspace.Save();
            }
            catch { workspace.Settings = previous; throw; }
            Appearance.Apply(workspace.Settings);
            StatusText.Text = "Setările au fost salvate.";
        }
        catch (Exception ex) { Fail(ex); }
    }

    void OpenHistory(object sender, RoutedEventArgs e)
    {
        if (Busy) return;
        try
        {
            Commit();
            workspace.Save();
            new HistoryWindow(workspace) { Owner = this }.ShowDialog();
        }
        catch (Exception ex) { Fail(ex); }
        finally { Refresh(workspace.Documents.Contains(current!) ? current : workspace.Documents.FirstOrDefault()); }
    }

    void Do(Action<Document> action)
    {
        if (current is not { } doc || Busy) return;
        try { action(doc); } catch (Exception ex) { Fail(ex); }
    }
}
