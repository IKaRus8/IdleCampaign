using Core.ScreenManager;
using UI.UIController;
using Zenject;

namespace DI.Installers
{
    public sealed class SceneScreensInstaller : MonoInstaller
    {
        public override void InstallBindings()
        {
            ScreenManagerInstaller.Install(Container);
            Container.Bind<MainMenuPresenter>().AsSingle();
        }
    }
}
