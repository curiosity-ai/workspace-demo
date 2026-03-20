using Curiosity.Library;

namespace McpDemo.DataConnector;

public static partial class Schema
{
    public static partial class Nodes
    {
        [Node]
        public class Medicine
        {
            [Key] public string Id { get; set; } = string.Empty;
            [Property] public string Name { get; set; } = string.Empty;
            [Property] public string ChemicalClass { get; set; } = string.Empty;
            [Property] public string HabitForming { get; set; } = string.Empty;
            [Property] public string TherapeuticClass { get; set; } = string.Empty;
            [Property] public string ActionClass { get; set; } = string.Empty;
        }
    }
}
