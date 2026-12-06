namespace Bruinet.Migrate.Tests;

// A migration's settings (081-Settings.json, AD-060): one reader, which refuses a key it does not know with its name.
public sealed class MigrationSettingsTests : IDisposable
{
    internal const string Example = """
        {
          "host": "localhost",
          "environment": { "remove": ["MSBUILDSDKSPATH"] },
          "bridge": { "variable": "BRUINET_BRIDGE", "on": "1", "key": "BRUINET_BRIDGE_KEY" },
          "apps": {
            "old": {
              "port": 5020,
              "setup": ["starter", "setup", "--source", "source"],
              "seed": ["starter", "seed"],
              "start": ["starter", "start", "--port", "{port}"],
              "ready": { "path": "/", "status": 200, "seconds": 180 }
            },
            "new": {
              "port": 5021,
              "build": ["dotnet", "build", "app.csproj"],
              "start": ["dotnet", "run", "--project", "app.csproj"],
              "environment": { "ASPNETCORE_URLS": "http://{host}:{port}" },
              "ready": { "path": "/favicon.ico" }
            }
          },
          "proxy": { "port": 5022, "routes": "proxy/routes.md", "form": "form.json", "name": "Shop", "seeds": ["old"] }
        }
        """;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "bruinet-settings", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void Every_part_is_read()
    {
        var settings = Read(Example);

        Assert.Equal("localhost", settings.Host);
        Assert.Equal(["MSBUILDSDKSPATH"], settings.RemovedVariables);
        Assert.Equal(new BridgeSettings("BRUINET_BRIDGE", "1", "BRUINET_BRIDGE_KEY"), settings.Bridge);
        Assert.Equal(["old", "new"], settings.Apps.Keys);
        var old = settings.Apps["old"];
        Assert.Equal((5020, "starter setup --source source", "starter seed", null), (old.Port, old.Setup?.ToString(), old.Seed?.ToString(), old.Build));
        Assert.Equal(new ReadySettings("/", 200, 180), old.Ready);
        var @new = settings.Apps["new"];
        Assert.Equal(new ReadySettings("/favicon.ico", null, 120), @new.Ready);
        Assert.Equal(["dotnet", "run", "--project", "app.csproj"], MigrationSettings.Filled(@new.Start, settings.Values(7000)));
        Assert.Equal("http://localhost:7000", MigrationSettings.Filled(@new.Environment["ASPNETCORE_URLS"], settings.Values(7000)));
        Assert.Equal(["starter", "start", "--port", "7000"], MigrationSettings.Filled(old.Start, settings.Values(7000)));
        var proxy = settings.Proxy!;
        Assert.Equal((5022, "proxy/routes.md", "form.json", "Shop"), (proxy.Port, proxy.Routes, proxy.Form, proxy.Name));
        Assert.Equal(["old"], proxy.Seeds);
        Assert.Equal(Path.Combine(_folder, "proxy", "routes.md"), settings.PathOf(proxy.Routes));
    }

    [Theory]
    [InlineData("\"host\": \"localhost\",", "\"hots\": \"localhost\",", "hots: a key the settings do not know")]
    [InlineData("\"seconds\": 180", "\"seconds\": 180, \"retries\": 3", "apps.old.ready.retries: a key the settings do not know")]
    [InlineData("\"old\": {", "\"neu\": { \"start\": [\"x\"] }, \"old\": {", "apps.neu: a key the settings do not know. Here they know old, new.")]
    [InlineData("\"name\": \"Shop\"", "\"name\": \"Shop\", \"tell\": true", "proxy.tell: a key the settings do not know")]
    public void A_key_it_does_not_know_is_refused_with_its_name(string was, string now, string message)
    {
        var error = Assert.Throws<SettingsException>(() => Read(Example.Replace(was, now, StringComparison.Ordinal)));

        Assert.Contains(message, error.Message, StringComparison.Ordinal);
        Assert.Contains("081-Settings.json", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"{port}\"]", "\"{prot}\"]", "apps.old.start: {prot} is no placeholder the settings know")]
    [InlineData("\"seeds\": [\"old\"]", "\"seeds\": [\"older\"]", "proxy.seeds: 'older' is no app of apps")]
    [InlineData("\"port\": 5020,", "\"port\": \"5020\",", "apps.old.port: not a whole number above 0")]
    [InlineData("\"start\": [\"dotnet\", \"run\", \"--project\", \"app.csproj\"],", "", "apps.new.start: missing")]
    [InlineData("\"port\": 5022,", "\"port\": 5022, \"port\": 5023,", "not JSON")]
    public void A_value_of_the_wrong_kind_is_refused_with_its_key(string was, string now, string message)
    {
        var error = Assert.Throws<SettingsException>(() => Read(Example.Replace(was, now, StringComparison.Ordinal)));

        Assert.Contains(message, error.Message, StringComparison.Ordinal);
    }

    private const string Retire = """
        "retire": {
          "copy": [".", "../../AGENTS.md"],
          "link": ["../../bruinet"],
          "move": [{ "from": "source/schema.sql", "to": "target/schema.sql" }],
          "edit": [{ "file": "units.md", "text": "| Old code | kept by D-1 |\n", "new": "" }],
          "remove": ["source"],
          "checks": [
            { "name": "build", "folder": "target", "run": ["cargo", "build"], "tries": 4 },
            { "name": "answers", "run": ["bruinet", "ask", "--app", "http://{host}:{port}"], "environment": { "MODE": "test" }, "passes": "same", "exit": 0 }
          ],
          "about": "The old app was removed here."
        },
        "proxy":
        """;

    [Fact]
    public void The_retire_part_is_read()
    {
        var retire = Read(Example.Replace("\"proxy\":", Retire, StringComparison.Ordinal)).Retire!;

        Assert.Equal([".", "../../AGENTS.md"], retire.Copy);
        Assert.Equal(["../../bruinet"], retire.Link);
        Assert.Equal([new RetireMove("source/schema.sql", "target/schema.sql")], retire.Move);
        Assert.Equal([new RetireEdit("units.md", "| Old code | kept by D-1 |\n", string.Empty)], retire.Edit);
        Assert.Equal(["source"], retire.Remove);
        Assert.Equal(("build", "target", 4, 0, null, false), (retire.Checks[0].Name, retire.Checks[0].Folder, retire.Checks[0].Tries, retire.Checks[0].Exit, retire.Checks[0].Passes, retire.Checks[0].NeedsApp));
        Assert.Equal((".", 1, "same", true), (retire.Checks[1].Folder, retire.Checks[1].Tries, retire.Checks[1].Passes, retire.Checks[1].NeedsApp));
        Assert.Equal("The old app was removed here.", retire.About);
    }

    [Theory]
    [InlineData("\"remove\": [\"source\"]", "\"removes\": [\"source\"]", "retire.removes: a key the settings do not know")]
    [InlineData("\"tries\": 4", "\"tries\": 4, \"retries\": 1", "retire.checks[0].retries: a key the settings do not know")]
    [InlineData("\"new\": \"\"", "\"new\": \"\", \"count\": 2", "retire.edit[0].count: a key the settings do not know")]
    [InlineData("\"tries\": 4", "\"tries\": 0", "retire.checks[0].tries: not a whole number above 0")]
    [InlineData("\"exit\": 0", "\"exit\": -1", "retire.checks[1].exit: not a whole number, 0 or above")]
    [InlineData("\"copy\": [\".\", \"../../AGENTS.md\"],", "", "retire.copy: missing")]
    [InlineData("{port}\"", "{prot}\"", "retire.checks[1].run: {prot} is no placeholder")]
    public void A_retire_key_the_reader_does_not_know_or_a_wrong_value_is_refused(string was, string now, string message)
    {
        var json = Example.Replace("\"proxy\":", Retire.Replace(was, now, StringComparison.Ordinal), StringComparison.Ordinal);

        var error = Assert.Throws<SettingsException>(() => Read(json));

        Assert.Contains(message, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_check_that_needs_the_new_app_needs_a_new_app()
    {
        var json = Example.Replace("\"proxy\":", Retire, StringComparison.Ordinal);
        json = System.Text.RegularExpressions.Regex.Replace(json, @",\s*""new"": \{.*?""/favicon\.ico"" \}\s*\}", string.Empty, System.Text.RegularExpressions.RegexOptions.Singleline, TimeSpan.FromSeconds(1));

        var error = Assert.Throws<SettingsException>(() => Read(json));

        Assert.Contains("retire.checks: 'answers' names {port}, and apps has no new app to start for it.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_database_is_named_by_its_variable_or_by_the_settings_and_a_name_set_here_wins()
    {
        var variable = "BRUINET_TEST_DATABASE_" + Guid.NewGuid().ToString("N");
        var json = Example
            .Replace("\"seed\": [\"starter\", \"seed\"]", "\"seed\": [\"starter\", \"seed\", \"--database\", \"{database}\"]", StringComparison.Ordinal)
            .Replace("\"proxy\":", $$"""
                "database": { "variable": "{{variable}}", "name": "Shop" },
                "retire": {
                  "copy": ["."],
                  "checks": [{ "name": "build", "run": ["cargo", "build"] }],
                  "about": "Removed.",
                  "database": { "connection": "Data Source=here; Initial Catalog={database}", "absent": ["__MigrationHistory"] }
                },
                "proxy":
                """, StringComparison.Ordinal);
        var settings = Read(json);
        var seed = settings.Apps["old"].Seed!;

        Assert.Equal(["starter", "seed", "--database", "Shop"], MigrationSettings.Filled(seed, settings.Values()));
        Assert.Empty(settings.Variables());
        Assert.Equal("Data Source=here; Initial Catalog={database}", settings.Retire!.Database!.Connection);
        Assert.Equal(["__MigrationHistory"], settings.Retire.Database.Absent);
        Environment.SetEnvironmentVariable(variable, "Other");
        try
        {
            Assert.Equal("Other", MigrationSettings.Filled(seed, settings.Values(7000))[^1]);
            var fixedHere = settings with { Database = settings.Database! with { Name = "Copy", Fixed = true } };
            Assert.Equal("Copy", MigrationSettings.Filled(seed, fixedHere.Values())[^1]);
            Assert.Equal("Copy", fixedHere.Variables()[variable]);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
        }
    }

    [Theory]
    [InlineData(false, "Initial Catalog={database}", "retire.database: the copy's database is named by the settings' database part")]
    [InlineData(true, "Initial Catalog=Shop", "retire.database.connection: it names the copy's database by {database}")]
    public void A_database_of_the_copy_needs_the_settings_database_part_and_its_name_in_the_connection(bool named, string connection, string message)
    {
        var json = Example.Replace("\"proxy\":", $$"""
            {{(named ? "\"database\": { \"variable\": \"SHOP_DATABASE\", \"name\": \"Shop\" }," : string.Empty)}}
            "retire": {
              "copy": ["."],
              "checks": [{ "name": "build", "run": ["cargo", "build"] }],
              "about": "Removed.",
              "database": { "connection": "Data Source=here; {{connection}}", "absent": [] }
            },
            "proxy":
            """, StringComparison.Ordinal);

        var error = Assert.Throws<SettingsException>(() => Read(json));

        Assert.Contains(message, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_line_that_names_the_database_without_a_database_part_is_refused_when_it_runs()
    {
        var settings = Read(Example.Replace("\"seed\": [\"starter\", \"seed\"]", "\"seed\": [\"starter\", \"{database}\"]", StringComparison.Ordinal));

        var error = Assert.Throws<SettingsException>(() => MigrationSettings.Filled(settings.Apps["old"].Seed!, settings.Values()));

        Assert.Contains("names {database}, and the settings have no database part", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_migration_without_settings_is_told_where_they_go()
    {
        Directory.CreateDirectory(Path.Combine(_folder, ".migration"));

        var error = Assert.Throws<SettingsException>(() => MigrationSettings.Of(MigrationFolder.Find(_folder)!));

        Assert.Contains("081-Settings.json: there are no settings", error.Message, StringComparison.Ordinal);
    }

    private MigrationSettings Read(string json)
    {
        var file = Path.Combine(_folder, ".migration", "020-architecture", "081-Settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, json);
        return MigrationSettings.Of(MigrationFolder.Find(_folder)!);
    }
}
