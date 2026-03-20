using System.Collections.Generic;

namespace McpDemo.DataConnector;

public static partial class SeedData
{
    public static IReadOnlyList<IndicationRecord> GetIndications() =>
        MedicineDataLoader.GetIndications();
}

public sealed record IndicationRecord(string Id, string Name);
