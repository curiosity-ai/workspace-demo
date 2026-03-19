using Mosaik;
using Mosaik.Components;
using Tesserae;
using static H5.Core.dom;

namespace CuriosityWorkspaceInitializer.FrontEnd
{
    internal static class CuriosityWorkspaceInitializerApp
    {
        private static void Main()
        {
            Admin.LazyLoad();
            App.Name = "Curiosity Init Starter";

            Router.Register("#/demo-items", state => App.ShowDefault(new DemoItemsView(state)));
            Router.Register("#/demo-item-detailses", state => App.ShowDefault(new DemoItemDetailsesView(state)));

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
                        var demoItem = new SidebarButton("demo-item", UIcons.Document, "Demo Items")
                            .OnClick(() => Router.Navigate("#/demo-items"));
                        tracker.Add(() => demoItem.IsSelected = window.location.hash.Contains("#/demo-items"));
                        sidebar.AddContent(demoItem);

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
