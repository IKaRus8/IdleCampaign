using Core.Initialization.Interfaces;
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
            Container.Bind<IResourceLoadService>().To<ResourceLoadService>().AsSingle();
            Container.Bind<ISceneLoadService>().To<SceneLoadService>().AsSingle();
        }
    }
}
