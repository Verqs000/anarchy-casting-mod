using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace CasterProLauncher;

public partial class MainWindow : Window
{
    private static readonly string[] Presets = { "Off", "Broadcast", "Esports Pop", "Neon Night", "Cinematic", "Anamorphic", "Dreamy", "Miniature", "Retro VHS", "Night", "Clean HD" };

    private static readonly (string, string)[] Hotkeys =
    {
        ("Open the menu", "TAB"),
        ("Spectate player", "0 – 9"),
        ("Camera mode", "CTRL"),
        ("Shaders on / off  ·  compare", "F5  ·  SHIFT+F5"),
        ("Picture in picture", "F6"),
        ("Next / previous look", "F7  ·  SHIFT+F7"),
        ("Letterbox", "F8"),
        ("Leaderboard", "F9"),
        ("Scene card (Starting Soon, BRB)", "F10"),
        ("Go to shot  ·  save shot", "ALT+1–4  ·  ALT+SHIFT+1–4"),
        ("Camera path through shots", "ALT+0"),
        ("Name tags  ·  hide overlays", "F3  ·  F4"),
    };

    private static readonly string[] NewNotes =
    {
        "Switch players with the menu closed, rig smoothing presets, Camera FX",
        "Anti-Cheat tab: long arms, tag reach / aura, speed, fly, noclip, FPS spoofing",
        "Scroll wheel zoom on the camera, photo mode (F12, up to 4x resolution)",
    };

    private static readonly string SettingsFile = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CasterPro", "launcher.txt");

    private static readonly Duration Quick = new(TimeSpan.FromMilliseconds(220));

    private string game;
    private GameState state;
    private bool busy, loading, closeOnLaunch;
    private int page;
    private readonly DispatcherTimer poll = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly DispatcherTimer noteTimer = new() { Interval = TimeSpan.FromSeconds(6) };

    public MainWindow()
    {
        InitializeComponent();
        Keys.ItemsSource = Hotkeys.Select(h => Tuple.Create(h.Item1, h.Item2)).ToList();
        NewItems.ItemsSource = NewNotes;
        string v = Setup.Short(Setup.BundledVersion);
        CardVersion.Text = "v" + v;
        CasterPill.Text = "v" + (Setup.BundledVersion == null ? "2.0" : $"{Setup.BundledVersion.Major}.{Setup.BundledVersion.Minor}");
        noteTimer.Tick += (_, _) => { noteTimer.Stop(); Fade(Note, 0, 400); };
        Loaded += (_, _) =>
        {
            LoadPrefs();
            game ??= GameFinder.Find();
            Refresh();
            SetPage(0, false);
            PlaySplash();
            poll.Tick += (_, _) => { if (!busy) RefreshChecks(); };
            poll.Start();
        };
    }

    // ---------- startup ----------

    private void PlaySplash()
    {
        var sb = new Storyboard();
        void At(UIElement e, double from, double to, double begin, double secs, DependencyProperty prop = null)
        {
            var a = new DoubleAnimation(from, to, TimeSpan.FromSeconds(secs)) { BeginTime = TimeSpan.FromSeconds(begin), EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
            Storyboard.SetTarget(a, e);
            Storyboard.SetTargetProperty(a, new PropertyPath(prop ?? OpacityProperty));
            sb.Children.Add(a);
        }
        SplashB.Text = game == null ? "Pick your game folder to begin" : "Ready to cast";
        At(SplashGlow, 0, 0.78, 0.10, 0.75);
        At(SplashStarting, 0, 1, 0.08, 0.44);
        At(SplashWelcome, 0, 1, 0.08, 0.44);
        At(SplashA, 0, 1, 0.12, 0.40);
        At(SplashA, 1, 0, 1.05, 0.19);
        At(SplashB, 0, 1, 1.25, 0.25);
        At(SplashGlow, 0.78, 1, 1.2, 0.9);
        // The splash hands over to the main view.
        At(Splash, 1, 0, 2.05, 0.45);
        At(Main, 0, 1, 2.15, 0.45);
        At(Who, 0, 1, 2.15, 0.45);
        sb.Completed += (_, _) =>
        {
            Splash.Visibility = Visibility.Collapsed;
            Main.IsHitTestVisible = true;
        };
        sb.Begin(this);
    }

    // ---------- window chrome ----------

    private void Drag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void Minimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void CloseWindow(object sender, RoutedEventArgs e) => Close();

    // ---------- prefs ----------

    private void LoadPrefs()
    {
        try
        {
            if (!File.Exists(SettingsFile)) return;
            var lines = File.ReadAllLines(SettingsFile);
            if (lines.Length > 0 && GameFinder.IsGameFolder(lines[0].Trim())) game = lines[0].Trim();
            if (lines.Length > 1) closeOnLaunch = lines[1].Trim() == "close";
        }
        catch { }
    }

    private void SavePrefs()
    {
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(SettingsFile)!);
            File.WriteAllLines(SettingsFile, new[] { game ?? "", closeOnLaunch ? "close" : "stay" });
        }
        catch { }
    }

    // ---------- pages ----------

    private void PageChanged(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: string t } && int.TryParse(t, out int p) && IsLoaded) SetPage(p, true);
    }

    private void SetPage(int p, bool animate)
    {
        page = p;
        var pages = new[] { Page0, Page1, Page2, Page3 };
        for (int i = 0; i < pages.Length; i++) pages[i].Visibility = i == p ? Visibility.Visible : Visibility.Collapsed;
        switch (p)
        {
            case 0:
                HeadTitle.Text = "Anarchy Casting Mod";
                SetPill("PRO", false);
                HeadSub.Text = "Cinematic camera, broadcast overlays, shaders and replays for Gorilla Tag";
                break;
            case 1:
                HeadTitle.Text = "Looks";
                SetPill(LooksPill.Text, false);
                HeadSub.Text = "Grade, bloom and lens presets for the stream. F7 cycles them in game";
                break;
            case 2:
                HeadTitle.Text = "Player Checks";
                SetPill("NEW", true);
                HeadSub.Text = "Flags Quests whose system properties were changed, usually with ADB";
                break;
            default:
                HeadTitle.Text = "Hotkeys";
                SetPill("F1–F10", false);
                HeadSub.Text = "Everything works from the keyboard while you cast";
                break;
        }
        if (!animate) return;
        // Out-and-in: the header and card contents fade and rise 4px; the card frame stays put.
        foreach (var (el, move) in new (UIElement, TranslateTransform)[] { (HeadArea, ContentMove), (Card, CardMove) })
        {
            el.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, Quick) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(4, 0, Quick) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }
    }

    private void SetPill(string text, bool green)
    {
        HeadPill.Text = text;
        HeadPill.Foreground = green ? Res("Green") : Res("Blue");
        HeadPillBox.Style = (Style)FindResource(green ? "PillGreen" : "PillBlue");
    }

    // ---------- game folder ----------

    private void Browse()
    {
        var dlg = new OpenFolderDialog { Title = "Pick your Gorilla Tag folder (the one with Gorilla Tag.exe)" };
        if (game != null && Directory.Exists(game)) dlg.InitialDirectory = game;
        if (dlg.ShowDialog(this) != true) return;
        if (!GameFinder.IsGameFolder(dlg.FolderName))
        {
            Say("That folder doesn't have Gorilla Tag.exe in it.", Res("Red"));
            return;
        }
        game = dlg.FolderName;
        SavePrefs();
        Refresh();
        Say("Game folder set.", Res("Green"));
    }

    // ---------- state ----------

    private void Refresh()
    {
        WhoText.Text = game == null ? "Game not found" : GameFinder.IsSteamCopy(game) ? "Gorilla Tag  ·  Steam" : "Gorilla Tag  ·  Meta";
        RefreshChecks();
        LoadQuick();
    }

    private void RefreshChecks()
    {
        state = game == null ? null : Setup.Inspect(game);
        StatusList.Children.Clear();
        string bundled = Setup.Short(Setup.BundledVersion);
        if (state == null)
        {
            AddStatus(Res("Amber"), "Game", "Not found. Folders › Change game folder");
            CasterSub.Text = "Game folder not found";
            SetLaunch("Locate", !busy);
            return;
        }

        if (!state.BepInEx) AddStatus(Res("Amber"), "BepInEx", "Not installed · Install adds " + Setup.BepInExVersion);
        else if (state.BepInExWrongBuild) AddStatus(Res("Red"), "BepInEx", "32-bit build, which this game never loads");
        else AddStatus(Res("Green"), "BepInEx", string.IsNullOrEmpty(state.BepInExVersion) ? "Installed" : state.BepInExVersion);

        if (!state.ModInstalled) AddStatus(Res("Amber"), "Anarchy Casting Mod", "Not installed · " + bundled + " ready");
        else if (!state.ModUpToDate) AddStatus(Res("Amber"), "Anarchy Casting Mod", Setup.Short(state.ModVersion) + " installed · " + bundled + " ready");
        else AddStatus(Res("Green"), "Anarchy Casting Mod", bundled + " · up to date");

        if (state.Duplicates.Count > 0) AddStatus(Res("Red"), "Conflicts", state.Duplicates.Count + " old Devicular / AutoRef DLL" + (state.Duplicates.Count == 1 ? "" : "s") + " · Install parks them");
        else AddStatus(Res("Green"), "Conflicts", "None");

        if (state.ShaderPackReady) AddStatus(Res("Amber"), "Shader pack", "New pack next to the launcher · Install adds it");
        else if (state.ShaderPack) AddStatus(Res("Green"), "Shader pack", "Installed · native URP + Pro Grade");
        else AddStatus(Res("Dim"), "Shader pack", "Not installed · optional, built with ShaderKit");

        AddStatus(state.Running ? Res("Blue") : Res("Dim"), "Game", state.Running ? "Running" : "Not running");

        CasterSub.Text = !state.ModInstalled ? "Not installed" : !state.ModUpToDate ? "Update ready · " + bundled : state.NeedsWork ? "Needs attention" : "Installed · up to date";
        if (state.Running) SetLaunch("Running", false);
        else SetLaunch(state.NeedsWork ? (state.ModInstalled ? "Update" : "Install") : "Launch", !busy);
        UninstallBtn.IsEnabled = !busy && state.ModInstalled;
    }

    private void SetLaunch(string text, bool enabled)
    {
        if (!busy) LaunchText.Text = text;
        LaunchBtn.IsEnabled = enabled;
    }

    private static Brush Res(string key) => (Brush)Application.Current.Resources[key];

    private void AddStatus(Brush color, string name, string detail)
    {
        var row = new Grid { Height = 21 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(92) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var dot = new Ellipse { Width = 7, Height = 7, Fill = color, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(dot);
        var label = new TextBlock { Text = name, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(label, 1);
        row.Children.Add(label);
        var info = new TextBlock { Text = detail, FontSize = 12, Foreground = Res("Soft"), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(info, 2);
        row.Children.Add(info);
        StatusList.Children.Add(row);
    }

    // ---------- looks and quick settings ----------

    private string currentLook = "Broadcast";

    private List<string> AllLooks()
    {
        var names = new List<string>(Presets);
        if (game == null) return names;
        string looks = System.IO.Path.Combine(Setup.DevicularDir(game), "looks");
        try
        {
            if (Directory.Exists(looks))
                names.AddRange(Directory.EnumerateFiles(looks, "*.look").Select(System.IO.Path.GetFileNameWithoutExtension).OrderBy(n => n));
        }
        catch { }
        return names;
    }

    private void LoadQuick()
    {
        loading = true;
        Looks.Children.Clear();
        bool have = game != null;
        PostFxBox.IsEnabled = ChecksBox.IsEnabled = ChecksTagsBox.IsEnabled = LookBtn.IsEnabled = have;
        CloseBox.IsChecked = closeOnLaunch;
        if (have)
        {
            string cfg = Setup.VisualsCfg(game);
            string cur = Setup.ReadCfg(cfg, "Visuals", "ApplyOnStart");
            if (string.IsNullOrEmpty(cur)) cur = Setup.ReadCfg(cfg, "Visuals", "Preset");
            currentLook = string.IsNullOrEmpty(cur) || cur == "Custom" ? "Broadcast" : cur;

            var names = AllLooks();
            foreach (var n in names)
            {
                var chip = new RadioButton { Style = (Style)FindResource("Chip"), Content = n, GroupName = "look", IsChecked = n == currentLook, Tag = n };
                chip.Checked += (s, _) => { if (!loading && s is RadioButton { Tag: string name }) PickLook(name); };
                Looks.Children.Add(chip);
            }
            LooksPill.Text = names.Count.ToString();
            PostFxBox.IsChecked = !IsFalse(Setup.ReadCfg(cfg, "Post FX", "On"));
            ChecksBox.IsChecked = !IsFalse(Setup.ReadCfg(ChecksCfg(), "Player Checks", "Enabled"));
            ChecksTagsBox.IsChecked = !IsFalse(Setup.ReadCfg(ChecksCfg(), "Player Checks", "OnNameTags"));
        }
        LookBtnText.Text = currentLook;
        LooksSub.Text = "Starting look · " + currentLook;
        ChecksSub.Text = have && ChecksBox.IsChecked == true ? "On · Quest system-property flags" : "Quest system-property flags";
        if (page == 1) SetPill(LooksPill.Text, false);
        loading = false;
    }

    private static bool IsFalse(string v) => string.Equals(v, "false", StringComparison.OrdinalIgnoreCase);

    private string ChecksCfg() => System.IO.Path.Combine(Setup.ConfigDir(game), "devicular-player-checks.cfg");

    private void PickLook(string name)
    {
        if (game == null) return;
        if (Write(() => Setup.WriteCfg(Setup.VisualsCfg(game), "Visuals", "ApplyOnStart", name),
                  state?.Running == true ? $"{name} is set for the next start. In game now: F7 or Tab › Look." : $"Starting look: {name}"))
        {
            currentLook = name;
            LoadQuick();
        }
    }

    private void QuickChanged(object sender, RoutedEventArgs e)
    {
        if (loading || game == null) return;
        Write(() =>
        {
            Setup.WriteCfg(Setup.VisualsCfg(game), "Post FX", "On", PostFxBox.IsChecked == true ? "true" : "false");
            Setup.WriteCfg(ChecksCfg(), "Player Checks", "Enabled", ChecksBox.IsChecked == true ? "true" : "false");
            Setup.WriteCfg(ChecksCfg(), "Player Checks", "OnNameTags", ChecksTagsBox.IsChecked == true ? "true" : "false");
        }, state?.Running == true ? "Saved. Restart the game to use it." : "Saved.");
        ChecksSub.Text = ChecksBox.IsChecked == true ? "On · Quest system-property flags" : "Quest system-property flags";
    }

    private void CloseChanged(object sender, RoutedEventArgs e)
    {
        closeOnLaunch = CloseBox.IsChecked == true;
        SavePrefs();
    }

    private bool Write(Action write, string ok)
    {
        try
        {
            write();
            Say(ok, Res("Green"));
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            OfferAdmin();
        }
        catch (Exception ex)
        {
            Say("Couldn't save: " + ex.Message, Res("Red"));
        }
        return false;
    }

    // ---------- footer ----------

    private void LaunchHover(object sender, MouseEventArgs e)
    {
        double to = LaunchBtn.IsMouseOver && LaunchBtn.IsEnabled && !busy ? 2.5 : 0;
        ArrowMove.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    private async void LaunchClick(object sender, RoutedEventArgs e)
    {
        if (busy) return;
        if (game == null) { Browse(); return; }
        if (state != null && state.NeedsWork)
        {
            await Install();
            return;
        }
        try
        {
            Setup.Launch(game);
            Say("Starting Gorilla Tag. Press TAB in game for the menu.", Res("Green"));
            if (closeOnLaunch)
            {
                await Task.Delay(1200);
                Close();
            }
        }
        catch (Exception ex)
        {
            Say("Couldn't start the game: " + ex.Message, Res("Red"));
        }
    }

    private async Task Install()
    {
        if (!Setup.CanWrite(game)) { OfferAdmin(); return; }
        busy = true;
        SetPage(0, page != 0);
        RowCaster.IsChecked = true;
        LaunchText.Text = "Loading";
        Arrow.Visibility = Visibility.Collapsed;
        Spinner.Visibility = Visibility.Visible;
        SpinnerTurn.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(0.9)) { RepeatBehavior = RepeatBehavior.Forever });
        LaunchBtn.IsEnabled = false;
        WhatsNew.Visibility = Visibility.Collapsed;
        ProgressPanel.Visibility = Visibility.Visible;
        Bar.Value = 0;
        var progress = new Progress<(double progress, string text)>(p =>
        {
            Bar.BeginAnimation(System.Windows.Controls.Primitives.RangeBase.ValueProperty, new DoubleAnimation(p.progress, TimeSpan.FromMilliseconds(220)));
            ProgressText.Text = p.text;
        });
        try
        {
            await Task.Run(() => Setup.Install(game, progress, CancellationToken.None));
            Say("Anarchy Casting Mod " + Setup.Short(Setup.BundledVersion) + " is installed. Press Launch.", Res("Green"));
        }
        catch (Exception ex)
        {
            Say(ex.Message, Res("Red"));
        }
        finally
        {
            await Task.Delay(450);
            busy = false;
            SpinnerTurn.BeginAnimation(RotateTransform.AngleProperty, null);
            Spinner.Visibility = Visibility.Collapsed;
            Arrow.Visibility = Visibility.Visible;
            ProgressPanel.Visibility = Visibility.Collapsed;
            WhatsNew.Visibility = Visibility.Visible;
            Refresh();
        }
    }

    private void UninstallClick(object sender, RoutedEventArgs e)
    {
        if (game == null || busy) return;
        var ok = MessageBox.Show(this, "Remove Anarchy Casting Mod from this game?\n\nBepInEx, your configs and saved looks stay.", "Uninstall", MessageBoxButton.OKCancel, MessageBoxImage.Question);
        if (ok != MessageBoxResult.OK) return;
        try
        {
            Setup.Uninstall(game);
            Say("Anarchy Casting Mod was removed. Your settings are kept.", Res("Green"));
        }
        catch (UnauthorizedAccessException) { OfferAdmin(); }
        catch (Exception ex) { Say(ex.Message, Res("Red")); }
        CloseSettings(null, null);
        RefreshChecks();
    }

    // ---------- drop-up menus ----------

    private void ShowMenu(UIElement target, IEnumerable<(string label, Action act, bool selected)> items, double width)
    {
        MenuItems.Children.Clear();
        foreach (var (label, act, selected) in items)
        {
            var text = new TextBlock { Text = label, FontSize = 12.5, Foreground = selected ? Res("Blue") : Res("Fg") };
            var b = new Button { Style = (Style)FindResource("MenuItemBtn"), Content = text };
            var run = act;
            b.Click += (_, _) => { DropMenu.IsOpen = false; run(); };
            MenuItems.Children.Add(b);
        }
        MenuCard.Width = width;
        DropMenu.PlacementTarget = target;
        DropMenu.IsOpen = true;
        MenuCard.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
        MenuMove.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(6, 0, TimeSpan.FromMilliseconds(200)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    private void FoldersClick(object sender, RoutedEventArgs e)
    {
        ShowMenu(FoldersBtn, new (string, Action, bool)[]
        {
            ("Mods folder", () => OpenIn(Setup.PluginsDir), false),
            ("Saved looks", () => OpenIn(g =>
            {
                string d = System.IO.Path.Combine(Setup.DevicularDir(g), "looks");
                try { Directory.CreateDirectory(d); } catch { }
                return d;
            }), false),
            ("Game log", () => OpenIn(Setup.LogFile), false),
            ("Player Checks log", () => OpenIn(Setup.ChecksLog), false),
            ("Change game folder…", Browse, false),
        }, 190);
    }

    private void LookClick(object sender, RoutedEventArgs e)
    {
        ShowMenu(LookBtn, AllLooks().Select(n => (n, (Action)(() => PickLook(n)), n == currentLook)), 170);
    }

    private void OpenChecks(object sender, RoutedEventArgs e) => OpenIn(Setup.ChecksLog);

    private void OpenIn(Func<string, string> path)
    {
        if (game == null) { Say("Pick the game folder first.", Res("Amber")); return; }
        string p = path(game);
        if (!File.Exists(p) && !Directory.Exists(p))
        {
            Say("Nothing there yet. Start the game once with Anarchy Casting Mod installed.", Res("Amber"));
            return;
        }
        try { Setup.Open(p); }
        catch (Exception ex) { Say(ex.Message, Res("Red")); }
    }

    // ---------- settings dialog ----------

    private void OpenSettings(object sender, RoutedEventArgs e)
    {
        Modal.Visibility = Visibility.Visible;
        Modal.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
        ModalMove.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(240)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    private void CloseSettings(object sender, RoutedEventArgs e)
    {
        if (Modal.Visibility != Visibility.Visible) return;
        var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(160));
        a.Completed += (_, _) => Modal.Visibility = Visibility.Collapsed;
        Modal.BeginAnimation(OpacityProperty, a);
        ModalMove.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, TimeSpan.FromMilliseconds(160)));
    }

    // ---------- helpers ----------

    private void Say(string text, Brush color)
    {
        Note.Text = text;
        Note.Foreground = color;
        Fade(Note, 1, 220);
        noteTimer.Stop();
        noteTimer.Start();
    }

    private static void Fade(UIElement e, double to, int ms) =>
        e.BeginAnimation(OpacityProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)));

    private static bool IsAdmin()
    {
        using var id = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
    }

    private void OfferAdmin()
    {
        if (IsAdmin())
        {
            Say("Windows won't let the launcher write to the game folder.", Res("Red"));
            return;
        }
        var r = MessageBox.Show(this, "The game folder needs administrator access to change.\n\nRestart the launcher as administrator?", "Anarchy Casting Mod", MessageBoxButton.YesNo, MessageBoxImage.Information);
        if (r != MessageBoxResult.Yes) return;
        try
        {
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" });
            Application.Current.Shutdown();
        }
        catch
        {
            Say("Still no access. Right-click the launcher › Run as administrator.", Res("Red"));
        }
    }
}
