# The examples, as the Java Structurizr read them

Written by `tools/ExpectedModels.java`; do not edit. A `workspace` has its expected model in `expected/`.

| File | Kind | Network | Java's result |
| --- | --- | --- | --- |
| `amazon-web-services-local.dsl` | workspace | yes | parsed |
| `amazon-web-services.dsl` | workspace | yes | parsed |
| `archetypes-for-custom-elements.dsl` | workspace |  | parsed |
| `archetypes-for-defaults.dsl` | workspace |  | parsed |
| `archetypes-for-extension.dsl` | workspace |  | parsed |
| `archetypes-for-implicit-relationships.dsl` | workspace |  | parsed |
| `archetypes-from-workspace-extension-child.dsl` | workspace |  | parsed |
| `archetypes-from-workspace-extension-parent.dsl` | workspace |  | parsed |
| `archetypes.dsl` | workspace |  | parsed |
| `big-bank-plc.dsl` | workspace |  | parsed |
| `big-bank-plc/internet-banking-system.dsl` | workspace |  | parsed |
| `big-bank-plc/model/internet-banking-system/details.dsl` | fragment |  | included by another example |
| `big-bank-plc/model/internet-banking-system/summary.dsl` | fragment |  | included by another example |
| `big-bank-plc/model/people-and-software-systems.dsl` | fragment |  | included by another example |
| `big-bank-plc/system-landscape.dsl` | workspace |  | parsed |
| `big-bank-plc/views/styles-people.dsl` | fragment |  | included by another example |
| `bulk-operations.dsl` | workspace |  | parsed |
| `color-schemes.dsl` | workspace |  | parsed |
| `constant.dsl` | fails |  | line 3: !constant was previously deprecated, and has now been removed - please use !const or !var instead at line 3 of constant.dsl: !constant NAME VALUE |
| `constants-and-variables-from-workspace-extension-child.dsl` | workspace |  | parsed |
| `constants-and-variables-from-workspace-extension-parent.dsl` | workspace |  | parsed |
| `custom-view-animation.dsl` | workspace |  | parsed |
| `decisions/workspace.dsl` | workspace |  | parsed |
| `deployment-environment-empty.dsl` | workspace |  | parsed |
| `deployment-groups-flat.dsl` | workspace |  | parsed |
| `deployment-groups-hierarchical.dsl` | workspace |  | parsed |
| `deployment-view-animation.dsl` | workspace |  | parsed |
| `docs/workspace.dsl` | workspace |  | parsed |
| `dynamic-view-with-custom-elements.dsl` | workspace |  | parsed |
| `dynamic-view-with-explicit-ordering.dsl` | workspace |  | parsed |
| `dynamic-view-with-explicit-relationships.dsl` | workspace |  | parsed |
| `dynamic.dsl` | workspace |  | parsed |
| `enterprise.dsl` | fails |  | line 4: The enterprise keyword was previously deprecated, and has now been removed - please use group instead (https://docs.structurizr.com/dsl/language#group) at line 4 of enterprise.dsl: enterprise "Name" { |
| `exclude-implied-relationship.dsl` | workspace |  | parsed |
| `exclude-relationships.dsl` | workspace |  | parsed |
| `extend/1.dsl` | workspace |  | parsed |
| `extend/2.dsl` | workspace |  | parsed |
| `extend/3.dsl` | workspace |  | parsed |
| `extend/4.dsl` | workspace |  | parsed |
| `extend/extend-workspace-from-dsl-file.dsl` | workspace |  | parsed |
| `extend/extend-workspace-from-dsl-url.dsl` | workspace | yes | parsed |
| `extend/extend-workspace-from-json-file.dsl` | workspace |  | parsed |
| `extend/extend-workspace-from-json-url.dsl` | workspace | yes | parsed |
| `extend/workspace.dsl` | workspace |  | parsed |
| `filteredviews.dsl` | workspace |  | parsed |
| `financial-risk-system.dsl` | workspace |  | parsed |
| `find-element-hierarchical.dsl` | workspace |  | parsed |
| `find-element.dsl` | workspace |  | parsed |
| `find-elements-in-flat-group.dsl` | workspace |  | parsed |
| `find-elements-in-nested-group.dsl` | workspace |  | parsed |
| `getting-started-short.dsl` | workspace |  | parsed |
| `getting-started.dsl` | workspace |  | parsed |
| `group-url.dsl` | fails |  | line 6: Unexpected tokens (expected: !docs, !decisions, group, container, description, tags, url, properties, perspectives, ->) at line 6 of group-url.dsl: url "https://example.com" |
| `group-without-brace.dsl` | fails |  | line 4: Expected: group <name> { at line 4 of group-without-brace.dsl: group "Name" |
| `groups-nested.dsl` | workspace |  | parsed |
| `groups.dsl` | workspace |  | parsed |
| `hierarchical-identifiers-and-deployment-nodes-1.dsl` | workspace |  | parsed |
| `hierarchical-identifiers-and-deployment-nodes-2.dsl` | workspace |  | parsed |
| `hierarchical-identifiers-and-deployment-nodes-3.dsl` | workspace |  | parsed |
| `hierarchical-identifiers-when-unassigned.dsl` | workspace |  | parsed |
| `hierarchical-identifiers.dsl` | workspace |  | parsed |
| `identifiers.dsl` | workspace |  | parsed |
| `image-view.dsl` | fails |  | line 5: The file at image.png does not exist at line 5 of image-view.dsl: image image.png |
| `image-views/workspace-via-file.dsl` | workspace |  | parsed |
| `image-views/workspace-via-source.dsl` | workspace |  | parsed |
| `image-views/workspace-via-url.dsl` | workspace | yes | parsed |
| `include-directory.dsl` | workspace |  | parsed |
| `include-file.dsl` | workspace |  | parsed |
| `include-implied-relationship.dsl` | workspace |  | parsed |
| `include-url.dsl` | workspace | yes | parsed |
| `include/model.dsl` | fragment |  | included by another example |
| `include/model/software-system/model.dsl` | fragment |  | included by another example |
| `iso-8859.dsl` | workspace |  | parsed |
| `multi-line-with-error.dsl` | fails |  | line 8: Unexpected tokens (expected: !docs, !decisions, group, container, description, tags, url, properties, perspectives, ->) at line 8 of multi-line-with-error.dsl: component "Component" // components not permitted inside software systems |
| `multi-line.dsl` | workspace |  | parsed |
| `multiple-model-tokens.dsl` | fails |  | line 7: Multiple models are not permitted in a DSL definition at line 7 of multiple-model-tokens.dsl: model { |
| `multiple-view-tokens.dsl` | fails |  | line 13: Multiple view sets are not permitted in a DSL definition at line 13 of multiple-view-tokens.dsl: views { |
| `multiple-workspace-tokens.dsl` | fails |  | line 9: Multiple workspaces are not permitted in a DSL definition at line 9 of multiple-workspace-tokens.dsl: workspace { |
| `no-relationship.dsl` | workspace |  | parsed |
| `parallel1.dsl` | workspace |  | parsed |
| `parallel2.dsl` | workspace |  | parsed |
| `parallel3.dsl` | workspace |  | parsed |
| `plugin-with-parameters.dsl` | workspace |  | parsed |
| `plugin-without-parameters.dsl` | workspace |  | parsed |
| `relationship-already-exists.dsl` | fails |  | line 10: A relationship between "SoftwareSystem://B" and "SoftwareSystem://A" already exists at line 10 of relationship-already-exists.dsl: b -> a |
| `relationship-without-identifier.dsl` | workspace |  | parsed |
| `script-external-with-parameters.dsl` | workspace |  | parsed |
| `script-external.dsl` | workspace |  | parsed |
| `script-in-dynamic-view.dsl` | workspace |  | parsed |
| `script-inline.dsl` | workspace |  | parsed |
| `shapes.dsl` | workspace |  | parsed |
| `source-child.dsl` | workspace |  | parsed |
| `source-not-retained.dsl` | workspace |  | parsed |
| `source-parent.dsl` | workspace |  | parsed |
| `spring-petclinic/workspace.dsl` | out of scope |  | !components on Java code; Java code is not read (decision 6) |
| `static-view-animation.dsl` | workspace |  | parsed |
| `test.dsl` | workspace | yes | parsed |
| `text-block.dsl` | workspace |  | parsed |
| `this.dsl` | workspace |  | parsed |
| `unexpected-tokens-after-workspace.dsl` | fails |  | line 4: Unexpected tokens at line 4 of unexpected-tokens-after-workspace.dsl: hello world |
| `unexpected-tokens-before-workspace.dsl` | fails |  | line 1: Unexpected tokens (expected: workspace) at line 1 of unexpected-tokens-before-workspace.dsl: hello world |
| `unexpected-tokens-in-workspace.dsl` | fails |  | line 3: Unexpected tokens (expected: name, description, properties, !docs, !decisions, !identifiers, !impliedRelationships, model, views, configuration) at line 3 of unexpected-tokens-in-workspace.dsl: softwareSystem "Name" |
| `utf8.dsl` | workspace |  | parsed |
| `views-without-keys.dsl` | workspace |  | parsed |
| `workspace-properties.dsl` | workspace |  | parsed |
| `workspace-with-bom-model.dsl` | fragment |  | included by another example |
| `workspace-with-bom.dsl` | workspace |  | parsed |
