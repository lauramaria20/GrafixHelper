using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Runtime.Versioning;
using System.Text;
using System.Text.RegularExpressions;

namespace GrafixHelper;

[SupportedOSPlatform("windows")]
internal static class GrafixShortcuts
{
    private static readonly Regex productName = new(@"(?<![a-z])(Gestix|Contix|Imobix|Salix)(?=[^a-z]|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex utilityName = new(@"(?<![a-z])(?:uninstall|dezinstal|update|actualiz|manual|ajutor|help)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex accessFile = new(
        """(?:^|\s)(?:"(?<path>[^"]+\.(?:mde|mdb|accde|accdb|accdr))"|(?<path>[^"\s]+\.(?:mde|mdb|accde|accdb|accdr)))(?=\s|$)""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex workgroupFile = new(
        """(?:^|\s)/wrkgrp\s+(?:"(?<path>[^"]+)"|(?<path>[^"\s]+))""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static bool IsAvailable(string path) =>
        Path.IsPathFullyQualified(path) &&
        Path.GetExtension(path).ToLowerInvariant() is ".lnk" or ".exe" or ".mde" or ".accde" &&
        File.Exists(path);

    public static Dictionary<string, string[]> Find() => Find(ShortcutFolders());

    private static IEnumerable<string> ShortcutFolders()
    {
        var folders = new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory,
            Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms };
        return folders.Select(folder => Environment.GetFolderPath(folder));
    }

    public static (string[] Folders, string? Workgroup) Installation(string app, string path,
        IEnumerable<string>? shortcutFolders = null)
    {
        if (!IsAvailable(path)) return ([], null);
        path = Path.GetFullPath(path);
        if (Path.GetExtension(path).Equals(".lnk", StringComparison.OrdinalIgnoreCase))
        {
            var link = ReadInstallation(path);
            return (link.Folders, link.Workgroup);
        }

        var folder = Path.GetDirectoryName(path)!;
        if (!Path.GetExtension(path).Equals(".exe", StringComparison.OrdinalIgnoreCase))
            return ([folder], null);

        // Product shortcuts can supply a working directory or a frontend to a shared executable.
        var access = IsAccess(path);
        var installations = Find(shortcutFolders ?? ShortcutFolders())[app].Select(ReadInstallation)
            .Where(link => link.Target != null &&
                (path.Equals(link.Target, StringComparison.OrdinalIgnoreCase) ||
                 (access && Path.GetExtension(link.Target).ToLowerInvariant() is ".mde" or ".accde")))
            .Where(link => link.Folders.Length > 0).ToArray();
        var groups = installations.Select(link => link.Workgroup).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var folders = installations.SelectMany(link => link.Folders);
        if (!access)
        {
            var parent = Path.GetDirectoryName(folder);
            folders = folders.Append(folder);
            if (parent != null && Directory.Exists(Path.Combine(parent, app + "DB"))) folders = folders.Append(parent);
        }
        return (folders.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            groups.Length == 1 ? groups[0] : null);
    }

    private static bool IsAccess(string? path) =>
        string.Equals(Path.GetFileName(path), "MSACCESS.EXE", StringComparison.OrdinalIgnoreCase);

    private static (string? Target, string[] Folders, string? Workgroup) ReadInstallation(string path)
    {
        ShellLink? link = null;
        try
        {
            link = new ShellLink();
            ((IPersistFile)link).Load(path, 0);
            var shortcut = (IShellLinkW)link;
            var target = new StringBuilder(260);
            var working = new StringBuilder(260);
            var arguments = new StringBuilder(32768);
            shortcut.GetPath(target, target.Capacity, IntPtr.Zero, 4);
            shortcut.GetWorkingDirectory(working, working.Capacity);
            shortcut.GetArguments(arguments, arguments.Capacity);
            string? Resolve(string value, string? relativeTo = null)
            {
                value = Environment.ExpandEnvironmentVariables(value);
                if (value.Length == 0) return null;
                if (Path.IsPathFullyQualified(value)) return Path.GetFullPath(value);
                return relativeTo == null ? null : Path.GetFullPath(value, relativeTo);
            }
            var workingFolder = Resolve(working.ToString());
            var executable = Resolve(target.ToString(), workingFolder);
            var frontend = Resolve(accessFile.Match(arguments.ToString()).Groups["path"].Value,
                workingFolder ?? Path.GetDirectoryName(executable));
            var database = frontend ?? (IsAccess(executable) ? null : executable);
            var folders = new[] { Path.GetDirectoryName(database), workingFolder }.OfType<string>()
                .Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var workgroup = Resolve(workgroupFile.Match(arguments.ToString()).Groups["path"].Value, workingFolder ?? folders.FirstOrDefault());
            return (executable, folders, workgroup);
        }
        catch (Exception ex) when (ex is COMException or ArgumentException or IOException) { return (null, [], null); }
        finally { if (link != null) Marshal.ReleaseComObject(link); }
    }

    internal static Dictionary<string, string[]> Find(IEnumerable<string> folders)
    {
        var results = Routes.Applications.ToDictionary(product => product, _ => new List<string>());
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true, IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System
        };
        var target = new StringBuilder(260);
        var arguments = new StringBuilder(32768);
        ShellLink? link = null;
        try
        {
            link = new ShellLink();
            var file = (IPersistFile)link;
            var shortcut = (IShellLinkW)link;
            foreach (var folder in folders.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    foreach (var path in Directory.EnumerateFiles(folder, "*.lnk", options))
                    {
                        if (!seen.Add(path) || utilityName.IsMatch(Path.GetFileNameWithoutExtension(path))) continue;
                        var names = ReadProductNames(path, file, shortcut, target, arguments);
                        if (names.Length == 1)
                            results[Routes.Applications.First(product => product.Equals(names[0], StringComparison.OrdinalIgnoreCase))]
                                .Add(path);
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
        }
        catch (COMException) { }
        finally
        {
            if (link != null) Marshal.ReleaseComObject(link);
        }
        return results.ToDictionary(entry => entry.Key,
            entry => entry.Value.Order(StringComparer.OrdinalIgnoreCase).ToArray());
    }

    private static string[] ReadProductNames(string path, IPersistFile file, IShellLinkW shortcut,
        StringBuilder targetPath, StringBuilder arguments)
    {
        try
        {
            const int rawPath = 4;
            targetPath.Clear();
            file.Load(path, 0);
            shortcut.GetPath(targetPath, targetPath.Capacity, IntPtr.Zero, rawPath);
            var target = Environment.ExpandEnvironmentVariables(targetPath.ToString());
            if (!Path.IsPathFullyQualified(target) || !File.Exists(target)) return [];
            if (Path.GetExtension(target).ToLowerInvariant() is not (".exe" or ".mde" or ".mdb" or ".accde" or ".accdb" or ".accdr"))
                return [];
            var targetName = Path.GetFileNameWithoutExtension(target);
            if (utilityName.IsMatch(targetName)) return [];
            var name = Path.GetFileNameWithoutExtension(path);
            var names = new List<string> { name, targetName };
            if (targetName.Equals("MSACCESS", StringComparison.OrdinalIgnoreCase))
            {
                arguments.Clear();
                shortcut.GetArguments(arguments, arguments.Capacity);
                var databaseArg = accessFile.Match(arguments.ToString());
                if (databaseArg.Success)
                {
                    var database = Environment.ExpandEnvironmentVariables(databaseArg.Groups["path"].Value);
                    if (Path.IsPathFullyQualified(database) && !File.Exists(database)) return [];
                    names.Add(Path.GetFileNameWithoutExtension(database));
                }
            }
            return names.SelectMany(name => productName.Matches(name).Select(match => match.Value))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }
        catch (COMException) { return []; }
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink { }

    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLinkW
    {
        // Methods through GetArguments in the Windows SDK vtable order.
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int capacity, IntPtr findData, int flags);
        void GetIDList(out IntPtr list);
        void SetIDList(IntPtr list);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder description, int capacity);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string description);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder directory, int capacity);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string directory);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder arguments, int capacity);
    }
}
