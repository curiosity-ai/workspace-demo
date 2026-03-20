using System.Collections.Generic;

namespace McpDemo.DataConnector;

public static partial class SeedData
{
    public static IReadOnlyList<SideEffectRecord> GetSideEffects() =>
        MedicineDataLoader.GetSideEffects();
}

public sealed record SideEffectRecord(string Id, string Name);