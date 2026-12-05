using Bruinet.Bridges.AspNetCore;
using Bruinet.Migrate.Bridges;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Bruinet.Bridges.Tests;

/// <summary>The ASP.NET Core part, in an app of its own on Kestrel, held to Bruinet's conformance check.</summary>
public sealed class AspNetCoreBridgeTests
{
    private const string Key = "a-test-key";

    [Fact]
    public async Task The_bridge_passes_the_conformance_check_with_a_key_and_a_build_that_is_off()
    {
        var seeds = new List<string>();
        var clock = new List<ulong?>();
        await using var on = await StartAsync(Environment(active: "1", key: Key), seeds, clock);
        await using var off = await StartAsync(Environment(active: null, key: null), seeds, clock);

        var conformance = new AppBridgeConformance(new AppBridgeClient(on.Address, Key), new AppBridgeClient(off.Address), Key, reset: true);
        var findings = conformance.Run();

        Assert.Empty(findings);
        Assert.Contains("default", seeds);
        Assert.Contains(null, clock);
    }

    [Fact]
    public async Task Without_a_key_the_bridge_passes_too_answering_this_machine()
    {
        await using var on = await StartAsync(Environment(active: "1", key: null), [], []);

        var findings = new AppBridgeConformance(new AppBridgeClient(on.Address), off: null, key: null, reset: true).Run();

        Assert.Empty(findings);
    }

    [Theory]
    [InlineData("true")]
    [InlineData("1 ")]
    [InlineData("yes")]
    public async Task Only_exactly_1_turns_the_bridge_on(string value)
    {
        await using var app = await StartAsync(Environment(active: value, key: null), [], []);

        using var client = new HttpClient();
        using var answer = await client.GetAsync(new Uri(app.Address, "/_bruinet"));

        Assert.Equal(404, (int)answer.StatusCode);
        Assert.Equal("the app", await answer.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task The_app_s_seed_failing_is_a_500_with_its_message()
    {
        await using var app = await StartAsync(Environment(active: "1", key: null), [], [], failingSeed: true);

        using var client = new HttpClient();
        using var body = new StringContent("{\"seed\": \"default\"}");
        using var answer = await client.PostAsync(new Uri(app.Address, "/_bruinet/state/reset"), body);

        Assert.Equal(500, (int)answer.StatusCode);
        Assert.Contains("the database is gone", await answer.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    private static Func<string, string?> Environment(string? active, string? key)
        => name => name switch
        {
            "BRUINET_BRIDGE" => active,
            "BRUINET_BRIDGE_KEY" => key,
            _ => null,
        };

    private static async Task<RunningApp> StartAsync(Func<string, string?> environment, List<string> seeds, List<ulong?> clock, bool failingSeed = false)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        app.UseBruinetBridge(options =>
        {
            options.Name = "test";
            options.Environment = environment;
            options.Seed("default", _ =>
            {
                if (failingSeed)
                {
                    throw new InvalidOperationException("the database is gone");
                }

                lock (seeds)
                {
                    seeds.Add("default");
                }

                return Task.CompletedTask;
            });
            options.SetClock((_, unix) =>
            {
                lock (clock)
                {
                    clock.Add(unix);
                }

                return Task.CompletedTask;
            });
        });
        app.Run(context =>
        {
            context.Response.StatusCode = context.Request.Path == "/" ? 200 : 404;
            return context.Response.WriteAsync("the app");
        });
        await app.StartAsync();
        return new RunningApp(app, new Uri(app.Urls.First()));
    }

    private sealed class RunningApp(WebApplication app, Uri address) : IAsyncDisposable
    {
        public Uri Address { get; } = address;

        public async ValueTask DisposeAsync()
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }
}
