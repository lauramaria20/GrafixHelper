using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GrafixHelper;

internal static class InteractionChecks
{
    public static void Run(Action<Preferences> applyTheme)
    {
        var scratch = Directory.CreateTempSubdirectory("grafix-wpf-interaction-");
        var previousContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        try
        {
            CheckIntakeAndEditor(scratch.FullName, applyTheme);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previousContext);
            scratch.Delete(recursive: true);
        }
    }

    private static void CheckIntakeAndEditor(string folder, Action<Preferences> applyTheme)
    {
        var company = new CompanyDatabase("Gestix", Path.Combine(folder, "Firma-demo.mdb"), "Firmă demonstrativă", "980000016", null);
        var fixture = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Factura-demo.xml"));
        var firstFile = Path.Combine(folder, "Factura-a.xml");
        var secondFile = Path.Combine(folder, "Factura-b.xml");
        File.WriteAllText(firstFile, fixture);
        File.WriteAllText(secondFile, fixture.Replace("LAB-FACT-001", "LAB-FACT-002", StringComparison.Ordinal));
        var workspace = new Workspace(Path.Combine(folder, "Workspace"));
        workspace.Settings = workspace.Settings with { Databases = [company] };

        int verifications = 0;
        CompanyDatabase Verify(CompanyDatabase candidate)
        {
            Require(candidate == company, "The window attempted to verify an unexpected database.");
            Interlocked.Increment(ref verifications);
            return candidate;
        }

        // The workflow and routed events are real; only the external DAO lookup is replaced.
        var window = (MainWindow)Activator.CreateInstance(typeof(MainWindow),
            BindingFlags.Instance | BindingFlags.NonPublic, binder: null, [workspace, (Func<CompanyDatabase, CompanyDatabase>)Verify],
            culture: null)!;
        window.Left = -10000;
        window.Top = -10000;
        window.ShowInTaskbar = false;
        window.ShowActivated = false;
        window.Show();
        try
        {
            var routes = Named<ListBox>(window, "DestinationRoutes");
            var continueButton = Named<Button>(window, "ContinueButton");
            var companyButton = Named<Button>(window, "CompanyButton");
            var queue = Named<ListBox>(window, "Queue");
            var grid = Named<DataGrid>(window, "Lines");
            var add = Named<Button>(window, "AddButton");
            var destinationHelp = Named<Expander>(window, "DestinationHelp");
            var destinationPath = Named<TextBlock>(window, "DestinationPath");

            var files = new DataObject(DataFormats.FileDrop, new[] { firstFile, secondFile });
            Require(window.AllowDrop && RaiseDrop(window, files), "File drop did not reach the intake handler.");
            Require(!RaiseDrop(window, new DataObject(DataFormats.UnicodeText, "Clipboard test")),
                "The intake handler consumed a non-file drop.");
            Require(!continueButton.IsEnabled && workspace.Documents.Count == 0 && workspace.Sessions.Count == 0 &&
                verifications == 0, "A drop reached an unconfirmed database.");
            Console.WriteLine("Passed file-drop gating before company confirmation.");

            // Select the supplier-invoice route using the same accessibility pattern a screen reader invokes.
            var supplierRoute = new ListBoxAutomationPeer(routes).GetChildren()
                .Single(peer => peer.GetName() == Routes.Find(Routes.Purchase).Label);
            ((ISelectionItemProvider)supplierRoute.GetPattern(PatternInterface.SelectionItem)).Select();
            Require((routes.SelectedItem as EntryRoute)?.Name == Routes.Purchase, "Accessible selection did not choose the invoice route.");
            Require(!destinationHelp.IsExpanded && !destinationPath.IsVisible, "Technical instructions start expanded.");
            ((IExpandCollapseProvider)new ExpanderAutomationPeer(destinationHelp).GetPattern(PatternInterface.ExpandCollapse)).Expand();
            FlushLayout(window);
            Require(destinationHelp.IsExpanded && destinationPath.IsVisible && destinationPath.Text == Routes.EInvoiceImport,
                "Expanding the help did not show the selected route's Grafix screen.");

            WithDialog(window, companyButton, dialog =>
            {
                var choices = Visuals<ListBox>(dialog).Single();
                choices.SelectedItem = company;
                Click(Visuals<Button>(dialog).Single(button => Equals(button.Content, "Folosește această bază")));
            });
            WaitUntil(window, () => continueButton.IsEnabled, "Company confirmation did not enable intake.");
            Click(continueButton);
            Require(add.IsEnabled && Named<FrameworkElement>(window, "Empty").IsVisible,
                "The empty document view or its add action was unavailable after confirmation.");
            Require(Named<TextBlock>(window, "ConfirmedDestination").Text.Contains(company.Display, StringComparison.Ordinal),
                "The document view did not identify the company for new files.");
            Require(RaiseDrop(window, files), "The confirmed workspace did not handle the file drop.");
            WaitUntil(window, () => add.IsEnabled && workspace.Documents.Count == 2, "The routed drop did not finish importing both invoices.");
            Require(verifications == 2 && workspace.Sessions.Count == 1 &&
                workspace.Documents.All(document => document.Route == Routes.Purchase && document.TargetDatabase == company),
                "The dropped invoices were not saved against the confirmed company and route.");
            Console.WriteLine("Passed company confirmation and routed intake for two synthetic invoices.");

            var first = workspace.Documents.Single(document => document.Invoice.Number == "LAB-FACT-001");
            var second = workspace.Documents.Single(document => document.Invoice.Number == "LAB-FACT-002");
            Require(ReferenceEquals(queue.SelectedItem, first), "The first dropped document was not selected.");
            CheckGridEditing(window, queue, grid, first, second, workspace);
            Console.WriteLine("Passed keyboard document selection and table editing.");
            CheckLayout(window, grid, add, applyTheme);
            Console.WriteLine("Passed light and dark layout rendering at 96, 120 and 144 DPI.");
            CheckConfirmation(window, second, workspace);
            Console.WriteLine("Passed canceling and saving the operator confirmation.");
            CheckHandoffMessages(window, queue, first, second, workspace);
            Console.WriteLine("Passed handoff messages for prepared, unprepared and confirmed documents.");
        }
        finally
        {
            window.Close();
        }
    }

    private static void CheckGridEditing(MainWindow window, ListBox queue, DataGrid grid, Document first, Document second, Workspace workspace)
    {
        // WPF's TextSearch uses the same routed text input sent by the keyboard.
        var textSearch = new TextComposition(InputManager.Current, queue, "Factura-b");
        queue.RaiseEvent(new TextCompositionEventArgs(Keyboard.PrimaryDevice, textSearch)
        {
            RoutedEvent = TextCompositionManager.TextInputEvent,
        });
        Require(ReferenceEquals(queue.SelectedItem, second), "Keyboard text search did not select the second invoice.");

        var row = second.Invoice.Lines.Single();
        grid.ScrollIntoView(row, grid.Columns[0]);
        grid.UpdateLayout();
        grid.SelectedItem = row;
        grid.CurrentCell = new DataGridCellInfo(row, grid.Columns[0]);
        Require(grid.BeginEdit(), "The selected grid cell did not enter edit mode.");
        var editor = grid.Columns[0].GetCellContent(row) as TextBox
            ?? throw new InvalidOperationException("The selected cell did not create its text editor.");
        const string editedName = "Articol de test editat";
        editor.Text = editedName;
        Require(grid.CommitEdit(DataGridEditingUnit.Cell, true) && grid.CommitEdit(DataGridEditingUnit.Row, true),
            "The grid did not commit the edit.");
        queue.SelectedItem = first;
        Require(grid.Items.Count == 1 && ReferenceEquals(grid.Items[0], first.Invoice.Lines.Single()),
            "Changing queue selection did not switch the invoice table.");
        queue.SelectedItem = second;
        Require(grid.Items.Count == 1 && ReferenceEquals(grid.Items[0], row) &&
            new Workspace(workspace.Folder).Documents.Single(item => item.Id == second.Id).Invoice.Lines.Single().Name == editedName,
            "The selected invoice's edit was not saved when switching documents.");
        row.Name = first.Invoice.Lines.Single().Name;
        workspace.Save();
    }

    private static void CheckLayout(MainWindow window, DataGrid grid, Button add, Action<Preferences> applyTheme)
    {
        var root = (FrameworkElement)window.Content;
        foreach (var theme in new[] { "Deschisă", "Întunecată" })
        {
            applyTheme(new Preferences { Theme = theme });
            foreach (double scale in new[] { 1, 1.25, 1.5 })
            {
                // Render a 1440x900 physical-pixel viewport at each DPI without changing Windows settings.
                window.Width = 1440 / scale;
                window.Height = 900 / scale;
                var original = Named<Button>(window, "OpenOriginalButton");
                original.BringIntoView();
                FlushLayout(window);
                var viewport = new Rect(root.RenderSize);
                foreach (var control in new FrameworkElement[] { add, Named<FrameworkElement>(window, "Queue"),
                    original, Named<Button>(window, "PrepareButton") })
                {
                    var bounds = control.TransformToAncestor(root).TransformBounds(new Rect(control.RenderSize));
                    Require(control.IsVisible && bounds.Width > 0 && bounds.Height > 0 &&
                        new Rect(-1, -1, viewport.Width + 2, viewport.Height + 2).Contains(bounds),
                        $"{theme} at {scale:P0} clips a primary control.");
                }
                grid.BringIntoView();
                FlushLayout(window);
                var image = new RenderTargetBitmap((int)Math.Ceiling(viewport.Width * scale),
                    (int)Math.Ceiling(viewport.Height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
                image.Render(root);
                Require(Visuals<DataGridColumnHeader>(grid).Any(header => Equals(header.Content, "Descriere")),
                    $"{theme} at {scale:P0} did not render the invoice headers.");
            }
        }
    }

    private static void CheckConfirmation(MainWindow window, Document selected, Workspace workspace)
    {
        // Prepare the fixture locally without opening its export folder in the Explorer.
        workspace.Prepare(selected, requireNativeImport: true);
        var button = Visuals<Button>(window).Single(item => Equals(item.Content, "Confirmă înregistrarea"));
        WithDialog(window, button, dialog =>
        {
            var cancel = Visuals<Button>(dialog).Single(item => item.IsCancel);
            ((IInvokeProvider)new ButtonAutomationPeer(cancel).GetPattern(PatternInterface.Invoke)).Invoke();
        });
        Require(!selected.Confirmed, "Canceling the confirmation changed the invoice.");
        WithDialog(window, button, dialog =>
        {
            Visuals<TextBox>(dialog).First().Text = "GESTIX-QA-001";
            Click(Visuals<Button>(dialog).Single(item => item.IsDefault));
        });
        Require(selected.Confirmed && !Named<FrameworkElement>(window, "Editor").IsEnabled &&
            new Workspace(workspace.Folder).Documents.Single(item => item.Id == selected.Id).GestixReference == "GESTIX-QA-001",
            "The confirmed reference or the editor's locked state was not saved.");
    }

    private static void CheckHandoffMessages(MainWindow window, ListBox queue, Document first, Document second, Workspace workspace)
    {
        var status = Named<TextBlock>(window, "StatusText");
        queue.SelectedItem = first;
        Require(status.Text.Contains("originalul", StringComparison.Ordinal), "The unprepared invoice did not show review guidance.");
        workspace.Prepare(first, requireNativeImport: true);
        queue.SelectedItem = second;
        Require(status.Text.Contains("Confirmat în Gestix", StringComparison.Ordinal), "The confirmed invoice did not show its own status.");
        queue.SelectedItem = first;
        Require(status.Text.Contains("XML-ul este pregătit", StringComparison.Ordinal) &&
            status.Text.Contains("Gestix", StringComparison.Ordinal), "The prepared invoice did not show the correct handoff guidance.");
    }

    private static bool RaiseDrop(UIElement target, IDataObject data)
    {
        // WPF constructs this event internally on drag/drop; use the real constructor for a deterministic file-drop payload.
        var constructor = typeof(DragEventArgs).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null, [typeof(IDataObject), typeof(DragDropKeyStates), typeof(DragDropEffects), typeof(DependencyObject), typeof(Point)],
            modifiers: null) ?? throw new InvalidOperationException("The WPF drag event constructor is unavailable.");
        var args = (DragEventArgs)constructor.Invoke([data, DragDropKeyStates.None, DragDropEffects.Copy, target, new Point()]);
        args.RoutedEvent = DragDrop.DropEvent;
        target.RaiseEvent(args);
        return args.Handled;
    }

    private static void WithDialog(Window owner, Button button, Action<Window> action)
    {
        Exception? error = null;
        bool seen = false;
        var deadline = Stopwatch.StartNew();
        var timer = new DispatcherTimer(DispatcherPriority.ApplicationIdle, owner.Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(20)
        };
        timer.Tick += (_, _) =>
        {
            var dialog = Application.Current.Windows.OfType<Window>().SingleOrDefault(window => window.Owner == owner);
            if (dialog != null && !seen)
            {
                seen = true;
                try { action(dialog); }
                catch (Exception exception)
                {
                    error = exception;
                    dialog.Close();
                }
            }
            else if (deadline.Elapsed >= TimeSpan.FromSeconds(5))
            {
                error = new TimeoutException("The expected modal dialog did not complete.");
                dialog?.Close();
                timer.Stop();
            }
        };
        timer.Start();
        try { Click(button); }
        finally { timer.Stop(); }
        if (error != null) throw new InvalidOperationException("The dialog interaction failed.", error);
        Require(seen, "The expected modal dialog was not shown.");
    }

    private static void Click(Button button)
    {
        Require(button.IsEnabled, $"Cannot click disabled control {button.Content}.");
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    }

    private static T Named<T>(Window window, string name) where T : FrameworkElement => (T)window.FindName(name);

    private static IEnumerable<T> Visuals<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is T match) yield return match;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var child in Visuals<T>(VisualTreeHelper.GetChild(root, i)))
                yield return child;
    }

    private static void WaitUntil(Window window, Func<bool> ready, string message)
    {
        var elapsed = Stopwatch.StartNew();
        while (!ready() && elapsed.Elapsed < TimeSpan.FromSeconds(10))
        {
            FlushLayout(window);
            Thread.Sleep(10);
        }
        Require(ready(), message);
    }

    private static void FlushLayout(Window window) =>
        window.Dispatcher.Invoke(window.UpdateLayout, DispatcherPriority.ApplicationIdle);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
