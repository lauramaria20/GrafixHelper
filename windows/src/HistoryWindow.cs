using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;

namespace GrafixHelper;

sealed class HistoryWindow : Window
{
    readonly Workspace workspace;
    readonly ListBox sessions = new() { MinWidth = 250, DisplayMemberPath = "Label" };
    readonly DataGrid entries = new()
    {
        AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false, HeadersVisibility = DataGridHeadersVisibility.Column
    };
    readonly Button revert = new() { Margin = new Thickness(0, 8, 0, 0) };
    readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };

    record SessionChoice(IntakeSession? Session, string Label);
    record Activity(string When, string Action, string Document, string Fields);

    public HistoryWindow(Workspace workspace)
    {
        this.workspace = workspace;
        Title = "Istoric și sesiuni";
        Width = 1040;
        Height = 620;
        MinWidth = 760;
        MinHeight = 440;
        FontSize = 14;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "Canvas");
        SetResourceReference(ForegroundProperty, "Ink");
        sessions.SetResourceReference(ItemsControl.ItemContainerStyleProperty, "LabeledListBoxItem");
        AutomationProperties.SetName(sessions, "Sesiuni de încărcare");
        AutomationProperties.SetName(entries, "Activitatea din sesiune");
        var layout = new Grid { Margin = new Thickness(16) };
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(290) });
        layout.ColumnDefinitions.Add(new ColumnDefinition());
        var sidebar = new DockPanel { Margin = new Thickness(0, 0, 14, 0) };
        var title = new TextBlock { Text = "Sesiuni de încărcare", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(title, Dock.Top);
        sidebar.Children.Add(title);
        var actions = new StackPanel();
        actions.Children.Add(revert);
        actions.Children.Add(status);
        DockPanel.SetDock(actions, Dock.Bottom);
        sidebar.Children.Add(actions);
        sidebar.Children.Add(sessions);
        layout.Children.Add(sidebar);
        Grid.SetColumn(entries, 1);
        layout.Children.Add(entries);
        Content = layout;

        entries.Columns.Add(new DataGridTextColumn { Header = "Data și ora", Binding = new Binding(nameof(Activity.When)) });
        entries.Columns.Add(new DataGridTextColumn { Header = "Operațiune", Binding = new Binding(nameof(Activity.Action)), Width = new DataGridLength(2, DataGridLengthUnitType.Star) });
        entries.Columns.Add(new DataGridTextColumn { Header = "Document", Binding = new Binding(nameof(Activity.Document)), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        entries.Columns.Add(new DataGridTextColumn { Header = "Câmpuri modificate", Binding = new Binding(nameof(Activity.Fields)), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        sessions.SelectionChanged += (_, _) => ShowSelection();
        revert.Click += (_, _) => Revert();
        Reload();
    }

    void Reload(Guid? selected = null)
    {
        SessionChoice[] choices = [new(null, "Toată activitatea"), .. workspace.Sessions.Reverse().Select(session =>
            new SessionChoice(session, $"{session.StartedAt.ToLocalTime():dd.MM HH:mm} · {session.App} · {session.Company}"))];
        sessions.ItemsSource = choices;
        sessions.SelectedItem = choices.FirstOrDefault(choice => choice.Session?.Id == selected) ?? choices[0];
    }

    void ShowSelection()
    {
        var session = (sessions.SelectedItem as SessionChoice)?.Session;
        entries.ItemsSource = workspace.History.Where(entry => session == null || entry.SessionId == session.Id)
            .Reverse().Select(entry => new Activity(entry.Time.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss"),
                entry.Action, entry.Document, string.Join(", ", entry.Fields ?? []))).ToArray();
        revert.Visibility = session == null ? Visibility.Collapsed : Visibility.Visible;
        revert.IsEnabled = session is { Confirmed: false, CleanupComplete: false };
        revert.Content = session?.RevertedAt == null ? "Anulează sesiunea" : "Termină curățarea locală";
        status.Text = session == null ? "Istoricul înregistrează modificările salvate în Asistent Grafix." :
            $"{session.Area}\n{session.Sources.Length} fișiere sursă" + (session.Confirmed
                ? "\nSesiunea conține înregistrări confirmate în Grafix. Verificați-le în aplicația de destinație."
                : session.CleanupComplete ? "\nSesiune anulată. Fișierele locale au fost eliminate." : "");
    }

    void Revert()
    {
        if ((sessions.SelectedItem as SessionChoice)?.Session is not { Confirmed: false } session) return;
        var message = "Anulați sesiunea și ștergeți documentele, copiile locale și pachetele pregătite ale acesteia?";
        if (session.Exports.Length > 0)
            message += "\n\nContinuați numai dacă fișierele pregătite nu au fost importate sau dacă ați anulat deja importul în Grafix.";
        if (MessageBox.Show(this, message, Title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;
        try { workspace.RevertIntake(session.Id, externalImportResolved: true); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning); }
        finally { Reload(session.Id); }
    }
}
