// Cut from target/src/Eshop.Web/Components/Forms/Validator.cs (task 12.24), whole: the rules, for the span, the script and the server.
using System.Globalization;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Eshop.Web.Components.Forms;

/// <summary>What a validator of a Web Forms page checks, for the message's span, the script and the server (T-013).</summary>
public enum ValidatorKind
{
    /// <summary><c>asp:RequiredFieldValidator</c>: the field, trimmed, is not empty.</summary>
    Required,

    /// <summary><c>asp:RangeValidator Type="Integer"</c>: empty, or a whole number between the bounds.</summary>
    IntegerRange,

    /// <summary><c>asp:RangeValidator Type="Currency"</c>: empty, or an amount between the bounds.</summary>
    CurrencyRange,
}

/// <summary>
/// One validator of an old page, as the old page's span wrote it for WebUIValidation.js (`create.page`): the field it
/// checks, its message, its kind, its bounds and, for an amount, the culture's characters. The page writes it into its
/// message's span (<see cref="ValidatorMessage"/>), where the app's script reads it (D-023, D-031); the server checks
/// the same rule on a post (D-023 point 2, KD-01, KD-02). What it lets through, the page then reads as the old server
/// did (D-024). Each check is the old script's, read in it and not copied: a range lets an empty value through, a whole
/// number takes a sign and spaces around it, an amount takes a sign, spaces, groups and at most its digits of decimals,
/// and its value is compared as JavaScript's numbers are.
/// </summary>
/// <param name="ControlToValidate">The field's <c>name</c> in the form.</param>
/// <param name="ErrorMessage">The message, as the old validator's <c>ErrorMessage</c>.</param>
/// <param name="Kind">What it checks.</param>
/// <param name="MinimumValue">A range's lowest value, as the old validator's <c>MinimumValue</c>.</param>
/// <param name="MaximumValue">A range's highest value, as the old validator's <c>MaximumValue</c>.</param>
/// <param name="DecimalChar">An amount's decimal separator.</param>
/// <param name="GroupChar">An amount's group separator.</param>
/// <param name="Digits">An amount's most decimals.</param>
/// <param name="GroupSize">An amount's digits in a group.</param>
public sealed partial record Validator(
    string ControlToValidate,
    string ErrorMessage,
    ValidatorKind Kind,
    string? MinimumValue = null,
    string? MaximumValue = null,
    string? DecimalChar = null,
    string? GroupChar = null,
    int? Digits = null,
    int? GroupSize = null)
{
    // JavaScript's white space (`\s`) and what is not (`\S`), which the old script's patterns name: .NET's are other sets.
    private const string Spaces = @"\t\n\v\f\r\p{Zs}\p{Zl}\p{Zp}\uFEFF";
    private const string Space = $"[{Spaces}]";
    private const string NotSpace = $"[^{Spaces}]";

    /// <summary>An <c>asp:RequiredFieldValidator</c> without an initial value.</summary>
    public static Validator Required(string control, string message) => new(control, message, ValidatorKind.Required);

    /// <summary>An <c>asp:RangeValidator Type="Integer"</c>.</summary>
    public static Validator IntegerRange(string control, string message, string minimum, string maximum)
        => new(control, message, ValidatorKind.IntegerRange, minimum, maximum);

    /// <summary>
    /// An <c>asp:RangeValidator Type="Currency"</c>, with the characters of the request's culture, as Web Forms wrote them
    /// from it (en-US: <c>.</c>, <c>,</c>, 2 decimals, groups of 3).
    /// </summary>
    /// <exception cref="NotSupportedException">The culture's amount has no decimals or no groups: T-013's Unless.</exception>
    public static Validator CurrencyRange(string control, string message, string minimum, string maximum)
    {
        var format = NumberFormatInfo.CurrentInfo;
        if (format.CurrencyDecimalDigits < 1 || format.CurrencyDecimalSeparator.Length == 0 || format.CurrencyGroupSeparator.Length == 0 || format.CurrencyGroupSizes is not [> 0, ..])
        {
            // The old script's pattern of an amount without decimals or groups is another one, which no page has asked.
            throw new NotSupportedException($"An amount of the culture '{CultureInfo.CurrentCulture.Name}' has no decimals or no groups; the script does not check it (T-013's Unless).");
        }

        return new(control, message, ValidatorKind.CurrencyRange, minimum, maximum, format.CurrencyDecimalSeparator,
            format.CurrencyGroupSeparator, format.CurrencyDecimalDigits, format.CurrencyGroupSizes[0]);
    }

    /// <summary>
    /// The rule as its message's span writes it for the script, in <c>data-val-*</c>, in this order: what
    /// <see cref="ValidatorMessage"/> writes and what the test of the script hands it. A kind the script does not check is
    /// refused here, not written as another kind. A value that is none is not written, as Razor writes no attribute whose
    /// value is null.
    /// </summary>
    /// <exception cref="NotSupportedException">The kind is none the script checks.</exception>
    public IReadOnlyList<KeyValuePair<string, object>> Data() =>
    [
        new("data-val-controltovalidate", ControlToValidate),
        new("data-val-kind", ScriptKind),
        new("data-val-minimumvalue", MinimumValue!),
        new("data-val-maximumvalue", MaximumValue!),
        new("data-val-decimalchar", DecimalChar!),
        new("data-val-groupchar", GroupChar!),
        new("data-val-digits", Digits!),
        new("data-val-groupsize", GroupSize!),
    ];

    // The kind's word in the script; each word is a branch of Validation.js, which refuses any other.
    private string ScriptKind => Kind switch
    {
        ValidatorKind.Required => "required",
        ValidatorKind.IntegerRange => "integer",
        ValidatorKind.CurrencyRange => "currency",
        _ => throw new NotSupportedException($"The validator of '{ControlToValidate}' is of the kind {Kind}, which the script does not check (T-013's Unless)."),
    };

    /// <summary>Whether a field's value passes, as the old script decided it.</summary>
    /// <param name="value">The field's value as it was sent; none is an empty field.</param>
    public bool IsValid(string? value)
    {
        value ??= string.Empty;
        if (Kind is ValidatorKind.Required)
        {
            return Trimmed(value).Length > 0;
        }

        if (Kind is not (ValidatorKind.IntegerRange or ValidatorKind.CurrencyRange))
        {
            throw new NotSupportedException($"The validator of '{ControlToValidate}' is of the kind {Kind}, which the server does not check (T-013's Unless).");
        }

        if (Trimmed(value).Length == 0)
        {
            return true;
        }

        return Number(value) is { } number && number >= Number(MinimumValue!) && number <= Number(MaximumValue!);
    }

    // The old script's ValidatorTrim: the value without white space before and after it.
    private static string Trimmed(string value) => Trim().Match(value) is { Success: true } match ? match.Groups[1].Value : string.Empty;

    // The value as the old script's ValidatorConvert read it, as a JavaScript number; none when it is not of the kind.
    private double? Number(string value)
    {
        if (Kind is ValidatorKind.IntegerRange)
        {
            var integer = Integer().Match(value);
            return integer.Success ? double.Parse(integer.Groups[1].Value + integer.Groups[2].Value, CultureInfo.InvariantCulture) : null;
        }

        var amount = Regex.Match(
            value,
            $"^{Space}*([-+])?(([0-9]{{1,{GroupSize}}}({Regex.Escape(GroupChar!)}[0-9]{{{GroupSize}}})+)|[0-9]*){Regex.Escape(DecimalChar!)}?([0-9]{{0,{Digits}}}){Space}*$",
            RegexOptions.CultureInvariant);
        if (!amount.Success || (amount.Groups[2].Length == 0 && amount.Groups[5].Length == 0))
        {
            return null;
        }

        var whole = amount.Groups[2].Value.Replace(GroupChar!, string.Empty, StringComparison.Ordinal);
        var cents = amount.Groups[5].Length > 0 ? "." + amount.Groups[5].Value : string.Empty;
        return double.Parse(amount.Groups[1].Value + (whole.Length > 0 ? whole : "0") + cents, CultureInfo.InvariantCulture);
    }

    [GeneratedRegex($"^{Space}*({NotSpace}+({Space}+{NotSpace}+)*){Space}*$", RegexOptions.CultureInvariant)]
    private static partial Regex Trim();

    [GeneratedRegex($"^{Space}*([-+]?)([0-9]+){Space}*$", RegexOptions.CultureInvariant)]
    private static partial Regex Integer();
}
