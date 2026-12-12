namespace Bruinet.C4.Syntax;

// A kind of diagnostic: its code, a short name, and the hint it gives when the place gives no better one.
internal sealed record Code(string Id, string Name, string Hint);

// Every code Bruinet.C4 gives, in one closed list. Errors are C40xx and stop the workspace; warnings are C41xx, from
// the inspections of a workspace that read without an error; C42xx come from drawing a view in Mermaid. The message of an error keeps upstream's text where
// upstream has one; the hint is ours.
internal static class Codes
{
    public static readonly Code NotReadYet = new(
        "C4000", "not read yet", "this part of the DSL is not read by Bruinet.C4 yet; leave it out, or write the model without it");

    public static readonly Code IncludeMissing = new("C4001", "include not found", "write a path relative to the including file");

    public static readonly Code IncludeUrl = new("C4002", "include of a URL", "include a file beside the workspace instead of a URL");

    public static readonly Code IncludeSelf = new("C4003", "include of itself", "remove the !include that leads back to this file");

    public static readonly Code Syntax = new("C4010", "syntax", "check the braces and quotes of this line: a block opens with { at its end and closes with } on a line of its own");

    public static readonly Code MultipleWorkspaces = new("C4011", "more than one workspace", "put everything in one workspace { ... } block");

    public static readonly Code MultipleBlocks = new("C4012", "a block twice", "merge the two blocks into one");

    public static readonly Code UnexpectedStatement = new("C4020", "statement not allowed here", "move the statement into a block that takes it");

    public static readonly Code WrongArguments = new("C4021", "wrong arguments", "write the statement as its grammar says");

    public static readonly Code UnknownIdentifier = new("C4022", "unknown identifier", "define the element first, as `id = softwareSystem \"Name\"`, and use its identifier");

    public static readonly Code WrongType = new("C4023", "identifier of the wrong type", "use the identifier of an element of the type the statement needs");

    public static readonly Code IdentifierInUse = new("C4024", "identifier in use", "give each element and relationship an identifier of its own");

    public static readonly Code InvalidIdentifier = new("C4025", "invalid identifier", "use only a-z, A-Z, 0-9, _ and - in an identifier, and do not start it with -");

    public static readonly Code NameInUse = new("C4026", "name in use", "give each element a name of its own among its siblings");

    public static readonly Code RelationshipExists = new("C4027", "relationship exists", "give the second relationship another description, or leave it out");

    public static readonly Code ParentChildRelationship = new("C4028", "relationship between a parent and its child", "draw the relationship between the child and another element");

    public static readonly Code ViewKeyInUse = new("C4029", "view key in use", "give each view a key of its own");

    public static readonly Code NotPermittedInView = new("C4030", "element not permitted in the view", "include only elements of the kinds this view shows");

    public static readonly Code NoRelationshipForStep = new("C4031", "no relationship for a dynamic step", "add the relationship to the model first, as `a -> b \"Description\"`");

    public static readonly Code RemovedKeyword = new("C4032", "removed keyword", "use the keyword that replaced it");

    public static readonly Code NestedGroupWithoutSeparator = new(
        "C4033", "nested group without a separator", "add `properties { structurizr.groupSeparator / }` to the model");

    public static readonly Code ConstantExists = new("C4034", "constant set twice", "set each !const once, or use !var for a value that changes");

    public static readonly Code DocumentationNotImported = new("C4035", "documentation not imported", "check the path of !docs or !decisions, relative to this file, and the files there");

    public static readonly Code ImageNotImported = new(
        "C4036", "image view not imported", "give an image view a file beside this one, inline source or the key of a view, and set plantuml.url, mermaid.url or kroki.url in the properties of views");

    public static readonly Code CodeNotAllowed = new(
        "C4040", "code in a model", "a model may name code only when the person reading it allows it: pass --allow-code to `bruinet c4 validate` or `bruinet c4 render`, or leave the statement out");

    public static readonly Code TypeNotFound = new("C4041", "type not found", "name a .NET type, by its full name, of an assembly loaded with Bruinet.C4");

    public static readonly Code ScriptLanguage = new(
        "C4042", "script language", "write the script in C#: `!script csharp { ... }` inline, or a .csx file; Bruinet.C4 runs no Groovy, Kotlin, JavaScript or Ruby");

    public static readonly Code CodeFailed = new("C4043", "code failed", "mend the script or plugin at the line the message gives, and read the workspace again");

    public static readonly Code TooManyErrors = new("C4099", "too many errors", "mend the errors above and read the workspace again");

    // The inspections of a valid workspace, each named by upstream's type key, which a structurizr.inspection.<key>
    // property sets to error, warning, info or ignore.
    public static readonly Code ModelEmpty = new("C4101", "model.empty", "add the people and software systems to the model block");

    public static readonly Code WorkspaceScope = new("C4102", "workspace.scope", "keep one software system's details in a workspace, and say so with `configuration { scope softwaresystem }`");

    public static readonly Code PersonDescription = new("C4103", "model.person.description", "add a description after the name: person \"Name\" \"Description\"");

    public static readonly Code SoftwareSystemDescription = new("C4104", "model.softwaresystem.description", "add a description after the name: softwareSystem \"Name\" \"Description\"");

    public static readonly Code ContainerDescription = new("C4105", "model.container.description", "add a description after the name: container \"Name\" \"Description\" \"Technology\"");

    public static readonly Code ContainerTechnology = new("C4106", "model.container.technology", "add a technology after the description: container \"Name\" \"Description\" \"Technology\"");

    public static readonly Code ComponentDescription = new("C4107", "model.component.description", "add a description after the name: component \"Name\" \"Description\" \"Technology\"");

    public static readonly Code ComponentTechnology = new("C4108", "model.component.technology", "add a technology after the description: component \"Name\" \"Description\" \"Technology\"");

    public static readonly Code DeploymentNodeDescription = new("C4109", "model.deploymentnode.description", "add a description after the name: deploymentNode \"Name\" \"Description\" \"Technology\"");

    public static readonly Code DeploymentNodeTechnology = new("C4110", "model.deploymentnode.technology", "add a technology after the description: deploymentNode \"Name\" \"Description\" \"Technology\"");

    public static readonly Code DeploymentNodeEmpty = new("C4111", "model.deploymentnode.empty", "put an instance, an infrastructure node or a deployment node in it, or remove it");

    public static readonly Code InfrastructureNodeDescription = new("C4112", "model.infrastructurenode.description", "add a description after the name: infrastructureNode \"Name\" \"Description\" \"Technology\"");

    public static readonly Code InfrastructureNodeTechnology = new("C4113", "model.infrastructurenode.technology", "add a technology after the description: infrastructureNode \"Name\" \"Description\" \"Technology\"");

    public static readonly Code ElementDisconnected = new("C4114", "model.element.disconnected", "add a relationship to or from it, as a -> b \"Description\", or remove it");

    public static readonly Code ElementNotInView = new("C4115", "model.element.noview", "show it in a view: `include *`, or `include` with its identifier");

    public static readonly Code RelationshipDescription = new("C4116", "model.relationship.description", "add a description after the destination: a -> b \"Description\" \"Technology\"");

    public static readonly Code RelationshipTechnology = new("C4117", "model.relationship.technology", "add a technology after the description: a -> b \"Description\" \"Technology\"");

    public static readonly Code ViewsEmpty = new("C4118", "views.empty", "add a views block with a view, as `systemContext s \"Context\" { include * }`");

    public static readonly Code ViewEmpty = new("C4119", "views.view.empty", "add `include *`, or the identifiers of what the view shows");

    public static readonly Code ViewGeneratedKey = new("C4120", "views.view.key", "give the view a key after its scope, as `systemContext s \"Context\" {`");

    public static readonly Code SoftwareSystemDocumentation = new(
        "C4121", "model.softwaresystem.documentation", "add documentation to the software system: `!docs docs` in its block, with Markdown files in the docs folder");

    public static readonly Code SoftwareSystemDecisions = new(
        "C4122", "model.softwaresystem.decisions", "add decisions to the software system: `!decisions adrs` in its block, with adr-tools, MADR or Log4brains files there");

    public static readonly Code EmbeddedViewMissing = new(
        "C4123", "documentation.embeddedview", "embed a view by the key it has in the views block, as ![](embed:Key), or add a view with that key");

    public static readonly Code EmbeddedViewGeneratedKey = new(
        "C4124", "documentation.embeddedview", "give the embedded view a key of its own after its scope, and embed it by that key");

    // Drawing a view in Mermaid's C4.
    public static readonly Code ViewTooLarge = new(
        "C4201", "view too large", "split the view: a filtered view by tag, a group, or one view per software system; Mermaid's C4 lays shapes out in rows and has no layout engine");

    public static readonly Code RelationshipsMerged = new(
        "C4202", "relationships merged", "Mermaid draws one line per pair of elements, so the descriptions share one line; keep one relationship per pair in this view, or exclude one");

    public static readonly Code DynamicOrderInLabels = new(
        "C4203", "dynamic view drawn without numbering", "Mermaid's C4Dynamic numbers lines 1, 2, 3 in the order written; with parallel steps or a pair twice the orders are written in the labels instead");

    public static readonly Code DrawnAsContainer = new(
        "C4204", "no Mermaid shape", "Mermaid's C4 has no shape for this kind, so it is drawn as a container with its kind in the technology");

    public static readonly Code RelationshipToBoundary = new(
        "C4205", "line to a boundary", "draw the relationship between what the deployment nodes hold, such as their container instances; Mermaid's C4 draws no line to a boundary");

    public static readonly Code PictureNotDrawn = new(
        "C4206", "picture not drawn", "Mermaid draws no PlantUML, Kroki or image file: open the picture itself, or write the view as Mermaid source or as a view of the model");

    public static IReadOnlyList<Code> Inspections { get; } =
    [
        ModelEmpty, WorkspaceScope, PersonDescription, SoftwareSystemDescription, ContainerDescription, ContainerTechnology,
        ComponentDescription, ComponentTechnology, DeploymentNodeDescription, DeploymentNodeTechnology, DeploymentNodeEmpty,
        InfrastructureNodeDescription, InfrastructureNodeTechnology, ElementDisconnected, ElementNotInView, RelationshipDescription,
        RelationshipTechnology, ViewsEmpty, ViewEmpty, ViewGeneratedKey, SoftwareSystemDocumentation, SoftwareSystemDecisions,
        EmbeddedViewMissing, EmbeddedViewGeneratedKey,
    ];

    public static IReadOnlyList<Code> Render { get; } = [ViewTooLarge, RelationshipsMerged, DynamicOrderInLabels, DrawnAsContainer, RelationshipToBoundary, PictureNotDrawn];

    public static IReadOnlyList<Code> Errors { get; } =
    [
        NotReadYet, IncludeMissing, IncludeUrl, IncludeSelf, Syntax, MultipleWorkspaces, MultipleBlocks, UnexpectedStatement,
        WrongArguments, UnknownIdentifier, WrongType, IdentifierInUse, InvalidIdentifier, NameInUse, RelationshipExists,
        ParentChildRelationship, ViewKeyInUse, NotPermittedInView, NoRelationshipForStep, RemovedKeyword, NestedGroupWithoutSeparator,
        ConstantExists, DocumentationNotImported, ImageNotImported, CodeNotAllowed, TypeNotFound, ScriptLanguage, CodeFailed,
        TooManyErrors,
    ];
}
