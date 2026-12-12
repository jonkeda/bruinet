using Bruinet.C4.Json;
using Bruinet.C4.Models;
using Bruinet.C4.Syntax;

namespace Bruinet.C4.Dsl;

// Ported from com.structurizr.dsl.WorkspaceParser and StructurizrDslParser.configureFrom (Structurizr, Apache 2.0),
// modified: no URL is read.
internal sealed partial class WorkspaceReader
{
    // workspace extends <file>: the workspace of a DSL file, with its identifiers, constants, archetypes and identifier
    // scope, or of a workspace JSON file, with the DSL identifiers it kept. False when the file has errors: they are
    // recorded at their own lines, and the workspace that extends it is not read.
    private bool Extend(Statement statement, IReadOnlyList<string> tokens)
    {
        if (tokens.Count != 3)
        {
            throw Error(statement, Codes.WrongArguments, "Expected: workspace extends <file|url>");
        }

        var source = tokens[2];
        if (source.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || source.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            throw new ReadException(statement.First, Codes.IncludeUrl, $"Extending a workspace from a URL is not read by Bruinet.C4: {source}", "copy the workspace beside this file and extend it by its path");
        }

        var file = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Span(statement).File) ?? string.Empty, source));
        if (options.Root is { } root && !Inside(file, root))
        {
            throw Error(statement, Codes.IncludeMissing, $"{file} is outside {root}");
        }

        if (Directory.Exists(file))
        {
            throw Error(statement, Codes.IncludeMissing, $"{file} should be a single file");
        }

        if (!File.Exists(file))
        {
            throw Error(statement, Codes.IncludeMissing, $"{file} could not be found");
        }

        if (extended.Contains(file) || string.Equals(file, Path.GetFullPath(Span(statement).File), StringComparison.OrdinalIgnoreCase))
        {
            throw Error(statement, Codes.IncludeSelf, $"{file} extends itself");
        }

        if (file.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            At(statement, () =>
            {
                var (read, named) = WorkspaceJson.Read(File.ReadAllText(file));
                workspace = read;
                foreach (var (identifier, item) in named)
                {
                    identifiers.Register(identifier, item);
                }
            });
        }
        else
        {
            var parent = new WorkspaceReader(options, new HashSet<string>(extended, StringComparer.OrdinalIgnoreCase) { Path.GetFullPath(Span(statement).File) });
            var (read, diagnostics) = parent.ReadAll(DslSyntax.Parse(file));
            if (read is null)
            {
                errors.AddRange(diagnostics);
                return false;
            }

            workspace = read;
            identifiers = parent.identifiers;
            archetypes = parent.archetypes;
            foreach (var (name, value) in parent.constants)
            {
                constants[name] = value;
            }
        }

        // upstream's WorkspaceParser sets the default strategy again, whatever the extended workspace had.
        Model.ImpliedRelationships = ImpliedRelationships.UnlessAnyExists;
        extending = Model.Elements.Count > 0;
        return true;
    }

    // When extending a workspace, a person, software system, container or component written with the name of one
    // before is that one, given the description (and technology) again (upstream's isExtendingWorkspace).
    private T Made<T>(IEnumerable<T> siblings, string name, Func<T> add, string description, string? technology = null)
        where T : Element
    {
        if (!extending || siblings.FirstOrDefault(e => e.Name == name) is not { } found)
        {
            return add();
        }

        found.Description = description;
        if (technology is not null)
        {
            SetTechnology(found, technology);
        }

        return found;
    }

    private static bool Inside(string path, string root)
    {
        var relative = Path.GetRelativePath(Path.GetFullPath(root), path);
        return relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) && !Path.IsPathRooted(relative);
    }
}
