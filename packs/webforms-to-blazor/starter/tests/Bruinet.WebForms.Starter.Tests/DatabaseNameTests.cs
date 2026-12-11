using Xunit;

namespace Bruinet.WebForms.Starter.Tests;

/// <summary>The option <c>--database old=new</c>: the build copy's app gets a database of its own, and the source
/// is not changed.</summary>
public sealed class DatabaseNameTests : IDisposable
{
    private const string Old = "Shop.CatalogDb";
    private const string New = "Shop2.CatalogDb";

    private const string WebConfig = """
        <configuration>
          <connectionStrings>
            <add name="Catalog" connectionString="Data Source=(localdb)\MSSQLLocalDB; Initial Catalog=Shop.CatalogDb; Integrated Security=True;" providerName="System.Data.SqlClient" />
            <add name="Other" connectionString="Server=.; Database=Shop.CatalogDb_Log" />
          </connectionStrings>
        </configuration>
        """;

    private readonly string _root = Directory.CreateTempSubdirectory("starter-database-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void The_connection_string_that_names_the_database_names_the_new_one()
    {
        var text = DatabaseName.InWebConfig("Web.config", WebConfig, Old, New);

        Assert.Contains("Initial Catalog=Shop2.CatalogDb;", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Initial Catalog=Shop.CatalogDb;", text, StringComparison.Ordinal);
        Assert.Contains("Database=Shop.CatalogDb_Log", text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_database_no_connection_string_names_is_refused()
    {
        var error = Assert.Throws<StarterException>(() => DatabaseName.InWebConfig("Web.config", WebConfig, "Nothing", New));

        Assert.Contains("Nothing", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_scripts_use_line_names_the_new_database_and_the_rest_is_as_it_was()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_root, "build", "Models")).FullName;
        var script = Path.Combine(folder, "a.Sequence.sql");
        File.WriteAllText(script, "\r\nUSE [Shop.CatalogDb]\r\nCREATE SEQUENCE [dbo].[a]\r\n");
        var other = Path.Combine(folder, "b.sql");
        File.WriteAllText(other, "USE [Shop.CatalogDb_Log]\r\nGO\r\n");

        var changed = DatabaseName.InScripts(Path.Combine(_root, "build"), Old, New);

        Assert.Equal([script], changed);
        Assert.Equal("\r\nUSE [Shop2.CatalogDb]\r\nCREATE SEQUENCE [dbo].[a]\r\n", File.ReadAllText(script));
        Assert.Equal("USE [Shop.CatalogDb_Log]\r\nGO\r\n", File.ReadAllText(other));
    }
}
