using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace CasterProLauncher;

/// <summary>Finds the Gorilla Tag folder: every Steam library, then the Meta (Oculus) PC app's library.</summary>
internal static class GameFinder
{
    public const string ExeName = "Gorilla Tag.exe";
    public const string SteamAppId = "1533390";

    public static bool IsGameFolder(string dir) =>
        !string.IsNullOrWhiteSpace(dir) && File.Exists(Path.Combine(dir, ExeName));

    public static bool IsSteamCopy(string dir) =>
        dir.Replace('/', '\\').Contains(@"\steamapps\common\", StringComparison.OrdinalIgnoreCase);

    public static string Find()
    {
        foreach (var dir in Candidates())
        {
            try
            {
                if (IsGameFolder(dir)) return Path.GetFullPath(dir);
            }
            catch
            {
                // Unreadable drive or path: try the next one.
            }
        }
        return null;
    }

    private static IEnumerable<string> Candidates()
    {
        foreach (var lib in SteamLibraries())
            yield return Path.Combine(lib, "steamapps", "common", "Gorilla Tag");

        // Meta (Oculus) PC app.
        foreach (var lib in OculusLibraries())
            yield return Path.Combine(lib, "Software", "another-axiom-gorilla-tag");

        yield return @"C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag";
        yield return @"C:\Program Files\Steam\steamapps\common\Gorilla Tag";
        yield return @"C:\Program Files\Oculus\Software\Software\another-axiom-gorilla-tag";
    }

    private static IEnumerable<string> SteamLibraries()
    {
        var roots = new List<string>();
        AddReg(roots, Registry.CurrentUser, @"Software\Valve\Steam", "SteamPath");
        AddReg(roots, Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath");
        AddReg(roots, Registry.LocalMachine, @"SOFTWARE\Valve\Steam", "InstallPath");

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots)
        {
            string norm = root.Replace('/', '\\').TrimEnd('\\');
            if (seen.Add(norm)) yield return norm;

            string vdf = Path.Combine(norm, "steamapps", "libraryfolders.vdf");
            string text = null;
            try
            {
                if (File.Exists(vdf)) text = File.ReadAllText(vdf);
            }
            catch
            {
                text = null;
            }
            if (text == null) continue;
            // "path"		"D:\\SteamLibrary"
            foreach (Match m in Regex.Matches(text, "\"path\"\\s*\"([^\"]+)\""))
            {
                string lib = m.Groups[1].Value.Replace(@"\\", @"\").TrimEnd('\\');
                if (seen.Add(lib)) yield return lib;
            }
        }
    }

    private static IEnumerable<string> OculusLibraries()
    {
        var list = new List<string>();
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Oculus VR, LLC\Oculus\Libraries");
            if (key != null)
            {
                foreach (var name in key.GetSubKeyNames())
                {
                    using var lib = key.OpenSubKey(name);
                    if (lib?.GetValue("OriginalPath") is string p && p.Length > 0) list.Add(p);
                }
            }
        }
        catch
        {
            // No Oculus app.
        }
        return list;
    }

    private static void AddReg(List<string> into, RegistryKey hive, string path, string value)
    {
        try
        {
            using var key = hive.OpenSubKey(path);
            if (key?.GetValue(value) is string s && s.Length > 0) into.Add(s);
        }
        catch
        {
            // Not there.
        }
    }
}
