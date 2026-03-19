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

namespace CuriosityWorkspaceInitializer.FrontEnd
{
    public class DemoItemDetailsRenderer : INodeRenderer, INodeTableRenderer
    {
        public string NodeType    => N.DemoItemDetails.Type;
        public string DisplayName => "Demo Item Details";
        public string LabelField  => N.DemoItemDetails.Id;
        public string Color       => "#e84855";
        public UIcons Icon        => UIcons.ObjFile;

        public string[] TableColumns => new[] { "Title", "Description", "FullText" };

        public void FillTableRow(Node node, Dictionary<string, IComponent> columns)
        {
            columns["Title"] = TextBlock(node.GetString(N.DemoItemDetails.Title)).SemiBold();
            columns["Description"] = TextBlock(node.GetString(N.DemoItemDetails.Description));
            columns["FullText"] = TextBlock(node.GetString(N.DemoItemDetails.FullText));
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
                Label("Title").WS().Inline().AutoWidth()
                    .SetContent(TextBlock(node.GetString(N.DemoItemDetails.Title))),
                Label("Description").WS().Inline().AutoWidth()
                    .SetContent(TextBlock(node.GetString(N.DemoItemDetails.Description))),
                Label("Full Text").WS().Inline().AutoWidth()
                    .SetContent(TextBlock(node.GetString(N.DemoItemDetails.FullText)))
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
