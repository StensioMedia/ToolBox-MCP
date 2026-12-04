using System.Security.Cryptography;
using ToolBox.Services;

namespace ToolBox.Catalog;

public sealed record Entry(string Name, string Category, string Kind, bool Favorite);
public sealed record Page(List<Entry> Entries, int? NextOffset);

/// <summary>Reads the same file format as the panel. Only display metadata survives a request.</summary>
public sealed class CatalogReader(string path)
{
    const int MaxBytes = 16 * 1024 * 1024;
    readonly object gate = new();
    byte[]? lastDigest;
    Entry[] entries = [];

    public Page Search(string query = "", bool favoritesOnly = false, int offset = 0, int limit = 25)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        if (limit is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(limit));
        var snapshot = Read();
        var needle = query.Trim();
        var page = new List<Entry>(limit);
        var skipped = 0;
        foreach (var entry in snapshot)
        {
            if (favoritesOnly && !entry.Favorite) continue;
            if (!entry.Name.Contains(needle, StringComparison.OrdinalIgnoreCase) &&
                !entry.Category.Contains(needle, StringComparison.OrdinalIgnoreCase)) continue;
            if (skipped < offset) { skipped++; continue; }
            if (page.Count == limit) return new(page, offset + limit);
            page.Add(entry);
        }
        return new(page, null);
    }

    Entry[] Read()
    {
        lock (gate)
        {
            // Atomic saves may replace the file while this handle completes a consistent read.
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            if (stream.Length > MaxBytes) throw new InvalidDataException("Catalog exceeds 16 MiB.");
            var digest = SHA256.HashData(stream);
            if (lastDigest is not null && digest.AsSpan().SequenceEqual(lastDigest)) return entries;
            stream.Position = 0;
            using var reader = new StreamReader(stream);
            var parsed = ConfigFormat.Parse(reader.ReadToEnd());
            if (parsed.Error is not null) throw new InvalidDataException("Invalid ToolBox catalog.");
            entries = parsed.Config.Scripts.Select(row => new Entry(row.Name, row.Category,
                row.Kind.ToString(), row.Favorite)).ToArray();
            lastDigest = digest;
            return entries;
        }
    }
}
