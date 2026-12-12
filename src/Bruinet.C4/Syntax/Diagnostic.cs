namespace Bruinet.C4.Syntax;

// How bad a diagnostic is.
internal enum Severity
{
    Error,
    Warning,
    Info,
}

// One finding in a DSL source: where it is (the file it is in, not the file that included it), what is wrong, and
// what to write instead.
internal sealed record Diagnostic(Severity Severity, string Code, string File, int Line, int Column, string Message, string Hint)
{
    // Every diagnostic says what to write: an agent acts on the hint.
    public string Hint { get; } = string.IsNullOrWhiteSpace(Hint) ? throw new ArgumentException("A diagnostic needs a hint.", nameof(Hint)) : Hint;

    // `file(line,column): error C4001: message (hint: …)`.
    public override string ToString() =>
        $"{File}({Line},{Column}): {Severity.ToString().ToLowerInvariant()} {Code}: {Message} (hint: {Hint})";
}
