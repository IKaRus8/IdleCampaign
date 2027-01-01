using GameInfoModels;
using GameInfoModels.Interfaces;
using GameLogic.Controllers;
using GameLogic.Interfaces;
using GameLogic.Services;
using GameLogic.State;
using GameLogic.StateEnemy;
using UI.Services;
using UnityEngine;
using Zenject;

namespace DI.Installers
{
    public class RoadSceneMainInstaller : MonoInstaller<RoadSceneMainInstaller>
    {
        [SerializeField]
        private UIContainer uiContainer;
        [SerializeField]
        private SegmentContainer segmentContainer;
        [SerializeField]
        private EnemyOptions enemyOptions;
        [SerializeField]
        private UnitOptions unitOptions;

        public override void InstallBindings()
        {
            Container.Bind<ISegmentContainer>().FromInstance(segmentContainer).AsSingle();
            Container.Bind<IEnemyOptions>().FromInstance(enemyOptions).AsSingle();
            Container.Bind<IUnitOptions>().FromInstance(unitOptions).AsSingle();

            Container.Bind<ISquadUnitsProvider>().To<SquadUnitsProvider>().AsSingle();
            Container.Bind<IEnemySquadsProvider>().To<EnemySquadsProvider>().AsSingle();

            Container.Bind<CharacterPrefabFactory>().AsSingle();
            Container.BindInterfacesTo<SceneLoader>().AsSingle().WithArguments(uiContainer.PlayerParent);
            Container.BindInterfacesAndSelfTo<RoadLoadingState>().AsSingle();
            Container.BindDisposableExecutionOrder<RoadLoadingState>(1);
            Container.Bind<IEnemyFactory>().To<EnemyFactory>().AsSingle().WithArguments(uiContainer.EnemiesParent);
            Container.Bind<IEnemySpawner>().To<EnemySpawner>().AsSingle();
            Container.BindInterfacesTo<EnemyManager>().AsSingle().NonLazy();
            Container.Bind<RandomGeneration>().AsSingle();

            Container.Bind<ISquadEnemyStateManager>().To<SquadEnemyStateManager>().AsSingle();
            Container.Bind<ISquadUnitsStateManager>().To<SquadUnitsStateManager>().AsSingle();
        }
    }
}
