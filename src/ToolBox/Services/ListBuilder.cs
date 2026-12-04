using ToolBox.Models;

namespace ToolBox.Services;

/// <summary>Bygger listan som visas: favoriter först, därefter en grupp per kategori.</summary>
public static class ListBuilder
{
    public const string FavoritesLabel = "FAVORITER";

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
