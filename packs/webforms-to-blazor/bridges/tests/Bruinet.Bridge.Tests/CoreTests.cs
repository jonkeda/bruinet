using Xunit;

namespace Bruinet.Bridges.Tests;

/// <summary>The protocol core both parts compile, and what it reads and writes, asked directly.</summary>
public sealed class CoreTests
{
    [Fact]
    public async Task Without_a_key_another_machine_is_refused_with_403()
    {
        var core = new BridgeCore("test", "old", key: null, ["default"], _ => Task.CompletedTask, clock: null);

        var answer = await core.AnswerAsync(Ask("GET", "/_bruinet", isLocal: false));

        Assert.Equal(403, answer.Status);
    }

    [Fact]
    public async Task With_a_key_the_key_is_asked_also_of_this_machine()
    {
        var core = new BridgeCore("test", "old", key: "k", ["default"], _ => Task.CompletedTask, clock: null);

        Assert.Equal(401, (await core.AnswerAsync(Ask("GET", "/_bruinet", isLocal: true))).Status);
        Assert.Equal(200, (await core.AnswerAsync(Ask("GET", "/_bruinet", isLocal: false, key: "k"))).Status);
    }

    [Fact]
    public async Task Without_seeds_and_a_clock_there_is_no_reset_and_no_clock()
    {
        var core = new BridgeCore("test", "old", key: null, [], _ => Task.CompletedTask, clock: null);

        var describe = await core.AnswerAsync(Ask("GET", "/_bruinet"));

        Assert.DoesNotContain("state.reset", describe.Json, StringComparison.Ordinal);
        Assert.Equal(404, (await core.AnswerAsync(Ask("POST", "/_bruinet/state/reset", body: "{\"seed\":\"default\"}"))).Status);
        Assert.Equal(404, (await core.AnswerAsync(Ask("POST", "/_bruinet/state/clock", body: "{\"unix\":1}"))).Status);
    }

    [Theory]
    [InlineData("x=1; bruinet-test=\"a b\"; y=2", "a b")]
    [InlineData("bruinet-test=plain", "plain")]
    [InlineData("bad name=1; bruinet-test=t", "t")]
    [InlineData("bruinet-test=", null)]
    [InlineData("other=1", null)]
    public void The_test_is_read_from_the_cookie_line_pair_by_pair(string cookies, string? test)
        => Assert.Equal(test, BridgeCore.TestOf(header: null, cookies));

    [Fact]
    public void The_header_comes_before_the_cookie()
        => Assert.Equal("from-header", BridgeCore.TestOf("from-header", "bruinet-test=from-cookie"));

    [Fact]
    public void A_recorded_path_is_as_sent_without_its_query()
        => Assert.Equal("/a%20b%2Fc", BridgeCore.PathAsSent("/a%20b%2Fc?x=1"));

    [Fact]
    public async Task The_requests_of_a_test_are_kept_to_1000()
    {
        var core = new BridgeCore("test", "old", key: null, [], _ => Task.CompletedTask, clock: null);
        for (var i = 0; i < 1005; i++)
        {
            core.Record("t", "GET", "/" + i);
        }

        var answer = await core.AnswerAsync(Ask("GET", "/_bruinet/requests", query: "test=t"));

        Assert.Contains("\"/999\"", answer.Json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"/1000\"", answer.Json, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{\"a\": [1, -2.5e3, true, null, \"x\\u00e9\\n\"]}")]
    [InlineData("[]")]
    [InlineData("\"\"")]
    public void Json_reads_what_it_writes(string text)
    {
        Assert.True(Json.TryParse(text, out var value));
        Assert.True(Json.TryParse(Json.Write(value), out var again));
        Assert.Equal(Json.Write(value), Json.Write(again));
    }

    [Theory]
    [InlineData("{")]
    [InlineData("{\"a\" 1}")]
    [InlineData("\"\\u12\"")]
    [InlineData("1 2")]
    [InlineData("-")]
    public void Json_refuses_what_is_not_json(string text) => Assert.False(Json.TryParse(text, out _));

    [Fact]
    public void A_script_is_cut_at_the_lines_that_hold_only_go()
    {
        var batches = SqlScript.Batches("SELECT 1\r\nGO\r\n  go  \nSELECT 'GO here'\nGO\n");

        Assert.Equal(["SELECT 1\n", "SELECT 'GO here'\n"], batches);
    }

    private static BridgeRequest Ask(string method, string path, bool isLocal = true, string? key = null, string query = "", string body = "")
        => new(method, path, query, name => name == BridgeCore.KeyHeader ? key : null, isLocal, () => System.Text.Encoding.UTF8.GetBytes(body));
}
