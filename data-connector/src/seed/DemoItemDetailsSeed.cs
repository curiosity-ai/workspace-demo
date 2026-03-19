using System.Collections.Generic;

namespace CuriosityWorkspaceInitializer.DataConnector;

public static partial class SeedData
{
    public static IReadOnlyList<DemoItemDetailsRecord> GetDemoItemDetailss() =>
    [
        new("demoitemdetails-001", "Sample Title 1", "Sample Description 1", "Sample FullText 1"),
        new("demoitemdetails-002", "Sample Title 2", "Sample Description 2", "Sample FullText 2"),
        new("demoitemdetails-003", "Sample Title 3", "Sample Description 3", "Sample FullText 3"),
    ];
}

public sealed record DemoItemDetailsRecord(string Id, string Title, string Description, string FullText);
