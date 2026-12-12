using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Bruinet.WebForms.Reader;

/// <summary>
/// Reads a Web Forms app's source and makes Bruinet's inventory of it (format 1). It never builds or runs the app.
/// The pack's AGENTS.md says which unit each part of the app becomes.
/// </summary>
internal sealed partial class WebFormsReader
{
    public const string Version = "webforms-reader 0.2";

    /// <summary>The markup files and the unit kind each makes.</summary>
    private static readonly Dictionary<string, string> MarkupKinds = new(StringComparer.OrdinalIgnoreCase)
    {
        [".aspx"] = "page",
        [".master"] = "master",
        [".ascx"] = "control",
        [".asax"] = "application",
        [".ashx"] = "handler",
        [".asmx"] = "service",
    };

    /// <summary>
    /// Script names that packages register with the ScriptManager, and the address each stands for. Read from the
    /// packages, not from the app: a use made by one is marked <c>by_name</c>.
    /// </summary>
    private static readonly Dictionary<string, (string Package, string Path)> PackageScripts = new(StringComparer.Ordinal)
    {
        ["MsAjaxBundle"] = ("Microsoft.AspNet.Web.Optimization.WebForms", "~/bundles/MsAjaxJs"),
        ["WebFormsBundle"] = ("Microsoft.AspNet.Web.Optimization.WebForms", "~/bundles/WebFormsJs"),
        ["jquery"] = ("AspNet.ScriptManager.jQuery", "~/Scripts/jquery-{version}.js"),
        ["bootstrap"] = ("AspNet.ScriptManager.bootstrap", "~/Scripts/bootstrap.js"),
    };

    private readonly WebProject _project;
    private readonly List<string> _warnings;
    private readonly CSharpCode _code;
    private readonly Tables _tables;
    private readonly SortedDictionary<string, Unit> _units = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Unit> _owners = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<INamedTypeSymbol, Unit> _types = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<string, Unit> _routes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<string>> _namedScripts = new(StringComparer.Ordinal);
    private readonly List<(Unit Unit, string File, Markup Markup)> _markups = [];
    private readonly JsonObject _facts = [];
    private Unit? _config;
    private HashSet<string> _configKeys = new(StringComparer.Ordinal);

    private WebFormsReader(WebProject project, List<string> warnings)
    {
        _project = project;
        _warnings = warnings;
        _code = CSharpCode.Read(project);
        _tables = new Tables(_code, warnings);
    }

    /// <summary>Reads the source under <paramref name="root"/> and gives the inventory.</summary>
    public static JsonObject Read(string root, string rootName, string? commit, IisRules rules)
    {
        var warnings = new List<string>();
        var project = WebProject.Find(root, rules, warnings);
        var reader = new WebFormsReader(project, warnings);
        reader.ReadAll();

        var source = new JsonObject { ["root"] = rootName };
        if (commit is not null)
        {
            source["commit"] = commit;
        }

        source["language"] = "csharp";
        source["framework"] = "webforms";
        return new JsonObject
        {
            ["format"] = 2,
            ["reader"] = Version,
            ["source"] = source,
            ["facts"] = reader._facts,
            ["warnings"] = Unit.Strings(warnings),
            ["units"] = new JsonArray([.. reader._units.Values.Select(unit => (JsonNode)unit.ToJson())]),
        };
    }

    private void ReadAll()
    {
        _tables.Read();
        _facts["web_project"] = _project.Prefix.TrimEnd('/') is { Length: > 0 } prefix ? prefix : ".";
        ReadProjectFiles();
        ReadConfig();
        ReadMarkupUnits();
        ReadTables();
        ReadSql();
        ReadTypes();
        ReadRoutes();
        ReadBundles();
        ReadStatic();
        LinkTypes();
        LinkMarkup();
        LinkBundles();
    }

    private Unit Add(string kind, string module, string name, string file, int line, string? id = null)
    {
        id ??= $"{module}.{kind}.{name}";
        if (_units.ContainsKey(id))
        {
            var number = 2;
            while (_units.ContainsKey($"{id}.{number}"))
            {
                number++;
            }

            _warnings.Add($"{file}: a second {kind} named {name} in {module}; its id is {id}.{number}");
            id = $"{id}.{number}";
        }

        var unit = new Unit(id, kind, module, name, _project.SourcePath(file), line);
        _units[id] = unit;
        Own(file, unit);
        return unit;
    }

    /// <summary>Marks a file of the web project as read into a unit: its own file or a part of it.</summary>
    private void Own(string file, Unit unit) => _owners.TryAdd(file, unit);

    private static string WithoutExtension(string file)
    {
        var name = Path.GetFileName(file);
        var dot = name.LastIndexOf('.');
        return dot > 0 ? name[..dot] : name;
    }

    /// <summary>The project file and packages.config: facts of the whole app, no unit.</summary>
    private void ReadProjectFiles()
    {
        foreach (var file in _project.Files)
        {
            var extension = Path.GetExtension(file);
            if (extension.Equals(".csproj", StringComparison.OrdinalIgnoreCase) || extension.Equals(".vbproj", StringComparison.OrdinalIgnoreCase))
            {
                var document = XDocument.Parse(_project.ReadText(file));
                var framework = document.Descendants().FirstOrDefault(element => element.Name.LocalName is "TargetFrameworkVersion" or "TargetFramework")?.Value;
                _facts["project"] = new JsonObject { ["file"] = _project.SourcePath(file), ["target_framework"] = framework };
            }
            else if (Path.GetFileName(file).Equals("packages.config", StringComparison.OrdinalIgnoreCase))
            {
                var document = XDocument.Parse(_project.ReadText(file));
                _facts["packages"] = Unit.Strings(document.Descendants("package").Select(package => $"{(string?)package.Attribute("id")}@{(string?)package.Attribute("version")}"));
            }
        }
    }

    private bool HasPackage(string id)
        => _facts["packages"] is JsonArray packages && packages.Any(package => package?.GetValue<string>().StartsWith(id + "@", StringComparison.OrdinalIgnoreCase) == true);

    /// <summary>Web.config is a unit of its own, with its transforms as parts; another .config file is one too.</summary>
    private void ReadConfig()
    {
        foreach (var file in _project.Files.Where(file => file.EndsWith(".config", StringComparison.OrdinalIgnoreCase)))
        {
            var name = Path.GetFileName(file);
            if (name.Equals("packages.config", StringComparison.OrdinalIgnoreCase) || name.Equals("Bundle.config", StringComparison.OrdinalIgnoreCase)
                || (name.StartsWith("Web.", StringComparison.OrdinalIgnoreCase) && !name.Equals("Web.config", StringComparison.OrdinalIgnoreCase) && !file.Contains('/', StringComparison.Ordinal)))
            {
                continue;
            }

            var unit = Add("config", WebProject.ModuleOf(file), file.Contains('/', StringComparison.Ordinal) ? file : name, file, 1);
            if (name.Equals("Web.config", StringComparison.OrdinalIgnoreCase) && !file.Contains('/', StringComparison.Ordinal))
            {
                _config = unit;
                ReadWebConfig(file, unit);
            }
        }
    }

    private void ReadWebConfig(string file, Unit unit)
    {
        foreach (var transform in _project.Files.Where(other => !other.Contains('/', StringComparison.Ordinal) && other.StartsWith("Web.", StringComparison.OrdinalIgnoreCase)
                     && other.EndsWith(".config", StringComparison.OrdinalIgnoreCase) && !other.Equals("Web.config", StringComparison.OrdinalIgnoreCase)))
        {
            unit.AddFact("transforms", _project.SourcePath(transform));
            Own(transform, unit);
        }

        XDocument document;
        try
        {
            document = XDocument.Parse(_project.ReadText(file));
        }
        catch (System.Xml.XmlException error)
        {
            _warnings.Add($"{file}: not XML ({error.Message})");
            return;
        }

        foreach (var setting in document.Descendants("appSettings").Elements("add"))
        {
            unit.AddFact("app_settings", new JsonObject { ["key"] = (string?)setting.Attribute("key"), ["value"] = (string?)setting.Attribute("value") });
            _configKeys.Add((string?)setting.Attribute("key") ?? "");
        }

        // A connection string may hold a secret: its name and provider are kept, never the string.
        foreach (var connection in document.Descendants("connectionStrings").Elements("add"))
        {
            unit.AddFact("connection_strings", new JsonObject { ["name"] = (string?)connection.Attribute("name"), ["provider"] = (string?)connection.Attribute("providerName") });
            _configKeys.Add((string?)connection.Attribute("name") ?? "");
            _configKeys.Add("name=" + (string?)connection.Attribute("name"));
        }

        foreach (var module in document.Descendants("modules").Elements("add").Concat(document.Descendants("httpModules").Elements("add")))
        {
            var label = $"{(string?)module.Attribute("name")}: {((string?)module.Attribute("type"))?.Split(',')[0]}";
            if (unit.Facts.TryGetValue("modules", out var list) && list is JsonArray array && array.Any(item => item?.GetValue<string>() == label))
            {
                continue;
            }

            unit.AddFact("modules", label);
        }

        foreach (var handler in document.Descendants("handlers").Elements("add").Concat(document.Descendants("httpHandlers").Elements("add")))
        {
            unit.AddFact("handlers", new JsonObject { ["path"] = (string?)handler.Attribute("path"), ["verb"] = (string?)handler.Attribute("verb"), ["type"] = ((string?)handler.Attribute("type"))?.Split(',')[0] });
            _warnings.Add($"{file}: a handler at {(string?)handler.Attribute("path")} is configured; its addresses are not read");
        }

        string? Attribute(string element, string attribute) => (string?)document.Descendants(element).FirstOrDefault()?.Attribute(attribute);
        unit.Facts["target_framework"] = Attribute("compilation", "targetFramework");
        unit.Facts["session_state"] = Attribute("sessionState", "mode") ?? "InProc (ASP.NET's default)";
        unit.Facts["authentication"] = Attribute("authentication", "mode") ?? "Windows (ASP.NET's default)";
        unit.Facts["culture"] = Attribute("globalization", "culture");
        if (Attribute("customErrors", "mode") is { } errors)
        {
            unit.Facts["custom_errors"] = errors;
        }
    }

    /// <summary>A page, a master page, a user control, Global.asax, a handler or a service: one unit with its code-behind.</summary>
    private void ReadMarkupUnits()
    {
        foreach (var file in _project.Files)
        {
            if (!MarkupKinds.TryGetValue(Path.GetExtension(file), out var kind))
            {
                continue;
            }

            var markup = Markup.Read(_project.ReadText(file));
            var unit = Add(kind, WebProject.ModuleOf(file), WithoutExtension(file), file, 1);
            _markups.Add((unit, file, markup));
            if (kind is "page" or "handler" or "service")
            {
                foreach (var address in _project.AddressesOf(file))
                {
                    unit.At.Add(address);
                }
            }

            if (markup.Directive is null)
            {
                _warnings.Add($"{file}: no directive; read as markup only");
            }

            ReadCodeBehind(file, markup, unit);
            ReadMarkupFacts(markup, unit);
        }
    }

    private void ReadCodeBehind(string file, Markup markup, Unit unit)
    {
        var folder = file.Contains('/', StringComparison.Ordinal) ? file[..(file.LastIndexOf('/') + 1)] : "";
        var codeBehind = markup.Attributes.GetValueOrDefault("CodeBehind") ?? markup.Attributes.GetValueOrDefault("CodeFile");
        if (codeBehind is not null && _project.FileAt(folder + codeBehind) is { } found)
        {
            Own(found, unit);
        }

        var inherits = markup.Attributes.GetValueOrDefault("Inherits") ?? markup.Attributes.GetValueOrDefault("Class");
        if (inherits is null)
        {
            return;
        }

        unit.Facts["class"] = inherits;
        if (_code.Compilation.GetTypeByMetadataName(inherits) is not { } type)
        {
            if (!inherits.StartsWith("System.", StringComparison.Ordinal))
            {
                _warnings.Add($"{file}: its class {inherits} is not in the source");
            }

            return;
        }

        _types[type] = unit;
        foreach (var location in type.Locations.Where(location => location.IsInSource))
        {
            if (location.SourceTree?.FilePath is { } part)
            {
                Own(part, unit);
                if (!part.Equals(file, StringComparison.OrdinalIgnoreCase))
                {
                    unit.AddFact("parts", _project.SourcePath(part));
                }
            }
        }

        foreach (var method in type.GetMembers().OfType<IMethodSymbol>().Where(method => method.MethodKind == MethodKind.Ordinary))
        {
            unit.AddFact(Regex.IsMatch(method.Name, "^(Page|Application|Session)_") ? "events" : "methods", method.Name);
        }

        foreach (var property in type.GetMembers().OfType<IPropertySymbol>().Where(property => property is { DeclaredAccessibility: Accessibility.Public, SetMethod: not null }))
        {
            if (CSharpCode.TopLevel(property.Type) is { TypeKind: TypeKind.Interface } service)
            {
                unit.AddFact("injected", $"{property.Name}: {service.Name}");
            }
        }
    }

    private static void ReadMarkupFacts(Markup markup, Unit unit)
    {
        if (markup.Directive is not null)
        {
            unit.Facts["directive"] = markup.Directive;
        }

        if (markup.Attributes.TryGetValue("Title", out var title))
        {
            unit.Facts["title"] = title;
        }

        if (markup.Attributes.TryGetValue("MasterPageFile", out var master))
        {
            unit.Facts["master"] = master;
        }

        foreach (var tag in markup.ServerTags)
        {
            var name = tag.Name;
            if (name.Equals("asp:Content", StringComparison.OrdinalIgnoreCase))
            {
                unit.AddFact("fills", tag.Attributes.GetValueOrDefault("ContentPlaceHolderID"));
                continue;
            }

            if (name.Equals("asp:ContentPlaceHolder", StringComparison.OrdinalIgnoreCase))
            {
                unit.AddFact("placeholders", tag.Id);
                continue;
            }

            unit.AddFact("controls", tag.Label);
            if (name.EndsWith("Validator", StringComparison.OrdinalIgnoreCase))
            {
                var validator = new JsonObject { ["validator"] = name };
                foreach (var attribute in new[] { "ControlToValidate", "ErrorMessage", "Type", "MinimumValue", "MaximumValue", "ValidationExpression", "Operator", "ValueToCompare", "ControlToCompare", "ClientValidationFunction", "OnServerValidate" })
                {
                    if (tag.Attributes.TryGetValue(attribute, out var value))
                    {
                        validator[attribute] = value;
                    }
                }

                unit.AddFact("validators", validator);
            }

            foreach (var (attribute, value) in tag.Attributes)
            {
                if ((attribute.StartsWith("On", StringComparison.Ordinal) && attribute.Length > 2 && char.IsUpper(attribute[2]))
                    || attribute is "SelectMethod" or "InsertMethod" or "UpdateMethod" or "DeleteMethod")
                {
                    unit.AddFact("handlers", new JsonObject { ["control"] = tag.Label, ["event"] = attribute, ["handler"] = value });
                }
            }
        }

        foreach (var (value, _) in markup.DynamicAddresses)
        {
            unit.AddFact("dynamic_addresses", value);
        }
    }

    /// <summary>A table per entity of the model, in the module <c>db</c>.</summary>
    private void ReadTables()
    {
        foreach (var entity in _tables.Entities)
        {
            var (name, read) = entity.TableName();
            var declaration = entity.Type.DeclaringSyntaxReferences[0];
            var file = declaration.SyntaxTree.FilePath;
            var unit = Add("table", "db", name, file, CSharpCode.LineOf(declaration.GetSyntax()), $"table.{name}");
            _types[entity.Type] = unit;
            unit.Facts["class"] = entity.Type.Name;
            unit.Facts["of"] = entity.Context.Name;
            if (!read)
            {
                unit.Facts["name_by"] = "the class's name: no ToTable and no [Table]; Entity Framework may name it otherwise";
                _warnings.Add($"{file}: the table of {entity.Type.Name} has no name in the code (no ToTable, no [Table]); the class's name is used");
            }
        }

        foreach (var entity in _tables.Entities)
        {
            var unit = _types[entity.Type];
            unit.Facts["columns"] = entity.ColumnsJson(TableOf, _code);
            if (entity.Ignored.Count > 0)
            {
                unit.Facts["ignored"] = Unit.Strings(entity.Ignored);
            }

            foreach (var relation in entity.Relations)
            {
                if (!entity.Navigations.TryGetValue(relation.Navigation, out var target))
                {
                    continue;
                }

                var other = _types[target];
                unit.AddFact("relations", new JsonObject { ["name"] = relation.Navigation, ["to"] = other.Id, ["by"] = relation.By });
                foreach (var key in relation.ForeignKeys)
                {
                    unit.AddFact("references", new JsonObject { ["column"] = key, ["table"] = other.Name });
                    unit.Code.Add(other.Id);
                }
            }
        }
    }

    private (string Table, string? Key) TableOf(INamedTypeSymbol type)
    {
        var entity = _tables.Of(type);
        return (entity.TableName().Name, entity.Keys.FirstOrDefault());
    }

    /// <summary>A sequence per <c>CREATE SEQUENCE</c> in a .sql file, in the module <c>db</c>.</summary>
    private void ReadSql()
    {
        foreach (var file in _project.Files.Where(file => file.EndsWith(".sql", StringComparison.OrdinalIgnoreCase)))
        {
            var text = _project.ReadText(file);
            var found = false;
            foreach (Match match in CreateSequence().Matches(text))
            {
                var unit = Add("sequence", "db", match.Groups[1].Value, file, text[..match.Index].Count(character => character == '\n') + 1, $"sequence.{match.Groups[1].Value}");
                foreach (var part in new[] { "start", "increment" })
                {
                    if (Regex.Match(text, part == "start" ? @"START\s+WITH\s+(-?\d+)" : @"INCREMENT\s+BY\s+(-?\d+)", RegexOptions.IgnoreCase) is { Success: true } value)
                    {
                        unit.Facts[part] = value.Groups[1].Value;
                    }
                }

                found = true;
            }

            if (!found)
            {
                _warnings.Add($"{file}: SQL without a CREATE SEQUENCE; not read");
            }
        }
    }

    /// <summary>Every other top-level type of the app is a class unit in its file's module.</summary>
    private void ReadTypes()
    {
        foreach (var (type, declarations) in _code.TopLevelTypes())
        {
            if (_types.ContainsKey(type))
            {
                continue;
            }

            var declaration = declarations.FirstOrDefault(item => !item.SyntaxTree.FilePath.EndsWith(".designer.cs", StringComparison.OrdinalIgnoreCase)) ?? declarations[0];
            var file = declaration.SyntaxTree.FilePath;
            var module = WebProject.ModuleOf(file);
            var id = _units.ContainsKey($"{module}.class.{type.Name}") ? $"{module}.class.{type.ToDisplayString()}" : null;
            var unit = Add("class", module, type.Name, file, CSharpCode.LineOf(declaration), id);
            unit.Facts["type"] = type.TypeKind.ToString().ToLowerInvariant();
            _types[type] = unit;
            foreach (var other in declarations.Where(item => item != declaration))
            {
                Own(other.SyntaxTree.FilePath, unit);
            }
        }

        foreach (var (file, tree) in _code.Trees)
        {
            if (!_owners.ContainsKey(file))
            {
                var attributes = tree.GetRoot().DescendantNodes().OfType<AttributeListSyntax>().Any(list => list.Target?.Identifier.ValueText == "assembly");
                _warnings.Add($"{_project.SourcePath(file)}: no type declared{(attributes ? ", only the assembly's attributes" : "")}; no unit");
            }
        }
    }

    /// <summary>
    /// <c>MapPageRoute(name, url, file)</c> gives a page an address more. FriendlyUrls gives every page its address
    /// without <c>.aspx</c>. Routes of MVC and Web API are not read, and say so.
    /// </summary>
    private void ReadRoutes()
    {
        foreach (var (file, tree) in _code.Trees)
        {
            foreach (var call in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                var name = CSharpCode.CalledName(call);
                var arguments = call.ArgumentList.Arguments.Select(argument => CSharpCode.Literal(argument.Expression)).ToList();
                if (name == "MapPageRoute" && arguments.Count >= 3)
                {
                    var (route, url, page) = (arguments[0], arguments[1], arguments[2]);
                    if (route is null || url is null || page is null || _project.FileAt(page) is not { } target || !_owners.TryGetValue(target, out var unit) || unit.Kind != "page")
                    {
                        _warnings.Add($"{_project.SourcePath(file)}:{CSharpCode.LineOf(call)}: a page route the reader cannot read ({call})");
                        continue;
                    }

                    unit.At.Add("/" + url);
                    unit.AddFact("routes", new JsonObject { ["name"] = route, ["url"] = url });
                    if (route.Length > 0)
                    {
                        _routes[route] = unit;
                    }
                }
                else if (name == "EnableFriendlyUrls")
                {
                    foreach (var page in _units.Values.Where(unit => unit.Kind == "page"))
                    {
                        var path = page.At.First(address => address.EndsWith(".aspx", StringComparison.OrdinalIgnoreCase));
                        page.At.Add(path[..^5]);
                    }

                    _warnings.Add($"{_project.SourcePath(file)}:{CSharpCode.LineOf(call)}: FriendlyUrls: every page answers without .aspx too; its settings are not read");
                }
                else if (name is "MapRoute" or "MapHttpRoute" or "MapODataServiceRoute" or "MapMvcAttributeRoutes" or "MapHttpAttributeRoutes")
                {
                    _warnings.Add($"{_project.SourcePath(file)}:{CSharpCode.LineOf(call)}: {name} is a route of MVC or Web API; not read");
                }
            }
        }
    }

    /// <summary>A bundle per <c>new ScriptBundle("~/…")</c> or <c>new StyleBundle("~/…")</c>, and per bundle in Bundle.config.</summary>
    private void ReadBundles()
    {
        foreach (var (file, tree) in _code.Trees)
        {
            foreach (var creation in tree.GetRoot().DescendantNodes().OfType<ObjectCreationExpressionSyntax>())
            {
                var type = creation.Type.ToString().Split('.')[^1];
                if (type is "ScriptBundle" or "StyleBundle" or "Bundle" && CSharpCode.Literal(creation.ArgumentList?.Arguments.FirstOrDefault()?.Expression) is { } path)
                {
                    var includes = new List<string>();
                    SyntaxNode node = creation;
                    while (node.Parent is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Include" or "IncludeDirectory" } member && member.Parent is InvocationExpressionSyntax call)
                    {
                        var arguments = call.ArgumentList.Arguments.Select(argument => CSharpCode.Literal(argument.Expression)).ToList();
                        includes.AddRange(member.Name.Identifier.ValueText == "Include" ? arguments.OfType<string>() : [$"{arguments[0]}/{arguments.ElementAtOrDefault(1) ?? "*"}"]);
                        node = call;
                    }

                    var bundle = Bundle(path, type, includes, file, CSharpCode.LineOf(creation));
                    if (CSharpCode.TopLevel(_code.Model(tree).GetEnclosingSymbol(creation.SpanStart)) is { } maker && _types.TryGetValue(maker, out var makerUnit))
                    {
                        makerUnit.Code.Add(bundle.Id);
                    }
                }

                if (type == "ScriptResourceDefinition" && creation.Parent is ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax define } }
                    && CSharpCode.CalledName(define) == "AddDefinition" && CSharpCode.Literal(define.ArgumentList.Arguments[0].Expression) is { } script)
                {
                    _namedScripts[script] = [.. creation.Initializer?.Expressions.OfType<AssignmentExpressionSyntax>()
                        .Where(assignment => assignment.Left.ToString() is "Path" or "DebugPath")
                        .Select(assignment => CSharpCode.Literal(assignment.Right)).OfType<string>() ?? []];
                }
            }
        }

        if (_project.Files.FirstOrDefault(file => file.Equals("Bundle.config", StringComparison.OrdinalIgnoreCase)) is { } config)
        {
            var document = XDocument.Parse(_project.ReadText(config));
            foreach (var bundle in document.Root?.Elements() ?? [])
            {
                if ((string?)bundle.Attribute("path") is { } path)
                {
                    Bundle(path, bundle.Name.LocalName, [.. bundle.Elements("include").Select(include => (string?)include.Attribute("path")).OfType<string>()], config, 1);
                }
            }
        }
    }

    private Unit Bundle(string path, string type, List<string> includes, string file, int line)
    {
        var address = "/" + path.TrimStart('~', '/');
        var existing = _units.Values.FirstOrDefault(unit => unit.Kind == "bundle" && unit.At.Contains(address));
        if (existing is not null)
        {
            _warnings.Add($"{_project.SourcePath(file)}:{line}: the bundle {path} is made in {existing.File} too; both are read, which one IIS serves is not");
        }

        var name = address.TrimStart('/');
        var unit = existing ?? Add("bundle", WebProject.FolderName(name.Split('/')[0]), name, file, line, $"{WebProject.FolderName(name.Split('/')[0])}.bundle.{name.Replace('/', '.')}");
        Own(file, unit);
        unit.At.Add(address);
        unit.AddFact("made", new JsonObject { ["by"] = type, ["in"] = $"{_project.SourcePath(file)}:{line}", ["includes"] = Unit.Strings(includes) });
        return unit;
    }

    /// <summary>Every other file IIS serves is a static unit at its address. A file it does not serve and nothing reads is named in a warning.</summary>
    private void ReadStatic()
    {
        foreach (var file in _project.Files)
        {
            if (_owners.ContainsKey(file) || file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var extension = Path.GetExtension(file);
            if (extension.Equals(".csproj", StringComparison.OrdinalIgnoreCase) || extension.Equals(".vbproj", StringComparison.OrdinalIgnoreCase)
                || Path.GetFileName(file).Equals("packages.config", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!_project.IsServed(file))
            {
                _warnings.Add($"{_project.SourcePath(file)}: IIS does not serve it and the reader reads nothing in it; no unit");
                continue;
            }

            var unit = Add("static", WebProject.ModuleOf(file), file, file, 1, $"{WebProject.ModuleOf(file)}.static.{file.Replace('/', '.')}");
            foreach (var address in _project.AddressesOf(file))
            {
                unit.At.Add(address);
            }
        }
    }

    /// <summary>
    /// The unit that answers at an address: by its address as written, or by a route's address with its parameters
    /// (<c>/Catalog/Edit/{id}</c>). IIS ignores case, and so does this.
    /// </summary>
    private Unit? UnitAt(string address)
    {
        var cut = address.IndexOfAny(['?', '#']);
        var path = cut >= 0 ? address[..cut] : address;
        if (path.Length == 0)
        {
            path = "/";
        }

        var exact = _units.Values.FirstOrDefault(unit => unit.At.Any(at => at.Equals(path, StringComparison.OrdinalIgnoreCase)));
        if (exact is not null)
        {
            return exact;
        }

        var segments = path.Split('/');
        return _units.Values.FirstOrDefault(unit => unit.At.Any(at =>
        {
            var pattern = at.Split('/');
            return pattern.Length == segments.Length && pattern.Zip(segments).All(pair => (pair.First.StartsWith('{') && pair.First.EndsWith('}') && pair.Second.Length > 0) || pair.First.Equals(pair.Second, StringComparison.OrdinalIgnoreCase));
        }));
    }

    /// <summary>An address written in the app, from the folder of the file that writes it, to the unit at it; null for one outside the app.</summary>
    private Unit? Resolve(string written, string folder, string where)
    {
        if (written.Length == 0 || written[0] == '#' || written.Contains("://", StringComparison.Ordinal) || written.StartsWith("//", StringComparison.Ordinal)
            || written.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) || written.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase)
            || written.StartsWith("data:", StringComparison.OrdinalIgnoreCase) || written.StartsWith("tel:", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var address = written switch
        {
            "~" => "/",
            _ when written.StartsWith("~/", StringComparison.Ordinal) => written[1..],
            _ when written.StartsWith('/') => written,
            _ => Relative(folder, written),
        };
        var unit = UnitAt(address);
        if (unit is null)
        {
            _warnings.Add($"{where}: {written} is no address of the app that the reader knows");
        }

        return unit;
    }

    /// <summary>A relative address from a folder: <c>../Content/a.css</c> from <c>Catalog</c> is <c>/Content/a.css</c>.</summary>
    private static string Relative(string folder, string written)
    {
        var segments = new List<string>(folder.Split('/', StringSplitOptions.RemoveEmptyEntries));
        foreach (var segment in written.Split('/'))
        {
            if (segment == "..")
            {
                if (segments.Count > 0)
                {
                    segments.RemoveAt(segments.Count - 1);
                }
            }
            else if (segment != ".")
            {
                segments.Add(segment);
            }
        }

        return "/" + string.Join('/', segments);
    }

    /// <summary>The uses of the C#: the app's types it names, and the routes, addresses, files, settings and SQL objects its strings name.</summary>
    private void LinkTypes()
    {
        foreach (var (type, declarations) in _code.TopLevelTypes())
        {
            var unit = _types[type];
            foreach (var declaration in declarations)
            {
                foreach (var used in _code.TypesUsedBy(declaration))
                {
                    if (_types.TryGetValue(used, out var other))
                    {
                        unit.Code.Add(other.Id);
                    }
                }

                // A table uses only the tables its keys point to: the entity's navigations are relations, not uses.
                if (unit.Kind == "table")
                {
                    unit.Code.RemoveWhere(id => id.StartsWith("table.", StringComparison.Ordinal) && !(unit.Facts.GetValueOrDefault("references") is JsonArray references
                        && references.Any(reference => "table." + reference?["table"]?.GetValue<string>() == id)));
                }

                foreach (var literal in declaration.DescendantNodes().OfType<LiteralExpressionSyntax>().Where(literal => literal.IsKind(SyntaxKind.StringLiteralExpression)))
                {
                    LinkLiteral(unit, literal);
                }
            }
        }
    }

    private void LinkLiteral(Unit unit, LiteralExpressionSyntax literal)
    {
        var value = literal.Token.ValueText;
        var file = literal.SyntaxTree.FilePath;
        var where = $"{_project.SourcePath(file)}:{CSharpCode.LineOf(literal)}";
        if (literal.Parent is ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax call } list } && list.Arguments[0].Expression == literal
            && CSharpCode.CalledName(call) is "GetRouteUrl" or "RouteUrl" or "RedirectToRoute" or "RedirectToRoutePermanent")
        {
            if (_routes.TryGetValue(value, out var page))
            {
                unit.Links.Add(page.Id);
            }
            else
            {
                _warnings.Add($"{where}: the route {value} is not among the routes read");
            }

            return;
        }

        if (value.Contains('*', StringComparison.Ordinal) || value.Contains("{version}", StringComparison.Ordinal))
        {
            // A pattern of a bundle's files: the bundle uses what it matches.
            return;
        }

        if (value == "~" || value.StartsWith("~/", StringComparison.Ordinal))
        {
            if (Resolve(value, "", where) is { } target)
            {
                unit.Links.Add(target.Id);
            }

            return;
        }

        if ((value.Contains('/', StringComparison.Ordinal) || value.Contains('\\', StringComparison.Ordinal)) && _project.FileAt(value) is { } path && _owners.TryGetValue(path, out var owner))
        {
            unit.Code.Add(owner.Id);
            unit.AddFact("by_path", owner.Id);
            return;
        }

        if (_config is not null && _configKeys.Contains(value))
        {
            unit.Code.Add(_config.Id);
            return;
        }

        if (SqlWords().IsMatch(value))
        {
            foreach (var other in _units.Values.Where(other => other.Kind is "sequence" or "table"))
            {
                if (Regex.IsMatch(value, $@"(?<![\w.]){Regex.Escape(other.Name)}(?!\w)", RegexOptions.IgnoreCase))
                {
                    unit.Code.Add(other.Id);
                    unit.AddFact("by_sql", other.Id);
                }
            }
        }
    }

    /// <summary>The uses of the markup: its master, its controls, its item types, and the addresses, routes and scripts it names.</summary>
    private void LinkMarkup()
    {
        foreach (var (unit, file, markup) in _markups)
        {
            var folder = file.Contains('/', StringComparison.Ordinal) ? file[..file.LastIndexOf('/')] : "";
            var where = _project.SourcePath(file);
            if (markup.Attributes.TryGetValue("MasterPageFile", out var master) && _project.FileAt(master) is { } masterFile && _owners.TryGetValue(masterFile, out var masterUnit))
            {
                unit.Code.Add(masterUnit.Id);
            }

            foreach (var register in markup.Registers)
            {
                if (register.TryGetValue("Src", out var source) && _project.FileAt(source) is { } control && _owners.TryGetValue(control, out var controlUnit))
                {
                    unit.Code.Add(controlUnit.Id);
                }
            }

            foreach (var tag in markup.ServerTags)
            {
                if (tag.Attributes.TryGetValue("ItemType", out var itemType) && _code.Compilation.GetTypeByMetadataName(itemType) is { } type && _types.TryGetValue(type, out var typeUnit))
                {
                    unit.Code.Add(typeUnit.Id);
                }

                if (tag.Name.Equals("asp:ScriptReference", StringComparison.OrdinalIgnoreCase) && tag.Attributes.TryGetValue("Name", out var script) && !tag.Attributes.ContainsKey("Path"))
                {
                    LinkScript(unit, script, $"{where}:{tag.Line}");
                }

                if (tag.Name.Equals("asp:ScriptManager", StringComparison.OrdinalIgnoreCase))
                {
                    _facts["framework_addresses"] = Unit.Strings(["/ScriptResource.axd", "/WebResource.axd"]);
                }
            }

            foreach (var (value, line) in markup.Addresses)
            {
                if (Resolve(value, folder, $"{where}:{line}") is { } target)
                {
                    unit.Links.Add(target.Id);
                }
            }

            foreach (var (name, line) in markup.RouteNames)
            {
                if (_routes.TryGetValue(name, out var page))
                {
                    unit.Links.Add(page.Id);
                }
                else
                {
                    _warnings.Add($"{where}:{line}: the route {name} is not among the routes read");
                }
            }

            CheckHandlers(unit, where);
        }
    }

    /// <summary>A ScriptManager's script by name: the app's own definition, or one a package registers (<c>by_name</c>).</summary>
    private void LinkScript(Unit unit, string script, string where)
    {
        if (_namedScripts.TryGetValue(script, out var paths))
        {
            foreach (var path in paths)
            {
                if (Resolve(path, "", where) is { } target)
                {
                    unit.Links.Add(target.Id);
                }
            }

            return;
        }

        if (PackageScripts.TryGetValue(script, out var known) && HasPackage(known.Package))
        {
            var path = known.Path;
            if (path.Contains("{version}", StringComparison.Ordinal))
            {
                var pattern = "^" + Regex.Escape(path[2..]).Replace(@"\{version}", @"[\d.]+", StringComparison.Ordinal) + "$";
                path = "~/" + (_project.Files.FirstOrDefault(file => Regex.IsMatch(file, pattern, RegexOptions.IgnoreCase)) ?? path[2..]);
            }

            if (Resolve(path, "", where) is { } target)
            {
                unit.Links.Add(target.Id);
                unit.AddFact("by_name", target.Id);
            }

            return;
        }

        _warnings.Add($"{where}: the script {script} is registered by a package the reader does not know; its address is not read");
    }

    private void CheckHandlers(Unit unit, string where)
    {
        if (unit.Facts.GetValueOrDefault("handlers") is not JsonArray handlers)
        {
            return;
        }

        var methods = unit.Facts.GetValueOrDefault("methods") as JsonArray;
        foreach (var handler in handlers)
        {
            var name = handler?["handler"]?.GetValue<string>();
            if (methods?.Any(method => method?.GetValue<string>() == name) != true)
            {
                _warnings.Add($"{where}: the handler {name} is not a method of the page's class");
            }
        }
    }

    /// <summary>A bundle uses the files it includes; <c>*</c> and <c>{version}</c> are matched against the files.</summary>
    private void LinkBundles()
    {
        foreach (var unit in _units.Values.Where(unit => unit.Kind == "bundle"))
        {
            foreach (var made in unit.Facts["made"]!.AsArray())
            {
                foreach (var include in made!["includes"]!.AsArray().Select(item => item!.GetValue<string>()))
                {
                    var pattern = "^" + Regex.Escape(include.TrimStart('~', '/')).Replace(@"\*", "[^/]*", StringComparison.Ordinal).Replace(@"\{version}", @"[\d.]+", StringComparison.Ordinal) + "$";
                    var files = _project.Files.Where(file => Regex.IsMatch(file, pattern, RegexOptions.IgnoreCase)).ToList();
                    if (files.Count == 0)
                    {
                        _warnings.Add($"{unit.File}: the bundle {unit.Name} includes {include}, which is no file");
                    }

                    foreach (var file in files.Where(file => _owners.ContainsKey(file)))
                    {
                        unit.Code.Add(_owners[file].Id);
                    }
                }
            }
        }
    }

    [GeneratedRegex(@"CREATE\s+SEQUENCE\s+(?:\[?\w+\]?\.)?\[?(\w+)\]?", RegexOptions.IgnoreCase)]
    private static partial Regex CreateSequence();

    // A statement, not a word: "Catalog/Delete/{id}" is a route.
    [GeneratedRegex(@"\b(SELECT\s[\s\S]*\bFROM\b|SELECT\s+NEXT\s+VALUE\s+FOR\b|INSERT\s+INTO\b|UPDATE\s+\S+\s+SET\b|DELETE\s+FROM\b|MERGE\s+INTO\b|EXEC(UTE)?\s+\w)", RegexOptions.IgnoreCase)]
    private static partial Regex SqlWords();
}
