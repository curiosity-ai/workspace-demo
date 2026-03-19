using H5.Core;
using Mosaik;
using Mosaik.Components;
using Mosaik.Schema;
using Tesserae;
using static H5.Core.dom;
using static Mosaik.UI;
using static Tesserae.UI;

namespace CuriosityWorkspaceInitializer.FrontEnd
{
    public class HomeView : IComponent
    {
        private readonly IComponent _container;

        public HomeView(Parameters state)
        {
            _container = HubStack(HubTitle("Search", DefaultRoutes.Home), DefaultRoutes.Home)
                .Section(CreateSearchArea().S(), grow: true);
        }

        private static IComponent CreateSearchArea()
        {
            var searchArea = SearchArea();
            searchArea.WithFacets();
            return searchArea.S();
        }

        public HTMLElement Render() => _container.Render();
    }
}
