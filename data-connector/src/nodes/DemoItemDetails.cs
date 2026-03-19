using Curiosity.Library;

namespace CuriosityWorkspaceInitializer.DataConnector;

public static partial class Schema
{
    public static partial class Nodes
    {
        [Node]
        public class DemoItemDetails
        {
            [Key] public string Id { get; set; } = string.Empty;
            [Property] public string Title { get; set; } = string.Empty;
            [Property] public string Description { get; set; } = string.Empty;
            [Property] public string FullText { get; set; } = string.Empty;
        }
    }
}
