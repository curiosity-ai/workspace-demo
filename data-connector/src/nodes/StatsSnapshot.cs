using Curiosity.Library;

namespace McpDemo.DataConnector;

public static partial class Schema
{
    public static partial class Nodes
    {
        // Internal cache node (not seeded with data and not rendered in the UI):
        // holds the precomputed counts snapshot written by the "Refresh Stats"
        // scheduled task (workspace-definitions/code/scheduled-tasks/refresh-stats.cs)
        // and read by the "stats" endpoint. Registering it here means the node
        // type + its N.StatsSnapshot.* constants exist in the workspace runtime.
        [Node]
        public class StatsSnapshot
        {
            [Key]      public string Id        { get; set; } = string.Empty;
            [Property] public string Content   { get; set; } = string.Empty;
            [Property] public string CreatedAt { get; set; } = string.Empty;
        }
    }
}
