using Curiosity.Library;

namespace CuriosityWorkspaceInitializer.DataConnector;

// Node classes are defined in nodes/*.cs via partial class.
public static partial class Schema
{
    public static partial class Nodes { }

    public static class Edges
    {
        public const string HasDetails = nameof(HasDetails);
    }
}
