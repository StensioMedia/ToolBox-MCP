using ToolBox.Catalog;
using ToolBox.Models;
using ToolBox.Services;

namespace ToolBox.Tests;

public class CatalogReaderTests
{
    [Fact]
    public void Reads_the_file_saved_by_the_desktop_and_observes_replacements()
    {
        var dir = Directory.CreateTempSubdirectory("toolbox-catalog-");
        try
        {
            var path = Path.Combine(dir.FullName, "scripts.json");
            var config = ConfigStore.CreateSample(dir.FullName);
            ConfigStore.Save(path, config);
            var reader = new CatalogReader(path);
            Assert.Equal(config.Scripts.Count, reader.Search().Entries.Count);
            var entry = config.Scripts[0];
            entry.Name = "Återställning";
            ConfigStore.Save(path, config);
            var match = Assert.Single(reader.Search("återställ", favoritesOnly: true).Entries);
            Assert.Equal(entry.Name, match.Name);
        }
        finally { dir.Delete(recursive: true); }
    }
}
