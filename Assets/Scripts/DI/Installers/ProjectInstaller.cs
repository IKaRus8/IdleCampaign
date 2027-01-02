using Core.Events;
using Core.Initialization.Interfaces;
using Core.ResourceLoader;
using GameLogic.Configuration;
using GameLogic.Interfaces;
using UI.Interfaces;
using UI.Services;
using UnityEngine;
using Zenject;

namespace DI.Installers
{
    public class ProjectInstaller : MonoInstaller
    {
        [SerializeField] private ChapterCatalogAsset _chapterCatalog;
        [SerializeField] private CombatCatalogAsset _combatCatalog;

        public override void InstallBindings()
        {
            Container.Bind<IInitializableAsync>().To<AddressablesManager>().AsSingle();
            Container.Bind<BootInitialization>().AsSingle();
            ResourceLoaderInstaller.Install(Container);
            EventBusInstaller.Install(Container);
            Container.Bind<IChapterCatalogSource>().To<ChapterCatalogSource>().AsSingle().WithArguments(_chapterCatalog);
            Container.Bind<ICombatCatalogSource>().To<CombatCatalogSource>().AsSingle().WithArguments(_combatCatalog);
            Container.Bind<ISceneTransport>().To<AddressableSceneTransport>().AsSingle();
            Container.Bind<ISceneLoadService>().To<SceneLoadService>().AsSingle();
        }
    }
}
