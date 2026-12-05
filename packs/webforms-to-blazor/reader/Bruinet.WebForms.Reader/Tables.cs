using System.Globalization;
using System.Text.Json.Nodes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Bruinet.WebForms.Reader;

/// <summary>
/// The tables of an Entity Framework model (EF6 or EF Core): the entities a context names (<c>DbSet&lt;T&gt;</c>,
/// <c>Entity&lt;T&gt;()</c>, a configuration of <c>T</c>), with their columns from the entity's properties, its
/// annotations and the context's fluent calls. Columns are written in the one shape of Bruinet's inventory format.
/// </summary>
internal sealed class Tables(CSharpCode code, List<string> warnings)
{
    private static readonly HashSet<string> Scalars = new(StringComparer.Ordinal)
    {
        "bool", "byte", "sbyte", "short", "ushort", "int", "uint", "long", "ulong", "float", "double", "decimal", "char", "string",
        "System.DateTime", "System.DateTimeOffset", "System.TimeSpan", "System.Guid", "byte[]", "System.DateOnly", "System.TimeOnly",
    };

    private static readonly HashSet<string> BuilderTypes = new(StringComparer.Ordinal) { "EntityTypeConfiguration", "EntityTypeBuilder", "IEntityTypeConfiguration" };

    private readonly Dictionary<INamedTypeSymbol, Entity> _entities = new(SymbolEqualityComparer.Default);

    /// <summary>The entities by their class, in the order they were found.</summary>
    public IReadOnlyCollection<Entity> Entities => _entities.Values;

    public bool IsEntity(INamedTypeSymbol type) => _entities.ContainsKey(type);

    public Entity Of(INamedTypeSymbol type) => _entities[type];

    public void Read()
    {
        foreach (var (type, declarations) in code.TopLevelTypes())
        {
            if (IsContext(type))
            {
                ReadContext(type, declarations);
            }
        }

        foreach (var (type, declarations) in code.TopLevelTypes())
        {
            if (Configured(type) is { } entity)
            {
                foreach (var declaration in declarations)
                {
                    ReadFluent(declaration, entity);
                }
            }
        }

        foreach (var entity in _entities.Values)
        {
            ReadProperties(entity);
        }

        foreach (var entity in _entities.Values)
        {
            ReadConventions(entity);
        }
    }

    private static bool IsContext(INamedTypeSymbol type)
    {
        for (var base_ = type.BaseType; base_ is not null; base_ = base_.BaseType)
        {
            if (base_.Name is "DbContext" or "IdentityDbContext" or "ObjectContext")
            {
                return true;
            }
        }

        return false;
    }

    private Entity Add(INamedTypeSymbol type, INamedTypeSymbol context)
    {
        if (!_entities.TryGetValue(type, out var entity))
        {
            entity = new Entity(type, context);
            _entities[type] = entity;
        }

        return entity;
    }

    private void ReadContext(INamedTypeSymbol context, IReadOnlyList<MemberDeclarationSyntax> declarations)
    {
        foreach (var property in context.GetMembers().OfType<IPropertySymbol>())
        {
            if (property.Type is INamedTypeSymbol { Name: "DbSet" or "IDbSet", TypeArguments: [INamedTypeSymbol entity] } && CSharpCode.TopLevel(entity) is { } own)
            {
                Add(own, context).Sets.Add(property.Name);
            }
        }

        foreach (var declaration in declarations)
        {
            ReadFluent(declaration, null, context);
        }
    }

    /// <summary>A class that configures one entity: <c>: EntityTypeConfiguration&lt;T&gt;</c> or <c>: IEntityTypeConfiguration&lt;T&gt;</c>.</summary>
    private Entity? Configured(INamedTypeSymbol type)
    {
        foreach (var candidate in type.AllInterfaces.Append(type.BaseType))
        {
            if (candidate is { TypeArguments: [INamedTypeSymbol entity] } && BuilderTypes.Contains(candidate.Name) && CSharpCode.TopLevel(entity) is { } own)
            {
                return _entities.TryGetValue(own, out var found) ? found : Add(own, type);
            }
        }

        return null;
    }

    /// <summary>
    /// The fluent calls in a declaration. A chain starts at a builder of one entity: a parameter or a local of type
    /// <c>EntityTypeConfiguration&lt;T&gt;</c> (or <c>EntityTypeBuilder&lt;T&gt;</c>), a call of <c>Entity&lt;T&gt;()</c>,
    /// or, in a class that configures <paramref name="own"/>, a call without a receiver.
    /// </summary>
    private void ReadFluent(MemberDeclarationSyntax declaration, Entity? own, INamedTypeSymbol? context = null)
    {
        var model = code.Model(declaration.SyntaxTree);
        foreach (var last in declaration.DescendantNodes().OfType<InvocationExpressionSyntax>()
                     .Where(call => call.Parent is not MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax }))
        {
            var (receiver, calls) = CSharpCode.Chain(last);
            var entity = receiver is null ? own : BuilderOf(receiver, model, context ?? own?.Context);
            var start = 0;
            if (entity is null && calls.Count > 0 && CSharpCode.CalledName(calls[0]) == "Entity"
                && calls[0].Expression is MemberAccessExpressionSyntax { Name: GenericNameSyntax { TypeArgumentList.Arguments: [var argument] } }
                && CSharpCode.TopLevel(model.GetTypeInfo(argument).Type) is { } type && context is not null)
            {
                entity = Add(type, context);
                start = 1;
            }

            if (entity is not null)
            {
                ReadCalls(entity, calls.Skip(start).ToList());
            }
        }
    }

    private Entity? BuilderOf(ExpressionSyntax receiver, SemanticModel model, INamedTypeSymbol? context)
    {
        if (context is null || model.GetSymbolInfo(receiver).Symbol is not (IParameterSymbol or ILocalSymbol) || receiver is not IdentifierNameSyntax)
        {
            return null;
        }

        var symbol = model.GetSymbolInfo(receiver).Symbol!;
        var typeSyntax = symbol.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() switch
        {
            ParameterSyntax parameter => parameter.Type,
            VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax variable } => variable.Type,
            _ => null,
        };
        if (typeSyntax is GenericNameSyntax { TypeArgumentList.Arguments: [var argument] } generic && BuilderTypes.Contains(generic.Identifier.ValueText)
            && CSharpCode.TopLevel(model.GetTypeInfo(argument).Type) is { } type)
        {
            return Add(type, context);
        }

        return null;
    }

    private void ReadCalls(Entity entity, IReadOnlyList<InvocationExpressionSyntax> calls)
    {
        if (calls.Count == 0)
        {
            return;
        }

        var first = CSharpCode.CalledName(calls[0]);
        var arguments = calls[0].ArgumentList.Arguments;
        var argument = arguments.Count > 0 ? arguments[0].Expression : null;
        switch (first)
        {
            case "ToTable" when CSharpCode.Literal(argument) is { } table:
                entity.Table = table;
                break;
            case "HasKey":
                entity.Keys.Clear();
                entity.Keys.AddRange(CSharpCode.LambdaMembers(argument));
                break;
            case "Ignore":
                entity.Ignored.AddRange(CSharpCode.LambdaMembers(argument));
                break;
            case "Property" when CSharpCode.LambdaMembers(argument) is [var name]:
                foreach (var call in calls.Skip(1))
                {
                    entity.Rule(name, call);
                }

                break;
            case "HasRequired" or "HasOptional" or "HasOne" or "HasMany" when CSharpCode.LambdaMembers(argument) is [var navigation]:
                var keys = calls.Where(call => CSharpCode.CalledName(call) == "HasForeignKey")
                    .SelectMany(call => CSharpCode.LambdaMembers(call.ArgumentList.Arguments.FirstOrDefault()?.Expression)).ToList();
                entity.Relations.Add(new Relation(navigation, first, keys));
                break;
            default:
                break;
        }
    }

    /// <summary>The columns: public properties with a getter and a setter whose type is a value, an enum or a string.</summary>
    private void ReadProperties(Entity entity)
    {
        foreach (var property in entity.Type.GetMembers().OfType<IPropertySymbol>().Where(property => property is { IsStatic: false, DeclaredAccessibility: Accessibility.Public, GetMethod: not null, SetMethod: not null }))
        {
            var type = property.Type;
            var underlying = type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T, TypeArguments: [var inner] } ? inner : type;
            var shown = underlying.ToDisplayString();
            if (Scalars.Contains(shown) || underlying.TypeKind == TypeKind.Enum)
            {
                entity.Columns.Add(new Column(property, type));
            }
            else if (CSharpCode.TopLevel(underlying) is { } other && _entities.ContainsKey(other))
            {
                entity.Navigations[property.Name] = other;
            }
            else if (underlying is INamedTypeSymbol { TypeArguments: [var element] } && CSharpCode.TopLevel(element) is { } item && _entities.ContainsKey(item))
            {
                entity.Navigations[property.Name] = item;
            }
            else if (!entity.Ignored.Contains(property.Name) && !NotMapped(property))
            {
                warnings.Add($"{entity.Type.Locations[0].SourceTree?.FilePath}: {entity.Type.Name}.{property.Name} is of type {shown}, which is no column and no entity; left out");
            }
        }
    }

    private static bool NotMapped(IPropertySymbol property) => property.GetAttributes().Any(attribute => attribute.AttributeClass?.Name is "NotMapped" or "NotMappedAttribute");

    /// <summary>Entity Framework's conventions: a key named Id or &lt;Class&gt;Id, a foreign key named &lt;Navigation&gt;Id.</summary>
    private static void ReadConventions(Entity entity)
    {
        if (entity.Keys.Count == 0)
        {
            var key = entity.Columns.FirstOrDefault(column => column.Name == "Id" || column.Name == entity.Type.Name + "Id")
                      ?? entity.Columns.FirstOrDefault(column => column.Attribute("Key") is not null);
            if (key is not null)
            {
                entity.Keys.Add(key.Name);
                entity.KeyByConvention = key.Attribute("Key") is null;
            }
        }

        foreach (var navigation in entity.Navigations.Keys)
        {
            if (entity.Relations.Any(relation => relation.Navigation == navigation))
            {
                continue;
            }

            var key = entity.Columns.FirstOrDefault(column => column.Name == navigation + "Id");
            entity.Relations.Add(new Relation(navigation, "convention", key is null ? [] : [key.Name]));
        }
    }
}

/// <summary>An entity of the model and what makes its table.</summary>
internal sealed class Entity(INamedTypeSymbol type, INamedTypeSymbol context)
{
    public INamedTypeSymbol Type { get; } = type;

    /// <summary>The context that names it, or the class that configures it.</summary>
    public INamedTypeSymbol Context { get; } = context;

    /// <summary>The table's name: from <c>ToTable</c> or <c>[Table]</c>; else Entity Framework's own, which the reader does not make.</summary>
    public string? Table { get; set; }

    public List<string> Sets { get; } = [];

    public List<string> Keys { get; } = [];

    public bool KeyByConvention { get; set; }

    public List<string> Ignored { get; } = [];

    public List<Column> Columns { get; } = [];

    public Dictionary<string, INamedTypeSymbol> Navigations { get; } = new(StringComparer.Ordinal);

    public List<Relation> Relations { get; } = [];

    public Dictionary<string, List<InvocationExpressionSyntax>> Rules { get; } = new(StringComparer.Ordinal);

    public void Rule(string property, InvocationExpressionSyntax call)
    {
        if (!Rules.TryGetValue(property, out var list))
        {
            list = [];
            Rules[property] = list;
        }

        list.Add(call);
    }

    /// <summary>The name of its table, and whether that name was read or is the class's name.</summary>
    public (string Name, bool Read) TableName()
    {
        if (Table is not null)
        {
            return (Table, true);
        }

        var attribute = Type.GetAttributes().FirstOrDefault(item => item.AttributeClass?.Name is "Table" or "TableAttribute");
        if (attribute?.ConstructorArguments is [{ Value: string name }])
        {
            return (name, true);
        }

        return (Type.Name, false);
    }

    /// <summary>The columns in the inventory's one shape.</summary>
    public JsonArray ColumnsJson(Func<INamedTypeSymbol, (string Table, string? Key)> tableOf, CSharpCode code)
    {
        var columns = new JsonArray();
        foreach (var column in Columns.Where(column => !Ignored.Contains(column.Name) && column.Attribute("NotMapped") is null))
        {
            columns.Add(column.ToJson(this, tableOf, code));
        }

        return columns;
    }
}

/// <summary>A relation of an entity: by a fluent call (<c>HasRequired</c>, <c>HasOne</c>) or by convention.</summary>
internal sealed record Relation(string Navigation, string By, IReadOnlyList<string> ForeignKeys);

/// <summary>A column: a property of an entity, with its annotations.</summary>
internal sealed class Column(IPropertySymbol property, ITypeSymbol type)
{
    public string Name => property.Name;

    public AttributeData? Attribute(string name)
        => property.GetAttributes().FirstOrDefault(attribute => attribute.AttributeClass?.Name == name || attribute.AttributeClass?.Name == name + "Attribute");

    public JsonObject ToJson(Entity entity, Func<INamedTypeSymbol, (string Table, string? Key)> tableOf, CSharpCode code)
    {
        var rules = new Rules(entity.Rules.TryGetValue(Name, out var calls) ? calls : []);
        var syntax = property.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() as PropertyDeclarationSyntax;
        var nullableValue = type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T };
        var required = rules.Has("IsRequired") || Attribute("Required") is not null;
        var nullable = !rules.Has("IsOptional") && !nullableValue ? (type.IsReferenceType && !required) : !required;
        var json = new JsonObject
        {
            ["name"] = ColumnName(rules),
            ["type"] = syntax?.Type.ToString() ?? type.ToDisplayString(),
            ["nullable"] = nullable,
        };
        if (entity.Keys.Contains(Name))
        {
            json["key"] = true;
        }

        if (MaxLength(rules) is { } length)
        {
            json["max_length"] = length;
        }

        AddGenerated(json, entity, rules);
        if (AppDefault(entity, code) is { } appDefault)
        {
            json["app_default"] = appDefault;
        }

        AddReference(json, entity, tableOf);
        var validation = property.GetAttributes()
            .Where(attribute => attribute.AttributeClass?.Name is "RangeAttribute" or "Range" or "RegularExpressionAttribute" or "RegularExpression" or "EmailAddressAttribute" or "EmailAddress" or "CompareAttribute" or "Compare")
            .Select(attribute => attribute.ApplicationSyntaxReference?.GetSyntax().ToString() ?? "")
            .ToList();
        if (validation.Count > 0)
        {
            json["validation"] = Unit.Strings(validation);
        }

        if (!SymbolEqualityComparer.Default.Equals(property.ContainingType, entity.Type))
        {
            json["from"] = property.ContainingType.Name;
        }

        return json;
    }

    private string ColumnName(Rules rules)
    {
        if (rules.Called("HasColumnName") is { } renamed)
        {
            return renamed.Trim('"');
        }

        return Attribute("Column")?.ConstructorArguments is [{ Value: string column }, ..] ? column : Name;
    }

    private string? MaxLength(Rules rules)
    {
        if (rules.Called("HasMaxLength") is { } length)
        {
            return length;
        }

        return (Attribute("MaxLength") ?? Attribute("StringLength"))?.ConstructorArguments is [{ Value: int max }, ..] ? max.ToString(CultureInfo.InvariantCulture) : null;
    }

    /// <summary>The database's default and how a key is made: as configured, or Entity Framework's identity by convention.</summary>
    private void AddGenerated(JsonObject json, Entity entity, Rules rules)
    {
        if (rules.Called("HasDefaultValue") is { } value)
        {
            json["default"] = value;
        }
        else if (rules.Has("HasDefaultValueSql") || rules.Has("HasComputedColumnSql"))
        {
            json["default"] = "{?}";
        }

        if (rules.Called("HasDatabaseGeneratedOption") is { } generated)
        {
            json["generated"] = generated.Split('.')[^1];
        }
        else if (Attribute("DatabaseGenerated")?.ConstructorArguments is [{ Value: int option }])
        {
            json["generated"] = option switch { 0 => "None", 1 => "Identity", _ => "Computed" };
        }
        else if (entity.Keys is [var only] && only == Name && type.SpecialType is SpecialType.System_Int32 or SpecialType.System_Int64)
        {
            json["generated"] = "Identity (Entity Framework's convention)";
            json["default"] = "{?}";
        }
    }

    private void AddReference(JsonObject json, Entity entity, Func<INamedTypeSymbol, (string Table, string? Key)> tableOf)
    {
        foreach (var relation in entity.Relations.Where(relation => relation.ForeignKeys.Contains(Name)))
        {
            if (entity.Navigations.TryGetValue(relation.Navigation, out var target))
            {
                var (table, key) = tableOf(target);
                json["refers"] = $"{table}.{key ?? "?"}";
                if (relation.By == "HasRequired")
                {
                    json["nullable"] = false;
                }
            }
        }
    }

    /// <summary>What the entity's constructor or the property's initializer sets: a constant's value, or else the code as written.</summary>
    private string? AppDefault(Entity entity, CSharpCode code)
    {
        var syntax = property.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() as PropertyDeclarationSyntax;
        var initializer = syntax?.Initializer?.Value;
        if (initializer is null)
        {
            initializer = entity.Type.Constructors
                .SelectMany(constructor => constructor.DeclaringSyntaxReferences)
                .Select(reference => reference.GetSyntax())
                .SelectMany(node => node.DescendantNodes().OfType<AssignmentExpressionSyntax>())
                .Where(assignment => assignment.Left is IdentifierNameSyntax { Identifier.ValueText: var name } && name == Name
                    || assignment.Left is MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name.Identifier.ValueText: var member } && member == Name)
                .Select(assignment => assignment.Right)
                .FirstOrDefault();
        }

        if (initializer is null)
        {
            return null;
        }

        var constant = code.Model(initializer.SyntaxTree).GetConstantValue(initializer);
        return constant.HasValue ? Convert.ToString(constant.Value, CultureInfo.InvariantCulture) : initializer.ToString();
    }
}

/// <summary>The fluent calls made on one property: <c>.IsRequired().HasMaxLength(50)</c>.</summary>
internal sealed class Rules(IReadOnlyList<InvocationExpressionSyntax> calls)
{
    public bool Has(string name) => calls.Any(call => CSharpCode.CalledName(call) == name);

    /// <summary>The first argument of the call, as written; null when there is no such call.</summary>
    public string? Called(string name)
        => calls.Where(call => CSharpCode.CalledName(call) == name).Select(call => call.ArgumentList.Arguments.FirstOrDefault()?.Expression.ToString() ?? "").FirstOrDefault();
}
