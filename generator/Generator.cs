using System.Text;
using System.Text.RegularExpressions;

namespace CuriosityGenerator;

internal static class Generator
{
    // ── Color palette for auto-assignment ────────────────────────────────────
    private static readonly string[] DefaultColors =
    [
        "#2d7dd2", "#e84855", "#f9a620", "#7768ae",
        "#3bb273", "#e85d75", "#4ecdc4", "#ff6b6b"
    ];

    // ── Helpers ────────────────────────────────────────────────────────────────

    public static string ToIdentifier(string s) =>
        string.Concat(s.Split(' ', '-', '.').Where(t => t.Length > 0).Select(t => char.ToUpper(t[0]) + t[1..]));

    /// <summary>Split PascalCase into space-separated words: "ActionClass" → "Action Class"</summary>
    public static string SplitPascalCase(string s) =>
        Regex.Replace(s, "(?<=[a-z])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", " ");

    /// <summary>Convert PascalCase to kebab-case: "ActionClass" → "action-class"</summary>
    public static string ToKebabCase(string s) =>
        Regex.Replace(s, "(?<=[a-z])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", "-").ToLowerInvariant();

    /// <summary>Naive pluralisation: "Class" → "Classes", "Medicine" → "Medicines"</summary>
    public static string Pluralise(string s) =>
        s.EndsWith("s") ? s + "es" :
        s.EndsWith("y") && !s.EndsWith("ay") && !s.EndsWith("ey") && !s.EndsWith("oy") && !s.EndsWith("uy")
            ? s[..^1] + "ies" :
        s.EndsWith("sh") || s.EndsWith("ch") || s.EndsWith("x") || s.EndsWith("z")
            ? s + "es" :
        s + "s";

    public static string GetDisplayName(NodeConfig node) =>
        node.DisplayName ?? SplitPascalCase(node.Name);

    public static string GetColor(NodeConfig node, int index) =>
        node.Color ?? DefaultColors[index % DefaultColors.Length];

    public static string GetIcon(NodeConfig node) =>
        node.Icon ?? "Document";

    public static bool GetGeneratePreview(NodeConfig node) =>
        node.GeneratePreview ?? true;

    public static string GetRoute(NodeConfig node) =>
        "#/" + ToKebabCase(Pluralise(node.Name));

    private static (string CsType, string Default) TypeMap(string t) => t.ToLowerInvariant() switch
    {
        "int" or "integer"  => ("int",            "0"),
        "long"              => ("long",           "0L"),
        "double"            => ("double",         "0.0"),
        "float"             => ("float",          "0f"),
        "bool" or "boolean" => ("bool",           "false"),
        "datetime"          => ("DateTime",       "default"),
        "datetimeoffset"    => ("DateTimeOffset", "default"),
        _                   => ("string",         "string.Empty"),
    };

    private static string KeyTypeOf(NodeConfig node) =>
        node.Properties.FirstOrDefault(p => p.Name == node.KeyField)?.Type ?? "string";

    // Use the edge name directly as the property name to avoid collisions
    // when multiple edges point to the same target node type.
    private static string EdgePropName(EdgeConfig edge) => edge.Name;

    private static string SeedVal(string type, string name, int i) => type.ToLowerInvariant() switch
    {
        "int" or "integer"  => (i + 1).ToString(),
        "long"              => $"{i + 1}L",
        "double"            => $"{i + 1}.0",
        "float"             => $"{i + 1}f",
        "bool" or "boolean" => (i % 2 == 0).ToString().ToLower(),
        "datetime"          => $"DateTime.UtcNow.AddDays(-{i})",
        "datetimeoffset"    => $"DateTimeOffset.UtcNow.AddDays(-{i})",
        _                   => $"\"Sample {name} {i + 1}\"",
    };

    // Seed IDs for fromNode[i]:
    //   hasMany=true  → toNode[i] and toNode[(i+1)%n]
    //   hasMany=false → toNode[i % n]
    private static string[] SeedTargetIds(int i, string toNodeName, bool hasMany, int seedCount)
    {
        var base_ = toNodeName.ToLower();
        if (hasMany)
        {
            var j1 = i;
            var j2 = (i + 1) % seedCount;
            var k1 = $"{base_}-{j1 + 1:D3}";
            var k2 = $"{base_}-{j2 + 1:D3}";
            return j1 != j2 ? new[] { k1, k2 } : new[] { k1 };
        }
        return new[] { $"{base_}-{i % seedCount + 1:D3}" };
    }

    private static string ArrayLiteral(string[] ids) =>
        $"[{string.Join(", ", ids.Select(id => $"\"{id}\""))}]";

    // ═══════════════════════════════════════════════════════════════════════════
    //  DATA-CONNECTOR GENERATION
    // ═══════════════════════════════════════════════════════════════════════════

    // ── data-connector/src/Schema.cs  (always regenerated — thin orchestrator) ─

    public static string ConnectorSchema(string ns, List<EdgeConfig> edges)
    {
        var sb = new StringBuilder();
        sb.AppendLine("using Curiosity.Library;");
        sb.AppendLine();
        sb.AppendLine($"namespace {ns}.DataConnector;");
        sb.AppendLine();
        sb.AppendLine("// Node classes are defined in nodes/*.cs via partial class.");
        sb.AppendLine("public static partial class Schema");
        sb.AppendLine("{");
        sb.AppendLine("    public static partial class Nodes { }");

        if (edges.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("    public static class Edges");
            sb.AppendLine("    {");
            foreach (var e in edges)
                sb.AppendLine($"        public const string {e.Name} = nameof({e.Name});");
            sb.AppendLine("    }");
        }

        sb.AppendLine("}");
        return sb.ToString();
    }

    // ── data-connector/src/nodes/{Node}.cs  (per-node, respects overwrite) ────

    public static string ConnectorNodeSchema(string ns, NodeConfig node, List<EdgeConfig> edges, List<NodeConfig> allNodes)
    {
        var sb = new StringBuilder();
        sb.AppendLine("using Curiosity.Library;");
        sb.AppendLine();
        sb.AppendLine($"namespace {ns}.DataConnector;");
        sb.AppendLine();
        sb.AppendLine("public static partial class Schema");
        sb.AppendLine("{");
        sb.AppendLine("    public static partial class Nodes");
        sb.AppendLine("    {");

        var regularProps = node.Properties.Where(p => p.Name != node.KeyField).ToList();

        sb.AppendLine("        [Node]");
        sb.AppendLine($"        public class {node.Name}");
        sb.AppendLine("        {");
        sb.AppendLine($"            [Key] public string {node.KeyField} {{ get; set; }} = string.Empty;");

        foreach (var prop in regularProps)
        {
            var (t, d) = TypeMap(prop.Type);
            sb.AppendLine($"            [Property] public {t} {prop.Name} {{ get; set; }} = {d};");
        }

        sb.AppendLine("        }");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }

    // ── data-connector/src/SeedData.cs  (always regenerated — thin orchestrator) ─

    public static string ConnectorSeedOrchestrator(string ns)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"namespace {ns}.DataConnector;");
        sb.AppendLine();
        sb.AppendLine("// Seed methods and records are defined in seed/*.cs via partial class.");
        sb.AppendLine("public static partial class SeedData { }");
        return sb.ToString();
    }

    // ── data-connector/src/seed/{Node}Seed.cs  (per-node, respects overwrite) ─

    public static string ConnectorNodeSeed(string ns, NodeConfig node, List<EdgeConfig> edges, List<NodeConfig> allNodes)
    {
        const int SeedCount = 3;
        var sb = new StringBuilder();
        sb.AppendLine("using System.Collections.Generic;");
        sb.AppendLine();
        sb.AppendLine($"namespace {ns}.DataConnector;");
        sb.AppendLine();
        sb.AppendLine("public static partial class SeedData");
        sb.AppendLine("{");

        var regularProps  = node.Properties.Where(p => p.Name != node.KeyField).ToList();
        var edgesFromHere = edges.Where(e => e.FromNode == node.Name).ToList();

        sb.AppendLine($"    public static IReadOnlyList<{node.Name}Record> Get{node.Name}s() =>");
        sb.AppendLine("    [");

        for (int i = 0; i < SeedCount; i++)
        {
            var args = new List<string>();
            args.Add($"\"{node.Name.ToLower()}-{i + 1:D3}\"");
            foreach (var prop in regularProps)
                args.Add(SeedVal(prop.Type, prop.Name, i));
            foreach (var edge in edgesFromHere)
            {
                var ids = SeedTargetIds(i, edge.ToNode, edge.HasMany, SeedCount);
                args.Add(edge.HasMany ? ArrayLiteral(ids) : $"\"{ids[0]}\"");
            }
            sb.AppendLine($"        new({string.Join(", ", args)}),");
        }

        sb.AppendLine("    ];");
        sb.AppendLine("}");
        sb.AppendLine();

        // Record type
        var ctorParams = new List<string>();
        ctorParams.Add($"string {node.KeyField}");
        foreach (var prop in regularProps)
        {
            var (t, _) = TypeMap(prop.Type);
            ctorParams.Add($"{t} {prop.Name}");
        }
        foreach (var edge in edgesFromHere)
        {
            var toNode = allNodes.FirstOrDefault(n => n.Name == edge.ToNode);
            var (csType, _) = TypeMap(toNode != null ? KeyTypeOf(toNode) : "string");
            var propName = EdgePropName(edge);
            ctorParams.Add(edge.HasMany ? $"{csType}[] {propName}" : $"{csType} {propName}");
        }

        sb.AppendLine($"public sealed record {node.Name}Record({string.Join(", ", ctorParams)});");
        return sb.ToString();
    }

    // ── data-connector/src/Program.cs  (always regenerated) ──────────────────

    public static string ConnectorProgram(string ns, string workspaceName, List<NodeConfig> nodes, List<EdgeConfig> edges)
    {
        var sb = new StringBuilder();
        sb.AppendLine("using System;");
        sb.AppendLine("using System.Threading.Tasks;");
        sb.AppendLine("using Curiosity.Library;");
        sb.AppendLine($"using {ns}.DataConnector;");
        sb.AppendLine($"using static {ns}.DataConnector.Schema;");
        sb.AppendLine();
        sb.AppendLine("var workspaceUrl  = Environment.GetEnvironmentVariable(\"CURIOSITY_URL\")            ?? \"http://localhost:8080/\";");
        sb.AppendLine("var apiToken      = Environment.GetEnvironmentVariable(\"CURIOSITY_API_TOKEN\");");
        sb.AppendLine($"var connectorName = Environment.GetEnvironmentVariable(\"CURIOSITY_CONNECTOR_NAME\") ?? \"{workspaceName}\";");
        sb.AppendLine();
        sb.AppendLine("if (string.IsNullOrWhiteSpace(apiToken) || apiToken == \"replace-with-api-token\")");
        sb.AppendLine("{");
        sb.AppendLine("    Console.Error.WriteLine(\"Missing CURIOSITY_API_TOKEN. See .env for setup\");");
        sb.AppendLine("    return;");
        sb.AppendLine("}");
        sb.AppendLine();
        sb.AppendLine("using var graph = Graph.Connect(workspaceUrl, apiToken, connectorName);");
        sb.AppendLine();
        sb.AppendLine("await CreateSchemasAsync(graph);");
        sb.AppendLine("await UploadDataAsync(graph);");
        if (edges.Count > 0)
            sb.AppendLine("await CreateLinksAsync(graph);");
        sb.AppendLine();

        foreach (var node in nodes)
        {
            var resp  = char.ToLower(node.Name[0]) + node.Name[1..] + "Resp";
            var count = char.ToLower(node.Name[0]) + node.Name[1..] + "Count";
            sb.AppendLine($"var {resp}  = await graph.QueryAsync(q => q.StartAt(nameof(Nodes.{node.Name})).EmitCount(\"C\"));");
            sb.AppendLine($"var {count} = {resp}.GetEmittedCount(\"C\");");
            sb.AppendLine($"Console.WriteLine($\"Connector completed. {node.Name} count: {{{count}}}\");");
        }

        sb.AppendLine();

        // CreateSchemasAsync
        sb.AppendLine("static async Task CreateSchemasAsync(Graph graph)");
        sb.AppendLine("{");
        foreach (var node in nodes)
            sb.AppendLine($"    await graph.CreateNodeSchemaAsync<Nodes.{node.Name}>();");
        if (edges.Count > 0)
            sb.AppendLine("    await graph.CreateEdgeSchemaAsync(typeof(Edges));");
        sb.AppendLine("}");
        sb.AppendLine();

        // UploadDataAsync
        sb.AppendLine("static async Task UploadDataAsync(Graph graph)");
        sb.AppendLine("{");
        foreach (var node in nodes)
        {
            var regularProps = node.Properties.Where(p => p.Name != node.KeyField).ToList();

            sb.AppendLine($"    foreach (var item in SeedData.Get{node.Name}s())");
            sb.AppendLine("    {");
            sb.AppendLine($"        graph.AddOrUpdate(new Nodes.{node.Name}");
            sb.AppendLine("        {");
            sb.AppendLine($"            {node.KeyField} = item.{node.KeyField},");
            foreach (var p in regularProps)
                sb.AppendLine($"            {p.Name} = item.{p.Name},");
            sb.AppendLine("        });");
            sb.AppendLine("    }");
            sb.AppendLine();
        }
        sb.AppendLine("    await graph.CommitPendingAsync();");
        sb.AppendLine("}");

        // CreateLinksAsync
        if (edges.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("static async Task CreateLinksAsync(Graph graph)");
            sb.AppendLine("{");

            foreach (var edge in edges)
            {
                var fromNode = nodes.FirstOrDefault(n => n.Name == edge.FromNode);
                if (fromNode == null) continue;
                var propName = EdgePropName(edge);

                sb.AppendLine($"    // {edge.Name}: {edge.FromNode} → {edge.ToNode}");
                sb.AppendLine($"    foreach (var item in SeedData.Get{edge.FromNode}s())");
                sb.AppendLine("    {");
                sb.AppendLine($"        var from = Node.FromKey(nameof(Nodes.{edge.FromNode}), item.{fromNode.KeyField}.ToString());");

                if (edge.HasMany)
                {
                    sb.AppendLine($"        foreach (var toId in item.{propName})");
                    sb.AppendLine($"            graph.Link(from, Node.FromKey(nameof(Nodes.{edge.ToNode}), toId.ToString()), Edges.{edge.Name});");
                }
                else
                {
                    var toNode = nodes.FirstOrDefault(n => n.Name == edge.ToNode);
                    var (csType, _) = TypeMap(toNode != null ? KeyTypeOf(toNode) : "string");
                    var emptyCheck = csType == "string"
                        ? $"!string.IsNullOrEmpty(item.{propName})"
                        : $"item.{propName} != default";
                    sb.AppendLine($"        if ({emptyCheck})");
                    sb.AppendLine($"            graph.Link(from, Node.FromKey(nameof(Nodes.{edge.ToNode}), item.{propName}.ToString()), Edges.{edge.Name});");
                }

                sb.AppendLine("    }");
                sb.AppendLine();
            }

            sb.AppendLine("    await graph.CommitPendingAsync();");
            sb.AppendLine("}");
        }

        return sb.ToString();
    }

    // ═══════════════════════════════════════════════════════════════════════════
    //  FRONT-END GENERATION
    // ═══════════════════════════════════════════════════════════════════════════

    // ── custom-front-end/src/Schema.cs  (always regenerated — thin orchestrator) ─

    public static string FrontEndSchema(string ns, List<EdgeConfig> edges)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"namespace {ns}.FrontEnd");
        sb.AppendLine("{");
        sb.AppendLine("    // Node constant classes are defined in nodes/*.cs via partial class.");
        sb.AppendLine("    public static partial class N { }");

        if (edges.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("    public static class E");
            sb.AppendLine("    {");
            foreach (var e in edges)
                sb.AppendLine($"        public const string {e.Name} = nameof({e.Name});");
            sb.AppendLine("    }");
        }

        sb.AppendLine("}");
        return sb.ToString();
    }

    // ── custom-front-end/src/nodes/{Node}.cs  (per-node, respects overwrite) ──

    public static string FrontEndNodeSchema(string ns, NodeConfig node)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"namespace {ns}.FrontEnd");
        sb.AppendLine("{");
        sb.AppendLine("    public static partial class N");
        sb.AppendLine("    {");

        var props = node.Properties.Where(p => p.Name != node.KeyField).ToList();
        sb.AppendLine($"        public sealed class {node.Name}");
        sb.AppendLine("        {");
        sb.AppendLine($"            public const string Type = nameof({node.Name});");
        sb.AppendLine($"            public const string {node.KeyField} = nameof({node.KeyField});");
        foreach (var p in props)
            sb.AppendLine($"            public const string {p.Name} = nameof({p.Name});");
        sb.AppendLine("        }");

        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }

    // ── custom-front-end/src/{Node}sView.cs  (per-node, respects overwrite) ──

    public static string FrontEndListView(string ns, NodeConfig node, int nodeIndex)
    {
        var displayName   = GetDisplayName(node);
        var displayPlural = Pluralise(displayName);
        var route         = GetRoute(node);
        var className     = Pluralise(node.Name) + "View";

        var sb = new StringBuilder();
        sb.AppendLine("using Mosaik;");
        sb.AppendLine("using Tesserae;");
        sb.AppendLine("using static Mosaik.UI;");
        sb.AppendLine("using static H5.Core.dom;");
        sb.AppendLine();
        sb.AppendLine($"namespace {ns}.FrontEnd");
        sb.AppendLine("{");
        sb.AppendLine($"    internal class {className} : IComponent");
        sb.AppendLine("    {");
        sb.AppendLine("        private readonly IComponent _container;");
        sb.AppendLine();
        sb.AppendLine($"        public {className}(Parameters state)");
        sb.AppendLine("        {");
        sb.AppendLine($"            _container = HubStack(HubTitle(\"{displayPlural}\", \"{route}\"), DefaultRoutes.Home)");
        sb.AppendLine("                .Section(CreateView().S(), grow: true);");
        sb.AppendLine("        }");
        sb.AppendLine();
        sb.AppendLine("        private static IComponent CreateView()");
        sb.AppendLine("        {");
        sb.AppendLine("            return SearchArea()");
        sb.AppendLine("                .WithFacets()");
        sb.AppendLine($"                .OnSearch(s => s.SetBeforeTypesFacet(N.{node.Name}.Type))");
        sb.AppendLine("                .Renderer(r => r.Table())");
        sb.AppendLine("                .S();");
        sb.AppendLine("        }");
        sb.AppendLine();
        sb.AppendLine("        public HTMLElement Render() => _container.Render();");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }

    // ── custom-front-end/src/Views/{Node}Renderer.cs  (per-node, respects overwrite) ──

    public static string FrontEndRenderer(string ns, NodeConfig node, int nodeIndex, List<EdgeConfig> edges, List<NodeConfig> allNodes)
    {
        var displayName    = GetDisplayName(node);
        var color          = GetColor(node, nodeIndex);
        var icon           = GetIcon(node);
        var generatePreview = GetGeneratePreview(node);
        var regularProps   = node.Properties.Where(p => p.Name != node.KeyField).ToList();
        var edgesFromHere  = edges.Where(e => e.FromNode == node.Name).ToList();

        var sb = new StringBuilder();
        sb.AppendLine("using System.Collections.Generic;");
        sb.AppendLine("using System.Linq;");
        sb.AppendLine("using System.Threading.Tasks;");
        sb.AppendLine("using Mosaik;");
        sb.AppendLine("using Mosaik.Components;");
        sb.AppendLine("using Mosaik.Schema;");
        sb.AppendLine("using Mosaik.Views;");
        sb.AppendLine("using Tesserae;");
        sb.AppendLine("using static Tesserae.UI;");
        sb.AppendLine("using static Mosaik.UI;");
        sb.AppendLine("using Node = Mosaik.Schema.Node;");
        sb.AppendLine();
        sb.AppendLine($"namespace {ns}.FrontEnd");
        sb.AppendLine("{");
        sb.AppendLine($"    public class {node.Name}Renderer : INodeRenderer, INodeTableRenderer");
        sb.AppendLine("    {");

        // Properties
        sb.AppendLine($"        public string NodeType    => N.{node.Name}.Type;");
        sb.AppendLine($"        public string DisplayName => \"{displayName}\";");
        // Use Name field if it exists, otherwise fall back to key field
        var labelField = regularProps.Any(p => p.Name == "Name") ? "Name" : node.KeyField;
        sb.AppendLine($"        public string LabelField  => N.{node.Name}.{labelField};");
        sb.AppendLine($"        public string Color       => \"{color}\";");
        sb.AppendLine($"        public UIcons Icon        => UIcons.{icon};");
        sb.AppendLine();

        // TableColumns
        var tableColNames = regularProps.Select(p => p.Name).ToList();
        if (tableColNames.Count == 0) tableColNames.Add(node.KeyField);
        var colsLiteral = string.Join(", ", tableColNames.Select(c => $"\"{c}\""));
        sb.AppendLine($"        public string[] TableColumns => new[] {{ {colsLiteral} }};");
        sb.AppendLine();

        // FillTableRow
        sb.AppendLine("        public void FillTableRow(Node node, Dictionary<string, IComponent> columns)");
        sb.AppendLine("        {");
        if (regularProps.Count > 0)
        {
            var first = true;
            foreach (var prop in regularProps)
            {
                var suffix = first ? ".SemiBold()" : "";
                sb.AppendLine($"            columns[\"{prop.Name}\"] = TextBlock(node.GetString(N.{node.Name}.{prop.Name})){suffix};");
                first = false;
            }
        }
        else
        {
            sb.AppendLine($"            columns[\"{node.KeyField}\"] = TextBlock(node.GetString(N.{node.Name}.{node.KeyField})).SemiBold();");
        }
        sb.AppendLine("        }");
        sb.AppendLine();

        // CompactView
        sb.AppendLine("        public CardContent CompactView(Node node)");
        sb.AppendLine("        {");
        sb.AppendLine("            return CardContent(Header(this, node), null);");
        sb.AppendLine("        }");
        sb.AppendLine();

        // PreviewAsync
        sb.AppendLine("        public async Task<CardContent> PreviewAsync(Node node, Parameters state)");
        sb.AppendLine("        {");
        if (generatePreview)
            sb.AppendLine("            return CardContent(Header(this, node), CreateView(node, state));");
        else
            sb.AppendLine("            return CardContent(Header(this, node), null);");
        sb.AppendLine("        }");
        sb.AppendLine();

        // ViewAsync
        sb.AppendLine("        public async Task<IComponent> ViewAsync(Node node, Parameters state)");
        sb.AppendLine("        {");
        sb.AppendLine("            return (await PreviewAsync(node, state)).Merge();");
        sb.AppendLine("        }");
        sb.AppendLine();

        // CreateView — pivot tabs
        sb.AppendLine("        private IComponent CreateView(Node node, Parameters state)");
        sb.AppendLine("        {");
        sb.AppendLine("            return Pivot().S()");

        // Overview tab
        sb.Append("                .Pivot(\"overview\", PivotTitle(\"Overview\"), () => RenderOverview(node))");

        // One tab per outgoing edge
        foreach (var edge in edgesFromHere)
        {
            var toNode = allNodes.FirstOrDefault(n => n.Name == edge.ToNode);
            if (toNode == null) continue;
            var tabId    = ToKebabCase(edge.Name);
            var tabLabel = SplitPascalCase(edge.Name);
            var methodName = "Render" + edge.Name;
            sb.AppendLine();
            sb.Append($"                .Pivot(\"{tabId}\", PivotTitle(\"{tabLabel}\"), () => {methodName}(node))");
        }

        // Graph tab
        sb.AppendLine();
        sb.AppendLine("                .Pivot(\"graph\", PivotTitle(\"Graph\"), () => RenderGraph(node));");
        sb.AppendLine("        }");
        sb.AppendLine();

        // RenderOverview
        sb.AppendLine("        private IComponent RenderOverview(Node node)");
        sb.AppendLine("        {");
        sb.AppendLine("            return VStack().S().Children(");
        var overviewProps = regularProps.Count > 0 ? regularProps : [new PropertyConfig { Name = node.KeyField, Type = "string" }];
        for (int i = 0; i < overviewProps.Count; i++)
        {
            var p = overviewProps[i];
            var comma = i < overviewProps.Count - 1 ? "," : "";
            sb.AppendLine($"                Label(\"{SplitPascalCase(p.Name)}\").WS().Inline().AutoWidth()");
            sb.AppendLine($"                    .SetContent(TextBlock(node.GetString(N.{node.Name}.{p.Name}))){comma}");
        }
        sb.AppendLine("            );");
        sb.AppendLine("        }");

        // Render methods for each outgoing edge
        foreach (var edge in edgesFromHere)
        {
            var toNode = allNodes.FirstOrDefault(n => n.Name == edge.ToNode);
            if (toNode == null) continue;
            var methodName = "Render" + edge.Name;

            sb.AppendLine();
            sb.AppendLine($"        private IComponent {methodName}(Node node)");
            sb.AppendLine("        {");
            sb.AppendLine("            return Neighbors(");
            sb.AppendLine($"                () => Mosaik.API.Query.StartAt(node.UID).Out(N.{edge.ToNode}.Type, E.{edge.Name}).TakeAll().GetUIDsAsync(),");
            sb.AppendLine($"                new[] {{ N.{edge.ToNode}.Type }},");
            sb.AppendLine("                showSearchBox: true,");
            sb.AppendLine("                facetDisplay: FacetDisplayOptions.Visible).S();");
            sb.AppendLine("        }");
        }

        // RenderGraph
        sb.AppendLine();
        sb.AppendLine("        private IComponent RenderGraph(Node node)");
        sb.AppendLine("        {");
        sb.AppendLine("            return Defer(async () =>");
        sb.AppendLine("            {");
        sb.AppendLine("                var queryResult = await Mosaik.API.Query.StartAt(node.UID).Out().TakeAll().GetUIDsAsync();");
        sb.AppendLine("                return GraphExplorerView.ComponentFor(enableInteraction: true, uids: queryResult.UIDs.Append(node.UID).ToArray()).S();");
        sb.AppendLine("            }).S();");
        sb.AppendLine("        }");

        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }

    // ── custom-front-end/src/HomeView.cs  (always regenerated) ───────────────

    public static string HomeView(string ns, List<NodeConfig> nodes, string primary)
    {
        var sb = new StringBuilder();
        sb.AppendLine("using H5.Core;");
        sb.AppendLine("using Mosaik;");
        sb.AppendLine("using Mosaik.Components;");
        sb.AppendLine("using Mosaik.Schema;");
        sb.AppendLine("using Tesserae;");
        sb.AppendLine("using static H5.Core.dom;");
        sb.AppendLine("using static Mosaik.UI;");
        sb.AppendLine("using static Tesserae.UI;");
        sb.AppendLine();
        sb.AppendLine($"namespace {ns}.FrontEnd");
        sb.AppendLine("{");
        sb.AppendLine("    public class HomeView : IComponent");
        sb.AppendLine("    {");
        sb.AppendLine("        private readonly IComponent _container;");
        sb.AppendLine();
        sb.AppendLine("        public HomeView(Parameters state)");
        sb.AppendLine("        {");
        var title = nodes.Count == 1 ? $"{primary}s" : "Search";
        sb.AppendLine($"            _container = HubStack(HubTitle(\"{title}\", DefaultRoutes.Home), DefaultRoutes.Home)");
        sb.AppendLine("                .Section(CreateSearchArea().S(), grow: true);");
        sb.AppendLine("        }");
        sb.AppendLine();
        sb.AppendLine("        private static IComponent CreateSearchArea()");
        sb.AppendLine("        {");
        sb.AppendLine("            var searchArea = SearchArea();");
        if (nodes.Count == 1)
            sb.AppendLine($"            searchArea.OnSearch(s => s.SetBeforeTypesFacet(N.{primary}.Type));");
        sb.AppendLine("            searchArea.WithFacets();");
        sb.AppendLine("            return searchArea.S();");
        sb.AppendLine("        }");
        sb.AppendLine();
        sb.AppendLine("        public HTMLElement Render() => _container.Render();");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }

    // ── custom-front-end/src/App.cs  (always regenerated) ────────────────────

    public static string App(string ns, string workspaceName, List<NodeConfig> nodes)
    {
        var appClass = ns + "App";
        var sb = new StringBuilder();
        sb.AppendLine("using Mosaik;");
        sb.AppendLine("using Mosaik.Components;");
        sb.AppendLine("using Tesserae;");
        sb.AppendLine("using static H5.Core.dom;");
        sb.AppendLine();
        sb.AppendLine($"namespace {ns}.FrontEnd");
        sb.AppendLine("{");
        sb.AppendLine($"    internal static class {appClass}");
        sb.AppendLine("    {");
        sb.AppendLine("        private static void Main()");
        sb.AppendLine("        {");
        sb.AppendLine("            Admin.LazyLoad();");
        sb.AppendLine($"            App.Name = \"{workspaceName}\";");
        sb.AppendLine();

        // Register routes for each node
        foreach (var node in nodes)
        {
            var route     = GetRoute(node);
            var viewClass = Pluralise(node.Name) + "View";
            sb.AppendLine($"            Router.Register(\"{route}\", state => App.ShowDefault(new {viewClass}(state)));");
        }

        sb.AppendLine();
        sb.AppendLine("            App.Initialize(Configure, OnLoad);");
        sb.AppendLine("        }");
        sb.AppendLine();
        sb.AppendLine("        private static void Configure(App.DefaultSettings settings)");
        sb.AppendLine("        {");
        sb.AppendLine("            settings.HomeView = state => new HomeView(state);");

        // Generate sidebar if any node has sidebar: true
        var sidebarNodes = nodes.Where(n => n.Sidebar).ToList();
        if (sidebarNodes.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("            App.Sidebar.OnSidebarRebuild_BeforeFooter += (sidebar, mode, tracker) =>");
            sb.AppendLine("            {");
            sb.AppendLine("                switch (mode)");
            sb.AppendLine("                {");
            sb.AppendLine("                    case App.Sidebar.Mode.Default:");
            sb.AppendLine("                    {");
            foreach (var node in sidebarNodes)
            {
                var varName     = char.ToLower(node.Name[0]) + node.Name[1..];
                var route       = GetRoute(node);
                var icon        = GetIcon(node);
                var displayName = Pluralise(GetDisplayName(node));
                sb.AppendLine($"                        var {varName} = new SidebarButton(\"{ToKebabCase(node.Name)}\", UIcons.{icon}, \"{displayName}\")");
                sb.AppendLine($"                            .OnClick(() => Router.Navigate(\"{route}\"));");
                sb.AppendLine($"                        tracker.Add(() => {varName}.IsSelected = window.location.hash.Contains(\"{route}\"));");
                sb.AppendLine($"                        sidebar.AddContent({varName});");
                sb.AppendLine();
            }
            sb.AppendLine("                        break;");
            sb.AppendLine("                    }");
            sb.AppendLine("                    case App.Sidebar.Mode.UserPreferences:");
            sb.AppendLine("                    {");
            sb.AppendLine("                        break;");
            sb.AppendLine("                    }");
            sb.AppendLine("                    case App.Sidebar.Mode.AdminSettings:");
            sb.AppendLine("                    {");
            sb.AppendLine("                        break;");
            sb.AppendLine("                    }");
            sb.AppendLine("                }");
            sb.AppendLine("            };");
        }

        sb.AppendLine("        }");
        sb.AppendLine();
        sb.AppendLine("        private static void OnLoad() { }");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }
}
