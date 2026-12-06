using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace GrafixHelper;

abstract class HelperDialog : Window
{
    protected readonly StackPanel Fields = new() { Margin = new Thickness(20) };

    protected HelperDialog(string title, double width)
    {
        Title = title;
        Icon = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/GrafixHelper;component/Assets/AsistentGrafix.ico"));
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 14;
        SetResourceReference(BackgroundProperty, "Canvas");
        SetResourceReference(ForegroundProperty, "Ink");
        Width = width;
        MaxHeight = 720;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Content = new ScrollViewer { Content = Fields, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    protected void Hint(string text)
    {
        Fields.Children.Add(new TextBlock
        {
            Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12)
        });
    }

    protected void Label(string name, Control control)
    {
        Fields.Children.Add(new Label { Content = name, Target = control, Padding = new Thickness(0, 5, 0, 0) });
    }

    protected TextBox Text(string label, string value)
    {
        var field = new TextBox { Text = value, Margin = new Thickness(0, 4, 0, 9) };
        Label(label, field);
        Fields.Children.Add(field);
        return field;
    }

    protected void Buttons(string label, Action accept)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        row.Children.Add(new Button { Content = "Anulează", IsCancel = true, Margin = new Thickness(0, 0, 8, 0) });
        var primary = new Button { Content = label, IsDefault = true, Style = (Style)FindResource("PrimaryButton") };
        primary.Click += (_, _) =>
        {
            try { accept(); DialogResult = true; }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning); }
        };
        row.Children.Add(primary);
        Fields.Children.Add(row);
    }
}

sealed class SettingsWindow : HelperDialog
{
    public Preferences Saved { get; private set; }
    public string? CredentialAction { get; private set; }

    public SettingsWindow(Preferences settings) : base("Setări", 610)
    {
        Saved = settings;
        Fields.Children.Add(new TextBlock
        {
            Text = "Setări", FontSize = 26, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 16)
        });
        var appearance = AddSettingsSection("Aspect");
        var appearanceOptions = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
        appearance.Children.Add(appearanceOptions);
        var themePanel = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
        var accentPanel = new StackPanel();
        appearanceOptions.Children.Add(themePanel);
        appearanceOptions.Children.Add(accentPanel);
        var theme = AddChoice(themePanel, "Temă", Appearance.Themes, settings.Theme);
        var accent = AddChoice(accentPanel, "Culoare de accent", Appearance.Accents, settings.Accent);
        var ai = AddSettingsSection("Citire cu AI");
        var model = new TextBox { Text = settings.Model, Margin = new Thickness(0, 4, 0, 12) };
        var modelLabel = new Label { Content = "Model OpenAI", Target = model };
        AutomationProperties.SetLabeledBy(model, modelLabel);
        AutomationProperties.SetName(model, "Model OpenAI");
        ai.Children.Add(modelLabel);
        ai.Children.Add(model);
        var token = new PasswordBox { Margin = new Thickness(0, 4, 0, 6) };
        var tokenLabel = new Label { Content = "Cheie OpenAI", Target = token };
        AutomationProperties.SetLabeledBy(token, tokenLabel);
        AutomationProperties.SetName(token, "Cheie OpenAI");
        ai.Children.Add(tokenLabel);
        ai.Children.Add(token);
        var keyHint = new TextBlock { TextWrapping = TextWrapping.Wrap,
            Text = "Lasă câmpul gol dacă vrei să păstrezi cheia salvată." };
        keyHint.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        ai.Children.Add(keyHint);
        var remove = new CheckBox { Content = "Șterge cheia salvată", Margin = new Thickness(0, 10, 0, 0) };
        ai.Children.Add(remove);
        Buttons("Salvează", () =>
        {
            if (remove.IsChecked == true && token.Password.Length > 0)
                throw new InvalidDataException("Alegeți fie ștergerea tokenului, fie înlocuirea lui.");
            if (remove.IsChecked == true)
            {
                Credentials.Delete();
                CredentialAction = "Token OpenAI eliminat";
            }
            if (token.Password.Length > 0)
            {
                Credentials.Write(token.Password.Trim());
                CredentialAction = "Token OpenAI actualizat";
            }
            Saved = settings with
            {
                Theme = (string)theme.SelectedItem, Accent = (string)accent.SelectedItem,
                Model = string.IsNullOrWhiteSpace(model.Text) ? OpenAiReader.DefaultModel : model.Text.Trim()
            };
            token.Clear();
        });
    }

    StackPanel AddSettingsSection(string title)
    {
        var content = new StackPanel();
        var heading = new TextBlock { Text = title };
        heading.SetResourceReference(StyleProperty, "Section");
        content.Children.Add(heading);
        var card = new Border
        {
            Child = content, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1),
            Padding = new Thickness(16), Margin = new Thickness(0, 0, 0, 10)
        };
        card.SetResourceReference(Border.BackgroundProperty, "Surface");
        card.SetResourceReference(Border.BorderBrushProperty, "Outline");
        Fields.Children.Add(card);
        return content;
    }

    static ComboBox AddChoice(Panel panel, string label, string[] options, string value)
    {
        var choice = new ComboBox { ItemsSource = options, SelectedItem = options.Contains(value) ? value : options[0] };
        var caption = new Label { Content = label, Target = choice };
        AutomationProperties.SetLabeledBy(choice, caption);
        panel.Children.Add(caption);
        panel.Children.Add(choice);
        return choice;
    }
}

sealed class GrafixConnectionsWindow : HelperDialog
{
    private readonly Dictionary<string, ComboBox> paths = new();
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    public Preferences Saved { get; private set; }

    public GrafixConnectionsWindow(Preferences settings) : base("Conectează Grafix", 650)
    {
        Saved = settings;
        Hint("Alegeți executabilul, scurtătura sau fișierul de pornire Access pentru fiecare aplicație.");
        foreach (var product in Routes.Applications)
        {
            var field = new ComboBox
            {
                Text = settings.GrafixPath(product), IsEditable = true, IsTextSearchEnabled = false,
                Margin = new Thickness(0, 4, 0, 9)
            };
            paths.Add(product, field);
            Label(product, field);
            var row = new DockPanel();
            var browse = new Button { Content = "Alege…", Margin = new Thickness(8, 4, 0, 9) };
            DockPanel.SetDock(browse, Dock.Right);
            browse.Click += (_, _) =>
            {
                var picker = new OpenFileDialog
                {
                    Filter = "Lansatoare Grafix|*.exe;*.lnk;*.mde;*.accde",
                    Title = $"Alegeți lansatorul {product}", DereferenceLinks = false,
                    InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
                };
                if (picker.ShowDialog(this) == true) field.Text = picker.FileName;
            };
            row.Children.Add(browse);
            row.Children.Add(field);
            Fields.Children.Add(row);
        }
        Fields.Children.Add(status);
        Loaded += FindShortcuts;
        Buttons("Salvează conexiunile", () =>
        {
            var chosen = paths.ToDictionary(entry => entry.Key, entry => entry.Value.Text.Trim());
            foreach (var (product, path) in chosen)
            {
                if (path.Length != 0 && path != settings.GrafixPath(product) && !GrafixShortcuts.IsAvailable(path))
                    throw new InvalidDataException($"Alegeți un lansator Grafix existent pentru {product}.");
            }
            Saved = settings with
            {
                Gestix = chosen["Gestix"], Contix = chosen["Contix"], Imobix = chosen["Imobix"], Salix = chosen["Salix"]
            };
        });
    }

    private async void FindShortcuts(object sender, RoutedEventArgs e)
    {
        Loaded -= FindShortcuts;
        status.Text = "Caut scurtături pe desktop și în meniul Start…";
        try
        {
            var found = await Task.Run(() => GrafixShortcuts.Find());
            if (!IsVisible) return;
            foreach (var (product, field) in paths)
            {
                var current = field.Text;
                var candidates = found[product];
                field.ItemsSource = candidates;
                field.Text = string.IsNullOrWhiteSpace(current) && !field.IsKeyboardFocusWithin && candidates.Length == 1
                    ? candidates[0] : current;
            }
            var count = found.Values.Sum(items => items.Length);
            status.Text = count == 0
                ? "Folosiți «Alege…» pentru a selecta scurtătura din alt folder."
                : "Verificați scurtăturile găsite și salvați conexiunile.";
        }
        catch (Exception)
        {
            status.Text = "Căutarea nu s-a încheiat. Folosiți «Alege…» pentru a selecta scurtăturile.";
        }
    }
}

sealed class CompanyDatabaseWindow : HelperDialog
{
    private readonly ListBox choices = new() { MinHeight = 100, MaxHeight = 280, DisplayMemberPath = nameof(CompanyDatabase.ChoiceLabel) };
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly List<CompanyDatabase> companies = [];
    public CompanyDatabase? Selected { get; private set; }

    public CompanyDatabaseWindow(string app, string shortcut, IEnumerable<CompanyDatabase> saved,
        Task<(CompanyDatabase[] Companies, int Unverified)> discovery) : base($"Firma și baza de date · {app}", 710)
    {
        Hint("Alegeți firma și verificați calea. Dacă aceeași firmă apare în mai multe fișiere, selectați baza în care lucrați în Grafix.");
        Fields.Children.Add(choices);
        var actions = new WrapPanel { Margin = new Thickness(0, 9, 0, 0) };
        var browse = new Button { Content = "Alege fișier .mdb…", Margin = new Thickness(0, 0, 8, 0) };
        var reload = new Button { Content = "Caută din nou", Margin = new Thickness(0, 0, 8, 0) };
        var workgroupButton = new Button { Content = "Grup de lucru .mdw…" };
        actions.Children.Add(browse);
        actions.Children.Add(reload);
        actions.Children.Add(workgroupButton);
        Fields.Children.Add(actions);
        Fields.Children.Add(status);
        foreach (var previous in saved) AddCompany(previous);
        RefreshChoices();

        string? chosenWorkgroup = null;
        workgroupButton.Click += (_, _) =>
        {
            var picker = new OpenFileDialog { Filter = "Grup de lucru Access|*.mdw", Title = "Alegeți grupul de lucru folosit de Grafix" };
            if (picker.ShowDialog(this) == true)
            {
                chosenWorkgroup = picker.FileName;
                status.Text = "Grup de lucru ales. Selectați acum fișierul firmei.";
            }
        };
        browse.Click += async (_, _) =>
        {
            var picker = new OpenFileDialog { Filter = "Bază de date Grafix|*.mdb", Title = $"Alegeți baza firmei din {app}" };
            if (picker.ShowDialog(this) != true) return;
            browse.IsEnabled = false;
            status.Text = "Se verifică firma din baza de date…";
            try
            {
                var chosen = await Task.Run(() => CompanyDatabases.Read(app, picker.FileName,
                    chosenWorkgroup ?? CompanyDatabases.DefaultWorkgroup(app, shortcut)));
                if (!IsVisible) return;
                AddCompany(chosen);
                RefreshChoices(chosen);
                status.Text = "Verificați firma și calea, apoi confirmați.";
            }
            catch (Exception ex) { status.Text = ex.Message; }
            finally { browse.IsEnabled = true; }
        };

        async Task ShowDiscovered(Task<(CompanyDatabase[] Companies, int Unverified)> search)
        {
            reload.IsEnabled = false;
            status.Text = $"Se caută firmele din instalarea {app}…";
            try
            {
                var found = await search;
                if (!IsVisible) return;
                var previous = choices.SelectedItem as CompanyDatabase;
                foreach (var candidate in found.Companies) AddCompany(candidate);
                RefreshChoices(previous);
                status.Text = found.Companies.Length == 0
                    ? "Alegeți fișierul firmei. Pentru un fișier partajat folosiți calea din Grafix."
                    : $"{found.Companies.Length} baze identificate. Verificați calea bazei folosite în Grafix.";
                if (found.Unverified > 0)
                    status.Text += $" {found.Unverified} fișier(e) din folderele căutate nu au putut fi identificate pentru {app}.";
            }
            catch (Exception) { status.Text = "Căutarea nu s-a încheiat. Alegeți fișierul firmei."; }
            finally { reload.IsEnabled = true; }
        }
        RoutedEventHandler? loaded = null;
        loaded = async (_, _) =>
        {
            Loaded -= loaded;
            await ShowDiscovered(discovery);
        };
        Loaded += loaded;
        reload.Click += async (_, _) => await ShowDiscovered(Task.Run(() => CompanyDatabases.Discover(app, shortcut)));
        Buttons("Folosește această bază", () =>
        {
            Selected = choices.SelectedItem as CompanyDatabase
                ?? throw new InvalidDataException("Selectați o bază de date pentru firma dorită.");
        });
    }

    private void AddCompany(CompanyDatabase candidate)
    {
        var index = companies.FindIndex(company => company.SameFile(candidate));
        if (index < 0) companies.Add(candidate);
        else companies[index] = candidate;
    }

    private void RefreshChoices(CompanyDatabase? selected = null)
    {
        choices.ItemsSource = companies.OrderBy(company => company.Company, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(company => company.Path, StringComparer.OrdinalIgnoreCase).ToArray();
        if (selected != null) choices.SelectedItem = companies.Find(company => company.SameFile(selected));
    }
}

sealed class ConfirmationWindow : HelperDialog
{
    public string Gestix { get; private set; } = "";
    public string Contix { get; private set; } = "";
    public string Target { get; private set; } = "";

    public ConfirmationWindow(Document doc) : base("Confirmarea operatorului", 480)
    {
        Hint("Completați referința pe care o vedeți în aplicație după ce ați verificat salvarea.");
        var route = Routes.Find(doc.Route);
        if (!route.Invoice)
        {
            var target = Text($"Referință {route.App}", doc.TargetReference);
            target.IsReadOnly = doc.TargetReference.Length > 0;
            Buttons("Salvează confirmarea", () =>
            {
                Target = target.Text.Trim();
                if (Target.Length == 0) throw new InvalidDataException("Adăugați referința verificată.");
            });
            return;
        }
        var gestix = Text("Referință Gestix sau NIR", doc.GestixReference);
        var contix = Text("Referință Contix sau număr notă", doc.ContixReference);
        gestix.IsReadOnly = doc.GestixReference.Length > 0;
        contix.IsReadOnly = doc.ContixReference.Length > 0;
        Buttons("Salvează confirmarea", () =>
        {
            Gestix = gestix.Text.Trim();
            Contix = contix.Text.Trim();
            if (Gestix.Length == 0 && Contix.Length == 0) throw new InvalidDataException("Adăugați cel puțin o referință.");
        });
    }
}

sealed class BatchWindow : HelperDialog
{
    public List<Document> Documents { get; } = [];

    public BatchWindow(IEnumerable<Document> eligible) : base("Pregătește un lot", 650)
    {
        Hint("Bifați documentele verificate pentru aceeași firmă și aceeași bază de date.");
        var choices = new List<(CheckBox Box, Document Doc)>();
        foreach (var doc in eligible)
        {
            var box = new CheckBox
            {
                Content = new TextBlock
                {
                    Text = Routes.Find(doc.Route).Invoice
                        ? $"{doc.Company} · {doc.Invoice.Supplier} · {doc.Invoice.Number} · {doc.Invoice.Gross:0.00} {doc.Invoice.Currency}"
                        : $"{doc.Company} · {doc.Route} · {doc.DisplayName}",
                    TextWrapping = TextWrapping.Wrap
                },
                Margin = new Thickness(0, 4, 0, 9)
            };
            choices.Add((box, doc));
            Fields.Children.Add(box);
        }
        Buttons("Pregătește lotul", () =>
        {
            Documents.Clear();
            Documents.AddRange(choices.Where(x => x.Box.IsChecked == true).Select(x => x.Doc));
            if (Documents.Count == 0) throw new InvalidDataException("Bifați documentele verificate.");
            if (Documents.Select(d => InvoiceReader.Fiscal(d.CompanyId)).Distinct().Count() != 1)
                throw new InvalidDataException("Alegeți documente pentru o singură firmă.");
            var target = Documents[0].TargetDatabase;
            if (Documents.Any(doc => target == null ? doc.TargetDatabase != null :
                doc.TargetDatabase == null || !target.SameFile(doc.TargetDatabase)))
                throw new InvalidDataException("Alegeți documente pentru aceeași bază de date.");
        });
    }
}
