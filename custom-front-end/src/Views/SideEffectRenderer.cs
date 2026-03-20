using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Mosaik;
using Mosaik.Components;
using Mosaik.Schema;
using Mosaik.Views;
using Tesserae;
using static Tesserae.UI;
using static Mosaik.UI;
using Node = Mosaik.Schema.Node;

namespace McpDemo.FrontEnd
{
    public class SideEffectRenderer : INodeRenderer, INodeTableRenderer
    {
        public string NodeType    => N.SideEffect.Type;
        public string DisplayName => "Side Effect";
        public string LabelField  => N.SideEffect.Name;
        public string Color       => "#e84855";
        public UIcons Icon        => UIcons.TriangleWarning;

        public string[] TableColumns => new[] { "Name" };

        public void FillTableRow(Node node, Dictionary<string, IComponent> columns)
        {
            columns["Name"] = TextBlock(node.GetString(N.SideEffect.Name)).SemiBold();
        }

        public CardContent CompactView(Node node)
        {
            return CardContent(Header(this, node), null);
        }

        public async Task<CardContent> PreviewAsync(Node node, Parameters state)
        {
            return CardContent(Header(this, node), CreateView(node, state));
        }

        public async Task<IComponent> ViewAsync(Node node, Parameters state)
        {
            return (await PreviewAsync(node, state)).Merge();
        }

        private IComponent CreateView(Node node, Parameters state)
        {
            return Pivot().S()
                .Pivot("overview", PivotTitle("Overview"), () => RenderOverview(node))
                .Pivot("graph", PivotTitle("Graph"), () => RenderGraph(node));
        }

        private IComponent RenderOverview(Node node)
        {
            return VStack().S().Children(
                Label("Name").WS().Inline().AutoWidth()
                    .SetContent(TextBlock(node.GetString(N.SideEffect.Name)))
            );
        }

        private IComponent RenderGraph(Node node)
        {
            return Defer(async () =>
            {
                var queryResult = await Mosaik.API.Query.StartAt(node.UID).Out().TakeAll().GetUIDsAsync();
                return GraphExplorerView.ComponentFor(enableInteraction: true, uids: queryResult.UIDs.Append(node.UID).ToArray()).S();
            }).S();
        }
    }
}
