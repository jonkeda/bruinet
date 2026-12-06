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
