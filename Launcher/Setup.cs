using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace CasterProLauncher;

/// <summary>What's in a Gorilla Tag folder right now.</summary>
internal sealed class GameState
{
    public string Dir;
    public bool Running;
    public bool BepInEx;
    public string BepInExVersion = "";
    /// <summary>A 32-bit BepInEx, which the 64-bit game never loads.</summary>
    public bool BepInExWrongBuild;
    public bool ModInstalled;
    public Version ModVersion;
    public bool ModUpToDate;
    public List<string> Duplicates = new();
    /// <summary>The shader pack (native URP + Pro Grade) is in the game.</summary>
    public bool ShaderPack;
    /// <summary>A newer or different pack sits next to the launcher, ready to install.</summary>
    public bool ShaderPackReady;

    public bool NeedsWork => !BepInEx || BepInExWrongBuild || !ModInstalled || !ModUpToDate || Duplicates.Count > 0 || ShaderPackReady;
}

internal static class Setup
{
    // BepInEx 5 for 64-bit Windows games, pinned so every install gets exactly this file.
    public const string BepInExVersion = "5.4.23.5";
    public const string BepInExUrl = "https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.5/BepInEx_win_x64_5.4.23.5.zip";
    private const string BepInExSha256 = "82f9878551030f54657792c0740d9d51a09500eeae1fba21106b0c441e6732c4";

    public const string ModFile = "DevicularAllInOne.dll";

    // The All-in-One won't load next to any of these (or a second copy of itself).
    private static readonly Regex DuplicateName = new(@"^(DevicularAllInOne|Devicular[A-Za-z0-9_.-]*|AutoRef[A-Za-z0-9_.-]*)\.dll$", RegexOptions.IgnoreCase);

    private static byte[] bundled;

    /// <summary>The mod DLL built into this exe.</summary>
    public static byte[] Bundled
    {
        get
        {
            if (bundled != null) return bundled;
            using var s = typeof(Setup).Assembly.GetManifestResourceStream("mod.dll")
                          ?? throw new InvalidOperationException("This launcher was built without the mod inside it.");
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            return bundled = ms.ToArray();
        }
    }

    public static string BundledSha => Convert.ToHexString(SHA256.HashData(Bundled));

    public static Version BundledVersion
    {
        get
        {
            try { return Assembly.Load(Bundled).GetName().Version; }
            catch { return null; }
        }
    }

    public static string Short(Version v) => v == null ? "?" : $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}";

    public static string PluginsDir(string game) => Path.Combine(game, "BepInEx", "plugins");
    public static string ModPath(string game) => Path.Combine(PluginsDir(game), ModFile);
    public static string ConfigDir(string game) => Path.Combine(game, "BepInEx", "config");
    public static string DevicularDir(string game) => Path.Combine(game, "BepInEx", "Devicular");
    public static string LogFile(string game) => Path.Combine(game, "BepInEx", "LogOutput.log");
    public static string ChecksLog(string game) => Path.Combine(game, "BepInEx", "devicular-player-checks.log");
    public const string PackFile = "casterpro.shaders";
    public static string PackPath(string game) => Path.Combine(DevicularDir(game), PackFile);
    /// <summary>A shader pack shipped next to the launcher (built by ShaderKit).</summary>
    public static string LocalPack => Path.Combine(AppContext.BaseDirectory, PackFile);

    public static bool GameRunning() => Process.GetProcessesByName("Gorilla Tag").Length > 0;

    public static GameState Inspect(string dir)
    {
        var st = new GameState { Dir = dir, Running = GameRunning() };
        string core = Path.Combine(dir, "BepInEx", "core", "BepInEx.dll");
        string loader = Path.Combine(dir, "winhttp.dll");
        st.BepInEx = File.Exists(core) && File.Exists(loader);
        if (st.BepInEx)
        {
            try { st.BepInExVersion = FileVersionInfo.GetVersionInfo(core).FileVersion ?? ""; }
            catch { st.BepInExVersion = ""; }
            st.BepInExWrongBuild = MachineOf(loader) == 0x014c;
        }

        string mod = ModPath(dir);
        st.ModInstalled = File.Exists(mod);
        if (st.ModInstalled)
        {
            try { st.ModVersion = AssemblyName.GetAssemblyName(mod).Version; }
            catch { st.ModVersion = null; }
            try { st.ModUpToDate = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(mod))).Equals(BundledSha, StringComparison.OrdinalIgnoreCase); }
            catch { st.ModUpToDate = false; }
        }

        st.ShaderPack = File.Exists(PackPath(dir));
        try
        {
            st.ShaderPackReady = File.Exists(LocalPack) &&
                (!st.ShaderPack || !Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(LocalPack))).Equals(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(PackPath(dir)))), StringComparison.OrdinalIgnoreCase));
        }
        catch { st.ShaderPackReady = false; }

        string plugins = PluginsDir(dir);
        if (Directory.Exists(plugins))
        {
            foreach (var f in Directory.EnumerateFiles(plugins, "*.dll", SearchOption.AllDirectories))
            {
                if (string.Equals(Path.GetFullPath(f), Path.GetFullPath(mod), StringComparison.OrdinalIgnoreCase)) continue;
                if (DuplicateName.IsMatch(Path.GetFileName(f))) st.Duplicates.Add(f);
            }
        }
        return st;
    }

    /// <summary>The PE machine type of a DLL (0x014c is 32-bit, 0x8664 is 64-bit).</summary>
    private static int MachineOf(string file)
    {
        try
        {
            using var fs = File.OpenRead(file);
            using var br = new BinaryReader(fs);
            fs.Position = 0x3C;
            int pe = br.ReadInt32();
            fs.Position = pe + 4;
            return br.ReadUInt16();
        }
        catch
        {
            return 0;
        }
    }

    public static bool CanWrite(string dir)
    {
        try
        {
            string probe = Path.Combine(dir, ".casterpro-write-test");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return true;
        }
        catch (UnauthorizedAccessException) { return false; }
        catch (IOException) { return false; }
    }

    /// <summary>Installs (or updates) BepInEx if needed and the mod. Other copies are parked, never deleted.</summary>
    public static async Task Install(string dir, IProgress<(double progress, string text)> report, CancellationToken cancel)
    {
        if (GameRunning()) throw new InvalidOperationException("Close Gorilla Tag first, then press Install again.");
        var st = Inspect(dir);
        byte[] mod = Bundled;

        if (!st.BepInEx || st.BepInExWrongBuild)
        {
            report.Report((0.08, st.BepInExWrongBuild ? "Replacing 32-bit BepInEx with the 64-bit build..." : "Downloading BepInEx " + BepInExVersion + "..."));
            byte[] zip = await Download(BepInExUrl, report, cancel);
            string hash = Convert.ToHexString(SHA256.HashData(zip)).ToLowerInvariant();
            if (hash != BepInExSha256) throw new InvalidOperationException("The BepInEx download didn't match the expected file. Nothing was changed. Try again later.");
            report.Report((0.82, "Installing BepInEx..."));
            Extract(zip, dir);
        }

        report.Report((0.9, "Installing Anarchy Casting Mod..."));
        Directory.CreateDirectory(PluginsDir(dir));
        Directory.CreateDirectory(ConfigDir(dir));

        if (st.Duplicates.Count > 0)
        {
            string parked = Path.Combine(dir, "BepInEx", "plugins-disabled", DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(parked);
            foreach (var f in st.Duplicates)
            {
                string to = Path.Combine(parked, Path.GetFileName(f));
                int n = 2;
                while (File.Exists(to)) to = Path.Combine(parked, $"{Path.GetFileNameWithoutExtension(f)} ({n++}).dll");
                File.Move(f, to);
            }
        }

        string target = ModPath(dir);
        string temp = target + ".new";
        await File.WriteAllBytesAsync(temp, mod, cancel);
        File.Move(temp, target, true);

        // The shader pack, when one ships next to the launcher.
        if (File.Exists(LocalPack))
        {
            report.Report((0.96, "Installing the shader pack..."));
            Directory.CreateDirectory(DevicularDir(dir));
            File.Copy(LocalPack, PackPath(dir), true);
        }
        report.Report((1.0, "Installed."));
    }

    public static void Uninstall(string dir)
    {
        if (GameRunning()) throw new InvalidOperationException("Close Gorilla Tag first.");
        string mod = ModPath(dir);
        if (File.Exists(mod)) File.Delete(mod);
    }

    private static async Task<byte[]> Download(string url, IProgress<(double, string)> report, CancellationToken cancel)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("AnarchyLauncher/2.0");
        using var res = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancel);
        res.EnsureSuccessStatusCode();
        long total = res.Content.Headers.ContentLength ?? 0;
        await using var s = await res.Content.ReadAsStreamAsync(cancel);
        using var ms = new MemoryStream();
        var buf = new byte[81920];
        int read;
        while ((read = await s.ReadAsync(buf, cancel)) > 0)
        {
            ms.Write(buf, 0, read);
            if (total > 0) report.Report((0.08 + 0.72 * ms.Length / total, $"Downloading BepInEx...  {ms.Length / 1024} KB"));
        }
        return ms.ToArray();
    }

    private static void Extract(byte[] zip, string dir)
    {
        string root = Path.GetFullPath(dir) + Path.DirectorySeparatorChar;
        using var archive = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
        foreach (var entry in archive.Entries)
        {
            string to = Path.GetFullPath(Path.Combine(dir, entry.FullName));
            if (!to.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue; // never outside the game folder
            if (entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\"))
            {
                Directory.CreateDirectory(to);
                continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            entry.ExtractToFile(to, true);
        }
    }

    public static void Launch(string dir)
    {
        if (GameFinder.IsSteamCopy(dir))
            // Through Explorer, so Steam starts as the normal user even when this launcher runs as admin.
            Process.Start(new ProcessStartInfo("explorer.exe", "steam://rungameid/" + GameFinder.SteamAppId) { UseShellExecute = false });
        else
            Process.Start(new ProcessStartInfo(Path.Combine(dir, GameFinder.ExeName)) { WorkingDirectory = dir, UseShellExecute = true });
    }

    public static void Open(string path)
    {
        if (File.Exists(path))
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            return;
        }
        if (!Directory.Exists(path)) path = Path.GetDirectoryName(path);
        if (path != null && Directory.Exists(path)) Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = false });
    }

    // ---------- quick settings (written straight into the mod's config files, read when the game starts) ----------

    public static string VisualsCfg(string game) => Path.Combine(ConfigDir(game), "devicular-visuals.cfg");

    /// <summary>Reads one "Key = value" from a section of a BepInEx .cfg file.</summary>
    public static string ReadCfg(string file, string section, string key)
    {
        try
        {
            if (!File.Exists(file)) return null;
            string cur = "";
            foreach (var raw in File.ReadAllLines(file))
            {
                string line = raw.Trim();
                if (line.StartsWith("[") && line.EndsWith("]")) { cur = line[1..^1]; continue; }
                int eq = line.IndexOf('=');
                if (eq > 0 && cur == section && line[..eq].Trim() == key) return line[(eq + 1)..].Trim();
            }
        }
        catch { }
        return null;
    }

    /// <summary>Sets one "Key = value" in a BepInEx .cfg file, adding the section or key if it's missing.</summary>
    public static void WriteCfg(string file, string section, string key, string value)
    {
        var lines = File.Exists(file) ? File.ReadAllLines(file).ToList() : new List<string>();
        int sectionAt = -1, end = lines.Count;
        for (int i = 0; i < lines.Count; i++)
        {
            string t = lines[i].Trim();
            if (t.StartsWith("[") && t.EndsWith("]"))
            {
                if (sectionAt >= 0) { end = i; break; }
                if (t[1..^1] == section) sectionAt = i;
            }
        }
        if (sectionAt < 0)
        {
            if (lines.Count > 0 && lines[^1].Trim().Length > 0) lines.Add("");
            lines.Add("[" + section + "]");
            lines.Add(key + " = " + value);
        }
        else
        {
            bool done = false;
            for (int i = sectionAt + 1; i < end; i++)
            {
                int eq = lines[i].IndexOf('=');
                if (eq > 0 && !lines[i].TrimStart().StartsWith("#") && lines[i][..eq].Trim() == key)
                {
                    lines[i] = key + " = " + value;
                    done = true;
                    break;
                }
            }
            if (!done) lines.Insert(end, key + " = " + value);
        }
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllLines(file, lines);
    }
}
