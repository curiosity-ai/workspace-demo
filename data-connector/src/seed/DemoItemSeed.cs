using System.Collections.Generic;

namespace CuriosityWorkspaceInitializer.DataConnector;

public static partial class SeedData
{
    public static IReadOnlyList<DemoItemRecord> GetDemoItems() =>
    [
        new("demoitem-001", "Sample Title 1", "Sample Description 1", "Sample Category 1", "demoitemdetails-001"),
        new("demoitem-002", "Sample Title 2", "Sample Description 2", "Sample Category 2", "demoitemdetails-002"),
        new("demoitem-003", "Sample Title 3", "Sample Description 3", "Sample Category 3", "demoitemdetails-003"),
    ];
}

public sealed record DemoItemRecord(string Id, string Title, string Description, string Category, string HasDetails);
