using System.Collections;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Bruinet.Api.Contracts;

/// <summary>Starts a <see cref="DtoRoundTrip{TSent, TRead}"/>.</summary>
public static class DtoRoundTrip
{
    /// <summary>A round trip from the request type the app sends to the type it reads the record back into.</summary>
    /// <param name="options">The app's own serializer options: the bodies are read with them, and they say which properties are sent.</param>
    public static DtoRoundTrip<TSent, TRead> For<TSent, TRead>(JsonSerializerOptions options) => new(options);
}

/// <summary>
/// Compares what the app sent with what it reads back, as values of the app's own DTO classes, deserialized with the
/// app's own options: no JSON is compared. Each sent property is <see cref="Same{T}"/> (the same value in the read
/// type), <see cref="Map{TS, TR}(Expression{Func{TSent, TS}}, Expression{Func{TRead, TR}}, Func{TS, TR, bool}, string, string?)"/>
/// (another type or form, with the reason), or <see cref="NotReadBack{T}"/> (never returned, with the reason).
/// <see cref="Uncovered"/> lists what the serializer sends that no rule covers, so a new property fails until it is mapped.
/// </summary>
/// <typeparam name="TSent">The request type.</typeparam>
/// <typeparam name="TRead">The type a read gives.</typeparam>
public sealed class DtoRoundTrip<TSent, TRead>
{
    private readonly List<Rule> _rules = [];

    internal DtoRoundTrip(JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var copy = new JsonSerializerOptions(options);
        copy.TypeInfoResolver ??= new DefaultJsonTypeInfoResolver();
        copy.MakeReadOnly();
        Options = copy;
    }

    /// <summary>A read-only copy of the app's serializer options.</summary>
    public JsonSerializerOptions Options { get; }

    /// <summary>The sent property comes back as the same value of the same type.</summary>
    /// <param name="sent">The property on the request.</param>
    /// <param name="read">Where the read has it.</param>
    /// <param name="wireName">The JSON name the rule covers, when the sent property is written under another property.</param>
    public DtoRoundTrip<TSent, TRead> Same<T>(Expression<Func<TSent, T>> sent, Expression<Func<TRead, T>> read, string? wireName = null)
        => Add(sent, read, (a, b) => ValueRules.Difference(a, b), reason: null, wireName);

    /// <summary>The sent property comes back in another type or form; <paramref name="same"/> says when the two agree.</summary>
    /// <param name="sent">The property on the request.</param>
    /// <param name="read">Where the read has it.</param>
    /// <param name="same">Whether the sent and the read value agree.</param>
    /// <param name="reason">Why the two differ in type or form.</param>
    /// <param name="wireName">The JSON name the rule covers, when the sent property is written under another property.</param>
    public DtoRoundTrip<TSent, TRead> Map<TS, TR>(
        Expression<Func<TSent, TS>> sent, Expression<Func<TRead, TR>> read, Func<TS, TR, bool> same, string reason, string? wireName = null)
    {
        ArgumentNullException.ThrowIfNull(same);
        return Add(sent, read, (a, b) => same((TS)a!, (TR)b!) ? null : $"sent {ValueRules.Describe(a)}, read back {ValueRules.Describe(b)}", reason, wireName);
    }

    /// <summary>The sent property comes back in another type or form; <paramref name="difference"/> describes how they disagree.</summary>
    /// <param name="sent">The property on the request.</param>
    /// <param name="read">Where the read has it.</param>
    /// <param name="difference">How the two disagree; null when they agree.</param>
    /// <param name="reason">Why the two differ in type or form.</param>
    /// <param name="wireName">The JSON name the rule covers, when the sent property is written under another property.</param>
    public DtoRoundTrip<TSent, TRead> Map<TS, TR>(
        Expression<Func<TSent, TS>> sent, Expression<Func<TRead, TR>> read, Func<TS, TR, string?> difference, string reason, string? wireName = null)
    {
        ArgumentNullException.ThrowIfNull(difference);
        return Add(sent, read, (a, b) => difference((TS)a!, (TR)b!), reason, wireName);
    }

    /// <summary>The sent property is never returned by this read.</summary>
    /// <param name="sent">The property on the request.</param>
    /// <param name="reason">Why it is not returned.</param>
    /// <param name="wireName">The JSON name the rule covers, when the sent property is written under another property.</param>
    public DtoRoundTrip<TSent, TRead> NotReadBack<T>(Expression<Func<TSent, T>> sent, string reason, string? wireName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        var path = MemberPath.Of(sent);
        _rules.Add(new Rule(path, null, MemberPath.Getter(sent), null, null, reason, wireName ?? WireName(path)));
        return this;
    }

    /// <summary>The JSON names of the properties the serializer sends that no rule covers; empty when the map is complete.</summary>
    public IReadOnlyList<string> Uncovered()
    {
        var covered = _rules.Select(rule => rule.WireName).OfType<string>().ToHashSet(StringComparer.Ordinal);
        return [.. SentProperties().Select(property => property.Name).Where(name => !covered.Contains(name))];
    }

    /// <summary>Reads a request body into the request type, with the app's options.</summary>
    /// <param name="json">The body.</param>
    public TSent? ReadSent(string json) => JsonSerializer.Deserialize<TSent>(json, Options);

    /// <summary>Reads a response body into the read type, with the app's options.</summary>
    /// <param name="json">The body.</param>
    public TRead? ReadBack(string json) => JsonSerializer.Deserialize<TRead>(json, Options);

    /// <summary>
    /// Compares what the scenario entered with one read. A missing rule (<see cref="Uncovered"/>) is a failure here
    /// too, so a read is never reported as passed while a sent property is unchecked.
    /// </summary>
    /// <param name="name">The check's name in the report, such as <c>Round trip: detail</c>.</param>
    /// <param name="input">What the scenario entered, as the request type.</param>
    /// <param name="read">The record as the read gives it; null when the read did not return it.</param>
    public ContractResult Compare(string name, TSent input, TRead? read)
    {
        ArgumentNullException.ThrowIfNull(input);
        var result = new ContractResult(name);
        foreach (var missing in Uncovered())
        {
            result.Add(ContractSeverity.Failure, $"$.{missing}", $"{typeof(TSent).Name} sends '{missing}', and no Same, Map or NotReadBack covers it.");
        }

        if (read is null)
        {
            result.Add(ContractSeverity.Blocked, "$", $"The read returned no {typeof(TRead).Name}, so nothing was compared.");
            return result;
        }

        foreach (var rule in _rules.Where(rule => rule.Read is not null))
        {
            result.ItemCount++;
            var sentValue = rule.Sent(input);
            var readValue = rule.Read!(read);
            if (rule.Difference!(sentValue, readValue) is { } difference)
            {
                var why = rule.Reason is null ? string.Empty : $" (mapped: {rule.Reason})";
                result.Add(ContractSeverity.Failure, $"{rule.SentPath} -> {rule.ReadPath}", $"{Capital(difference)}{why}.");
            }
        }

        return result;
    }

    /// <summary>
    /// Compares what the scenario entered with the request the app sent. A difference is a failure on the write side
    /// (the form or the request mapper): the reads compare against what was sent, so a value lost or changed before the
    /// request passes them, and only this check finds it. A property the
    /// scenario left null or at its default (0, false) in <paramref name="input"/> was not entered and is not compared.
    /// </summary>
    /// <param name="name">The check's name in the report.</param>
    /// <param name="input">What the scenario entered.</param>
    /// <param name="sent">The request the app sent, read with <see cref="ReadSent"/>; null when it was not recorded.</param>
    public ContractResult CompareSent(string name, TSent input, TSent? sent)
    {
        ArgumentNullException.ThrowIfNull(input);
        var result = new ContractResult(name);
        if (sent is null)
        {
            result.Add(ContractSeverity.Blocked, "$", $"The {typeof(TSent).Name} the app sent was not recorded.");
            return result;
        }

        foreach (var rule in _rules.DistinctBy(rule => rule.SentPath))
        {
            if (rule.Sent(input) is not { } entered || IsDefault(entered))
            {
                continue;
            }

            result.ItemCount++;
            if (ValueRules.EnteredDifference(entered, rule.Sent(sent)) is { } difference)
            {
                result.Add(ContractSeverity.Failure, rule.SentPath, $"Entered and sent differ: {difference.Replace("sent ", "entered ", StringComparison.Ordinal).Replace("read back ", "sent ", StringComparison.Ordinal)}.");
            }
        }

        return result;
    }

    private DtoRoundTrip<TSent, TRead> Add(LambdaExpression sent, LambdaExpression read, Func<object?, object?, string?> difference, string? reason, string? wireName)
    {
        ArgumentNullException.ThrowIfNull(sent);
        ArgumentNullException.ThrowIfNull(read);
        if (reason is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        }

        var path = MemberPath.Of(sent);
        _rules.Add(new Rule(path, MemberPath.Of(read), MemberPath.Getter(sent), MemberPath.Getter(read), difference, reason, wireName ?? WireName(path)));
        return this;
    }

    private IEnumerable<JsonPropertyInfo> SentProperties()
        => Options.GetTypeInfo(typeof(TSent)).Properties.Where(property => property.Get is not null);

    // The JSON name of the top-level sent member; null when the serializer does not write it (a [JsonIgnore] member).
    private string? WireName(string path)
    {
        var member = path.Split('.')[0];
        return SentProperties().FirstOrDefault(property => property.AttributeProvider is MemberInfo info && info.Name == member)?.Name;
    }

    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    private static bool IsDefault(object value)
        => value.GetType().IsValueType && value.Equals(Activator.CreateInstance(value.GetType()));

    private sealed record Rule(
        string SentPath,
        string? ReadPath,
        Func<object, object?> Sent,
        Func<object, object?>? Read,
        Func<object?, object?, string?>? Difference,
        string? Reason,
        string? WireName);
}

/// <summary>How two values of the same type are compared in a round trip.</summary>
public static class ValueRules
{
    /// <summary>
    /// How <paramref name="sent"/> and <paramref name="read"/> differ; null when they are the same. Instants are equal
    /// as instants, and a read <see cref="DateTime"/> of kind Unspecified differs, because the app would show it in the
    /// wrong zone; numbers are equal by value (12.50 is 12.5); strings are ordinal, and empty is not null; lists are
    /// compared item by item.
    /// </summary>
    public static string? Difference(object? sent, object? read)
    {
        switch (sent, read)
        {
            case (null, null):
                return null;
            case (null, _) or (_, null):
                return $"sent {Describe(sent)}, read back {Describe(read)}";
            case (DateTime a, DateTime b):
                if (b.Kind == DateTimeKind.Unspecified)
                {
                    return $"read back {Describe(b)} without a zone (Kind Unspecified)";
                }

                return Instant(a) == b.ToUniversalTime() ? null : $"sent {Describe(a)}, read back {Describe(b)}: another instant";
            case (DateTimeOffset a, DateTimeOffset b):
                return a.UtcDateTime == b.UtcDateTime ? null : $"sent {Describe(a)}, read back {Describe(b)}: another instant";
            case (string a, string b):
                return string.Equals(a, b, StringComparison.Ordinal) ? null : $"sent {Describe(a)}, read back {Describe(b)}";
            case (IEnumerable a, IEnumerable b):
                return ListDifference(a.Cast<object?>().ToList(), b.Cast<object?>().ToList());
            default:
                return Equals(sent, read) ? null : $"sent {Describe(sent)}, read back {Describe(read)}";
        }
    }

    /// <summary>
    /// How an entered value and the request the app sent differ, as <see cref="Difference"/>, except that two
    /// <see cref="DateTime"/> values both of kind Unspecified are wall-clock values (a picked day or time without a
    /// zone): no zone was crossed between the form and the request, so they must be the same clock value exactly.
    /// </summary>
    public static string? EnteredDifference(object? entered, object? sent)
        => (entered, sent) is (DateTime { Kind: DateTimeKind.Unspecified } a, DateTime { Kind: DateTimeKind.Unspecified } b)
            ? a == b ? null : $"sent {Describe(a)}, read back {Describe(b)}"
            : Difference(entered, sent);

    /// <summary>A value as the report shows it: text quoted, instants in ISO 8601 with their kind.</summary>
    public static string Describe(object? value) => value switch
    {
        null => "null",
        string text => $"\"{text}\"",
        DateTime time => $"{time.ToString("O", CultureInfo.InvariantCulture)} ({time.Kind})",
        DateTimeOffset time => time.ToString("O", CultureInfo.InvariantCulture),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        IEnumerable list => $"[{string.Join(", ", list.Cast<object?>().Select(Describe))}]",
        _ => value.ToString() ?? string.Empty,
    };

    // A test-built instant without a zone is the machine's local time, as a user enters it.
    private static DateTime Instant(DateTime time) => time.Kind == DateTimeKind.Unspecified
        ? DateTime.SpecifyKind(time, DateTimeKind.Local).ToUniversalTime()
        : time.ToUniversalTime();

    private static string? ListDifference(IReadOnlyList<object?> sent, IReadOnlyList<object?> read)
    {
        if (sent.Count != read.Count)
        {
            return $"sent {sent.Count} item(s), read back {read.Count}";
        }

        for (var index = 0; index < sent.Count; index++)
        {
            if (Difference(sent[index], read[index]) is { } difference)
            {
                return $"item {index}: {difference}";
            }
        }

        return null;
    }
}

// A rule's property path, such as "Type.Id", and a getter that gives null where a step on the way is null.
internal static class MemberPath
{
    public static string Of(LambdaExpression expression)
    {
        var names = new Stack<string>();
        var body = Unwrap(expression.Body);
        while (body is MemberExpression member)
        {
            names.Push(member.Member.Name);
            body = Unwrap(member.Expression);
        }

        if (body is not ParameterExpression || names.Count == 0)
        {
            throw new ArgumentException($"A round-trip rule names a property path, such as x => x.Type.Id; '{expression}' is not one.", nameof(expression));
        }

        return string.Join('.', names);
    }

    public static Func<object, object?> Getter(LambdaExpression expression)
    {
        var members = new List<MemberInfo>();
        var body = Unwrap(expression.Body);
        while (body is MemberExpression member)
        {
            members.Insert(0, member.Member);
            body = Unwrap(member.Expression);
        }

        return target =>
        {
            object? value = target;
            foreach (var member in members)
            {
                if (value is null)
                {
                    return null;
                }

                value = member switch
                {
                    PropertyInfo property => property.GetValue(value),
                    FieldInfo field => field.GetValue(value),
                    _ => throw new InvalidOperationException($"{member.Name} is neither a property nor a field."),
                };
            }

            return value;
        };
    }

    private static Expression? Unwrap(Expression? expression)
    {
        while (expression is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } convert)
        {
            expression = convert.Operand;
        }

        return expression;
    }
}
