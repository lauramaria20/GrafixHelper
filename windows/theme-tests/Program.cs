using System.Reflection;
using System.IO;
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using GrafixHelper;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        var application = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        application.InitializeComponent();
        var apply = typeof(App).Assembly.GetType("GrafixHelper.Appearance", throwOnError: true)!
            .GetMethod("Apply", BindingFlags.Public | BindingFlags.Static)!;

        var choices = new ComboBox { ItemsSource = new[] { "Gestix", "Contix" }, SelectedIndex = 0 };
        var editable = new ComboBox { IsEditable = true, Text = "C:\\Grafix", IsTextSearchEnabled = false };
        var date = new DatePicker { SelectedDate = new DateTime(2025, 2, 3) };
        var list = new ListBox { ItemsSource = new[] { "Document", "Sesiune" }, SelectedIndex = 0 };
        var panel = new StackPanel();
        panel.Children.Add(choices);
        panel.Children.Add(editable);
        panel.Children.Add(date);
        panel.Children.Add(list);

        var window = new Window
        {
            Content = panel,
            Width = 400,
            Height = 300,
            Left = -10000,
            Top = -10000,
            ShowInTaskbar = false,
            ShowActivated = false,
        };
        window.SetResourceReference(Window.BackgroundProperty, "Canvas");
        window.SetResourceReference(Window.ForegroundProperty, "Ink");
        window.Show();

        try
        {
            foreach (string theme in new[] { "Deschisă", "Întunecată", "Deschisă" })
            {
                apply.Invoke(null, new object[] { new Preferences { Theme = theme } });
                Layout(window);
                VerifyControls(choices, editable, date, list, theme);
                Console.WriteLine($"Passed theme contrast and control checks: {theme}");
            }
        }
        finally
        {
            window.Close();
        }
        VerifyRouteAccessibility();
        VerifySettings(apply);
        VerifyHistory(apply);
        InteractionChecks.Run(preferences => apply.Invoke(null, new object[] { preferences }));
    }

    private static void VerifySettings(MethodInfo apply)
    {
        var type = typeof(App).Assembly.GetType("GrafixHelper.SettingsWindow", throwOnError: true)!;
        var window = (Window)Activator.CreateInstance(type, new Preferences())!;
        window.Left = -10000;
        window.Top = -10000;
        window.ShowActivated = false;
        window.ShowInTaskbar = false;
        window.Show();
        try
        {
            foreach (string theme in new[] { "Deschisă", "Întunecată" })
            {
                apply.Invoke(null, new object[] { new Preferences { Theme = theme } });
                Layout(window);
                var model = Descendant<TextBox>(window, field => field.IsVisible);
                var key = Descendant<PasswordBox>(window, _ => true);
                var remove = Descendant<CheckBox>(window, _ => true);
                var aiCard = Descendant<Border>(window, item => item.Child is StackPanel items &&
                    items.Children.OfType<TextBlock>().Any(text => text.Text == "Citire cu AI"));
                Contrast(model.Foreground, model.Background, $"{theme}: settings model");
                Contrast(key.Foreground, key.Background, $"{theme}: settings OpenAI key");
                Contrast(remove.Foreground, aiCard.Background, $"{theme}: settings checkbox label");
                Equal("Model OpenAI", new TextBoxAutomationPeer(model).GetName(), "settings model label");
                Equal("Cheie OpenAI", new PasswordBoxAutomationPeer(key).GetName(), "settings key label");
                Equal(true, key.IsVisible, "settings fields visible without a tab change");
            }
            Console.WriteLine("Passed settings contrast and accessibility in both themes.");
        }
        finally { window.Close(); }
    }

    private static void VerifyHistory(MethodInfo apply)
    {
        using var scratch = new TempWorkspace();
        var workspace = new Workspace(scratch.Folder);
        workspace.Settings = workspace.Settings with { Theme = "Întunecată" };
        workspace.Save();
        var historyType = typeof(App).Assembly.GetType("GrafixHelper.HistoryWindow", throwOnError: true)!;
        var window = (Window)Activator.CreateInstance(historyType, workspace)!;
        window.Left = -10000;
        window.Top = -10000;
        window.ShowInTaskbar = false;
        window.ShowActivated = false;
        window.Show();
        try
        {
            foreach (string theme in new[] { "Deschisă", "Întunecată" })
            {
                apply.Invoke(null, new object[] { new Preferences { Theme = theme } });
                Layout(window);
                var sessions = Descendant<ListBox>(window, _ => true);
                var session = new ListBoxAutomationPeer(sessions).GetChildren().Single();
                Equal("Toată activitatea", session.GetName(), "history session name");

                var header = Descendant<DataGridColumnHeader>(window, item => item.Content is "Data și ora");
                var surface = (Border)header.Template.FindName("HeaderBackground", header);
                Contrast(header.Foreground, surface.Background, $"{theme}: history column header");
                if (header.Template.FindName("PART_RightHeaderGripper", header) is not Thumb)
                    throw new InvalidOperationException("History column resize handle is missing.");
                var arrow = (FrameworkElement)header.Template.FindName("SortArrow", header);
                header.Column.SortDirection = ListSortDirection.Ascending;
                Equal(Visibility.Visible, arrow.Visibility, "history sort indicator");
                header.Column.SortDirection = null;
                Equal(Visibility.Collapsed, arrow.Visibility, "history unsorted indicator");
            }
            Console.WriteLine("Passed history headers and accessible session labels in both themes.");
        }
        finally
        {
            window.Close();
        }
    }

    private static void VerifyRouteAccessibility()
    {
        using var scratch = new TempWorkspace();
        var window = new MainWindow(new Workspace(scratch.Folder))
        {
            Left = -10000,
            Top = -10000,
            ShowInTaskbar = false,
            ShowActivated = false,
        };
        window.Show();
        try
        {
            var applications = (ListBox)window.FindName("DestinationApps");
            var routes = (ListBox)window.FindName("DestinationRoutes");
            foreach (string product in Routes.Applications)
            {
                applications.SelectedItem = product;
                Layout(window);
                var names = new ListBoxAutomationPeer(routes).GetChildren()?.Select(peer => peer.GetName()).ToArray() ?? [];
                var expected = Routes.ImportFor(product).Select(route => route.Label);
                if (!names.SequenceEqual(expected))
                    throw new InvalidOperationException($"{product} exposes incorrect route names: {string.Join(" | ", names)}");
            }
            Console.WriteLine("Passed route accessibility names for all four applications.");
        }
        finally
        {
            window.Close();
        }
    }

    private sealed class TempWorkspace : IDisposable
    {
        private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("grafix-a11y-");
        public string Folder => directory.FullName;
        public void Dispose() => directory.Delete(recursive: true);
    }

    private static void VerifyControls(ComboBox choices, ComboBox editable, DatePicker date, ListBox list, string theme)
    {
        var choiceChrome = Descendant<Border>(choices, border => border.Name == "Chrome");
        Contrast(choices.Foreground, choiceChrome.Background, $"{theme}: selected combo box value");

        var editor = (TextBox)editable.Template.FindName("PART_EditableTextBox", editable);
        Contrast(editor.Foreground, editor.Background, $"{theme}: editable combo box");
        Equal("C:\\Grafix", editor.Text, "editable combo box text");

        var dateBox = (DatePickerTextBox)date.Template.FindName("PART_TextBox", date);
        Contrast(dateBox.Foreground, dateBox.Background, $"{theme}: date text");

        var listBackground = Descendant<Border>(list, border => border.Name == "Bd");
        var selected = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(0);
        var unselected = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(1);
        var selectedBackground = Descendant<Border>(selected, border => border.Name == "Item");
        Contrast(unselected.Foreground, listBackground.Background, $"{theme}: unselected list item");
        Contrast(selected.Foreground, selectedBackground.Background, $"{theme}: selected list item");

        var expand = (IExpandCollapseProvider)new ComboBoxAutomationPeer(choices).GetPattern(PatternInterface.ExpandCollapse);
        expand.Expand();
        var choicesPopup = (Popup)choices.Template.FindName("PART_Popup", choices);
        Layout((FrameworkElement)choicesPopup.Child);
        Equal(true, choicesPopup.IsOpen, "combo box expands");
        var availableChoice = (ComboBoxItem)choices.ItemContainerGenerator.ContainerFromIndex(1);
        Contrast(availableChoice.Foreground, ((Border)choicesPopup.Child).Background, $"{theme}: combo box dropdown choice");
        availableChoice.IsSelected = true;
        Equal("Contix", choices.SelectedItem, "combo box item selection");
        expand.Collapse();
        Equal(false, choicesPopup.IsOpen, "combo box collapses");
        choices.SelectedIndex = 0;

        date.IsDropDownOpen = true;
        var calendarPopup = (Popup)date.Template.FindName("PART_Popup", date);
        var calendar = (Calendar)calendarPopup.Child;
        Layout(calendar);
        Equal(true, calendarPopup.IsOpen, "calendar opens");
        Contrast(calendar.Foreground, calendar.Background, $"{theme}: calendar text");
        date.IsDropDownOpen = false;
        Equal(false, calendarPopup.IsOpen, "calendar closes");
    }

    private static void Layout(FrameworkElement element)
    {
        element.Dispatcher.Invoke(element.UpdateLayout, DispatcherPriority.ApplicationIdle);
    }

    private static T Descendant<T>(DependencyObject root, Predicate<T> matches) where T : DependencyObject
    {
        return Find(root) ?? throw new InvalidOperationException($"Visual {typeof(T).Name} not found.");

        T? Find(DependencyObject node)
        {
            if (node is T candidate && matches(candidate)) return candidate;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            {
                if (Find(VisualTreeHelper.GetChild(node, i)) is { } child) return child;
            }
            return null;
        }
    }

    private static void Contrast(Brush foreground, Brush background, string label)
    {
        if (foreground is not SolidColorBrush ink || background is not SolidColorBrush surface)
            throw new InvalidOperationException($"{label} did not resolve to solid palette colors.");
        double first = Luminance(ink.Color);
        double second = Luminance(surface.Color);
        double ratio = (Math.Max(first, second) + 0.05) / (Math.Min(first, second) + 0.05);
        if (ratio < 4.5)
            throw new InvalidOperationException($"{label} contrast is {ratio:F2}:1.");
    }

    private static double Luminance(Color color)
    {
        static double Linear(byte channel)
        {
            double srgb = channel / 255.0;
            return srgb <= 0.04045 ? srgb / 12.92 : Math.Pow((srgb + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
    }

    private static void Equal(object expected, object actual, string label)
    {
        if (!expected.Equals(actual))
            throw new InvalidOperationException($"{label} expected {expected}, got {actual}.");
    }
}
