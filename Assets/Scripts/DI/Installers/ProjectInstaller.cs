using Core.Events;
using Core.Initialization.Interfaces;
using Core.ResourceLoader;
using UI.Interfaces;
using UI.Services;
using Zenject;

namespace DI.Installers
{
    public class ProjectInstaller : MonoInstaller
    {
        public override void InstallBindings()
        {
            Container.Bind<IInitializableAsync>().To<AddressablesManager>().AsSingle();
            Container.Bind<BootInitialization>().AsSingle();
            ResourceLoaderInstaller.Install(Container);
            EventBusInstaller.Install(Container);
            Container.Bind<ISceneLoadService>().To<SceneLoadService>().AsSingle();
        }
    }
}
