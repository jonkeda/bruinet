using System.Reflection;
using Bruinet.Spec.Format;
using Xunit.Sdk;

namespace Bruinet.Spec.Xunit;

/// <summary>
/// Gives a theory the cases of a rule table (<c>docs/spec/table-formats.md</c>): a section of a
/// <c>*.tables.md</c> file. Every column but <c>#</c> is a parameter, as text, in the table's order.
/// </summary>
/// <param name="file">The file, as a path from the test assembly's folder or from a folder above it.</param>
/// <param name="table">The section's name, such as <c>Overdue</c>.</param>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class SpecTableAttribute(string file, string table) : DataAttribute
{
    /// <summary>The file, as given.</summary>
    public string File { get; } = file;

    /// <summary>The section's name.</summary>
    public string Table { get; } = table;

    /// <inheritdoc />
    public override IEnumerable<object[]> GetData(MethodInfo testMethod)
    {
        ArgumentNullException.ThrowIfNull(testMethod);
        var path = Find(File) ?? throw new FileNotFoundException($"The spec table file '{File}' was not found in {AppContext.BaseDirectory} or a folder above it.", File);
        var document = TableDocument.Read(System.IO.File.ReadAllText(path));
        var found = document.Section(Table)?.Tables.FirstOrDefault()
            ?? throw new InvalidOperationException($"'{File}' has no table under \"## {Table}\". It has: {string.Join(", ", document.Sections.Select(section => section.Name))}.");
        var columns = SpecTableCases.Columns(found);
        var parameters = testMethod.GetParameters().Length;
        if (parameters != columns.Count)
        {
            throw new InvalidOperationException(
                $"{testMethod.DeclaringType?.Name}.{testMethod.Name} takes {parameters} values and the table \"{Table}\" has {columns.Count}: {string.Join(", ", columns)}.");
        }

        return SpecTableCases.Of(found).Select(values => values.Cast<object>().ToArray());
    }

    private static string? Find(string file)
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var path = Path.Combine(folder.FullName, file);
            if (System.IO.File.Exists(path))
                return path;
        }

        return null;
    }
}
