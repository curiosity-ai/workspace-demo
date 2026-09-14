using System;
using System.Threading.Tasks;
using Curiosity.Library;
using McpDemo.DataConnector;
using static McpDemo.DataConnector.Schema;

var workspaceUrl  = Environment.GetEnvironmentVariable("CURIOSITY_URL")            ?? "http://localhost:8080/";
var apiToken      = Environment.GetEnvironmentVariable("MSK_LIBRARY_TOKEN");
var connectorName = Environment.GetEnvironmentVariable("CURIOSITY_CONNECTOR_NAME") ?? "Medicine Explorer";

if (string.IsNullOrWhiteSpace(apiToken))
{
    Console.Error.WriteLine("Missing MSK_LIBRARY_TOKEN.");
    Console.Error.WriteLine("Get one with: dotnet run --project cli/McpDemo.Cli.csproj -- login --save");
    return;
}

using var graph = Graph.Connect(workspaceUrl, apiToken, connectorName);

await CreateSchemasAsync(graph);
await UploadDataAsync(graph);
await CreateLinksAsync(graph);

var medicineResp  = await graph.QueryAsync(q => q.StartAt(nameof(Nodes.Medicine)).EmitCount("C"));
var medicineCount = medicineResp.GetEmittedCount("C");
Console.WriteLine($"Connector completed. Medicine count: {medicineCount}");
var sideEffectResp  = await graph.QueryAsync(q => q.StartAt(nameof(Nodes.SideEffect)).EmitCount("C"));
var sideEffectCount = sideEffectResp.GetEmittedCount("C");
Console.WriteLine($"Connector completed. SideEffect count: {sideEffectCount}");
var indicationResp  = await graph.QueryAsync(q => q.StartAt(nameof(Nodes.Indication)).EmitCount("C"));
var indicationCount = indicationResp.GetEmittedCount("C");
Console.WriteLine($"Connector completed. Indication count: {indicationCount}");

static async Task CreateSchemasAsync(Graph graph)
{
    await graph.CreateNodeSchemaAsync<Nodes.Medicine>();
    await graph.CreateNodeSchemaAsync<Nodes.SideEffect>();
    await graph.CreateNodeSchemaAsync<Nodes.Indication>();
    await graph.CreateNodeSchemaAsync<Nodes.StatsSnapshot>();
    await graph.CreateEdgeSchemaAsync(typeof(Edges));
}

static async Task UploadDataAsync(Graph graph)
{
    foreach (var item in SeedData.GetMedicines())
    {
        graph.AddOrUpdate(new Nodes.Medicine
        {
            Id = item.Id,
            Name = item.Name,
            ChemicalClass = item.ChemicalClass,
            HabitForming = item.HabitForming,
            TherapeuticClass = item.TherapeuticClass,
            ActionClass = item.ActionClass,
        });
    }

    foreach (var item in SeedData.GetSideEffects())
    {
        graph.AddOrUpdate(new Nodes.SideEffect
        {
            Id = item.Id,
            Name = item.Name,
        });
    }

    foreach (var item in SeedData.GetIndications())
    {
        graph.AddOrUpdate(new Nodes.Indication
        {
            Id = item.Id,
            Name = item.Name,
        });
    }

    await graph.CommitPendingAsync();
}

static async Task CreateLinksAsync(Graph graph)
{
    // HasSideEffect: Medicine → SideEffect
    foreach (var item in SeedData.GetMedicines())
    {
        var from = Node.FromKey(nameof(Nodes.Medicine), item.Id.ToString());
        foreach (var toId in item.HasSideEffect)
            graph.Link(from, Node.FromKey(nameof(Nodes.SideEffect), toId.ToString()), Edges.HasSideEffect);
    }

    // HasIndication: Medicine → Indication
    foreach (var item in SeedData.GetMedicines())
    {
        var from = Node.FromKey(nameof(Nodes.Medicine), item.Id.ToString());
        foreach (var toId in item.HasIndication)
            graph.Link(from, Node.FromKey(nameof(Nodes.Indication), toId.ToString()), Edges.HasIndication);
    }

    // HasSubstitute: Medicine → Medicine
    foreach (var item in SeedData.GetMedicines())
    {
        var from = Node.FromKey(nameof(Nodes.Medicine), item.Id.ToString());
        foreach (var toId in item.HasSubstitute)
            graph.Link(from, Node.FromKey(nameof(Nodes.Medicine), toId.ToString()), Edges.HasSubstitute);
    }

    await graph.CommitPendingAsync();
}
