using Mosaik;
using Tesserae;
using static Mosaik.UI;
using static H5.Core.dom;

namespace McpDemo.FrontEnd
{
    internal class SideEffectsView : IComponent
    {
        private readonly IComponent _container;

        public SideEffectsView(Parameters state)
        {
            _container = HubStack(HubTitle("Side Effects", "#/side-effects"), DefaultRoutes.Home)
                .Section(CreateView().S(), grow: true);
        }

        private static IComponent CreateView()
        {
            return SearchArea()
                .WithFacets()
                .OnSearch(s => s.SetBeforeTypesFacet(N.SideEffect.Type))
                .Renderer(r => r.Table())
                .S();
        }

        public HTMLElement Render() => _container.Render();
    }
}
