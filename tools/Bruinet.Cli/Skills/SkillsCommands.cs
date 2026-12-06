using System.CommandLine;

namespace Bruinet.Cli.Skills;

/// <summary><c>bruinet skills</c>: the skills agents follow, checked for their form.</summary>
internal static class SkillsCommands
{
    public static Command Build(CliIo io) => new("skills", "The skills agents follow (a folder with a SKILL.md): check their form.")
    {
        Check(io),
    };

    private static Command Check(CliIo io)
    {
        var paths = new Argument<string[]>("path") { Description = "A SKILL.md, or a folder: every SKILL.md under it.", Arity = ArgumentArity.OneOrMore };
        var rules = new Option<string?>("--rules") { Description = "The folder of the transform rules (a migration's 020-architecture/060-Transforms, or a pack's rules), for the rule ids the skills name. Without it they are not checked, and a note says so." };
        var command = new Command("check", "Check the form of skills by six criteria: (1) the name is the folder's; (2) the description says what and, in a sentence that starts with \"Use\", when; (3) a row in the AGENTS.md above it; (4) every relative link resolves; (5) a line resting on one migration's record (D-, F-, KD-) says it was seen once; (6) every rule id it names is a file of --rules. A line per finding, 'file(line): criterion: what'. Exit 1 on a finding.")
        {
            paths, rules,
        };
        command.Action(io, parsed =>
        {
            var folder = parsed.GetValue(rules) is { Length: > 0 } given ? Path.GetFullPath(given, io.CurrentDirectory) : null;
            if (folder is not null && !Directory.Exists(folder))
                throw new ArgumentException($"The rules folder {folder} does not exist.");
            var files = parsed.GetValue(paths)!.SelectMany(path => SkillForm.Files(Path.GetFullPath(path, io.CurrentDirectory))).Distinct(StringComparer.Ordinal).ToList();
            var count = 0;
            foreach (var file in files)
            {
                var check = SkillForm.Check(file, folder);
                var shown = Path.GetRelativePath(io.CurrentDirectory, file);
                foreach (var finding in check.Findings)
                    io.Out.WriteLine($"{shown}({finding.Line}): {finding.Criterion}: {finding.Message}");
                foreach (var note in check.Notes)
                    io.Error.WriteLine($"{shown}: {note}");
                count += check.Findings.Count;
            }

            io.Out.WriteLine($"{files.Count} {(files.Count == 1 ? "skill" : "skills")}, {count} {(count == 1 ? "finding" : "findings")}");
            return count == 0 ? 0 : 1;
        });
        return command;
    }
}
