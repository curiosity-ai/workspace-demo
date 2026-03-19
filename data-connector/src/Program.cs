using System;
using System.Threading.Tasks;
using Curiosity.Library;
using CuriosityWorkspaceInitializer.DataConnector;
using static CuriosityWorkspaceInitializer.DataConnector.Schema;

var workspaceUrl  = Environment.GetEnvironmentVariable("CURIOSITY_URL")            ?? "http://localhost:8080/";
var apiToken      = Environment.GetEnvironmentVariable("CURIOSITY_API_TOKEN");
var connectorName = Environment.GetEnvironmentVariable("CURIOSITY_CONNECTOR_NAME") ?? "Curiosity Init Starter";

if (string.IsNullOrWhiteSpace(apiToken) || apiToken == "replace-with-api-token")
{
    Console.Error.WriteLine("Missing CURIOSITY_API_TOKEN. See .env for setup");
    return;
}

using var graph = Graph.Connect(workspaceUrl, apiToken, connectorName);

await CreateSchemasAsync(graph);
await UploadDataAsync(graph);
await CreateLinksAsync(graph);

var demoItemResp  = await graph.QueryAsync(q => q.StartAt(nameof(Nodes.DemoItem)).EmitCount("C"));
var demoItemCount = demoItemResp.GetEmittedCount("C");
Console.WriteLine($"Connector completed. DemoItem count: {demoItemCount}");
var demoItemDetailsResp  = await graph.QueryAsync(q => q.StartAt(nameof(Nodes.DemoItemDetails)).EmitCount("C"));
var demoItemDetailsCount = demoItemDetailsResp.GetEmittedCount("C");
Console.WriteLine($"Connector completed. DemoItemDetails count: {demoItemDetailsCount}");

static async Task CreateSchemasAsync(Graph graph)
{
    await graph.CreateNodeSchemaAsync<Nodes.DemoItem>();
    await graph.CreateNodeSchemaAsync<Nodes.DemoItemDetails>();
    await graph.CreateEdgeSchemaAsync(typeof(Edges));
}

static async Task UploadDataAsync(Graph graph)
{
    foreach (var item in SeedData.GetDemoItems())
    {
        graph.AddOrUpdate(new Nodes.DemoItem
        {
            Id = item.Id,
            Title = item.Title,
            Description = item.Description,
            Category = item.Category,
        });
    }

    foreach (var item in SeedData.GetDemoItemDetailss())
    {
        graph.AddOrUpdate(new Nodes.DemoItemDetails
        {
            Id = item.Id,
            Title = item.Title,
            Description = item.Description,
            FullText = item.FullText,
        });
    }

    await graph.CommitPendingAsync();
}

static async Task CreateLinksAsync(Graph graph)
{
    // HasDetails: DemoItem → DemoItemDetails
    foreach (var item in SeedData.GetDemoItems())
    {
        var from = Node.FromKey(nameof(Nodes.DemoItem), item.Id.ToString());
        if (!string.IsNullOrEmpty(item.HasDetails))
            graph.Link(from, Node.FromKey(nameof(Nodes.DemoItemDetails), item.HasDetails.ToString()), Edges.HasDetails);
    }

    await graph.CommitPendingAsync();
}
