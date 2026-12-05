using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace GrafixHelper;

public sealed record CompanyDatabase(string App, string Path, string Company, string Cui, string? Workgroup)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public string Display => $"{Company} · CUI {Cui}";

    [System.Text.Json.Serialization.JsonIgnore]
    public string ChoiceLabel => $"{Display}\n{Path}";

    public bool SameFile(CompanyDatabase other) =>
        App == other.App && Path.Equals(other.Path, StringComparison.OrdinalIgnoreCase);
}

[SupportedOSPlatform("windows")]
internal static class CompanyDatabases
{
    public static (CompanyDatabase[] Companies, int Unverified) Discover(string app, string shortcut)
    {
        var (folders, workgroup) = GrafixShortcuts.Installation(app, shortcut);
        workgroup ??= Workgroup(folders);
        var candidates = folders.SelectMany(folder => new[] { System.IO.Path.Combine(folder, app + "DB"), folder })
            .Distinct(StringComparer.OrdinalIgnoreCase).SelectMany(CompanyFiles).Distinct(StringComparer.OrdinalIgnoreCase);
        var companies = new List<CompanyDatabase>();
        var unverified = 0;
        foreach (var path in candidates)
        {
            try { companies.Add(Read(app, path, workgroup)); }
            catch (InvalidDataException) { unverified++; }
        }
        return (companies.OrderBy(company => company.Company, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(company => company.Path, StringComparer.OrdinalIgnoreCase).ToArray(), unverified);
    }

    public static string? DefaultWorkgroup(string app, string shortcut)
    {
        var installation = GrafixShortcuts.Installation(app, shortcut);
        return installation.Workgroup ?? Workgroup(installation.Folders);
    }

    private static string? Workgroup(string[] folders)
    {
        return folders.Select(folder => System.IO.Path.Combine(folder, "System.mdw")).FirstOrDefault(File.Exists);
    }

    private static IEnumerable<string> CompanyFiles(string folder)
    {
        try
        {
            if (!Directory.Exists(folder)) return [];
            return Directory.GetFiles(folder, "*.mdb").Where(path =>
            {
                var name = System.IO.Path.GetFileNameWithoutExtension(path);
                return !name.StartsWith("~", StringComparison.Ordinal) &&
                    !Routes.Applications.Any(app => name.Equals(app + "BE", StringComparison.OrdinalIgnoreCase)) &&
                    !name.Contains("backup", StringComparison.OrdinalIgnoreCase);
            }).ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
    }

    public static CompanyDatabase Read(string app, string path, string? workgroup)
    {
        if (!System.IO.Path.IsPathFullyQualified(path) ||
            !System.IO.Path.GetExtension(path).Equals(".mdb", StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
            throw new InvalidDataException("Alegeți fișierul .mdb al firmei din Grafix.");
        if (workgroup == null)
        {
            var profileWorkgroup = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Microsoft", "Access", "System.mdw");
            if (File.Exists(profileWorkgroup)) workgroup = profileWorkgroup;
        }
        if (workgroup != null && (!System.IO.Path.IsPathFullyQualified(workgroup) ||
            !System.IO.Path.GetExtension(workgroup).Equals(".mdw", StringComparison.OrdinalIgnoreCase) || !File.Exists(workgroup)))
            throw new InvalidDataException("Fișierul grupului de lucru Grafix nu este disponibil.");
        path = System.IO.Path.GetFullPath(path);
        var (identity, records, details) = app switch
        {
            "Gestix" => ("tblFirma", "tblIntrari", "tblIntDet"),
            "Contix" => ("tblDateFirme", "tblNC", "tblJurnale"),
            "Imobix" => ("tblFirma", "tblImobilizari", "tblObInv"),
            "Salix" => ("tblFirma", "tblPersonal", "tblPontaj"),
            _ => throw new ArgumentOutOfRangeException(nameof(app))
        };
        dynamic? engine = null, workspaces = null, session = null, database = null, tables = null, rows = null, fields = null;
        try
        {
            var provider = Type.GetTypeFromProgID("DAO.DBEngine.36") ??
                throw new InvalidDataException("Componenta DAO pe 32 de biți lipsește. Verificați instalarea Grafix.");
            engine = Activator.CreateInstance(provider);
            if (workgroup != null) engine!.SystemDB = workgroup;
            workspaces = engine!.Workspaces;
            session = workspaces.Item(0);
            database = session.OpenDatabase(path, false, true);
            tables = database.TableDefs;
            foreach (var name in new[] { identity, records, details })
            {
                dynamic? definition = null;
                try
                {
                    definition = tables.Item(name);
                    if (!string.IsNullOrEmpty((string)definition.Connect))
                        throw new InvalidDataException($"Alegeți baza de date a firmei din {app}, cu tabelele ei locale.");
                }
                catch (COMException) { throw new InvalidDataException($"Fișierul ales nu are structura unei baze de firmă {app}."); }
                finally { Release(definition); }
            }
            rows = database.OpenRecordset($"SELECT TOP 2 [Denumire], [CodFiscal] FROM [{identity}]", 4);
            if ((bool)rows.EOF) throw new InvalidDataException("Completați datele firmei în Grafix.");
            fields = rows.Fields;
            var company = ReadText((object)fields, "Denumire");
            var cui = InvoiceReader.Fiscal(ReadText((object)fields, "CodFiscal"));
            rows.MoveNext();
            if (!(bool)rows.EOF)
                throw new InvalidDataException("Baza trebuie să conțină datele unei singure firme.");
            if (company.Length == 0 || cui.Length == 0 || !cui.All(char.IsAsciiDigit) || cui.All(c => c == '0'))
                throw new InvalidDataException("Completați denumirea și un CUI valid în datele firmei din Grafix.");
            return new CompanyDatabase(app, path, company, cui, workgroup);
        }
        catch (COMException ex)
        {
            throw new InvalidDataException("Access nu poate citi baza. Verificați accesul la fișier sau alegeți grupul de lucru .mdw folosit în Grafix.", ex);
        }
        finally
        {
            Release(fields);
            Close(rows);
            Release(tables);
            Close(database);
            Close(session);
            Release(workspaces);
            Release(engine);
        }
    }

    public static CompanyDatabase Verify(CompanyDatabase target)
    {
        var observed = Read(target.App, target.Path, target.Workgroup);
        if (observed.Cui != target.Cui)
            throw new InvalidDataException("CUI-ul din baza de date s-a schimbat. Alegeți din nou firma înainte de a continua.");
        return observed;
    }

    private static string ReadText(dynamic fields, string name)
    {
        object? field = null;
        try
        {
            field = fields.Item(name);
            object? value = ((dynamic)field).Value;
            return value is string text ? text.Trim() : value is null or DBNull ? "" : Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? "";
        }
        finally { Release(field); }
    }

    private static void Close(dynamic? resource)
    {
        if (resource == null) return;
        try { resource.Close(); }
        catch (COMException) { }
        finally { Release(resource); }
    }

    private static void Release(object? resource)
    {
        if (resource != null && Marshal.IsComObject(resource)) Marshal.ReleaseComObject(resource);
    }
}
