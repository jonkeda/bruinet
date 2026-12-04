using Bruinet.Spec.Format;

namespace Bruinet.Spec;

/// <summary>A user of the rights file's "Users" section: who it is, and how it signs in.</summary>
/// <param name="Name">The user's name: a column of the rights, such as <c>The author</c>.</param>
/// <param name="SignsInOn">The screen it signs in on, by its name.</param>
/// <param name="Account">The test account it signs in with, by its name in <c>TestAccounts.md</c>. The file of tables holds no username and no password (AD-038).</param>
public sealed record TableUser(string Name, string SignsInOn, string Account)
{
    /// <summary>The users a rights document names in its "Users" section; none when it has no such section.</summary>
    /// <param name="rights">A document of the kind <see cref="TableDocument.Rights"/>.</param>
    public static IReadOnlyList<TableUser> Read(TableDocument rights)
    {
        ArgumentNullException.ThrowIfNull(rights);
        return [.. (rights.Section("Users")?.Tables.FirstOrDefault()?.Rows ?? [])
            .Select(row => new TableUser(row["User"], row["Signs in on"], ScreenTable.Plain(row["Account"])))];
    }

    /// <summary>
    /// Reads the values a cell gives to fields: <c>username: test; password: test</c>. A value may stand in
    /// double quotes or code marks, and is empty when nothing follows the colon. A value with a semicolon stands in
    /// double quotes.
    /// </summary>
    /// <param name="cell">The cell's text.</param>
    public static IReadOnlyList<KeyValuePair<string, string>> Values(string cell)
    {
        ArgumentNullException.ThrowIfNull(cell);
        // A semicolon between double quotes is part of the value.
        List<string> pairs = [];
        var start = 0;
        var quoted = false;
        for (var index = 0; index <= cell.Length; index++)
        {
            if (index < cell.Length && cell[index] == '"')
                quoted = !quoted;
            if (index == cell.Length || (cell[index] == ';' && !quoted))
            {
                pairs.Add(cell[start..index]);
                start = index + 1;
            }
        }

        return [.. pairs
            .Select(pair => pair.Split(':', 2))
            .Where(pair => pair.Length == 2 && pair[0].Trim().Length > 0)
            .Select(pair => KeyValuePair.Create(ScreenTable.Plain(pair[0]), TableAnswer.Message(ScreenTable.Plain(pair[1]))))];
    }

    /// <summary>The messages a messages document lists, in their order.</summary>
    /// <param name="messages">A document of the kind <see cref="TableDocument.Messages"/>.</param>
    public static IReadOnlyList<string> Messages(TableDocument messages)
    {
        ArgumentNullException.ThrowIfNull(messages);
        return [.. (messages.Top.FirstOrDefault()?.Rows ?? []).Select(row => row["Message"]).Where(message => message.Length > 0)];
    }
}
