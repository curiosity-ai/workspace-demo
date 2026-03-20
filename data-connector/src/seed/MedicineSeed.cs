using System.Collections.Generic;

namespace McpDemo.DataConnector;

public static partial class SeedData
{
    public static IReadOnlyList<MedicineRecord> GetMedicines() =>
        MedicineDataLoader.GetMedicines();
}

public sealed record MedicineRecord(string Id, string Name, string ChemicalClass, string HabitForming, string TherapeuticClass, string ActionClass, string[] HasSideEffect, string[] HasIndication, string[] HasSubstitute);