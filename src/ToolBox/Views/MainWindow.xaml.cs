using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;
using ToolBox.Models;
using ToolBox.Native;
using ToolBox.Services;
using Forms = System.Windows.Forms;

namespace ToolBox.Views;

public partial class MainWindow : Window
{
    const int HotkeyId = 0x7B01;
    const double PanelGap = 12, MaxPanelHeight = 740;
    const int SlideMs = 230;

    readonly string _configPath = ConfigStore.DefaultPath;
    readonly DispatcherTimer _reloadTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    FileSystemWatcher? _watcher;
    LauncherButton? _button;
    SettingsView? _settingsView;
    AddView? _addView;
    ToolBoxConfig _config = new();
    List<CardVm> _cards = new();
    List<RowVm> _rows = new();
    int _selected = -1;
    string? _hotkeyText;
    bool _hotkeyOk, _closing, _overlay, _dialogOpen;
    /// <summary>Senaste inläsningen misslyckades. Då sparas ingenting, så att användarens fil inte skrivs över med en äldre eller tom lista.</summary>
    bool _configBroken;
    bool _loadedOnce;
    double _targetLeft, _slide;
    System.Drawing.Rectangle _workArea;
    double _panelScale = 1.0;   // skalningen för skärmen panelen öppnats på (1.0 = 100 %)
    DateTime _ignoreWatcherUntil;

    public bool IsOpen { get; private set; }
    public ToolBoxConfig Config => _config;

    public MainWindow()
    {
        InitializeComponent();
        _reloadTimer.Tick += (_, _) => { _reloadTimer.Stop(); Reload(); };
    }

    // ---------- start ----------

    /// <summary>Skapar fönsterhandtaget utan att visa något, och registrerar genväg och bevakning.</summary>
    public void Initialize()
    {
        var hwnd = new WindowInteropHelper(this).EnsureHandle();
        HwndSource.FromHwnd(hwnd)!.AddHook(WndProc);

        _settingsView = new SettingsView(() => _config.Settings, Change, OpenJson, () => ShowOverlay(null));
        _addView = new AddView(PickFiles, PickFolder, AddUrl, () => ShowOverlay(null));

        Reload();
        StartWatcher();

        SystemEvents.DisplaySettingsChanged += (_, _) => Dispatcher.BeginInvoke(() => _button?.Place());
    }

    IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_HOTKEY && wParam.ToInt32() == HotkeyId)
        {
            Toggle();
            handled = true;
        }
        else if (msg == NativeMethods.TaskbarCreatedMessage && NativeMethods.TaskbarCreatedMessage != 0)
        {
            // Utforskaren har startats om. En inbäddad knapp försvann med det gamla aktivitetsfältet, så skapa en ny.
            Dispatcher.BeginInvoke(RecreateButton);
        }
        return IntPtr.Zero;
    }

    void RecreateButton()
    {
        if (_button is not null)
        {
            _button.StopKeepOnTop();
            try { _button.Close(); } catch (InvalidOperationException) { /* redan stängd när fältet försvann */ }
            _button = null;
        }
        ApplyButton();
    }

    void RegisterHotkey()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (_hotkeyOk) NativeMethods.UnregisterHotKey(hwnd, HotkeyId);
        _hotkeyOk = false;
        _hotkeyText = _config.Settings.Hotkey;

        var parsed = HotkeyParser.Parse(_hotkeyText);
        if (parsed is null) { ShowError($"Genvägen '{_hotkeyText}' går inte att tolka."); return; }
        _hotkeyOk = NativeMethods.RegisterHotKey(hwnd, HotkeyId, parsed.Value.Modifiers, parsed.Value.Vk);
        if (!_hotkeyOk) ShowError($"Genvägen {_hotkeyText} används redan av ett annat program.");
    }

    // ---------- konfiguration ----------

    void StartWatcher()
    {
        try
        {
            var dir = Path.GetDirectoryName(_configPath)!;
            Directory.CreateDirectory(dir);
            _watcher = new FileSystemWatcher(dir, Path.GetFileName(_configPath))
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
                EnableRaisingEvents = true,
            };
            void Changed(object s, FileSystemEventArgs e) => Dispatcher.BeginInvoke(() =>
            {
                if (DateTime.UtcNow < _ignoreWatcherUntil) return;
                _reloadTimer.Stop();
                _reloadTimer.Start();
            });
            _watcher.Changed += Changed;
            _watcher.Created += Changed;
            _watcher.Renamed += (s, e) => Changed(s, e);
        }
        catch { /* utan bevakning fungerar panelen ändå, bara utan automatisk omladdning */ }
    }

    void Reload()
    {
        LoadResult result;
        try { result = ConfigStore.Load(_configPath); }
        catch (Exception e)   // t.ex. när exempelfilen inte går att skapa första gången
        {
            result = new LoadResult(new ToolBoxConfig(), "Kunde inte läsa scripts.json: " + e.Message);
        }
        if (result.Error is not null)
        {
            // Behåll senaste fungerande lista, och spara ingenting förrän filen är rättad.
            _configBroken = true;
            ShowError(result.Error);
            if (!_loadedOnce)
            {
                // Första inläsningen: knappen och genvägen ska ändå fungera (med standardinställningar), så att felet går att se.
                _loadedOnce = true;
                ApplyStyle();
                RegisterHotkey();
                ShowError(result.Error);   // RegisterHotkey kan ha skrivit över felraden
            }
            return;
        }
        _configBroken = false;
        _loadedOnce = true;
        HideError();
        _config = result.Config;
        ApplyStyle();
        BuildCards();
        if (_config.Settings.Hotkey != _hotkeyText || !_hotkeyOk) RegisterHotkey();
        AutostartService.Set(_config.Settings.Autostart);
        _settingsView?.Rebuild();
    }

    const string BrokenConfigMessage = "scripts.json har ett fel. Rätta filen först, annars skrivs den över.";

    /// <summary>Sant om det går att spara. Annars visas varför, och anroparen ska avbryta innan något ändras i minnet.</summary>
    bool CanSave()
    {
        if (!_configBroken) return true;
        ShowError(BrokenConfigMessage);
        return false;
    }

    /// <summary>Ändrar en inställning, sparar och tillämpar den direkt utan att starta om.</summary>
    void Change(Action<Settings> edit)
    {
        if (!CanSave()) { Undo(); return; }
        var before = JsonSerializer.Serialize(_config.Settings, ConfigFormat.Json);
        edit(_config.Settings);
        if (!Save())
        {
            // Inget sparades, så minnet ska inte heller visa ändringen.
            _config.Settings = JsonSerializer.Deserialize<Settings>(before, ConfigFormat.Json) ?? new Settings();
            Undo();
            return;
        }
        ApplyStyle();
        if (_config.Settings.Hotkey != _hotkeyText) RegisterHotkey();
        AutostartService.Set(_config.Settings.Autostart);
        _settingsView?.Rebuild();

        // Reglaget som klickades och knappen som drogs visar redan den nya platsen; lägg tillbaka dem.
        void Undo()
        {
            _settingsView?.Rebuild();
            if (_button is { IsVisible: true }) _button.Place();
        }
    }

    public void SetConfigFlag(Action<Settings> edit) => Change(edit);

    /// <summary>Sparar scripts.json. Falskt (och felet visas) om filen inte gick att skriva.</summary>
    bool Save()
    {
        _ignoreWatcherUntil = DateTime.UtcNow.AddMilliseconds(600);
        try
        {
            ConfigStore.Save(_configPath, _config);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ShowError("Kunde inte spara scripts.json: " + e.Message);
            return false;
        }
    }

    // ---------- utseende ----------

    double AnimFactor => _config.Settings.Animation switch { "Off" => 0, "Fast" => 0.6, "Slow" => 1.7, _ => 1 };

    TimeSpan Dur(double ms) => TimeSpan.FromMilliseconds(ms * AnimFactor);

    void ApplyStyle()
    {
        ThemeService.Apply(_config.Settings);
        var k = ThemeService.ScaleFactor(_config.Settings.Scale);
        Root.LayoutTransform = new ScaleTransform(k, k);   // allt, även text, skalas lika mycket
        ListScroll.VerticalScrollBarVisibility = _config.Settings.HideScrollbar ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Auto;
        Width = Math.Clamp(_config.Settings.PanelWidth, 360, 640) * k;

        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero) NativeMethods.RoundCorners(hwnd);

        if (IsOpen && !_closing)
        {
            Position();
            BeginAnimation(LeftProperty, null);
            Left = _targetLeft;
        }
        ApplyButton();
    }

    /// <summary>Visar eller döljer knappen vid aktivitetsfältet efter inställningen.</summary>
    void ApplyButton()
    {
        if (_config.Settings.ShowButton)
        {
            if (_button is null)
            {
                _button = new LauncherButton();
                _button.Clicked += Toggle;
                _button.Moved += (x, y) => Change(s =>
                {
                    s.ButtonX = x;
                    s.ButtonY = y;
                    if (x < 0) s.ButtonOffsetRight = -1;   // Ctrl+högerklick återställer båda sorternas läge
                });
                _button.MovedInTaskbar += offset => Change(s => s.ButtonOffsetRight = offset);
            }
            var st = _config.Settings;
            _button.CustomPos = st.ButtonX >= 0 && st.ButtonY >= 0 ? (st.ButtonX, st.ButtonY) : null;
            _button.TaskbarOffset = st.ButtonOffsetRight >= 0 ? st.ButtonOffsetRight : null;
            if (!_button.IsVisible) _button.Show();
            _button.Place();
            _button.SetActive(IsOpen && !_closing);
            _button.StartKeepOnTop();
        }
        else
        {
            _button?.StopKeepOnTop();
            _button?.Hide();
        }
    }

    // ---------- lista ----------

    void BuildCards()
    {
        // De nya korten tar över status från de gamla, så att "kör" slutar när processen som startades från det gamla kortet avslutas.
        // Dubletter (samma namn och sökväg) får inte krascha: första träffen vinner.
        var previous = new Dictionary<(string Name, string Path), CardVm>(_cards.Count);
        foreach (var c in _cards) previous.TryAdd((c.Entry.Name, c.Entry.Path), c);
        _cards = _config.Scripts.Select(s =>
        {
            var vm = new CardVm(s, IconService.Resolve(s));
            if (previous.Remove((s.Name, s.Path), out var old)) vm.AdoptStateFrom(old);
            return vm;
        }).ToList();
        Refresh();
    }

    void Refresh()
    {
        var keep = _selected >= 0 && _selected < _rows.Count ? _rows[_selected].Card?.Entry : null;
        _rows = ListBuilder.Build(_cards, SearchBox.Text);

        _selected = -1;
        var wanted = keep is null ? -1 : _rows.FindIndex(r => r.Card?.Entry == keep);
        Select(wanted >= 0 ? wanted : ListBuilder.FirstItem(_rows), scroll: false);

        RowList.ItemsSource = _rows;
        var shown = _rows.Count(r => !r.IsHeader);
        EmptyText.Visibility = shown == 0 ? Visibility.Visible : Visibility.Collapsed;
        CountText.Text = $"{shown} script";
        SearchHint.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (IsOpen && !_closing && _config.Settings.HideScrollbar) ApplyHeight();
    }

    void Select(int index, bool scroll)
    {
        if (_selected >= 0 && _selected < _rows.Count) _rows[_selected].IsSelected = false;
        _selected = index;
        if (index < 0 || index >= _rows.Count) { _selected = -1; return; }
        _rows[index].IsSelected = true;
        if (scroll && RowList.ItemContainerGenerator.ContainerFromIndex(index) is FrameworkElement fe) fe.BringIntoView();
    }

    CardVm? SelectedCard => _selected >= 0 && _selected < _rows.Count ? _rows[_selected].Card : null;

    void Search_TextChanged(object sender, TextChangedEventArgs e) => Refresh();

    void Row_Loaded(object sender, RoutedEventArgs e)
    {
        var fe = (FrameworkElement)sender;
        var f = AnimFactor;
        if (f == 0 || fe.DataContext is not RowVm row)
        {
            fe.Opacity = 1;
            return;
        }

        var index = Math.Min(Math.Max(_rows.IndexOf(row), 0), 14);
        var delay = TimeSpan.FromMilliseconds((index * 22 + 40) * f);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        fe.Opacity = 0;
        fe.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, Dur(240)) { BeginTime = delay });

        // Mallens egen transform är fryst, så varje rad får en ny.
        var shift = new TranslateTransform(-14, 0);
        fe.RenderTransform = shift;
        shift.BeginAnimation(TranslateTransform.XProperty,
            new DoubleAnimation(-14, 0, Dur(260)) { BeginTime = delay, EasingFunction = ease });
    }

    void Row_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is RowVm { Card: { } card }) ScriptRunner.Run(card);
    }

    void Row_MouseMove(object sender, MouseEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not RowVm row) return;
        var i = _rows.IndexOf(row);
        if (i != _selected) Select(i, scroll: false);
    }

    static CardVm? CardOfMenu(object sender) =>
        ((sender as MenuItem)?.Parent as ContextMenu)?.PlacementTarget is FrameworkElement fe
            ? (fe.DataContext as RowVm)?.Card
            : null;

    void Menu_Opened(object sender, RoutedEventArgs e) => _dialogOpen = true;
    void Menu_Closed(object sender, RoutedEventArgs e) => _dialogOpen = false;

    void Fav_Click(object sender, RoutedEventArgs e)
    {
        if (CardOfMenu(sender) is not { } card || !CanSave()) return;
        card.Entry.Favorite = !card.Entry.Favorite;
        if (!Save()) { card.Entry.Favorite = !card.Entry.Favorite; return; }
        BuildCards();
    }

    void Admin_Click(object sender, RoutedEventArgs e)
    {
        if (CardOfMenu(sender) is { } card) ScriptRunner.Run(card, forceAdmin: true);
    }

    void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (CardOfMenu(sender) is not { } card || !CanSave()) return;
        var index = _config.Scripts.IndexOf(card.Entry);
        if (index < 0) return;
        _config.Scripts.RemoveAt(index);
        if (!Save()) { _config.Scripts.Insert(index, card.Entry); return; }
        BuildCards();
    }

    void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files) AddPaths(files, "Allmänt");
    }

    // ---------- inställningar och lägg till ----------

    void Settings_Click(object sender, RoutedEventArgs e) => ToggleOverlay(_settingsView, () => _settingsView?.Rebuild());

    void Add_Click(object sender, RoutedEventArgs e) => ToggleOverlay(_addView, () => _addView?.Reset());

    void ToggleOverlay(UIElement? view, Action prepare)
    {
        if (_overlay && ReferenceEquals(SettingsHost.Content, view)) { ShowOverlay(null); return; }
        prepare();
        ShowOverlay(view);
    }

    /// <summary>Visar inställningar eller Lägg till i stället för sök och lista. Null går tillbaka till listan.</summary>
    void ShowOverlay(UIElement? view)
    {
        _overlay = view is not null;
        SearchBar.Visibility = ListScroll.Visibility = _overlay ? Visibility.Collapsed : Visibility.Visible;
        SettingsHost.Visibility = _overlay ? Visibility.Visible : Visibility.Collapsed;
        SettingsHost.Content = view;
        if (IsOpen && !_closing) ApplyHeight();
        if (!_overlay) SearchBox.Focus();
    }

    void PickFiles(string category)
    {
        var dlg = new OpenFileDialog
        {
            Multiselect = true,
            Title = "Välj program, genvägar eller script",
            Filter = "Program, genvägar och script|*.exe;*.lnk;*.ps1;*.py;*.pyw;*.bat;*.cmd|Alla filer|*.*",
        };
        _dialogOpen = true;   // dialogen tar fokus, och panelen ska inte stängas av det
        try { if (dlg.ShowDialog(this) == true) AddPaths(dlg.FileNames, category); }
        finally { _dialogOpen = false; Activate(); }
    }

    void PickFolder(string category)
    {
        using var dlg = new Forms.FolderBrowserDialog { Description = "Välj en mapp att lägga till", UseDescriptionForTitle = true };
        _dialogOpen = true;
        try
        {
            if (dlg.ShowDialog(new Win32Owner(new WindowInteropHelper(this).Handle)) == Forms.DialogResult.OK)
                AddPaths(new[] { dlg.SelectedPath }, category);
        }
        finally { _dialogOpen = false; Activate(); }
    }

    void AddUrl(string url, string category)
    {
        url = url.Trim();
        if (url.Length == 0) return;
        if (!url.Contains("://")) url = "https://" + url;
        var name = Uri.TryCreate(url, UriKind.Absolute, out var u) ? u.Host.Replace("www.", "") : url;
        AddEntries(new[] { new ScriptEntry { Name = name, Kind = ScriptKind.Url, Path = url, Category = category } });
    }

    void AddPaths(IEnumerable<string> paths, string category) =>
        AddEntries(paths.Select(f => new ScriptEntry
        {
            Name = EntryName(f),
            Kind = CommandBuilder.GuessKind(f),
            Path = f,
            Category = string.IsNullOrWhiteSpace(category) ? "Allmänt" : category.Trim(),
        }).ToList());

    /// <summary>Mappens eller filens namn. En enhetsrot som "C:\" har inget namn, så då används själva sökvägen.</summary>
    static string EntryName(string path)
    {
        var name = Directory.Exists(path)
            ? Path.GetFileName(path.TrimEnd('\\', '/'))
            : Path.GetFileNameWithoutExtension(path);
        return string.IsNullOrWhiteSpace(name) ? path : name;
    }

    void AddEntries(IReadOnlyCollection<ScriptEntry> entries)
    {
        if (entries.Count == 0 || !CanSave()) return;
        var before = _config.Scripts.Count;
        _config.Scripts.AddRange(entries);
        if (!Save()) { _config.Scripts.RemoveRange(before, entries.Count); return; }
        BuildCards();
        _addView?.ShowMessage(entries.Count == 1 ? $"Lade till {entries.First().Name}" : $"Lade till {entries.Count} script");
    }

    sealed class Win32Owner : Forms.IWin32Window
    {
        public Win32Owner(IntPtr handle) { Handle = handle; }
        public IntPtr Handle { get; }
    }

    void OpenJson()
    {
        OpenInEditor(_configPath);
        CloseAnimated();
    }

    /// <summary>Öppnar filen i det program som är kopplat till .json, och annars i Anteckningar. Kastar aldrig.</summary>
    public static void OpenInEditor(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch
        {
            try { Process.Start("notepad.exe", $"\"{path}\""); }
            catch { /* finns inte ens Anteckningar går det inte att göra mer */ }
        }
    }

    // ---------- tangentbord ----------

    void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape:
                if (_overlay) ShowOverlay(null);
                else if (SearchBox.Text.Length > 0) SearchBox.Clear();
                else CloseAnimated();
                e.Handled = true;
                break;
            case Key.Down when !_overlay:
                Select(ListBuilder.Move(_rows, _selected, +1), scroll: true);
                e.Handled = true;
                break;
            case Key.Up when !_overlay:
                Select(ListBuilder.Move(_rows, _selected, -1), scroll: true);
                e.Handled = true;
                break;
            case Key.Enter when !_overlay:
                if (SelectedCard is { } card) ScriptRunner.Run(card, forceAdmin: Keyboard.Modifiers.HasFlag(ModifierKeys.Control));
                e.Handled = true;
                break;
        }
    }

    // ---------- visa / dölj ----------

    public void Toggle()
    {
        if (IsOpen && !_closing) { CloseAnimated(); return; }
        OpenTiming.Begin(OpenTiming.SinceCurrentMessage());   // anropas från klicket eller snabbtangenten
        OpenAnimated();
    }

    /// <summary>Fast höjd, eller med dold rullist så hög som listan kräver (högst skärmens höjd). Nederkanten ligger kvar.</summary>
    void ApplyHeight()
    {
        var k = ThemeService.ScaleFactor(_config.Settings.Scale);
        var h = MaxPanelHeight * k;
        if (_config.Settings.HideScrollbar && !_overlay)
        {
            Root.Measure(new Size(Width, double.PositiveInfinity));
            h = Math.Max(Root.DesiredSize.Height, 220 * k);
        }
        var wa = new PxRect(_workArea.Left, _workArea.Top, _workArea.Right, _workArea.Bottom);
        var place = PanelPlacement.Compute(wa, _panelScale, h, PanelGap);
        Height = place.Height;
        Top = place.Top;
    }

    void Position()
    {
        NativeMethods.GetCursorPos(out var pt);
        var screen = Forms.Screen.FromPoint(new System.Drawing.Point(pt.X, pt.Y));
        var wa = _workArea = screen.WorkingArea;

        // Räkna med skalningen för skärmen panelen öppnas på, inte den den låg på senast. Har skärmarna olika skalning
        // flyttas den dolda panelen dit först, så att Windows och WPF byter skalning innan läget räknas ut och
        // panelen visas – inte mitt i glidningen.
        _panelScale = NativeMethods.ScaleAt(wa.Left + wa.Width / 2, wa.Top + wa.Height / 2);

        // Glidningen när panelen stängdes håller kvar Left på förra skärmen. Så länge den gör det skriver WPF tillbaka
        // det läget vid varje ändring, och panelen hoppar tillbaka dit och får den skärmens skalning igen.
        BeginAnimation(LeftProperty, null);
        if (Math.Abs(VisualTreeHelper.GetDpi(this).DpiScaleX - _panelScale) > 0.01)
        {
            int mx = wa.Left + wa.Width / 4, my = wa.Top + wa.Height / 4;
            NativeMethods.MoveTo(new WindowInteropHelper(this).EnsureHandle(), mx, my);
            // WPF uppdaterar inte heller Left och Top efter flytten, och skulle annars skriva tillbaka sina gamla värden.
            Left = mx / _panelScale;
            Top = my / _panelScale;
        }

        ApplyHeight();
        _targetLeft = PanelPlacement.Compute(new PxRect(wa.Left, wa.Top, wa.Right, wa.Bottom), _panelScale, Height, PanelGap).Left;

        // Finns en skärm till vänster skulle panelen synas där under glidningen, så då glider den kort.
        var hasLeftNeighbour = Forms.Screen.AllScreens.Any(s => s != screen && s.Bounds.Right == screen.Bounds.Left);
        _slide = hasLeftNeighbour ? 36 : Width + PanelGap;
    }

    public void OpenAnimated()
    {
        if (IsOpen && !_closing) return;
        if (!OpenTiming.Running) OpenTiming.Begin(-1);
        IsOpen = true;
        _closing = false;
        _button?.SetActive(true);

        if (_overlay) ShowOverlay(null);
        Position();
        OpenTiming.Mark("läge");
        SearchBox.Clear();
        Refresh();   // bygger om raderna så att de tonar in igen
        OpenTiming.Mark("lista");

        BeginAnimation(LeftProperty, null);
        Root.BeginAnimation(OpacityProperty, null);
        Left = _targetLeft - _slide;
        Root.Opacity = AnimFactor == 0 ? 1 : 0;
        Show();
        OpenTiming.Mark("visa");
        var hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.RoundCorners(hwnd);

        if (AnimFactor == 0)
        {
            Left = _targetLeft;
        }
        else
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            BeginAnimation(LeftProperty, new DoubleAnimation(_targetLeft - _slide, _targetLeft, Dur(SlideMs)) { EasingFunction = ease });
            Root.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, Dur(150)));
        }

        Activate();
        NativeMethods.ForceForeground(hwnd);
        SearchBox.Focus();
        Keyboard.Focus(SearchBox);
        OpenTiming.Mark("fokus");

        // Mätningen slutar när den andra bildrutan efter visningen ritas, då syns panelen på skärmen.
        var frames = 0;
        void OnFrame(object? s, EventArgs e)
        {
            if (++frames == 1) { OpenTiming.Mark("bild1"); return; }
            CompositionTarget.Rendering -= OnFrame;
            OpenTiming.End();
        }
        CompositionTarget.Rendering += OnFrame;
    }

    public void CloseAnimated()
    {
        if (!IsOpen || _closing) return;
        _closing = true;
        _button?.SetActive(false);

        void Finish()
        {
            if (!_closing) return;   // öppnades igen under tiden
            Hide();
            IsOpen = false;
            _closing = false;
        }

        if (AnimFactor == 0) { Finish(); return; }

        var ease = new CubicEase { EasingMode = EasingMode.EaseIn };
        var slide = new DoubleAnimation(Left, _targetLeft - _slide, Dur(170)) { EasingFunction = ease };
        slide.Completed += (_, _) => Finish();
        BeginAnimation(LeftProperty, slide);
        Root.BeginAnimation(OpacityProperty, new DoubleAnimation(Root.Opacity, 0, Dur(150)));
    }

    void Window_Deactivated(object sender, EventArgs e)
    {
        if (IsOpen && !_closing && !_dialogOpen) CloseAnimated();
    }

    // ---------- felmeddelande ----------

    public void ShowError(string text)
    {
        ErrorText.Text = text;
        ErrorBar.Visibility = Visibility.Visible;
    }

    void HideError() => ErrorBar.Visibility = Visibility.Collapsed;

    protected override void OnClosed(EventArgs e)
    {
        _watcher?.Dispose();
        _button?.Close();
        if (_hotkeyOk) NativeMethods.UnregisterHotKey(new WindowInteropHelper(this).Handle, HotkeyId);
        base.OnClosed(e);
    }
}
