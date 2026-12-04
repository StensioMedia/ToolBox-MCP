using ToolBox.Models;
using ToolBox.Services;

namespace ToolBox.Tests;

public class ArchitectureTests
{
    [Fact]
    public void Both_readers_share_the_format_and_only_the_desktop_owns_the_writer()
    {
        var core = typeof(ToolBoxConfig).Assembly;
        Assert.Equal("ToolBox.Core", core.GetName().Name);
        Assert.Same(core, typeof(ConfigFormat).Assembly);
        Assert.Same(core, typeof(ToolBox.Catalog.CatalogReader).Assembly);
        Assert.NotSame(core, typeof(ConfigStore).Assembly);
        Assert.NotSame(core, typeof(CardVm).Assembly);
    }

    [Fact]
    public void Core_depends_only_on_the_base_class_library()
    {
        var dependencies = typeof(ConfigFormat).Assembly.GetReferencedAssemblies();
        Assert.All(dependencies, dependency =>
            Assert.StartsWith("System.", dependency.Name));
        Assert.DoesNotContain(dependencies, dependency =>
            dependency.Name is "System.Windows.Forms" or "System.Diagnostics.Process");
    }

    [Fact]
    public void Desktop_does_not_load_the_MCP_runtime()
    {
        Assert.DoesNotContain(typeof(CardVm).Assembly.GetReferencedAssemblies(),
            dependency => dependency.Name!.Contains("Mcp", StringComparison.OrdinalIgnoreCase)
                || dependency.Name.StartsWith("ModelContextProtocol"));
    }

    [Fact]
    public void Mcp_server_uses_the_core_without_the_desktop_or_launcher()
    {
        var names = System.Reflection.Assembly.Load("ToolBox.Mcp").GetReferencedAssemblies()
            .Select(assembly => assembly.Name).ToArray();
        Assert.Contains("ToolBox.Core", names);
        Assert.DoesNotContain("ToolBox", names);
        Assert.DoesNotContain("System.Diagnostics.Process", names);
        Assert.DoesNotContain("PresentationFramework", names);
    }

    [Fact]
    public void Catalog_results_only_expose_display_metadata()
    {
        var fields = typeof(ToolBox.Catalog.Entry).GetProperties().Select(p => p.Name).Order();
        Assert.Equal(new[] { "Category", "Favorite", "Kind", "Name" }, fields);
    }
}
