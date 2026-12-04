using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using ToolBox.Services;

namespace ToolBox.Models;

public enum RunState { Idle, Running, Done, Failed, Started }

/// <summary>Ett script som det visas i listan.</summary>
public sealed class CardVm : INotifyPropertyChanged
{
    RunState _state;

    public CardVm(ScriptEntry entry, ImageSource? image)
    {
        Entry = entry;
        IconImage = image;

        if (image is not null) return;
        var name = string.IsNullOrWhiteSpace(entry.Icon) ? IconCatalog.DefaultFor(entry.Kind) : entry.Icon;
        IconGeometry = IconCatalog.GetGeometry(name);
        if (IconGeometry is null) IconText = entry.Icon;
    }

    public ScriptEntry Entry { get; }
    public string Name => Entry.Name;
    public string Category => Entry.Category;
    public bool IsFavorite => Entry.Favorite;

    public string KindTag => Entry.Kind switch
    {
        ScriptKind.PowerShell => "ps1",
        ScriptKind.Python => "py",
        ScriptKind.Batch => "bat",
        ScriptKind.Folder => "dir",
        ScriptKind.Url => "url",
        _ => "exe",
    };

    public ImageSource? IconImage { get; }
    public string IconText { get; } = "";
    public Geometry? IconGeometry { get; }

    public Visibility ImageVisibility => IconImage is null ? Visibility.Collapsed : Visibility.Visible;
    public Visibility TextVisibility => IconText.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    public Visibility PathVisibility => IconGeometry is null ? Visibility.Collapsed : Visibility.Visible;

    public RunState State
    {
        get => _state;
        set
        {
            if (_state != value)
            {
                _state = value;
                OnChanged();
                OnChanged(nameof(IsRunning));
                OnChanged(nameof(IsDone));
                OnChanged(nameof(IsStarted));
                OnChanged(nameof(IsFailed));
            }
            if (Successor is { } next) next.State = value;
        }
    }

    /// <summary>
    /// Kortet som ersatte det här när listan byggdes om. ScriptRunner håller kvar det gamla kortet tills
    /// processen avslutas, så varje ny status skickas vidare hit, även genom flera ombyggnader.
    /// </summary>
    public CardVm? Successor { get; private set; }

    /// <summary>Tar över statusen från kortet som det här ersätter och tar emot dess framtida statusändringar.</summary>
    public void AdoptStateFrom(CardVm old)
    {
        if (ReferenceEquals(old, this)) return;
        State = old.State;
        old.Successor = this;
    }

    public bool IsRunning => _state == RunState.Running;
    public bool IsStarted => _state == RunState.Started;
    public bool IsDone => _state == RunState.Done;
    public bool IsFailed => _state == RunState.Failed;

    public event PropertyChangedEventHandler? PropertyChanged;
    void OnChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>En rad i listan: antingen en kategorirubrik eller ett script.</summary>
public sealed class RowVm : INotifyPropertyChanged
{
    bool _selected;

    public RowVm(string label) { Label = label; }
    public RowVm(CardVm card) { Card = card; Label = card.Name; }

    public string Label { get; }
    public CardVm? Card { get; }
    public bool IsHeader => Card is null;
    public Visibility HeaderVisibility => IsHeader ? Visibility.Visible : Visibility.Collapsed;
    public Visibility ItemVisibility => IsHeader ? Visibility.Collapsed : Visibility.Visible;

    public bool IsSelected
    {
        get => _selected;
        set
        {
            if (_selected == value) return;
            _selected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
