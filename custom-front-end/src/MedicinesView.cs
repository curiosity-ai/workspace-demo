using Mosaik;
using Tesserae;
using static Mosaik.UI;
using static H5.Core.dom;

namespace McpDemo.FrontEnd
{
    internal class MedicinesView : IComponent
    {
        private readonly IComponent _container;

        public MedicinesView(Parameters state)
        {
            _container = HubStack(HubTitle("Medicines", "#/medicines"), DefaultRoutes.Home)
                .Section(CreateView().S(), grow: true);
        }

        private static IComponent CreateView()
        {
            return SearchArea()
                .WithFacets()
                .OnSearch(s => s.SetBeforeTypesFacet(N.Medicine.Type))
                .Renderer(r => r.Table())
                .S();
        }

        public HTMLElement Render() => _container.Render();
    }
}
