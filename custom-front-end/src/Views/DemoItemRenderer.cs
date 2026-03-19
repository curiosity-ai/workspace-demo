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
    public class DemoItemRenderer : INodeRenderer, INodeTableRenderer
    {
        public string NodeType    => N.DemoItem.Type;
        public string DisplayName => "Demo Item";
        public string LabelField  => N.DemoItem.Id;
        public string Color       => "#2d7dd2";
        public UIcons Icon        => UIcons.Document;

        public string[] TableColumns => new[] { "Title", "Description", "Category" };

        public void FillTableRow(Node node, Dictionary<string, IComponent> columns)
        {
            columns["Title"] = TextBlock(node.GetString(N.DemoItem.Title)).SemiBold();
            columns["Description"] = TextBlock(node.GetString(N.DemoItem.Description));
            columns["Category"] = TextBlock(node.GetString(N.DemoItem.Category));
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
                .Pivot("has-details", PivotTitle("Has Details"), () => RenderHasDetails(node))
                .Pivot("graph", PivotTitle("Graph"), () => RenderGraph(node));
        }

        private IComponent RenderOverview(Node node)
        {
            return VStack().S().Children(
                Label("Title").WS().Inline().AutoWidth()
                    .SetContent(TextBlock(node.GetString(N.DemoItem.Title))),
                Label("Description").WS().Inline().AutoWidth()
                    .SetContent(TextBlock(node.GetString(N.DemoItem.Description))),
                Label("Category").WS().Inline().AutoWidth()
                    .SetContent(TextBlock(node.GetString(N.DemoItem.Category)))
            );
        }

        private IComponent RenderHasDetails(Node node)
        {
            return Neighbors(
                () => Mosaik.API.Query.StartAt(node.UID).Out(N.DemoItemDetails.Type, E.HasDetails).TakeAll().GetUIDsAsync(),
                new[] { N.DemoItemDetails.Type },
                showSearchBox: true,
                facetDisplay: FacetDisplayOptions.Visible).S();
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
