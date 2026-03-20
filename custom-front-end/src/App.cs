using Mosaik;
using Mosaik.Components;
using Tesserae;
using static H5.Core.dom;

namespace McpDemo.FrontEnd
{
    internal static class McpDemoApp
    {
        private static void Main()
        {
            Admin.LazyLoad();
            App.Name = "Medicine Explorer";

            Router.Register("#/medicines", state => App.ShowDefault(new MedicinesView(state)));
            Router.Register("#/side-effects", state => App.ShowDefault(new SideEffectsView(state)));
            Router.Register("#/indications", state => App.ShowDefault(new IndicationsView(state)));

            App.Initialize(Configure, OnLoad);
        }

        private static void Configure(App.DefaultSettings settings)
        {
            settings.HomeView = state => new HomeView(state);

            App.Sidebar.OnSidebarRebuild_BeforeFooter += (sidebar, mode, tracker) =>
            {
                switch (mode)
                {
                    case App.Sidebar.Mode.Default:
                    {
                        var medicine = new SidebarButton("medicine", UIcons.Document, "Medicines")
                            .OnClick(() => Router.Navigate("#/medicines"));
                        tracker.Add(() => medicine.IsSelected = window.location.hash.Contains("#/medicines"));
                        sidebar.AddContent(medicine);

                        var sideEffect = new SidebarButton("side-effect", UIcons.TriangleWarning, "Side Effects")
                            .OnClick(() => Router.Navigate("#/side-effects"));
                        tracker.Add(() => sideEffect.IsSelected = window.location.hash.Contains("#/side-effects"));
                        sidebar.AddContent(sideEffect);

                        var indication = new SidebarButton("indication", UIcons.Layers, "Indications")
                            .OnClick(() => Router.Navigate("#/indications"));
                        tracker.Add(() => indication.IsSelected = window.location.hash.Contains("#/indications"));
                        sidebar.AddContent(indication);

                        break;
                    }
                    case App.Sidebar.Mode.UserPreferences:
                    {
                        break;
                    }
                    case App.Sidebar.Mode.AdminSettings:
                    {
                        break;
                    }
                }
            };
        }

        private static void OnLoad() { }
    }
}
