using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ToolBox.Services;

namespace ToolBox.Views;

/// <summary>Vyn Lägg till: filväljare för program, genvägar och script, mappväljare och webbadress.</summary>
public sealed class AddView : ScrollViewer
{
    readonly Action<string> _pickFiles;
    readonly Action<string> _pickFolder;
    readonly Action<string, string> _addUrl;
    readonly Action _back;

    TextBox _category = null!;
    TextBox _url = null!;
    TextBlock _message = null!;

    public AddView(Action<string> pickFiles, Action<string> pickFolder, Action<string, string> addUrl, Action back)
    {
        _pickFiles = pickFiles;
        _pickFolder = pickFolder;
        _addUrl = addUrl;
        _back = back;
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        Reset();
    }

    /// <summary>Bygger om vyn med tomma fält.</summary>
    public void Reset()
    {
        var root = new StackPanel { Margin = new Thickness(22, 0, 14, 16) };
        root.Children.Add(Header());

        root.Children.Add(Heading("Kategori"));
        _category = Field("Allmänt");
        root.Children.Add(Frame(_category));
        root.Children.Add(Hint("Nya script hamnar i den här gruppen. Du kan ändra den senare i scripts.json."));

        root.Children.Add(Heading("Lägg till"));
        root.Children.Add(BigButton("Program, genväg eller script…", "exe, lnk, ps1, py, bat och fler", () => _pickFiles(CategoryText())));
        root.Children.Add(BigButton("Mapp…", "Öppnas i Utforskaren", () => _pickFolder(CategoryText())));

        root.Children.Add(Heading("Webbadress"));
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _url = Field("");
        var urlFrame = Frame(_url);
        var add = SmallButton("Lägg till", AddUrl);
        Grid.SetColumn(add, 1);
        row.Children.Add(urlFrame);
        row.Children.Add(add);
        root.Children.Add(row);
        _url.KeyDown += (_, e) => { if (e.Key == Key.Enter) { AddUrl(); e.Handled = true; } };

        _message = new TextBlock { FontSize = 13.5, Margin = new Thickness(2, 18, 0, 0), TextWrapping = TextWrapping.Wrap };
        _message.SetResourceReference(TextBlock.ForegroundProperty, "AccentSoft");
        root.Children.Add(_message);

        root.Children.Add(Hint("Tips: du kan också redigera scripts.json direkt (knappen i inställningarna). Där går det att välja ikon, argument, arbetsmapp och att dölja fönstret."));
        Content = root;
    }

    public void ShowMessage(string text) => _message.Text = "✓  " + text;

    string CategoryText() => string.IsNullOrWhiteSpace(_category.Text) ? "Allmänt" : _category.Text.Trim();

    void AddUrl()
    {
        if (string.IsNullOrWhiteSpace(_url.Text)) return;
        if (!CommandBuilder.TryWebAddress(_url.Text, out var address, allowBareHost: true))
        {
            _message.Text = CommandBuilder.WebAddressError;
            _url.Focus();
            return;
        }
        _addUrl(address!.AbsoluteUri, CategoryText());
        _url.Clear();
    }

    // ---------- byggstenar ----------

    UIElement Header()
    {
        var grid = new Grid { Height = 66 };
        var title = new TextBlock
        {
            Text = "Lägg till", FontSize = 21, FontFamily = (FontFamily)FindResource("UiFontSemi"),
            VerticalAlignment = VerticalAlignment.Center,
        };
        title.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");

        var x = new TextBlock { Text = "✕", FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        x.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
        var close = new Button
        {
            Style = (Style)FindResource("CardButton"), Content = x, Width = 32, Height = 32,
            HorizontalAlignment = HorizontalAlignment.Right, ToolTip = "Tillbaka", Background = Brushes.Transparent,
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

    TextBlock Hint(string text)
    {
        var t = new TextBlock { Text = text, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 8, 0, 0) };
        t.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
        return t;
    }

    TextBox Field(string text)
    {
        var box = new TextBox
        {
            Text = text, BorderThickness = new Thickness(0), Background = Brushes.Transparent,
            Padding = new Thickness(12, 9, 12, 9), FontSize = 14,
        };
        box.SetResourceReference(Control.ForegroundProperty, "TextBrush");
        box.SetResourceReference(TextBoxBase.CaretBrushProperty, "AccentBrush");
        return box;
    }

    Border Frame(TextBox box)
    {
        var frame = new Border { CornerRadius = new CornerRadius(9), Child = box, Margin = new Thickness(0, 0, 8, 0) };
        frame.SetResourceReference(Border.BackgroundProperty, "TileBrush");
        return frame;
    }

    Button BigButton(string title, string subtitle, Action click)
    {
        var name = new TextBlock { Text = title, FontSize = 15, FontFamily = (FontFamily)FindResource("UiFontSemi") };
        name.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        var sub = new TextBlock { Text = subtitle, FontSize = 12.5, Margin = new Thickness(0, 2, 0, 0) };
        sub.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
        var text = new StackPanel { Margin = new Thickness(16, 12, 16, 12) };
        text.Children.Add(name);
        text.Children.Add(sub);

        var button = new Button { Style = (Style)FindResource("CardButton"), Content = text, Margin = new Thickness(0, 0, 0, 8), HorizontalContentAlignment = HorizontalAlignment.Left };
        button.Click += (_, _) => click();
        return button;
    }

    Button SmallButton(string label, Action click)
    {
        var text = new TextBlock { Text = label, FontSize = 14, Margin = new Thickness(16, 9, 16, 9) };
        text.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        var button = new Button { Style = (Style)FindResource("CardButton"), Content = text };
        button.Click += (_, _) => click();
        return button;
    }
}
