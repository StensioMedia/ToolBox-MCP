using ToolBox.Models;

namespace ToolBox.Services;

/// <summary>Bygger listan som visas: favoriter först, därefter en grupp per kategori.</summary>
public sealed class ListBuilder
{
    public static string FavoritesLabel => UiText.Get("Favorites");

    List<CardVm> _cards = new();
    public List<RowVm> Rows { get; private set; } = new();
    public int SelectedIndex { get; private set; } = -1;
    public CardVm? SelectedCard => SelectedIndex >= 0 && SelectedIndex < Rows.Count ? Rows[SelectedIndex].Card : null;

    public void RebuildCards(IEnumerable<ScriptEntry> entries)
    {
        // De nya korten tar över status från de gamla, så att UiText.Get("Running") slutar när processen som startades från det gamla kortet avslutas.
        // Dubletter (samma namn och sökväg) får inte krascha: första träffen vinner.
        var previous = new Dictionary<(string Name, string Path), CardVm>(_cards.Count);
        foreach (var c in _cards) previous.TryAdd((c.Entry.Name, c.Entry.Path), c);
        _cards = entries.Select(s =>
        {
            var vm = new CardVm(s, IconService.Resolve(s));
            if (previous.Remove((s.Name, s.Path), out var old)) vm.AdoptStateFrom(old);
            return vm;
        }).ToList();
    }

    public void Filter(string query)
    {
        var keep = SelectedCard?.Entry;
        Rows = Build(_cards, query);
        SelectedIndex = -1;
        var wanted = keep is null ? -1 : Rows.FindIndex(r => r.Card?.Entry == keep);
        Select(wanted >= 0 ? wanted : FirstItem(Rows));
    }

    public void Select(int index)
    {
        if (SelectedIndex >= 0 && SelectedIndex < Rows.Count) Rows[SelectedIndex].IsSelected = false;
        SelectedIndex = index >= 0 && index < Rows.Count ? index : -1;
        if (SelectedIndex >= 0) Rows[SelectedIndex].IsSelected = true;
    }

    public static List<RowVm> Build(IEnumerable<CardVm> cards, string query)
    {
        var q = query.Trim();
        var matches = cards.Where(c => q.Length == 0 ||
            c.Name.Contains(q, StringComparison.CurrentCultureIgnoreCase) ||
            c.Category.Contains(q, StringComparison.CurrentCultureIgnoreCase)).ToList();

        var rows = new List<RowVm>();
        var favorites = matches.Where(c => c.IsFavorite).ToList();
        if (favorites.Count > 0)
        {
            rows.Add(new RowVm(FavoritesLabel));
            rows.AddRange(favorites.Select(c => new RowVm(c)));
        }

        var groups = matches.Where(c => !c.IsFavorite)
            .GroupBy(c => c.Category, StringComparer.CurrentCultureIgnoreCase)
            .OrderBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase);
        foreach (var g in groups)
        {
            rows.Add(new RowVm(g.Key.ToUpperInvariant()));
            rows.AddRange(g.Select(c => new RowVm(c)));
        }
        return rows;
    }

    /// <summary>Flyttar markeringen till nästa eller föregående script och hoppar över rubriker.</summary>
    public static int Move(IReadOnlyList<RowVm> rows, int current, int step)
    {
        if (rows.Count == 0) return -1;
        var i = current;
        for (var n = 0; n < rows.Count; n++)
        {
            i += step;
            if (i < 0 || i >= rows.Count) break;
            if (!rows[i].IsHeader) return i;
        }
        return current;
    }

    public static int FirstItem(IReadOnlyList<RowVm> rows)
    {
        for (var i = 0; i < rows.Count; i++) if (!rows[i].IsHeader) return i;
        return -1;
    }
}
