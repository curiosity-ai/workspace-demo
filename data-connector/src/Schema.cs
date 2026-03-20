using Curiosity.Library;

namespace McpDemo.DataConnector;

// Node classes are defined in nodes/*.cs via partial class.
public static partial class Schema
{
    public static partial class Nodes { }

    public static class Edges
    {
        public const string HasSideEffect = nameof(HasSideEffect);
        public const string HasIndication = nameof(HasIndication);
        public const string HasSubstitute = nameof(HasSubstitute);
    }
}
