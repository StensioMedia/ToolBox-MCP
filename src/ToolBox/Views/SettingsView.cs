using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ToolBox.Models;
using ToolBox.Services;

namespace ToolBox.Views;

/// <summary>Inställningsmenyn. Byggs i kod och läser alla färger från samma resurser som resten av panelen.</summary>
public sealed class SettingsView : ScrollViewer
{
    readonly Func<Settings> _get;
    readonly Action<Action<Settings>> _change;
    readonly Action _openJson;
    readonly Action _back;

    static readonly (string Value, string Label)[] Scales = { ("90", "90 %"), ("100", "100 %"), ("110", "110 %") };
    static (string Value, string Label)[] Widths => [ ("420", UiText.Get("Narrow")), ("480", UiText.Get("Normal")), ("560", UiText.Get("Wide")) ];
    static (string Value, string Label)[] Animations => [ ("Off", UiText.Get("Off")), ("Fast", UiText.Get("Fast")), ("Normal", UiText.Get("Normal")), ("Slow", UiText.Get("Slow")) ];

    static (string Hex, string Tip)[] Swatches =>
    [
        ("", UiText.Get("DefaultBlue")), ("windows", UiText.Get("WindowsAccent")),
        ("#A78BFA", UiText.Get("Purple")), ("#F472B6", UiText.Get("Pink")), ("#FB7185", UiText.Get("Coral")),
        ("#FBBF24", UiText.Get("Yellow")), ("#4ADE80", UiText.Get("Green")), ("#2DD4BF", UiText.Get("Turquoise")),
    ];

    public SettingsView(Func<Settings> get, Action<Action<Settings>> change, Action openJson, Action back)
    {
        _get = get;
        _change = change;
        _openJson = openJson;
        _back = back;
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        Rebuild();
    }

    public void Rebuild()
    {
        var s = _get();
        var root = new StackPanel { Margin = new Thickness(22, 0, 14, 16) };

        root.Children.Add(Header());

        root.Children.Add(Heading(UiText.Get("Language")));
        root.Children.Add(Choice([("auto", UiText.Get("Automatic")), ("sv", UiText.Get("Swedish")), ("en", UiText.Get("English"))],
            s.Language is "sv" or "en" ? s.Language : "auto", v => _change(x => x.Language = v)));

        root.Children.Add(Heading(UiText.Get("Size")));
        root.Children.Add(Choice(Scales, s.Scale.ToString(), v => _change(x => x.Scale = int.Parse(v))));

        root.Children.Add(Heading(UiText.Get("Accent")));
        root.Children.Add(AccentRow(s));

        root.Children.Add(Heading(UiText.Get("Width")));
        root.Children.Add(Choice(Widths, s.PanelWidth.ToString(), v => _change(x => x.PanelWidth = int.Parse(v))));

        root.Children.Add(Heading(UiText.Get("Animations")));
        root.Children.Add(Choice(Animations, s.Animation, v => _change(x => x.Animation = v)));

        root.Children.Add(Heading(UiText.Get("List")));
        root.Children.Add(ToggleRow(UiText.Get("HideScroll"), s.HideScrollbar, v => _change(x => x.HideScrollbar = v)));

        root.Children.Add(Heading(UiText.Get("System")));
        root.Children.Add(HotkeyRow(s));
        root.Children.Add(ToggleRow(UiText.Get("ShowButton"), s.ShowButton, v => _change(x => x.ShowButton = v)));
        root.Children.Add(ToggleRow(UiText.Get("EmbedButton"), s.EmbedButton, v => _change(x => x.EmbedButton = v)));
        root.Children.Add(ToggleRow(UiText.Get("StartWindows"), s.Autostart, v => _change(x => x.Autostart = v)));
        root.Children.Add(JsonButton());

        Content = root;
    }

    // ---------- byggstenar ----------

    UIElement Header()
    {
        var grid = new Grid { Height = 66 };
        var title = new TextBlock
        {
            Text = UiText.Get("Settings"), FontSize = 21, FontFamily = (FontFamily)FindResource("UiFontSemi"),
            VerticalAlignment = VerticalAlignment.Center,
        };
        title.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");

        var x = new TextBlock { Text = "✕", FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        x.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
        var close = new Button
        {
            Style = (Style)FindResource("CardButton"), Content = x, Width = 32, Height = 32,
            HorizontalAlignment = HorizontalAlignment.Right, ToolTip = UiText.Get("Back"), Background = Brushes.Transparent,
        };
        close.Click += (_, _) => _back();

        grid.Children.Add(title);
        grid.Children.Add(close);
        return grid;
    }

    TextBlock Heading(string text)
    {
        var t = new TextBlock
        {
            Text = text.ToUpperInvariant(), FontSize = 11.5, FontWeight = FontWeights.Bold,
            Margin = new Thickness(2, 16, 0, 8),
        };
        t.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
        return t;
    }

    UIElement Choice((string Value, string Label)[] options, string current, Action<string> onPick)
    {
        var panel = new WrapPanel();
        var group = "g" + Guid.NewGuid().ToString("N");
        foreach (var (value, label) in options)
        {
            var rb = new RadioButton
            {
                Content = label, GroupName = group, Tag = value, IsChecked = value == current,
                Style = (Style)FindResource("TabPill"),
            };
            rb.Checked += (_, _) => onPick(value);
            panel.Children.Add(rb);
        }
        return panel;
    }

    UIElement AccentRow(Settings s)
    {
        var panel = new WrapPanel();
        foreach (var (hex, tip) in Swatches)
        {
            var selected = string.Equals(s.Accent ?? "", hex, StringComparison.OrdinalIgnoreCase);
            var dot = new Ellipse { Width = 24, Height = 24 };
            if (hex == "") dot.Fill = new SolidColorBrush(ThemeService.DefaultAccent);
            else if (hex == "windows") dot.Fill = new SolidColorBrush(ThemeService.SystemAccent());
            else dot.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));

            var content = new Grid { Width = 24, Height = 24, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            content.Children.Add(dot);
            if (hex == "windows")
                content.Children.Add(new TextBlock
                {
                    Text = "W", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                });

            var ring = new Border
            {
                Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Margin = new Thickness(0, 0, 6, 6),
                BorderThickness = new Thickness(2), Background = Brushes.Transparent, Cursor = Cursors.Hand,
                BorderBrush = Brushes.Transparent, Child = content, ToolTip = tip,
            };
            if (selected) ring.SetResourceReference(Border.BorderBrushProperty, "TextBrush");
            var value = hex;
            ring.MouseLeftButtonUp += (_, _) => _change(x => x.Accent = value);
            panel.Children.Add(ring);
        }
        return panel;
    }

    UIElement ToggleRow(string label, bool on, Action<bool> onChange)
    {
        var grid = new Grid { Margin = new Thickness(2, 5, 0, 5) };
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var text = new TextBlock { Text = label, FontSize = 14, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        text.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");

        var sw = new ToggleButton { Style = (Style)FindResource("Switch"), IsChecked = on, Margin = new Thickness(12, 0, 0, 0) };
        sw.Click += (_, _) => onChange(sw.IsChecked == true);

        grid.Children.Add(text);
        Grid.SetColumn(sw, 1);
        grid.Children.Add(sw);
        return grid;
    }

    UIElement HotkeyRow(Settings s)
    {
        var grid = new Grid { Margin = new Thickness(2, 0, 0, 6) };
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var label = new TextBlock { Text = UiText.Get("Hotkey"), FontSize = 14, VerticalAlignment = VerticalAlignment.Center };
        label.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");

        var box = new TextBox
        {
            Text = s.Hotkey, IsReadOnly = true, BorderThickness = new Thickness(0), Background = Brushes.Transparent,
            Padding = new Thickness(12, 6, 12, 6), MinWidth = 150, TextAlignment = TextAlignment.Center,
            Cursor = Cursors.Hand, ToolTip = UiText.Get("HotkeyTip"), FontSize = 14,
        };
        box.SetResourceReference(Control.ForegroundProperty, "TextBrush");
        box.SetResourceReference(TextBoxBase.CaretBrushProperty, "TextBrush");
        box.GotKeyboardFocus += (_, _) => box.Text = UiText.Get("HotkeyPrompt");
        box.LostKeyboardFocus += (_, _) => box.Text = _get().Hotkey;
        box.PreviewKeyDown += (_, e) =>
        {
            var key = e.Key is Key.System ? e.SystemKey : e.Key;
            var m = Keyboard.Modifiers;

            // Tab och Shift+Tab flyttar fokus som vanligt, så att man kan lämna fältet med tangentbordet.
            if (key == Key.Tab && (m & ~ModifierKeys.Shift) == ModifierKeys.None) return;

            e.Handled = true;
            if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift
                or Key.LWin or Key.RWin or Key.None or Key.DeadCharProcessed or Key.Escape) return;
            if (key == Key.F4 && m.HasFlag(ModifierKeys.Alt)) return;   // Alt+F4 stänger fönster och får aldrig bli en genväg

            var parts = new List<string>();
            if (m.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
            if (m.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
            if (m.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
            // Keyboard.Modifiers räknar inte alltid med Win-tangenten, så den läses direkt.
            if (m.HasFlag(ModifierKeys.Windows) || Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin)) parts.Add("Win");
            parts.Add(key.ToString());

            // HotkeyParser avgör vad som är en giltig genväg (t.ex. inte Shift ensam, som skulle ta över vanlig skrift).
            var text = string.Join("+", parts);
            if (HotkeyParser.Parse(text) is null) return;
            _change(x => x.Hotkey = text);
        };

        var frame = new Border { CornerRadius = new CornerRadius(9), Child = box };
        frame.SetResourceReference(Border.BackgroundProperty, "TileBrush");

        grid.Children.Add(label);
        Grid.SetColumn(frame, 1);
        grid.Children.Add(frame);
        return grid;
    }

    UIElement JsonButton()
    {
        var text = new TextBlock { Text = UiText.Get("OpenConfig"), FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 10) };
        text.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        var button = new Button { Style = (Style)FindResource("CardButton"), Content = text, Margin = new Thickness(0, 16, 0, 0) };
        button.Click += (_, _) => _openJson();
        return button;
    }
}
