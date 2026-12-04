using Bruinet.Spec;
using Bruinet.Spec.Format;

namespace Bruinet.Spec.Tests;

/// <summary>
/// The table check on good typed tables (<c>Tables/</c>), and on broken copies: each copy breaks one thing the
/// format asks (<c>docs/spec/table-formats.md</c>), and the check names it.
/// </summary>
public sealed class TableCheckTests
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "Tables");

    private static IReadOnlyDictionary<string, string> Texts() =>
        Directory.EnumerateFiles(Folder, "*.md").ToDictionary(path => Path.GetFileName(path), path => File.ReadAllText(path).ReplaceLineEndings("\n"));

    [Fact]
    public void TheTables_FollowTheFormat_EachAndTogether()
    {
        var findings = TableCheck.CheckTogether(Texts());

        Assert.Equal(5, findings.Count);
        Assert.All(findings, file => Assert.Empty(file.Value));
    }

    [Theory]
    [InlineData("register.screen.md", "# Screen: Register", "# Register", "title")]
    [InlineData("register.screen.md", "# Screen: Register", "# Messages", "kind")]
    [InlineData("register.screen.md", "| Sent by | Register |\n", "", "head-field")]
    [InlineData("register.screen.md", "## Other refusals", "## Notes", "section-unknown")]
    [InlineData("register.screen.md", "| Field | Kind |", "| Name | Kind |", "column-missing")]
    [InlineData("register.screen.md", "| Left out |", "| Sent twice |", "column-unknown")]
    [InlineData("register.screen.md", "| password | password | \"a password\" | yes |", "| username | password | \"a password\" | yes |", "field-twice")]
    [InlineData("register.screen.md", "| username | text | \"someone\" | yes |", "| username | text | \"someone\" | required |", "cell-words")]
    [InlineData("register.screen.md", "\"Username is required.\" | 400 |", "Username is required. | 400 |", "cell-words")]
    [InlineData("register.screen.md", "\"Password is required.\" | 400 |", "\"Password is required.\" | |", "cell-empty")]
    [InlineData("register.screen.md", "| The name is in use | \"User {name} is already registered.\" |", "| The name is in use | refused |", "cell-words")]
    [InlineData("register.screen.md", "| password · Left out | exchange `register.no_password_field` |\n", "", "cell-unheld")]
    [InlineData("register.screen.md", "| Order | exchange `register.both_empty` |", "| Order | **none** |", "cell-unheld")]
    [InlineData("register.screen.md", "| Order | exchange `register.both_empty` |\n", "", "cell-unheld")]
    [InlineData("register.screen.md", "| Order |", "| The order of the rows |", "holder-no-cell")]
    [InlineData("register.screen.md", "| The name is in use | exchange `register.taken` |", "| The name is in use | exchange `register.taken` |\n| Order | exchange `x` |", "holder-twice")]
    [InlineData("edit-post.screen.md", "\"test title\"", "The post's title", "cell-words")]
    [InlineData("edit-post.screen.md", "## Held by", "## Fields", "holders-missing")]
    [InlineData("app.messages.md", "| Message | Shown on |", "| Text | Shown on |", "column-missing")]
    [InlineData("app.messages.md", "| Title is required. | Edit Post |", "| Username is required. | Edit Post |", "message-twice")]
    [InlineData("app.messages.md", "The title is empty | exchange `update.no_title` |", "The title is empty | none |", "cell-unheld")]
    [InlineData("app.messages.md", "| Register | The name is in use |", "| | The name is in use |", "cell-empty")]
    [InlineData("app.rights.md", "| Action | Request |", "| Action | Address |", "table-missing")]
    [InlineData("app.rights.md", "| not offered | offered | as the author |", "| hidden | offered | as the author |", "cell-words")]
    [InlineData("app.rights.md", "| not offered | offered | as the author |", "| not offered | offered | as the owner |", "cell-words")]
    [InlineData("app.rights.md", "| exchange `update.visitor` |", "| **none** |", "cell-unheld")]
    [InlineData("app.rights.md", "| The author | Register |", "| The owner | Register |", "user-unknown")]
    [InlineData("app.rights.md", "| Read the list | scenario", "| Read a list | scenario", "holder-no-cell")]
    [InlineData("app.rights.md", "## Users", "## People", "section-unknown")]
    [InlineData("rules.tables.md", "# Tables: Rules", "# Tables", "title")]
    [InlineData("rules.tables.md", "| 2 | Done | — | Not overdue |", "| 2 | Done | Not overdue |", "row-cells")]
    [InlineData("rules.tables.md", "| 2 | Done | — | Not overdue |", "| 2 | Done | | Not overdue |", "cell-empty")]
    [InlineData("rules.tables.md", "| 2 | Done |", "| 1 | Done |", "row-twice")]
    [InlineData("rules.tables.md", "## Overdue", "## Overdue\n\n## Overdue", "table-twice")]
    public void ABrokenFile_IsNamed(string file, string from, string to, string code)
    {
        var text = Texts()[file];
        Assert.Contains(from, text, StringComparison.Ordinal);
        var at = text.IndexOf(from, StringComparison.Ordinal);

        var findings = TableCheck.Check(text[..at] + to + text[(at + from.Length)..], TableDocument.KindOf(file));

        Assert.Contains(findings, finding => finding.Code == code);
    }

    [Theory]
    [InlineData("register.screen.md", "\"Username is required.\"", "\"A name is required.\"", "register.screen.md", "message-unlisted")]
    [InlineData("app.messages.md", "| Title is required. | Edit Post |", "| Title is required. | Register |", "edit-post.screen.md", "message-not-here")]
    [InlineData("app.messages.md", "| Title is required. | Edit Post |", "| Title is required. | Register |", "app.messages.md", "message-unshown")]
    [InlineData("app.messages.md", "| Title is required. | Edit Post |", "| Title is required. | New Post |", "app.messages.md", "screen-unknown")]
    [InlineData("edit-post.screen.md", "| As | The author |", "| As | The owner |", "edit-post.screen.md", "user-unknown")]
    [InlineData("app.rights.md", "| to Register |", "| to Log In |", "app.rights.md", "screen-unknown")]
    [InlineData("app.rights.md", "| The author | Register |", "| The author | Log In |", "app.rights.md", "screen-unknown")]
    public void WhatOneFileSaysOfAnother_IsChecked(string file, string from, string to, string where, string code)
    {
        var texts = Texts().ToDictionary(text => text.Key, text => text.Value);
        Assert.Contains(from, texts[file], StringComparison.Ordinal);
        texts[file] = texts[file].Replace(from, to, StringComparison.Ordinal);

        var findings = TableCheck.CheckTogether(texts);

        Assert.Contains(findings[where], finding => finding.Code == code);
    }

    [Fact]
    public void AScreenInTwoFiles_IsAFinding()
    {
        var texts = Texts().ToDictionary(text => text.Key, text => text.Value);
        texts["again.screen.md"] = texts["register.screen.md"];

        var findings = TableCheck.CheckTogether(texts);

        Assert.Contains(findings["again.screen.md"], finding => finding.Code == "screen-twice");
    }

    [Fact]
    public void AScreensUser_HasARowThatSaysHowTheUserSignsIn()
    {
        var texts = Texts().ToDictionary(text => text.Key, text => text.Value);
        var row = texts["app.rights.md"].Split('\n').Single(line => line.StartsWith("| The author | ", StringComparison.Ordinal) && line.Contains("Author", StringComparison.Ordinal));
        texts["app.rights.md"] = texts["app.rights.md"].Replace(row + "\n", string.Empty, StringComparison.Ordinal);

        var findings = TableCheck.CheckTogether(texts);

        Assert.Contains(findings["edit-post.screen.md"], finding => finding.Code == "user-unknown" && finding.Message.Contains("signs in", StringComparison.Ordinal));
    }

    [Fact]
    public void AScreen_NamesItsCells()
    {
        var screen = ScreenTable.Read(Texts()["register.screen.md"]);

        Assert.Equal("/auth/register", screen.ReachedBy);
        Assert.Equal("someone", screen.Fields[0].Example);
        Assert.True(screen.HasOrder);
        Assert.Equal(8, screen.Cells.Count);
        Assert.Contains("password · Left out", screen.Cells);
    }

    [Fact]
    public void ACell_KeepsABarThatIsEscaped()
    {
        var screen = ScreenTable.Read(Texts()["edit-post.screen.md"]);

        Assert.Equal("\"test|body\"", screen.Fields[1][ScreenTable.StartsWith]);
        Assert.False(screen.HasOrder);
    }

    [Theory]
    [InlineData("\"User {name} is already registered.\"", "\"User test is already registered.\"", true)]
    [InlineData("\"User {name} is already registered.\"", "\"User is already registered.\"", false)]
    [InlineData("\"Title is required.\"", "\"Title is required?\"", false)]
    [InlineData("Accepted", "accepted", true)]
    [InlineData("400", "404", false)]
    [InlineData("\"400\"", "400", false)]
    public void AnAnswer_IsTheSame_WhenAPlaceholderStandsForAnyText(string expected, string actual, bool same)
        => Assert.Equal(same, TableAnswer.Same(expected, actual));

    [Fact]
    public void AMessage_IsFoundInAPagesText()
    {
        Assert.Equal("User test is already registered.", TableAnswer.Find("User {name} is already registered.", "Register\nUser test is already registered.\nUsername"));
        Assert.Null(TableAnswer.Find("Title is required.", "Title"));
    }
}
