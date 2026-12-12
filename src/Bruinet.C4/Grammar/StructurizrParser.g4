// The Structurizr DSL's statements, by the block they may stand in (com.structurizr.dsl, Apache 2.0, modified:
// upstream's StructurizrDslParser checks each line's first token against the context it is in; here each context is
// a rule). A statement is one line; a line that ends in { opens a block, closed by a line that is }. Which word is a
// keyword is the lexer's: only a line's head (see StructurizrLexer.Lines.cs). Whether a statement makes sense - an
// identifier that exists, a deprecated keyword, a second model - is checked after parsing, not here.

parser grammar StructurizrParser;

options { tokenVocab = StructurizrLexer; }

// Upstream reads !const, !var, !include and other directives before the workspace too. A second workspace is read
// here so that it can be named as such (DslSyntax).
dslFile : ( NL | directive NL )* workspace ( NL | directive NL | workspace )* EOF ;

workspace : K_WORKSPACE value* LBRACE NL ( NL | workspaceStatement NL )* RBRACE ;

workspaceStatement
    : K_NAME value
    | K_DESCRIPTION value
    | properties
    | documentation
    | K_MODEL model
    | K_VIEWS views
    | K_CONFIGURATION genericBlock
    | directive
    ;

// The model

model : LBRACE NL ( NL | modelStatement NL )* RBRACE ;

modelStatement
    : modelElement
    | identified? K_GROUP value+ modelGroup
    | K_ENTERPRISE value* modelGroup
    | identified? K_DEPLOYMENT_ENVIRONMENT value+ deploymentEnvironment?
    | K_ARCHETYPES archetypes
    | properties
    | relationship
    | find
    | directive
    ;

modelGroup : LBRACE NL ( NL | ( modelElement | identified? K_GROUP value+ modelGroup | relationship | find | directive ) NL )* RBRACE ;

modelElement
    : identified? K_PERSON value* personBody?
    | identified? K_SOFTWARE_SYSTEM value* softwareSystemBody?
    | identified? K_ELEMENT value* customElementBody?
    | identified? WORD value* anyElementBody?
    ;

personBody : LBRACE NL ( NL | elementCommon NL )* RBRACE ;

customElementBody : LBRACE NL ( NL | ( elementCommon | K_METADATA value ) NL )* RBRACE ;

softwareSystemBody : LBRACE NL ( NL | ( elementCommon | documentation | container | identified? K_GROUP value+ softwareSystemGroup ) NL )* RBRACE ;

softwareSystemGroup : LBRACE NL ( NL | ( container | identified? K_GROUP value+ softwareSystemGroup | relationship | find | directive ) NL )* RBRACE ;

container
    : identified? K_CONTAINER value* containerBody?
    | identified? WORD value* anyElementBody?
    ;

containerBody : LBRACE NL ( NL | ( elementCommon | K_TECHNOLOGY value | documentation | componentFinder | component | identified? K_GROUP value+ containerGroup ) NL )* RBRACE ;

containerGroup : LBRACE NL ( NL | ( component | identified? K_GROUP value+ containerGroup | relationship | find | directive ) NL )* RBRACE ;

component
    : identified? K_COMPONENT value* componentBody?
    | identified? WORD value* anyElementBody?
    ;

// A component names its group with a property: group "Name".
componentBody : LBRACE NL ( NL | ( elementCommon | K_TECHNOLOGY value | K_GROUP value | documentation ) NL )* RBRACE ;

// An element made from an archetype: its kind is known only once the archetype is.
anyElementBody
    : LBRACE NL ( NL | ( elementCommon | K_TECHNOLOGY value | K_METADATA value | documentation | componentFinder
        | container | identified? K_GROUP value+ softwareSystemGroup
        | deploymentChild | K_INSTANCES value ) NL )* RBRACE
    ;

elementCommon
    : K_DESCRIPTION value
    | ( K_TAGS | K_TAG ) value*
    | K_URL value
    | properties
    | perspectives
    | relationship
    | find
    | directive
    ;

relationship : identified? name? ( ARROW | NO_ARROW ) value* relationshipBody? ;

relationshipBody : LBRACE NL ( NL | relationshipStatement NL )* RBRACE ;

// A -/> line in a deployment environment holds the relationships it replaces.
relationshipStatement
    : K_DESCRIPTION value
    | K_TECHNOLOGY value
    | ( K_TAGS | K_TAG ) value*
    | K_URL value
    | properties
    | perspectives
    | relationship
    | directive
    ;

// !element, !elements, !relationship, !relationships, and the deprecated !ref and !extend.
find
    : identified? ( D_ELEMENT | D_ELEMENTS | D_REF | D_EXTEND ) value+ anyElementBody?
    | identified? ( D_RELATIONSHIP | D_RELATIONSHIPS ) value+ relationshipBody?
    ;

componentFinder : D_COMPONENTS value* genericBlock? ;

archetypes : LBRACE NL ( NL | archetype NL )* RBRACE ;

// name = kind { ... }, or a kind alone: the defaults of every element of that kind.
archetype : identified? ( name | ARROW ) value* genericBlock? ;

// Deployment

deploymentEnvironment : LBRACE NL ( NL | ( deploymentChild | identified? K_GROUP value+ deploymentGroupBlock | relationship | find | directive ) NL )* RBRACE ;

deploymentGroupBlock : LBRACE NL ( NL | ( deploymentChild | identified? K_GROUP value+ deploymentGroupBlock | relationship | find | directive ) NL )* RBRACE ;

deploymentChild
    : identified? K_DEPLOYMENT_GROUP value+
    | identified? ( K_DEPLOYMENT_NODE | WORD ) value* deploymentNodeBody?
    | identified? K_INFRASTRUCTURE_NODE value* infrastructureNodeBody?
    | identified? ( K_SOFTWARE_SYSTEM_INSTANCE | K_CONTAINER_INSTANCE | K_INSTANCE_OF ) value+ instanceBody?
    ;

deploymentNodeBody : LBRACE NL ( NL | ( elementCommon | K_TECHNOLOGY value | K_INSTANCES value | deploymentChild | identified? K_GROUP value+ deploymentGroupBlock ) NL )* RBRACE ;

infrastructureNodeBody : LBRACE NL ( NL | ( elementCommon | K_TECHNOLOGY value ) NL )* RBRACE ;

instanceBody : LBRACE NL ( NL | ( elementCommon | K_HEALTH_CHECK value+ ) NL )* RBRACE ;

// Views

views : LBRACE NL ( NL | viewsStatement NL )* RBRACE ;

viewsStatement
    : ( K_SYSTEM_LANDSCAPE | K_SYSTEM_CONTEXT | K_CONTAINER | K_COMPONENT | K_FILTERED | K_DEPLOYMENT | K_CUSTOM ) value* viewBody?
    | K_DYNAMIC value* dynamicViewBody?
    | K_IMAGE value* imageViewBody?
    | K_STYLES styles
    | ( K_THEME | K_THEMES ) value*
    | K_TERMINOLOGY genericBlock
    | properties
    | directive
    ;

viewBody : LBRACE NL ( NL | viewStatement NL )* RBRACE ;

viewStatement
    : ( K_INCLUDE | K_EXCLUDE ) anyToken*
    | K_ANIMATION genericBlock
    | K_ANIMATION_STEP anyToken*
    | viewCommon
    ;

viewCommon
    : K_AUTOLAYOUT value*
    | K_DEFAULT
    | K_TITLE value
    | K_DESCRIPTION value
    | properties
    | directive
    ;

dynamicViewBody : LBRACE NL ( NL | dynamicViewStatement NL )* RBRACE ;

// Any other line of a dynamic view is a step: [order:] source -> destination [description] [technology], or
// [order:] relationship [description]. A block of steps runs in parallel.
dynamicViewStatement
    : viewCommon
    | LBRACE NL ( NL | dynamicViewStatement NL )* RBRACE
    | anyToken+ relationshipBody?
    ;

imageViewBody : LBRACE NL ( NL | imageViewStatement NL )* RBRACE ;

imageViewStatement
    : ( K_PLANTUML | K_MERMAID | K_KROKI | K_IMAGE ) value+
    | ( K_LIGHT | K_DARK ) genericBlock
    | viewCommon
    ;

styles : LBRACE NL ( NL | stylesStatement NL )* RBRACE ;

stylesStatement
    : ( K_ELEMENT | K_RELATIONSHIP ) value genericBlock
    | ( K_LIGHT | K_DARK ) styles
    | ( K_THEME | K_THEMES ) value*
    | directive
    ;

// Shared

properties : K_PROPERTIES genericBlock ;

perspectives : K_PERSPECTIVES genericBlock ;

documentation : ( D_DOCS | D_ADRS | D_DECISIONS ) value+ genericBlock? ;

directive
    : ( D_CONST | D_VAR | D_CONSTANT ) value*
    | ( D_IDENTIFIERS | D_IMPLIED_RELATIONSHIPS ) value*
    | D_INCLUDE value*
    | D_SCRIPT value+ scriptBody?
    | D_PLUGIN value+ genericBlock?
    ;

// An inline script's lines, or an external script's parameters.
scriptBody : LBRACE NL ( NL | SCRIPT_LINE NL | genericLine NL )* RBRACE ;

// A block whose lines are not checked by the grammar: properties, perspectives, styles, configuration, parameters.
genericBlock : LBRACE NL ( NL | genericLine NL )* RBRACE ;

genericLine : anyToken+ genericBlock? ;

identified : name ASSIGN ;

name : WORD | STRING | keyword ;

value : WORD | STRING | TEXT_BLOCK ;

anyToken : name | TEXT_BLOCK | ARROW | NO_ARROW | ASSIGN ;

keyword
    : K_WORKSPACE | K_NAME | K_DESCRIPTION | K_PROPERTIES | K_MODEL | K_VIEWS | K_CONFIGURATION | K_ARCHETYPES
    | K_PERSON | K_SOFTWARE_SYSTEM | K_CONTAINER | K_COMPONENT | K_ELEMENT | K_GROUP | K_ENTERPRISE
    | K_DEPLOYMENT_ENVIRONMENT | K_DEPLOYMENT_GROUP | K_DEPLOYMENT_NODE | K_INFRASTRUCTURE_NODE
    | K_SOFTWARE_SYSTEM_INSTANCE | K_CONTAINER_INSTANCE | K_INSTANCE_OF | K_HEALTH_CHECK
    | K_TECHNOLOGY | K_INSTANCES | K_TAGS | K_TAG | K_URL | K_PERSPECTIVES | K_METADATA
    | K_SYSTEM_LANDSCAPE | K_SYSTEM_CONTEXT | K_DYNAMIC | K_DEPLOYMENT | K_FILTERED | K_IMAGE | K_CUSTOM
    | K_INCLUDE | K_EXCLUDE | K_ANIMATION | K_ANIMATION_STEP | K_AUTOLAYOUT | K_DEFAULT | K_TITLE
    | K_STYLES | K_LIGHT | K_DARK | K_RELATIONSHIP | K_THEME | K_THEMES | K_TERMINOLOGY
    | K_PLANTUML | K_MERMAID | K_KROKI | K_SCOPE | K_VISIBILITY | K_USERS
    | D_INCLUDE | D_DOCS | D_ADRS | D_DECISIONS | D_CONSTANT | D_CONST | D_VAR | D_IDENTIFIERS | D_IMPLIED_RELATIONSHIPS
    | D_REF | D_EXTEND | D_ELEMENT | D_ELEMENTS | D_RELATIONSHIP | D_RELATIONSHIPS | D_PLUGIN | D_SCRIPT | D_COMPONENTS
    ;
