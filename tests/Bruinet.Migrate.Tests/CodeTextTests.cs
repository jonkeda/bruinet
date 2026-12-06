using System.Text;

namespace Bruinet.Migrate.Tests;

/// <summary>
/// A file of code is marked without its comments (AD-061): a change of comments only leaves the mark, and so the
/// stamp of the tests and the compare report, as they were; any change of what the compiler, the database or the page
/// reads does not. Each form is shown both ways, with the places where a comment's marks are no comment.
/// </summary>
public sealed class CodeTextTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-code-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void A_change_of_comments_in_csharp_leaves_its_mark_and_a_change_of_code_or_text_does_not()
    {
        const string Before = """
            using System;

            // KD-06: what the old app made.
            namespace Shop;

            public sealed class Item
            {
                public string Url => "http://example.com/a"; // where it is
                /* a block */ public int Count { get; } = 1;
            }
            """;

        Same(".cs", Before, Before.Replace("// KD-06: what the old app made.", "// KD-06: what the old app made, said again\n// over two lines.", StringComparison.Ordinal));
        Same(".cs", Before, Before.Replace("// where it is", "/* where */", StringComparison.Ordinal).Replace("/* a block */ ", string.Empty, StringComparison.Ordinal));
        Same(".cs", Before, Before.Replace("// KD-06: what the old app made.\n", string.Empty, StringComparison.Ordinal));
        Same(".cs", "int x = a/**/+b;", "int x = a +b;");

        Differs(".cs", Before, Before.Replace("Count { get; } = 1", "Count { get; } = 2", StringComparison.Ordinal));
        // What looks like a comment in a text is the text.
        Differs(".cs", Before, Before.Replace("http://example.com/a", "http://example.com/b", StringComparison.Ordinal));
        Differs(".cs", "var a = @\"x // y\";", "var a = @\"x // z\";");
        Differs(".cs", "var a = @\"x \"\" // y\";", "var a = @\"x \"\" // z\";");
        Differs(".cs", "var a = $\"{(b ? \"x\" : \"y\")} // y\";", "var a = $\"{(b ? \"x\" : \"y\")} // z\";");
        Differs(".cs", "var a = $\"{d:yyyy'-'MM} // y\";", "var a = $\"{d:yyyy'-'MM} // z\";");
        Differs(".cs", "var a = \"\"\"\n  /* x */\n  \"\"\";", "var a = \"\"\"\n  /* y */\n  \"\"\";");
        Differs(".cs", "var q = '\"'; var s = \"// x\";", "var q = '\"'; var s = \"// y\";");
        Differs(".cs", "#region Don't touch\nvar s = \"// x\";", "#region Don't touch\nvar s = \"// y\";");
        // A doc comment is read by the compiler: it is code.
        Differs(".cs", "/// <summary>One.</summary>\nint x;", "/// <summary>Two.</summary>\nint x;");
    }

    [Fact]
    public void A_change_of_comments_in_rust_leaves_its_mark_and_a_doc_comment_or_a_raw_text_does_not()
    {
        const string Before = """
            // The pages of the blog.
            fn index<'a>(posts: &'a [Post]) -> &'a str {
                /* outer /* nested */ still outer */
                let quote = '"';
                "the index" // its title
            }
            """;

        Same(".rs", Before, Before.Replace("// The pages of the blog.", "// The pages of the blog, said otherwise.", StringComparison.Ordinal));
        Same(".rs", Before, Before.Replace("/* outer /* nested */ still outer */", "/* one */", StringComparison.Ordinal));
        Same(".rs", Before, Before.Replace(" // its title", string.Empty, StringComparison.Ordinal));

        Differs(".rs", Before, Before.Replace("\"the index\"", "\"the list\"", StringComparison.Ordinal));
        Differs(".rs", "let a = r#\"x // y \"# ;", "let a = r#\"x // z \"# ;");
        Differs(".rs", "let a = b\"/* x */\";", "let a = b\"/* y */\";");
        // A doc comment is a doc test as well: code.
        Differs(".rs", "/// ```\n/// assert!(true);\n/// ```\nfn a() {}", "/// ```\n/// assert!(false);\n/// ```\nfn a() {}");
        Differs(".rs", "//! The crate.\nfn a() {}", "//! A crate.\nfn a() {}");
        Same(".rs", "//// a line of slashes\nfn a() {}", "//// another\nfn a() {}");
    }

    [Fact]
    public void Sql_xml_and_razor_have_their_own_comments_and_a_text_that_holds_them_is_no_comment()
    {
        // F-033: a SQL file's comment of two lines became three.
        Same(".sql", "-- One.\n-- Two.\nSET NOCOUNT ON;\nSELECT 'a--b' AS [x--y];", "-- One.\n-- Two,\n-- and three.\nSET NOCOUNT ON; /* why */\nSELECT 'a--b' AS [x--y];");
        Differs(".sql", "SELECT 'it''s -- a';", "SELECT 'it''s -- b';");
        Assert.Null(CodeText.WithoutComments(".sql", "SELECT 'it\\'s'; -- MySQL"));

        // F-033: an MSBuild file's comment changed in a line.
        Same(".props", "<Project>\n  <!-- served as the old app (`run.py`) -->\n  <PropertyGroup />\n</Project>", "<Project>\n  <!-- served as the old app\n       (`bruinet migrate compare-static`) -->\n  <PropertyGroup />\n</Project>");
        Differs(".csproj", "<Project><![CDATA[ <!-- a --> ]]></Project>", "<Project><![CDATA[ <!-- b --> ]]></Project>");

        Same(".razor", "<p>@* a note *@Hello</p>", "<p>@* another note *@Hello</p>");
        // An HTML comment is sent with the page, and `@@` is a written @.
        Differs(".razor", "<p><!-- a --></p>", "<p><!-- b --></p>");
        Differs(".razor", "<p>@@* a *@</p>", "<p>@@* b *@</p>");
    }

    [Fact]
    public void A_form_it_does_not_know_or_cannot_read_is_marked_by_its_bytes()
    {
        Assert.Null(CodeText.WithoutComments(".js", "// a"));
        Assert.Null(CodeText.WithoutComments(".py", "# a"));
        Assert.Null(CodeText.WithoutComments(".cs", "var s = \"no end;"));
        Assert.Null(CodeText.WithoutComments(".cs", "/* no end"));
        Assert.Null(CodeText.WithoutComments(".rs", "let s = r#\"no end\";"));

        // A file without comments has the mark of its bytes; one that is no UTF-8 text has only that.
        Assert.Equal(Fingerprint.Mark(Encoding.UTF8.GetBytes("fn a() {}\n")), Fingerprint.CodeMark(".rs", Encoding.UTF8.GetBytes("fn a() {}\r\n")));
        Assert.Null(Fingerprint.CodeMark(".rs", [0xff, 0xfe, 0x00]));
    }

    [Fact]
    public void A_report_or_a_stamp_counts_after_a_change_of_comments_and_one_written_before_still_counts_for_the_same_bytes()
    {
        var file = Path.Combine(_root, "target", "Page.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "// One.\nclass Page { }\n");
        Fingerprint Now() => Fingerprint.Of(_root, [Path.Combine(_root, "target")], []);
        var kept = Now();

        File.WriteAllText(file, "// One, and more.\n/* A block. */\nclass Page { } // the page\n");
        Assert.Null(kept.FirstChange(Now()));
        File.WriteAllText(file, "// One.\nclass Page { int x; }\n");
        Assert.Equal("`target/Page.cs` is not what was compared", kept.FirstChange(Now()));

        // A report or a stamp written before has the mark of the bytes: those bytes still count, and nothing else.
        File.WriteAllText(file, "// One.\nclass Page { }\n");
        var before = new Fingerprint(new Dictionary<string, string> { ["target/Page.cs"] = Fingerprint.Mark(File.ReadAllBytes(file)) });
        Assert.Null(before.FirstChange(Now()));
        File.WriteAllText(file, "// One, reworded.\nclass Page { }\n");
        Assert.Equal("`target/Page.cs` is not what was compared", before.FirstChange(Now()));
    }

    private static void Same(string extension, string before, string after)
    {
        var (one, two) = (CodeText.WithoutComments(extension, before), CodeText.WithoutComments(extension, after));
        Assert.NotNull(one);
        Assert.Equal(one, two);
    }

    private static void Differs(string extension, string before, string after)
    {
        var (one, two) = (CodeText.WithoutComments(extension, before), CodeText.WithoutComments(extension, after));
        Assert.NotNull(one);
        Assert.NotNull(two);
        Assert.NotEqual(one, two);
    }
}
