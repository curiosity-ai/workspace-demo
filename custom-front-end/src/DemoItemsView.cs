using Mosaik;
using Tesserae;
using static Mosaik.UI;
using static H5.Core.dom;

namespace CuriosityWorkspaceInitializer.FrontEnd
{
    internal class DemoItemsView : IComponent
    {
        private readonly IComponent _container;

        public DemoItemsView(Parameters state)
        {
            _container = HubStack(HubTitle("Demo Items", "#/demo-items"), DefaultRoutes.Home)
                .Section(CreateView().S(), grow: true);
        }

        private static IComponent CreateView()
        {
            return SearchArea()
                .WithFacets()
                .OnSearch(s => s.SetBeforeTypesFacet(N.DemoItem.Type))
                .Renderer(r => r.Table())
                .S();
        }

        public HTMLElement Render() => _container.Render();
    }
}
