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
    readonly string _configPath = ConfigStore.DefaultPath;
    readonly DispatcherTimer _reloadTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    FileSystemWatcher? _watcher;
    LauncherButtonHost? _button;
    SettingsView? _settingsView;
    AddView? _addView;
    ToolBoxConfig _config = new();
    readonly ListBuilder _list = new();
    string? _hotkeyText;
    bool _hotkeyOk, _dialogOpen;
    /// <summary>Senaste inläsningen misslyckades. Då sparas ingenting, så att användarens fil inte skrivs över med en äldre eller tom lista.</summary>
    bool _configBroken;
    bool _loadedOnce;
    DateTime _ignoreWatcherUntil;

    readonly PanelAnimator _motion;
    internal OverlayNavigator Overlays { get; }
    public bool IsOpen => _motion.IsOpen;
    public ToolBoxConfig Config => _config;
    string DefaultCategory() => ConfigStore.CategoryForNewEntry(_config.Scripts, UiText.Get("General"));

    public MainWindow()
    {
        _motion = new PanelAnimator(this);
        Overlays = new OverlayNavigator(this);
        InitializeComponent();
        _reloadTimer.Tick += (_, _) => { _reloadTimer.Stop(); Reload(); };
    }

    // ---------- start ----------

    /// <summary>Skapar fönsterhandtaget utan att visa något, och registrerar genväg och bevakning.</summary>
    public void Initialize()
    {
        var hwnd = new WindowInteropHelper(this).EnsureHandle();
        HwndSource.FromHwnd(hwnd)!.AddHook(WndProc);

        _settingsView = new SettingsView(() => _config.Settings, Change, OpenJson, () => Overlays.Show(null));
        _addView = new AddView(PickFiles, PickFolder, AddUrl, () => Overlays.Show(null), DefaultCategory);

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
            _button.Close();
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
        if (parsed is null) { ShowError(UiText.Format("InvalidHotkey", _hotkeyText)); return; }
        _hotkeyOk = NativeMethods.RegisterHotKey(hwnd, HotkeyId, parsed.Value.Modifiers, parsed.Value.Vk);
        if (!_hotkeyOk) ShowError(UiText.Format("OccupiedHotkey", _hotkeyText));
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
            result = new LoadResult(new ToolBoxConfig(), UiText.Format("ReadError", e.Message));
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

    static string BrokenConfigMessage => UiText.Get("ConfigBroken");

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
            _button?.Place();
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
            ShowError(UiText.Format("WriteError", e.Message));
            return false;
        }
    }

    // ---------- utseende ----------

    void ApplyStyle()
    {
        if (UiText.Apply(_config.Settings.Language))
        {
            _addView?.Reset();
            Refresh();
        }
        ThemeService.Apply(_config.Settings);
        var k = ThemeService.ScaleFactor(_config.Settings.Scale);
        Root.LayoutTransform = new ScaleTransform(k, k);   // allt, även text, skalas lika mycket
        ListScroll.VerticalScrollBarVisibility = _config.Settings.HideScrollbar ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Auto;
        Width = Math.Clamp(_config.Settings.PanelWidth, 360, 640) * k;

        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero) NativeMethods.RoundCorners(hwnd);

        _motion.RepositionIfOpen();
        ApplyButton();
    }

    /// <summary>Visar eller döljer knappen vid aktivitetsfältet efter inställningen.</summary>
    void ApplyButton()
    {
        if (_config.Settings.ShowButton)
        {
            if (_button is null)
            {
                _button = new LauncherButtonHost(Dispatcher);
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
            _button.Show(st.EmbedButton, st.ButtonX >= 0 && st.ButtonY >= 0 ? (st.ButtonX, st.ButtonY) : null,
                st.ButtonOffsetRight >= 0 ? st.ButtonOffsetRight : null, IsOpen && !_motion.Closing);
        }
        else
        {
            _button?.Close();
            _button = null;
        }
    }

    // ---------- lista ----------

    void BuildCards()
    {
        _list.RebuildCards(_config.Scripts);
        Refresh();
    }

    internal void Refresh()
    {
        _list.Filter(SearchBox.Text);
        RowList.ItemsSource = _list.Rows;
        var shown = _list.Rows.Count(r => !r.IsHeader);
        EmptyText.Visibility = shown == 0 ? Visibility.Visible : Visibility.Collapsed;
        CountText.Text = shown == 1 ? UiText.Get("SingleScript") : UiText.Format("ScriptCount", shown);
        SearchHint.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (IsOpen && !_motion.Closing && _config.Settings.HideScrollbar) _motion.ApplyHeight();
    }

    void Select(int index, bool scroll)
    {
        _list.Select(index);
        if (_list.SelectedIndex < 0) return;
        if (scroll && RowList.ItemContainerGenerator.ContainerFromIndex(index) is FrameworkElement fe) fe.BringIntoView();
    }


    void Search_TextChanged(object sender, TextChangedEventArgs e) => Refresh();

    void Row_Loaded(object sender, RoutedEventArgs e)
    {
        var fe = (FrameworkElement)sender;
        var f = _motion.AnimFactor;
        if (f == 0 || fe.DataContext is not RowVm row)
        {
            fe.Opacity = 1;
            return;
        }

        var index = Math.Min(Math.Max(_list.Rows.IndexOf(row), 0), 14);
        var delay = TimeSpan.FromMilliseconds((index * 22 + 40) * f);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        fe.Opacity = 0;
        fe.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, _motion.Dur(240)) { BeginTime = delay });

        // Mallens egen transform är fryst, så varje rad får en ny.
        var shift = new TranslateTransform(-14, 0);
        fe.RenderTransform = shift;
        shift.BeginAnimation(TranslateTransform.XProperty,
            new DoubleAnimation(-14, 0, _motion.Dur(260)) { BeginTime = delay, EasingFunction = ease });
    }

    void Row_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is RowVm { Card: { } card }) ScriptRunner.Run(card);
    }

    void Row_MouseMove(object sender, MouseEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not RowVm row) return;
        var i = _list.Rows.IndexOf(row);
        if (i != _list.SelectedIndex) Select(i, scroll: false);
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
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files) AddPaths(files, DefaultCategory());
    }

    // ---------- inställningar och lägg till ----------

    void Settings_Click(object sender, RoutedEventArgs e) => Overlays.Toggle(_settingsView, () => _settingsView?.Rebuild());

    void Add_Click(object sender, RoutedEventArgs e) => Overlays.Toggle(_addView, () => _addView?.Reset());

    void PickFiles(string category)
    {
        var dlg = new OpenFileDialog
        {
            Multiselect = true,
            Title = UiText.Get("SelectFiles"),
            Filter = UiText.Get("FileFilter"),
        };
        _dialogOpen = true;   // dialogen tar fokus, och panelen ska inte stängas av det
        try { if (dlg.ShowDialog(this) == true) AddPaths(dlg.FileNames, category); }
        finally { _dialogOpen = false; Activate(); }
    }

    void PickFolder(string category)
    {
        using var dlg = new Forms.FolderBrowserDialog { Description = UiText.Get("SelectFolder"), UseDescriptionForTitle = true };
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
        var address = new Uri(url, UriKind.Absolute);
        var name = address.Scheme == Uri.UriSchemeMailto
            ? address.GetComponents(UriComponents.UserInfo | UriComponents.Host, UriFormat.Unescaped)
            : address.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? address.Host[4..] : address.Host;
        if (string.IsNullOrEmpty(name)) name = url;
        AddEntries(new[] { new ScriptEntry { Name = name, Kind = ScriptKind.Url, Path = url, Category = category } });
    }

    void AddPaths(IEnumerable<string> paths, string category) =>
        AddEntries(paths.Select(f => new ScriptEntry
        {
            Name = EntryName(f),
            Kind = CommandBuilder.GuessKind(f),
            Path = f,
            Category = string.IsNullOrWhiteSpace(category) ? DefaultCategory() : category.Trim(),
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
        _addView?.ShowMessage(entries.Count == 1 ? UiText.Format("AddedEntry", entries.First().Name) : UiText.Format("AddedCount", entries.Count));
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
                if (Overlays.IsOpen) Overlays.Show(null);
                else if (SearchBox.Text.Length > 0) SearchBox.Clear();
                else CloseAnimated();
                e.Handled = true;
                break;
            case Key.Down when !Overlays.IsOpen:
                Select(ListBuilder.Move(_list.Rows, _list.SelectedIndex, +1), scroll: true);
                e.Handled = true;
                break;
            case Key.Up when !Overlays.IsOpen:
                Select(ListBuilder.Move(_list.Rows, _list.SelectedIndex, -1), scroll: true);
                e.Handled = true;
                break;
            case Key.Enter when !Overlays.IsOpen:
                if (_list.SelectedCard is { } card) ScriptRunner.Run(card, forceAdmin: Keyboard.Modifiers.HasFlag(ModifierKeys.Control));
                e.Handled = true;
                break;
        }
    }

    // ---------- visa / dölj ----------

    public void Toggle()
    {
        if (IsOpen && !_motion.Closing) { CloseAnimated(); return; }
        OpenTiming.Begin(OpenTiming.SinceCurrentMessage());   // anropas från klicket eller snabbtangenten
        OpenAnimated();
    }

    public void OpenAnimated() => _motion.OpenAnimated();
    public void CloseAnimated() => _motion.CloseAnimated();
    internal void SetButtonActive(bool active) => _button?.SetActive(active);
    internal void ResizeIfOpen()
    {
        if (IsOpen && !_motion.Closing) _motion.ApplyHeight();
    }

    void Window_Deactivated(object sender, EventArgs e)
    {
        if (IsOpen && !_motion.Closing && !_dialogOpen) CloseAnimated();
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
