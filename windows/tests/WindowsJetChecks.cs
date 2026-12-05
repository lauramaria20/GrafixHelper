using System.Data.Common;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using GrafixHelper;

[SupportedOSPlatform("windows")]
internal static class WindowsJetChecks
{
    public static void Run()
    {
        if (Environment.Is64BitProcess)
            throw new InvalidOperationException("Run the Windows Jet check with the win-x86 build.");

        var scratch = Directory.CreateTempSubdirectory("grafix-windows-jet-");
        try
        {
            foreach (var (app, identity, records, details) in new[]
            {
                ("Gestix", "tblFirma", "tblIntrari", "tblIntDet"),
                ("Contix", "tblDateFirme", "tblNC", "tblJurnale"),
                ("Imobix", "tblFirma", "tblImobilizari", "tblObInv"),
                ("Salix", "tblFirma", "tblPersonal", "tblPontaj")
            })
            {
                var file = Path.Combine(scratch.FullName, app + "; test.mdb");
                CreateDatabase(file, identity, records, details);
                var hash = SHA256.HashData(File.ReadAllBytes(file));
                var company = CompanyDatabases.Read(app, file, null);
                if (company.Company != "Firma de test" || company.Cui != "980000016" ||
                    CompanyDatabases.Verify(company) != company ||
                    !SHA256.HashData(File.ReadAllBytes(file)).SequenceEqual(hash))
                    throw new InvalidOperationException($"Windows Jet failed the read-only company check for {app}.");

                Console.WriteLine($"PASS Windows Jet read and reverified {app} without changing its MDB.");
                if (app == "Gestix")
                    CheckReceipt(scratch.FullName, company);
            }

            var view = Path.Combine(scratch.FullName, "view.mdb");
            CreateDatabase(view, "tblFirma", "tblIntrari", "tblIntDet", useView: true);
            try
            {
                CompanyDatabases.Read("Gestix", view, null);
                throw new InvalidOperationException("A view was accepted as the local company table.");
            }
            catch (InvalidDataException error) when (error.Message.Contains("tabelele ei locale", StringComparison.Ordinal))
            {
                Console.WriteLine("PASS Windows Jet rejects a non-local company table before reading company data.");
            }
        }
        finally
        {
            scratch.Delete(recursive: true);
        }
    }

    private static void CheckReceipt(string folder, CompanyDatabase company)
    {
        var workspace = new Workspace(Path.Combine(folder, "receipt"));
        var xml = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Factura-demo.xml"));
        var draft = workspace.Add("Factura-demo.xml", xml, Routes.Find(Routes.Receipt), company).Single();
        draft.Warehouse = "Gestiune demonstrativă";
        draft.ReceiptDate = draft.Invoice.Date;
        var item = draft.Invoice.Lines.Single();
        item.Received = item.Quantity;
        item.Item = "Articol demonstrativ";

        var output = workspace.Prepare(draft);
        if (!File.ReadAllBytes(Path.Combine(output, "Factura-import-Gestix.xml")).SequenceEqual(xml))
            throw new InvalidOperationException("Office-free preparation changed the source invoice.");
        Console.WriteLine("PASS Windows Jet company selection and NIR export without launching Office.");
    }

    private static void CreateDatabase(string file, string identity, string records, string details, bool useView = false)
    {
        var properties = new DbConnectionStringBuilder
        {
            ["Provider"] = "Microsoft.Jet.OLEDB.4.0",
            ["Data Source"] = file,
            ["Jet OLEDB:Engine Type"] = 5
        };
        dynamic catalog = Activator.CreateInstance(Type.GetTypeFromProgID("ADOX.Catalog", throwOnError: true)!)!;
        dynamic? connection = null;
        try
        {
            connection = catalog.Create(properties.ConnectionString);
            var source = useView ? "FixtureCompany" : identity;
            connection.Execute($"CREATE TABLE [{source}] ([Denumire] TEXT(100), [CodFiscal] TEXT(30))");
            connection.Execute($"INSERT INTO [{source}] ([Denumire], [CodFiscal]) VALUES ('Firma de test', 'RO980000016')");
            connection.Execute($"CREATE TABLE [{records}] (Id LONG)");
            connection.Execute($"CREATE TABLE [{details}] (Id LONG)");
            if (useView)
                connection.Execute($"CREATE VIEW [{identity}] AS SELECT [Denumire], [CodFiscal] FROM [{source}]");
        }
        finally
        {
            if (connection != null)
            {
                connection.Close();
                Marshal.ReleaseComObject(connection);
            }
            Marshal.ReleaseComObject(catalog);
        }
    }
}
