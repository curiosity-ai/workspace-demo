using Mosaik;
using Tesserae;
using static Mosaik.UI;
using static H5.Core.dom;

namespace CuriosityWorkspaceInitializer.FrontEnd
{
    internal class DemoItemDetailsesView : IComponent
    {
        private readonly IComponent _container;

        public DemoItemDetailsesView(Parameters state)
        {
            _container = HubStack(HubTitle("Demo Item Detailses", "#/demo-item-detailses"), DefaultRoutes.Home)
                .Section(CreateView().S(), grow: true);
        }

        private static IComponent CreateView()
        {
            return SearchArea()
                .WithFacets()
                .OnSearch(s => s.SetBeforeTypesFacet(N.DemoItemDetails.Type))
                .Renderer(r => r.Table())
                .S();
        }

        public HTMLElement Render() => _container.Render();
    }
}
