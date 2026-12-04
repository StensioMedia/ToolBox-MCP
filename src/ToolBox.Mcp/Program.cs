using System.ComponentModel;
using System.Reflection;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ToolBox.Catalog;

var path = args switch
{
    [] => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ToolBox", "scripts.json"),
    ["--config", var file] => file,
    _ => null
};
if (string.IsNullOrWhiteSpace(path))
{
    Console.Error.WriteLine("Usage: ToolBox.Mcp [--config FILE]");
    return 2;
}

var catalog = new CatalogReader(path);
var options = new McpServerOptions
{
    ServerInfo = new Implementation { Name = "ToolBox-MCP", Version = Assembly.GetExecutingAssembly().GetName().Version!.ToString(3) },
    ToolCollection = [McpServerTool.Create(Search, new() { Name = "search_catalog" })]
};

await using var server = McpServer.Create(new StdioServerTransport(options), options);
await server.RunAsync();
return 0;

[Description("Search ToolBox entry names and categories. Results follow catalog order. Use nextOffset to continue.")]
[McpServerTool(ReadOnly = true, Idempotent = true, OpenWorld = false)]
Page Search(string query = "", bool favoritesOnly = false, int offset = 0, int limit = 25)
{
    try { return catalog.Search(query, favoritesOnly, offset, limit); }
    catch (FileNotFoundException) { throw new McpException("Catalog not found. Open ToolBox once or set --config."); }
    catch (DirectoryNotFoundException) { throw new McpException("Catalog folder not found. Open ToolBox once or set --config."); }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
    {
        throw new McpException("Cannot read the catalog. Check the file syntax, size and permissions, then retry.");
    }
    catch (ArgumentException) { throw new McpException("Expected a text query, a nonnegative offset and a limit from 1 to 100."); }
}
