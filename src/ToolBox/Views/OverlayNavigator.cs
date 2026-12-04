using System.Windows;

namespace ToolBox.Views;

internal sealed class OverlayNavigator(MainWindow window)
{
    public bool IsOpen { get; private set; }

    public void Toggle(UIElement? view, Action prepare)
    {
        if (IsOpen && ReferenceEquals(window.SettingsHost.Content, view)) { Show(null); return; }
        prepare();
        Show(view);
    }

    /// <summary>Visar inställningar eller Lägg till i stället för sök och lista. Null går tillbaka till listan.</summary>
    public void Show(UIElement? view)
    {
        IsOpen = view is not null;
        window.SearchBar.Visibility = window.ListScroll.Visibility = IsOpen ? Visibility.Collapsed : Visibility.Visible;
        window.SettingsHost.Visibility = IsOpen ? Visibility.Visible : Visibility.Collapsed;
        window.SettingsHost.Content = view;
        window.ResizeIfOpen();
        if (!IsOpen) window.SearchBox.Focus();
    }
}
