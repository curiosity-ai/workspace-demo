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
    public class MedicineRenderer : INodeRenderer, INodeTableRenderer
    {
        public string NodeType    => N.Medicine.Type;
        public string DisplayName => "Medicine";
        public string LabelField  => N.Medicine.Name;
        public string Color       => "#2d7dd2";
        public UIcons Icon        => UIcons.Document;

        public string[] TableColumns => new[] { "Name", "ChemicalClass", "HabitForming", "TherapeuticClass", "ActionClass" };

        public void FillTableRow(Node node, Dictionary<string, IComponent> columns)
        {
            columns["Name"] = TextBlock(node.GetString(N.Medicine.Name)).SemiBold();
            columns["ChemicalClass"] = TextBlock(node.GetString(N.Medicine.ChemicalClass));
            columns["HabitForming"] = TextBlock(node.GetString(N.Medicine.HabitForming));
            columns["TherapeuticClass"] = TextBlock(node.GetString(N.Medicine.TherapeuticClass));
            columns["ActionClass"] = TextBlock(node.GetString(N.Medicine.ActionClass));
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
                .Pivot("has-side-effect", PivotTitle("Has Side Effect"), () => RenderHasSideEffect(node))
                .Pivot("has-indication", PivotTitle("Has Indication"), () => RenderHasIndication(node))
                .Pivot("has-substitute", PivotTitle("Has Substitute"), () => RenderHasSubstitute(node))
                .Pivot("graph", PivotTitle("Graph"), () => RenderGraph(node));
        }

        private IComponent RenderOverview(Node node)
        {
            return VStack().S().Children(
                Label("Name").WS().Inline().AutoWidth()
                    .SetContent(TextBlock(node.GetString(N.Medicine.Name))),
                Label("Chemical Class").WS().Inline().AutoWidth()
                    .SetContent(TextBlock(node.GetString(N.Medicine.ChemicalClass))),
                Label("Habit Forming").WS().Inline().AutoWidth()
                    .SetContent(TextBlock(node.GetString(N.Medicine.HabitForming))),
                Label("Therapeutic Class").WS().Inline().AutoWidth()
                    .SetContent(TextBlock(node.GetString(N.Medicine.TherapeuticClass))),
                Label("Action Class").WS().Inline().AutoWidth()
                    .SetContent(TextBlock(node.GetString(N.Medicine.ActionClass)))
            );
        }

        private IComponent RenderHasSideEffect(Node node)
        {
            return Neighbors(
                () => Mosaik.API.Query.StartAt(node.UID).Out(N.SideEffect.Type, E.HasSideEffect).TakeAll().GetUIDsAsync(),
                new[] { N.SideEffect.Type },
                showSearchBox: true,
                facetDisplay: FacetDisplayOptions.Visible).S();
        }

        private IComponent RenderHasIndication(Node node)
        {
            return Neighbors(
                () => Mosaik.API.Query.StartAt(node.UID).Out(N.Indication.Type, E.HasIndication).TakeAll().GetUIDsAsync(),
                new[] { N.Indication.Type },
                showSearchBox: true,
                facetDisplay: FacetDisplayOptions.Visible).S();
        }

        private IComponent RenderHasSubstitute(Node node)
        {
            return Neighbors(
                () => Mosaik.API.Query.StartAt(node.UID).Out(N.Medicine.Type, E.HasSubstitute).TakeAll().GetUIDsAsync(),
                new[] { N.Medicine.Type },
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
