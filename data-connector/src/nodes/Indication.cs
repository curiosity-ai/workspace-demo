using Curiosity.Library;

namespace McpDemo.DataConnector;

public static partial class Schema
{
    public static partial class Nodes
    {
        [Node]
        public class Indication
        {
            [Key] public string Id { get; set; } = string.Empty;
            [Property] public string Name { get; set; } = string.Empty;
        }
    }
}
