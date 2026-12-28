using ServerBrowser.Core;
using ServerBrowser.UI;
using ServerBrowser.UI.Components;
using ServerBrowser.UI.Lobby;
using ServerBrowser.UI.Utils;
using ServerBrowser.UI.Views;
using ServerBrowser.UI.Toolkit;
using Zenject;

namespace ServerBrowser.Installers
{
    // ReSharper disable once ClassNeverInstantiated.Global
    public class BssbMenuInstaller : Installer
    {
        public override void InstallBindings()
        {
            // BSSB Core
            Container.BindInterfacesAndSelfTo<BssbBrowser>().AsSingle();
            Container.BindInterfacesAndSelfTo<BssbMenuDataCollector>().AsSingle();
            
            // Leave BeatTogether's registry and other integrations intact.
            var selector = IPA.Loader.PluginManager.GetPluginFromId("BeatTogether")?.Assembly
                .GetType("BeatTogether.UI.ServerSelectionController");
            if (selector != null && Container.HasBinding(selector))
            {
                Container.UnbindInterfacesTo(selector);
                Container.Unbind(selector);
            }
            Container.Bind<MaterialAccessor>().AsSingle();
            Container.Bind<LayoutBuilder>().AsTransient();
            Container.Bind<MasterServerSelectViewController>().FromNewComponentAsViewController().AsSingle();
            Container.BindInterfacesAndSelfTo<MasterServerSelector>().AsSingle();
            // UI Core
            Container.BindInterfacesAndSelfTo<ModeSelectionIntegrator>().AsSingle();
            Container.BindInterfacesAndSelfTo<CreateServerExtender>().AsSingle();
            Container.BindInterfacesAndSelfTo<CoverArtLoader>().FromNewComponentOnNewGameObject().AsSingle();

            // UI Views
            Container.Bind<ServerBrowserMainViewController>().FromNewComponentAsViewController().AsSingle();
            Container.Bind<ServerBrowserDetailViewController>().FromNewComponentAsViewController().AsSingle();
            Container.Bind<ServerBrowserFlowCoordinator>().FromNewComponentOnNewGameObject().AsSingle();
            
            // Helpers
            Container.BindInterfacesAndSelfTo<BssbFloatingAlertMenuInit>().AsSingle();
            
            // LobbyConfigPanel
            Container.BindInterfacesAndSelfTo<LobbyConfigPanel>().AsSingle();
            
            // UI Extras
            if (Plugin.Config.EnableJoiningLobbyExtender)
            {
                Container.BindInterfacesAndSelfTo<JoiningLobbyExtender>().AsSingle();
            }
        }
    }
}