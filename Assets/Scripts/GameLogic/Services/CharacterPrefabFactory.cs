using System;
using System.Threading;
using Core.ResourceLoader;
using Core.ResourceLoader.Interfaces;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace GameLogic.Services
{
    public sealed class CharacterPrefabFactory
    {
        private readonly IResourceLoadService _resources;

        public CharacterPrefabFactory(IResourceLoadService resources)
        {
            _resources = resources;
        }

        public async UniTask<GameObject> InstantiateAsync(string key, Transform parent,
            CancellationToken cancellationToken, Func<NavMeshAgent, Pose> getWorldPose = null)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (parent == null)
                throw new OperationCanceledException($"The spawn parent for {key} has been destroyed.");

            using var request = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken, parent.GetCancellationTokenOnDestroy());
            var token = request.Token;
            token.ThrowIfCancellationRequested();

            var lifetime = new Lifetime();
            GameObject clone = null;
            try
            {
                GameObject prefab;
                using (token.Register(lifetime.Dispose))
                {
                    prefab = await _resources.LoadAsync<GameObject>(key, lifetime);
                }

                token.ThrowIfCancellationRequested();
                if (parent == null || !parent.gameObject.scene.isLoaded)
                    throw new OperationCanceledException($"The spawn scene for {key} has been unloaded.");
                if (!parent.gameObject.activeInHierarchy)
                    throw new InvalidOperationException($"The spawn parent for {key} is inactive.");
                if (prefab == null || !prefab.activeSelf || !prefab.TryGetComponent<NavMeshAgent>(out var agent)
                    || !agent.enabled)
                {
                    throw new InvalidOperationException($"{key} requires an active prefab with an enabled NavMeshAgent.");
                }

                if (getWorldPose == null)
                {
                    clone = Object.Instantiate<GameObject>(prefab, parent, false);
                }
                else
                {
                    var pose = getWorldPose(agent);
                    clone = Object.Instantiate<GameObject>(prefab, pose.position, pose.rotation, parent);
                }

                // Destroy is deferred. The clone keeps the prefab loaded through OnDestroy.
                clone.AddComponent<CharacterPrefabLifetime>().Hold(lifetime);
                lifetime = null;

                token.ThrowIfCancellationRequested();
                if (!clone.GetComponent<NavMeshAgent>().isOnNavMesh)
                    throw new InvalidOperationException($"{key} did not bind to the NavMesh at its spawn position.");

                return clone;
            }
            catch
            {
                if (clone != null)
                    Object.Destroy(clone);
                throw;
            }
            finally
            {
                lifetime?.Dispose();
            }
        }
    }
}
