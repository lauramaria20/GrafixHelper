using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows;

namespace GrafixHelper;

public partial class App : Application
{
    private Mutex? session;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ro-RO");
        var folder = e.Args is ["--workspace", var selected] && Path.IsPathFullyQualified(selected)
            ? Path.GetFullPath(selected)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GrafixHelper");
        var profile = InvoiceReader.Hash(System.Text.Encoding.UTF8.GetBytes(folder.ToUpperInvariant().TrimEnd(Path.DirectorySeparatorChar)));
        session = new Mutex(true, $"Local\\GrafixHelper-{System.Security.Principal.WindowsIdentity.GetCurrent().User}-{profile}", out var created);
        if (!created)
        {
            MessageBox.Show("Asistentul Grafix este deja deschis.", "Asistent Grafix");
            Shutdown();
            return;
        }
        try
        {
            MainWindow = new MainWindow(new Workspace(folder));
            MainWindow.Show();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Dosarul local nu a putut fi deschis.\n{ex.Message}", "Asistent Grafix", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        session?.Dispose();
        base.OnExit(e);
    }
}
