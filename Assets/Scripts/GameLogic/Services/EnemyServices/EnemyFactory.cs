using Cysharp.Threading.Tasks;
using GameLogic.Interfaces;
using Models;
using Models.Interfaces;
using UI.Interfaces;
using UnityEngine;
using UnityEngine.AI;

namespace GameLogic.Services
{
    public class EnemyFactory : IEnemyFactory
    {
        private readonly IResourceLoadService _resourceLoadService;
        private readonly IUIContainerObjectsParents _uiContainerObjectsParents;
        public EnemyFactory(IResourceLoadService resourceLoadService, IUIContainerObjectsParents uiContainerObjectsParents)
        {
            _resourceLoadService = resourceLoadService;
            _uiContainerObjectsParents = uiContainerObjectsParents;
        }

        public async UniTask<IEnemy> CreateEnemy(Vector3 newPos, string enemyKey)
        {
            var parent = _uiContainerObjectsParents.EnemiesParent;
            var position = parent.TransformPoint(newPos);
            if (!NavMesh.SamplePosition(position, out var hit, 2f, NavMesh.AllAreas))
            {
                Debug.LogError($"No NavMesh near {position} for {enemyKey}");
                return null;
            }

            // NavMeshAgent binds during instantiation, before the model is constructed.
            var pose = new Pose(hit.position, parent.rotation * Quaternion.LookRotation(Vector3.back));
            var enemy = await _resourceLoadService.InstantiateAssetAsync(enemyKey, parent, pose);
            return enemy == null ? null : new Enemy(enemy);
        }
    }
}
