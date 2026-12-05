using System;
using System.Collections.Generic;
using System.Text;

namespace Bruinet.Bridges;

/// <summary>A SQL Server script cut into its batches at the lines that hold only <c>GO</c>, as sqlcmd cuts it.</summary>
internal static class SqlScript
{
    public static IReadOnlyList<string> Batches(string script)
    {
        var batches = new List<string>();
        var batch = new StringBuilder();
        foreach (var line in script.Replace("\r\n", "\n").Split('\n'))
        {
            if (line.Trim().Equals("GO", StringComparison.OrdinalIgnoreCase))
            {
                Add(batches, batch);
                continue;
            }

            batch.Append(line).Append('\n');
        }

        Add(batches, batch);
        return batches;
    }

    private static void Add(List<string> batches, StringBuilder batch)
    {
        if (batch.ToString().Trim().Length > 0)
        {
            batches.Add(batch.ToString());
        }

        batch.Clear();
    }
}
