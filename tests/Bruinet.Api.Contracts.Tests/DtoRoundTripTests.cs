using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bruinet.Api.Contracts.Tests;

[Trait("Category", "Unit")]
[Trait("Feature", "Contract")]
[Trait("Pyramid", "Unit")]
public sealed class DtoRoundTripTests
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    private static DtoRoundTrip<Sent, Read> Complete() => DtoRoundTrip.For<Sent, Read>(Options)
        .Same(s => s.Name, r => r.Name)
        .Same(s => s.Rate, r => r.Rate)
        .Same(s => s.At, r => r.At)
        .Map(s => s.TypeId, r => r.Type, (id, type) => id == (int?)type, "the read gives the type as an enum")
        .NotReadBack(s => s.Password, "never returned");

    [Fact]
    public void SameValues_Pass()
    {
        var at = new DateTimeOffset(2025, 3, 1, 9, 30, 0, TimeSpan.FromHours(1));
        var result = Complete().Compare("rt",
            new Sent { Name = "A", Rate = 12.50m, At = at, TypeId = 2, Password = "x" },
            new Read { Name = "A", Rate = 12.5m, At = at.ToUniversalTime(), Type = Kind.Two });

        Assert.True(result.Passed, result.ToMarkdown());
        Assert.Equal(4, result.ItemCount);
    }

    [Fact]
    public void ChangedValue_Fails_WithBothValues()
    {
        var result = Complete().Compare("rt", new Sent { Name = "A" }, new Read { Name = "B" });

        var failure = Assert.Single(result.Failures);
        Assert.Equal("Name -> Name", failure.Path);
        Assert.Equal("Sent \"A\", read back \"B\".", failure.Message);
    }

    [Fact]
    public void MappedValue_Fails_WithReason()
    {
        var result = Complete().Compare("rt", new Sent { TypeId = 2 }, new Read { Type = Kind.One });

        var failure = Assert.Single(result.Failures);
        Assert.Contains("the read gives the type as an enum", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void UncoveredProperty_Fails()
    {
        var round = DtoRoundTrip.For<Sent, Read>(Options).Same(s => s.Name, r => r.Name);

        Assert.Equal(["rate", "at", "type_id", "password"], round.Uncovered());
        var result = round.Compare("rt", new Sent(), new Read());
        Assert.Contains(result.Failures, failure => failure.Path == "$.type_id");
    }

    [Fact]
    public void IgnoredMember_WrittenUnderAnotherName_IsCoveredByWireName()
    {
        var round = DtoRoundTrip.For<WithIgnored, Read>(Options)
            .Same(s => s.Values, r => r.Values, wireName: "values_wire");

        Assert.Empty(round.Uncovered());
    }

    [Fact]
    public void UnspecifiedReadInstant_Fails()
    {
        var sent = new DateTime(2025, 3, 1, 8, 0, 0, DateTimeKind.Utc);

        Assert.Null(ValueRules.Difference(sent, sent));
        Assert.Contains("without a zone", ValueRules.Difference(sent, DateTime.SpecifyKind(sent, DateTimeKind.Unspecified)), StringComparison.Ordinal);
        Assert.Null(ValueRules.Difference(sent, sent.ToLocalTime()));
    }

    [Fact]
    public void EnteredWallClockDay_MustBeTheSameClockValue()
    {
        var day = new DateTime(2025, 3, 1, 0, 0, 0, DateTimeKind.Unspecified);

        Assert.Null(ValueRules.EnteredDifference(day, day));
        Assert.NotNull(ValueRules.EnteredDifference(day, day.AddDays(1)));
        Assert.Contains("without a zone", ValueRules.EnteredDifference(DateTime.SpecifyKind(day, DateTimeKind.Utc), day), StringComparison.Ordinal);
    }

    [Fact]
    public void EmptyIsNotNull_AndListsCompareByItem()
    {
        Assert.NotNull(ValueRules.Difference(string.Empty, null));
        Assert.Null(ValueRules.Difference(new[] { 1, 2 }, new List<int> { 1, 2 }));
        Assert.Equal("item 1: sent 2, read back 3", ValueRules.Difference(new[] { 1, 2 }, new[] { 1, 3 }));
    }

    [Fact]
    public void NullOnThePath_IsNotReadBack()
    {
        var round = DtoRoundTrip.For<Sent, Nested>(Options)
            .Same(s => s.Name, r => r.Inner!.Name)
            .NotReadBack(s => s.Rate, "-").NotReadBack(s => s.At, "-").NotReadBack(s => s.TypeId, "-").NotReadBack(s => s.Password, "-");

        var failure = Assert.Single(round.Compare("rt", new Sent { Name = "A" }, new Nested()).Failures);
        Assert.Equal("Sent \"A\", read back null.", failure.Message);
    }

    [Fact]
    public void MissingRead_IsBlocked()
    {
        var result = Complete().Compare("rt", new Sent(), null);

        Assert.False(result.Passed);
        Assert.Contains(result.Issues, issue => issue.Severity == ContractSeverity.Blocked);
    }

    [Fact]
    public void CompareSent_FailsWhereTheFormChangedTheValue()
    {
        var round = Complete();
        var sent = round.ReadSent("""{"name":"A ","rate":1,"type_id":2}""");

        var result = round.CompareSent("sent", new Sent { Name = "A", Rate = 1, TypeId = 2 }, sent);

        var failure = Assert.Single(result.Issues);
        Assert.Equal(ContractSeverity.Failure, failure.Severity);
        Assert.Equal("Name", failure.Path);
        Assert.False(result.Passed);
    }

    [Fact]
    public void CompareSent_SkipsWhatWasNotEntered()
    {
        var round = Complete();
        var sent = round.ReadSent("""{"name":"A","rate":7,"type_id":3,"password":"x"}""");

        var result = round.CompareSent("sent", new Sent { Name = "A", TypeId = 0 }, sent);

        Assert.Empty(result.Issues);
        Assert.Equal(1, result.ItemCount);
    }

    public sealed class Sent
    {
        public string? Name { get; set; }

        public decimal? Rate { get; set; }

        public DateTimeOffset? At { get; set; }

        [JsonPropertyName("type_id")]
        public int? TypeId { get; set; }

        public string? Password { get; set; }
    }

    public sealed class WithIgnored
    {
        [JsonIgnore]
        public List<int> Values { get; set; } = [];

        [JsonPropertyName("values_wire")]
        public List<string> Wire => [.. Values.Select(v => v.ToString(System.Globalization.CultureInfo.InvariantCulture))];
    }

    public enum Kind
    {
        One = 1,
        Two = 2,
    }

    public sealed class Read
    {
        public string? Name { get; set; }

        public decimal? Rate { get; set; }

        public DateTimeOffset? At { get; set; }

        public Kind? Type { get; set; }

        public List<int> Values { get; set; } = [];
    }

    public sealed class Nested
    {
        public Read? Inner { get; set; }
    }
}
