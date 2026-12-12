// Writes the expected models of the Structurizr examples: run once by a person with Java, never by a build or a test.
// See ../README.md for the command. Not part of Bruinet's product; Bruinet's port is in C#.

import com.fasterxml.jackson.databind.ObjectMapper;
import com.fasterxml.jackson.databind.SerializationFeature;
import com.structurizr.Workspace;
import com.structurizr.documentation.Decision;
import com.structurizr.documentation.Documentable;
import com.structurizr.documentation.Documentation;
import com.structurizr.documentation.Section;
import com.structurizr.dsl.StructurizrDslParser;
import com.structurizr.dsl.StructurizrDslParserException;
import com.structurizr.model.*;
import com.structurizr.view.*;

import java.io.File;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.*;
import java.util.stream.Collectors;
import java.util.stream.Stream;

public class ExpectedModels {

    // Examples that are out of scope by the owner's decision 6 (Java code is not read).
    private static final Map<String, String> OUT_OF_SCOPE = Map.of(
            "spring-petclinic/workspace.dsl", "!components on Java code; Java code is not read (decision 6)");

    private static Path root;

    public static void main(String[] args) throws Exception {
        root = Path.of(args[0]).toAbsolutePath().normalize();
        Path expected = Path.of(args[1]).toAbsolutePath().normalize();
        List<Path> files;
        try (Stream<Path> walk = Files.walk(root)) {
            files = walk.filter(p -> p.toString().endsWith(".dsl")).sorted().collect(Collectors.toList());
        }

        StringBuilder manifest = new StringBuilder();
        manifest.append("# The examples, as the Java Structurizr read them\n\n");
        manifest.append("Written by `tools/ExpectedModels.java`; do not edit. A `workspace` has its expected model in `expected/`.\n\n");
        manifest.append("| File | Kind | Network | Java's result |\n| --- | --- | --- | --- |\n");

        for (Path file : files) {
            String name = rel(file);
            String text = Files.readString(file, file.getFileName().toString().equals("iso-8859.dsl") ? StandardCharsets.ISO_8859_1 : StandardCharsets.UTF_8);
            Path tokensOut = expected.resolve(name.replaceAll("\\.dsl$", ".tokens.txt"));
            Files.createDirectories(tokensOut.getParent());
            Files.writeString(tokensOut, tokens(text));
            boolean network = text.matches("(?s).*(!include|!extend|!ref|theme|themes|workspace\\s+extends|image)\\s+\"?https?://.*");
            String kind;
            String result;
            if (OUT_OF_SCOPE.containsKey(name)) {
                kind = "out of scope";
                result = OUT_OF_SCOPE.get(name);
            } else if (!text.matches("(?s)^\\W*workspace\\b.*") && !text.matches("(?s).*\\n\\s*workspace\\b.*")) {
                kind = "fragment";
                result = "included by another example";
            } else {
                try {
                    // As upstream's own tests parse them: URLs allowed, the one ISO 8859-1 file in its charset.
                    StructurizrDslParser parser = new StructurizrDslParser();
                    parser.getHttpClient().allow(".*");
                    if (name.equals("iso-8859.dsl")) parser.setCharacterEncoding(StandardCharsets.ISO_8859_1);
                    parser.parse(file.toFile());
                    Map<String, Object> model = model(parser.getWorkspace());
                    Path out = expected.resolve(name.replaceAll("\\.dsl$", ".model.json"));
                    Files.createDirectories(out.getParent());
                    ObjectMapper mapper = new ObjectMapper()
                            .enable(SerializationFeature.INDENT_OUTPUT)
                            .enable(SerializationFeature.ORDER_MAP_ENTRIES_BY_KEYS);
                    Files.writeString(out, mapper.writeValueAsString(model).replace("\r\n", "\n") + "\n");
                    kind = "workspace";
                    result = "parsed";
                } catch (StructurizrDslParserException e) {
                    kind = "fails";
                    result = "line " + e.getLineNumber() + ": " + clean(e.getMessage());
                } catch (Exception e) {
                    kind = "fails";
                    result = e.getClass().getSimpleName() + ": " + clean(String.valueOf(e.getMessage()));
                }
            }
            manifest.append("| `").append(name).append("` | ").append(kind).append(" | ")
                    .append(network ? "yes" : "").append(" | ").append(result.replace("|", "\\|").replace("\n", " ")).append(" |\n");
        }

        Files.writeString(expected.getParent().resolve("manifest.md"), manifest.toString());
    }

    // Upstream's own reading of one file, alone: its logical lines (preProcessLines) and each line's tokens
    // (Tokenizer), as its parse loop meets them. Comment lines and /* */ blocks are left out, an inline script's
    // lines are given raw, and a text block's placeholder is written as <text block>. One line per logical line:
    // its number, then its tokens, separated by tabs.
    private static final java.util.regex.Pattern COMMENT = java.util.regex.Pattern.compile("^\\s*?(//|#).*$");
    private static final java.util.regex.Pattern TEXT_BLOCK = java.util.regex.Pattern.compile("\\$\\{[0-9a-f-]{36}\\}");
    private static final Set<String> SCRIPT_LANGUAGES = Set.of("groovy", "kotlin", "ruby", "javascript");

    @SuppressWarnings("unchecked")
    private static String tokens(String text) throws Exception {
        java.lang.reflect.Method preProcess = StructurizrDslParser.class.getDeclaredMethod("preProcessLines", List.class);
        preProcess.setAccessible(true);
        Class<?> tokenizerClass = Class.forName("com.structurizr.dsl.Tokenizer");
        java.lang.reflect.Constructor<?> ctor = tokenizerClass.getDeclaredConstructor();
        ctor.setAccessible(true);
        Object tokenizer = ctor.newInstance();
        java.lang.reflect.Method tokenize = tokenizerClass.getDeclaredMethod("tokenize", String.class);
        tokenize.setAccessible(true);
        java.lang.reflect.Method source = Class.forName("com.structurizr.dsl.DslLine").getDeclaredMethod("getSource");
        source.setAccessible(true);
        java.lang.reflect.Method number = Class.forName("com.structurizr.dsl.DslLine").getDeclaredMethod("getLineNumber");
        number.setAccessible(true);

        List<String> lines = new ArrayList<>(Arrays.asList(text.split("\\r?\\n", -1)));
        if (!lines.isEmpty() && lines.get(lines.size() - 1).isEmpty()) lines.remove(lines.size() - 1);
        List<Object> dslLines = (List<Object>) preProcess.invoke(new StructurizrDslParser(), lines);

        StringBuilder out = new StringBuilder();
        boolean comment = false;
        boolean script = false;
        for (Object dslLine : dslLines) {
            String line = (String) source.invoke(dslLine);
            int n = (Integer) number.invoke(dslLine);
            if (line.startsWith("\uFEFF")) line = line.substring(1);
            if (line.isBlank() || COMMENT.matcher(line).matches()) continue;
            if (script) {
                if (line.trim().equals("}")) {
                    script = false;
                    out.append(n).append("\t}\n");
                } else {
                    out.append(n).append("\tscript:").append(escape(line)).append("\n");
                }
                continue;
            }
            List<String> tokens = (List<String>) tokenize.invoke(tokenizer, line);
            String trimmed = line.trim();
            if (trimmed.startsWith("/*") && trimmed.endsWith("*/")) continue;
            if (!comment && !tokens.isEmpty() && tokens.get(0).startsWith("/*")) { comment = true; continue; }
            if (comment) { if (trimmed.endsWith("*/")) comment = false; continue; }
            out.append(n);
            for (String t : tokens) out.append("\t").append(escape(TEXT_BLOCK.matcher(t).replaceAll("<text block>")));
            out.append("\n");
            if (tokens.size() >= 3 && tokens.get(0).equalsIgnoreCase("!script") && tokens.get(tokens.size() - 1).equals("{")
                    && SCRIPT_LANGUAGES.contains(tokens.get(1).toLowerCase())) {
                script = true;
            }
        }
        return out.toString();
    }

    private static String escape(String s) {
        return s.replace("\\", "\\\\").replace("\t", "\\t").replace("\n", "\\n").replace("\r", "\\r");
    }

    private static String rel(Path p) {
        return root.relativize(p).toString().replace('\\', '/');
    }

    private static String clean(String message) {
        String m = message.replace(root.toString() + File.separator, "").replace(root.toString(), "");
        return m.replace('\\', '/').trim();
    }

    private static Map<String, Object> model(Workspace w) {
        Map<String, Object> m = new TreeMap<>();
        m.put("name", w.getName());
        m.put("description", w.getDescription());
        m.put("properties", props(w.getProperties()));
        m.put("documentation", docs(w.getDocumentation()));

        List<Map<String, Object>> elements = new ArrayList<>();
        for (Element e : w.getModel().getElements()) {
            elements.add(element(e));
        }
        elements.sort(Comparator.comparing(x -> (String) x.get("canonicalName")));
        m.put("elements", elements);

        List<Map<String, Object>> relationships = new ArrayList<>();
        for (Relationship r : w.getModel().getRelationships()) {
            relationships.add(relationship(r));
        }
        relationships.sort(Comparator.comparing(x -> (String) x.get("key")));
        m.put("relationships", relationships);

        List<Map<String, Object>> views = new ArrayList<>();
        for (View v : w.getViews().getViews()) {
            views.add(view(v));
        }
        views.sort(Comparator.comparing(x -> (String) x.get("key")));
        m.put("views", views);
        return m;
    }

    private static Map<String, Object> element(Element e) {
        Map<String, Object> m = new TreeMap<>();
        m.put("type", e.getClass().getSimpleName());
        m.put("canonicalName", e.getCanonicalName());
        m.put("name", e.getName());
        m.put("parent", e.getParent() == null ? null : e.getParent().getCanonicalName());
        m.put("description", e.getDescription());
        m.put("tags", tags(e.getTags()));
        m.put("url", e.getUrl());
        m.put("properties", props(e.getProperties()));
        m.put("perspectives", e.getPerspectives().stream()
                .map(p -> p.getName() + "=" + p.getDescription() + (p.getValue() == null ? "" : " (" + p.getValue() + ")"))
                .sorted().collect(Collectors.toList()));
        if (e instanceof GroupableElement g) m.put("group", g.getGroup());
        if (e instanceof Container c) m.put("technology", c.getTechnology());
        if (e instanceof Component c) m.put("technology", c.getTechnology());
        if (e instanceof InfrastructureNode n) m.put("technology", n.getTechnology());
        if (e instanceof DeploymentNode n) {
            m.put("technology", n.getTechnology());
            m.put("instances", n.getInstances());
        }
        if (e instanceof DeploymentElement d) m.put("environment", d.getEnvironment());
        if (e instanceof Documentable d) m.put("documentation", docs(d.getDocumentation()));
        return m;
    }

    private static Map<String, Object> relationship(Relationship r) {
        Map<String, Object> m = new TreeMap<>();
        m.put("key", r.getSource().getCanonicalName() + " -> " + r.getDestination().getCanonicalName() + " : " + Objects.toString(r.getDescription(), ""));
        m.put("source", r.getSource().getCanonicalName());
        m.put("destination", r.getDestination().getCanonicalName());
        m.put("description", r.getDescription());
        m.put("technology", r.getTechnology());
        m.put("tags", tags(r.getTags()));
        m.put("url", r.getUrl());
        m.put("properties", props(r.getProperties()));
        m.put("linked", r.getLinkedRelationshipId() != null);
        return m;
    }

    private static Map<String, Object> view(View v) {
        Map<String, Object> m = new TreeMap<>();
        m.put("type", v.getClass().getSimpleName());
        m.put("key", v.getKey());
        m.put("title", v.getTitle());
        m.put("description", v.getDescription());
        m.put("properties", props(v.getProperties()));
        if (v instanceof ModelView mv) {
            if (mv.getSoftwareSystem() != null) m.put("softwareSystem", mv.getSoftwareSystem().getCanonicalName());
            m.put("elements", mv.getElements().stream().map(ev -> ev.getElement().getCanonicalName()).sorted().collect(Collectors.toList()));
            m.put("relationships", mv.getRelationships().stream().map(rv -> {
                Relationship r = rv.getRelationship();
                String s = r.getSource().getCanonicalName() + " -> " + r.getDestination().getCanonicalName() + " : " + Objects.toString(r.getDescription(), "");
                if (v instanceof DynamicView) s = rv.getOrder() + ". " + s + (rv.getDescription() == null ? "" : " [" + rv.getDescription() + "]");
                return s;
            }).sorted().collect(Collectors.toList()));
        }
        if (v instanceof ComponentView cv) m.put("container", cv.getContainer().getCanonicalName());
        if (v instanceof DynamicView dv && dv.getElement() != null) m.put("element", dv.getElement().getCanonicalName());
        if (v instanceof DeploymentView dv) m.put("environment", dv.getEnvironment());
        if (v instanceof FilteredView fv) {
            m.put("baseViewKey", fv.getBaseViewKey());
            m.put("mode", String.valueOf(fv.getMode()));
            m.put("tags", new TreeSet<>(fv.getTags()));
        }
        if (v instanceof ImageView iv) {
            m.put("element", iv.getElement() == null ? null : iv.getElement().getCanonicalName());
            m.put("contentType", iv.getContentType());
        }
        return m;
    }

    private static Map<String, Object> docs(Documentation d) {
        Map<String, Object> m = new TreeMap<>();
        if (d == null) return m;
        m.put("sections", d.getSections().stream().map(Section::getTitle).collect(Collectors.toList()));
        m.put("decisions", d.getDecisions().stream()
                .sorted(Comparator.comparing(Decision::getId))
                .map(x -> x.getId() + ": " + x.getTitle() + " [" + x.getStatus() + "]")
                .collect(Collectors.toList()));
        return m;
    }

    private static List<String> tags(String tags) {
        if (tags == null || tags.isBlank()) return List.of();
        return Arrays.stream(tags.split(",")).map(String::trim).filter(t -> !t.isEmpty()).sorted().collect(Collectors.toList());
    }

    // The DSL's own bookkeeping (its source, its identifiers) is not part of the model.
    private static Map<String, String> props(Map<String, String> p) {
        Map<String, String> m = new TreeMap<>();
        if (p == null) return m;
        p.forEach((k, v) -> {
            if (!k.startsWith("structurizr.dsl")) m.put(k, v);
        });
        return m;
    }
}
