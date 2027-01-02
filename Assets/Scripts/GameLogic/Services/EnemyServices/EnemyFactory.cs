using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameLogic.Interfaces;
using Models;
using Models.Interfaces;
using UnityEngine;
using UnityEngine.AI;

namespace GameLogic.Services
{
    public class EnemyFactory : IEnemyFactory
    {
        private readonly CharacterPrefabFactory _characters;
        private readonly Transform _parent;

        public EnemyFactory(CharacterPrefabFactory characters, Transform parent)
        {
            _characters = characters;
            _parent = parent;
        }

        public async UniTask<IEnemy> CreateEnemy(Vector3 newPos, string enemyKey, CancellationToken cancellationToken)
        {
            var clone = await _characters.InstantiateAsync(enemyKey, _parent, cancellationToken, GetWorldPose);
            try
            {
                return new Enemy(clone);
            }
            catch
            {
                UnityEngine.Object.Destroy(clone);
                throw;
            }

            Pose GetWorldPose(NavMeshAgent agent)
            {
                if (!agent.TryGetComponent<Rigidbody>(out _))
                    throw new InvalidOperationException($"{enemyKey} requires a Rigidbody.");

                // The segment may have moved while loading. Find the pose on the current NavMesh.
                var position = _parent.TransformPoint(newPos);
                var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
                if (!NavMesh.SamplePosition(position, out var hit, 2f, filter))
                    throw new InvalidOperationException($"No NavMesh near {position} for {enemyKey}.");

                return new Pose(hit.position, _parent.rotation * Quaternion.LookRotation(Vector3.back));
            }
        }
    }
}
