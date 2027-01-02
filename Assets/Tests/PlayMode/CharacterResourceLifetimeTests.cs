using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Combat;
using Core.ResourceLoader;
using Core.ResourceLoader.Interfaces;
using Cysharp.Threading.Tasks;
using GameInfoModels;
using GameInfoModels.Interfaces;
using GameLogic.Interfaces;
using GameLogic.Services;
using Models.Interfaces;
using NUnit.Framework;
using UniRx;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.ResourceManagement;
using UnityEngine.ResourceManagement.ResourceLocations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace IdleCampaign.Tests.PlayMode
{
    public class CharacterResourceLifetimeTests
    {
        private static readonly Vector3 RoadOrigin = new(1000, 0, 1000);

        private Scene _road;
        private Transform _parent;
        private NavMeshData _navMesh;
        private NavMeshDataInstance _navMeshInstance;
        private GameObject _prefabRoot;
        private GameObject _prefab;
        private string _key;
        private CombatCatalogSnapshot _combat;
        private ControlledProvider _provider;
        private ResourceLocationMap _locator;
        private ResourcesLoadService _resources;
        private EnemyFactory _factory;
        private EnemyManager _manager;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            var initialization = Addressables.InitializeAsync(autoReleaseHandle: false);
            try
            {
                yield return initialization;
                Assert.That(initialization.Result, Is.Not.Null);
            }
            finally
            {
                Addressables.Release(initialization);
            }

            _key = Guid.NewGuid().ToString("N");
            _combat = new CombatCatalogSnapshot(CreateCombatant("player", "ConfiguredPlayer"),
                CreateCombatant("enemy", _key), 100);
            _provider = new ControlledProvider(_key);
            _locator = new ResourceLocationMap(_key);
            _locator.Add(_key, new ResourceLocationBase(_key, _key, _provider.ProviderId, typeof(GameObject)));
            Addressables.ResourceManager.ResourceProviders.Add(_provider);
            Addressables.AddResourceLocator(_locator);
            _resources = new ResourcesLoadService();

            var sources = new List<NavMeshBuildSource>
            {
                new()
                {
                    shape = NavMeshBuildSourceShape.Box,
                    transform = Matrix4x4.Translate(RoadOrigin + Vector3.down),
                    size = new Vector3(24, 2, 24)
                }
            };
            _navMesh = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByIndex(0), sources,
                new Bounds(RoadOrigin, new Vector3(28, 8, 28)), Vector3.zero, Quaternion.identity);
            Assert.That(_navMesh, Is.Not.Null);
            _navMeshInstance = NavMesh.AddNavMeshData(_navMesh);
            Assert.That(_navMeshInstance.valid, Is.True);
            Assert.That(NavMesh.SamplePosition(RoadOrigin, out var hit, 1f, NavMesh.AllAreas), Is.True);

            _prefabRoot = new GameObject("Character fixture source");
            _prefabRoot.transform.position = hit.position;
            _prefab = new GameObject("Character fixture");
            _prefab.transform.SetParent(_prefabRoot.transform, worldPositionStays: false);
            _prefab.transform.SetLocalPositionAndRotation(new Vector3(1, 0, 1), Quaternion.Euler(0, 17, 0));
            _prefab.AddComponent<Rigidbody>().isKinematic = true;
            _prefab.AddComponent<NavMeshAgent>();

            _road = SceneManager.CreateScene(_key);
            _parent = new GameObject("Enemy parent").transform;
            _parent.SetPositionAndRotation(hit.position, Quaternion.Euler(0, 37, 0));
            SceneManager.MoveGameObjectToScene(_parent.gameObject, _road);
            _factory = new EnemyFactory(new CharacterPrefabFactory(_resources), _parent);
        }

        [UnityTest]
        public IEnumerator TwoClonesRetainThePrefabUntilTheLastCloneIsDestroyed()
        {
            var first = _factory.CreateEnemy(new Vector3(3, 0, 3), _combat.Enemy, CancellationToken.None);
            var second = _factory.CreateEnemy(new Vector3(-3, 0, 3), _combat.Enemy, CancellationToken.None);
            yield return WaitFor(() => _provider.Loads == 1, "the shared provider load");
            Assert.That(first.Status, Is.EqualTo(UniTaskStatus.Pending));
            Assert.That(second.Status, Is.EqualTo(UniTaskStatus.Pending));

            _provider.Complete(_prefab);
            yield return WaitFor(() => IsComplete(first) && IsComplete(second), "both copies");
            var firstEnemy = first.GetAwaiter().GetResult();
            var secondEnemy = second.GetAwaiter().GetResult();
            var firstClone = firstEnemy.EnemyObject;
            var finalClone = secondEnemy.EnemyObject;
            Assert.That(firstClone, Is.Not.SameAs(finalClone));
            Assert.That(_provider.Loads, Is.EqualTo(1));
            Assert.That(_parent.childCount, Is.EqualTo(2));
            AssertPose(firstEnemy, new Vector3(3, 0, 3));
            AssertPose(secondEnemy, new Vector3(-3, 0, 3));

            var squads = new EnemySquadsProvider();
            Assert.That(squads.TryAddSquad(firstEnemy), Is.True);
            Assert.That(squads.TryAddSquad(secondEnemy), Is.True);

            KillEnemy(firstEnemy, squads);
            yield return WaitFor(() => firstClone == null, "the first dead clone to be destroyed");
            Assert.That(finalClone != null, Is.True);
            Assert.That(_provider.Releases, Is.Zero);

            bool releasedWhileCloneAlive = false;
            _provider.OnRelease = () => releasedWhileCloneAlive = finalClone != null;
            KillEnemy(secondEnemy, squads);
            Assert.That(_provider.Releases, Is.Zero);

            yield return WaitFor(() => _provider.Releases == 1, "the release after the final clone");
            Assert.That(finalClone == null, Is.True);
            Assert.That(releasedWhileCloneAlive, Is.False);
            Assert.That(_provider.ReleasedAsset, Is.SameAs(_prefab));
            Assert.That(_parent.childCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator RejectedEnemyRegistrationDestroysCloneBeforeReleasingPrefab()
        {
            using var road = new SegmentPositions();
            var squads = new RejectingSquads();
            var spawner = new ControlledSpawner(_factory, _combat);
            _manager = new EnemyManager(road, spawner, squads);
            road.EdgeSegmentPos.Value = 3;
            Assert.That(spawner.Requests, Is.Zero);

            _manager.StartSpawning(_combat);
            _manager.StartSpawning(_combat);
            yield return WaitFor(() => _provider.Loads == 1, "the enemy prefab request");
            Assert.That(spawner.Requests, Is.EqualTo(1));

            bool releasedWhileCloneAlive = false;
            _provider.OnRelease = () => releasedWhileCloneAlive = squads.RejectedClone != null;
            _provider.Complete(_prefab);
            yield return WaitFor(() => _provider.Releases == 1, "release after refused registration");

            Assert.That(squads.Attempts, Is.EqualTo(1));
            Assert.That(squads.WasLiveWhenRejected, Is.True);
            Assert.That(squads.RejectedClone == null, Is.True);
            Assert.That(releasedWhileCloneAlive, Is.False);
            Assert.That(squads.EnemySquads, Is.Empty);
            Assert.That(_parent.childCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator RejectedPlayerRegistrationFaultsInitializationAndReleasesPrefab()
        {
            using var resources = new PlayerKeyResources(_combat.Player.PrefabKey, _key);
            var squad = new RejectingPlayers();
            var loader = new SceneLoader(new CharacterPrefabFactory(resources), _parent, squad);
            var chapters = new ChapterCatalogSnapshot(new[] { new ChapterDefinition("first", "forest", 0) });
            var run = new RunSpec(Guid.NewGuid(), chapters, _combat);
            var initialization = loader.LoadPlayerAsync(run, CancellationToken.None);
            yield return WaitFor(() => _provider.Loads == 1, "the player prefab request");

            bool releasedWhileCloneAlive = false;
            _provider.OnRelease = () => releasedWhileCloneAlive = squad.RejectedClone != null;
            _provider.Complete(_prefab);
            yield return WaitFor(() => initialization.Status != UniTaskStatus.Pending, "the refused player initialization");

            Assert.That(() => initialization.GetAwaiter().GetResult(),
                Throws.TypeOf<InvalidOperationException>().With.Message.Contains(_combat.Player.PrefabKey));
            Assert.That(squad.WasLiveWhenRejected, Is.True);
            Assert.That(Vector3.Distance(squad.LocalPosition, _prefab.transform.localPosition), Is.LessThan(0.1f));
            Assert.That(Quaternion.Angle(squad.LocalRotation, _prefab.transform.localRotation), Is.LessThan(0.1f));

            yield return WaitFor(() => _provider.Releases == 1, "release after refused player registration");
            Assert.That(squad.RejectedClone == null, Is.True);
            Assert.That(releasedWhileCloneAlive, Is.False);
            Assert.That(squad.Units, Is.Empty);
            Assert.That(_parent.childCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator UnknownCharacterKeyLeavesNoCloneOrProviderLoad()
        {
            var previousHandler = ResourceManager.ExceptionHandler;
            ResourceManager.ExceptionHandler = (_, _) => { };
            try
            {
                var unknown = CreateCombatant("unknown", Guid.NewGuid().ToString("N"));
                var request = _factory.CreateEnemy(new Vector3(0, 0, 3), unknown, CancellationToken.None);
                yield return WaitFor(() => IsComplete(request), "failure for the unknown key");
                Assert.That(() => request.GetAwaiter().GetResult(), Throws.TypeOf<InvalidKeyException>());
            }
            finally
            {
                ResourceManager.ExceptionHandler = previousHandler;
            }

            Assert.That(_parent.childCount, Is.Zero);
            Assert.That(_provider.Loads, Is.Zero);
            Assert.That(_provider.Releases, Is.Zero);
        }

        [UnityTest]
        public IEnumerator SceneDisposalCancelsEnemyWaitBeforeLateLoadCompletes()
        {
            using var road = new SegmentPositions();
            var squads = new EnemySquadsProvider();
            var spawner = new ControlledSpawner(_factory, _combat);
            _manager = new EnemyManager(road, spawner, squads);
            _manager.StartSpawning(_combat);
            road.EdgeSegmentPos.Value = 3;
            yield return WaitFor(() => _provider.Loads == 1, "the pending enemy load");

            _manager.Dispose();
            _manager.Dispose();
            yield return WaitFor(() => spawner.WaitCancelled, "cancellation while the provider is still pending");
            Assert.That(_provider.IsPending, Is.True);
            Assert.That(_provider.Releases, Is.Zero);
            Assert.That(squads.EnemySquads, Is.Empty);
            Assert.That(_parent.childCount, Is.Zero);

            _manager.StartSpawning(_combat);
            road.EdgeSegmentPos.Value = 4;
            Assert.That(spawner.Requests, Is.EqualTo(1));
            _provider.Complete(_prefab);
            yield return WaitFor(() => _provider.Releases == 1, "release after the late provider completion");

            Assert.That(_provider.ReleasedAsset, Is.SameAs(_prefab));
            Assert.That(squads.EnemySquads, Is.Empty);
            Assert.That(_parent.childCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator UnloadingSceneDestroysItsLiveCloneAndReleasesPrefab()
        {
            using var road = new SegmentPositions();
            var squads = new EnemySquadsProvider();
            _manager = new EnemyManager(road, new ControlledSpawner(_factory, _combat), squads);
            _manager.StartSpawning(_combat);
            road.EdgeSegmentPos.Value = 3;
            yield return WaitFor(() => _provider.Loads == 1, "the live enemy prefab request");

            _provider.Complete(_prefab);
            yield return WaitFor(() => squads.EnemySquads.Count == 1, "the live enemy to register");
            var enemy = squads.EnemySquads[0].Enemies[0];
            var clone = enemy.EnemyObject;
            Assert.That(clone.scene, Is.EqualTo(_road));
            Assert.That(enemy.IsDead, Is.False);
            Assert.That(_provider.Releases, Is.Zero);

            bool releasedWhileCloneAlive = false;
            _provider.OnRelease = () => releasedWhileCloneAlive = clone != null;
            yield return SceneManager.UnloadSceneAsync(_road);

            yield return WaitFor(() => _provider.Releases == 1, "release after the live clone is unloaded");
            Assert.That(clone == null, Is.True);
            Assert.That(releasedWhileCloneAlive, Is.False);
            Assert.That(_provider.ReleasedAsset, Is.SameAs(_prefab));
        }

        [UnityTest]
        public IEnumerator PrefabWithoutAgentIsRejectedAndReleased()
        {
            Object.Destroy(_prefab.GetComponent<NavMeshAgent>());
            yield return null;
            var request = _factory.CreateEnemy(new Vector3(0, 0, 3), _combat.Enemy, CancellationToken.None);
            yield return WaitFor(() => _provider.Loads == 1, "the prefab with a missing component");

            _provider.Complete(_prefab);
            yield return WaitFor(() => IsComplete(request), "the invalid prefab to be rejected");
            Assert.That(() => request.GetAwaiter().GetResult(),
                Throws.TypeOf<InvalidOperationException>().With.Message.Contains("NavMeshAgent"));

            yield return WaitFor(() => _provider.Releases == 1, "the unused prefab to be released");
            Assert.That(_parent.childCount, Is.Zero);
            Assert.That(_provider.ReleasedAsset, Is.SameAs(_prefab));
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            _manager?.Dispose();
            if (_road.IsValid() && _road.isLoaded)
                yield return SceneManager.UnloadSceneAsync(_road);

            _resources?.Dispose();
            if (_provider?.IsPending == true)
                _provider.Complete(_prefab);
            if (_locator != null)
                Addressables.RemoveResourceLocator(_locator);
            if (_provider != null)
                Addressables.ResourceManager.ResourceProviders.Remove(_provider);
            if (_prefabRoot != null)
                Object.Destroy(_prefabRoot);
            yield return null;
            if (_navMeshInstance.valid)
                _navMeshInstance.Remove();
            if (_navMesh != null)
                Object.Destroy(_navMesh);
        }

        private void AssertPose(IEnemy enemy, Vector3 localPosition)
        {
            Assert.That(enemy.Agent.isOnNavMesh, Is.True);
            Assert.That(enemy.EnemyObject.transform.parent, Is.EqualTo(_parent));
            Assert.That(Vector3.Distance(enemy.EnemyPosition, _parent.TransformPoint(localPosition)), Is.LessThan(0.1f));
            var expectedRotation = _parent.rotation * Quaternion.LookRotation(Vector3.back);
            Assert.That(Quaternion.Angle(enemy.EnemyObject.transform.rotation, expectedRotation), Is.LessThan(0.1f));
        }

        private static CombatantDefinition CreateCombatant(string id, string prefabKey)
        {
            return new CombatantDefinition(id, prefabKey, new FighterStats(100f, 15f, 2f), 40f, 20f, 3f);
        }

        private static void KillEnemy(IEnemy enemy, EnemySquadsProvider squads)
        {
            var attacker = new Fighter(new FighterStats(100f, enemy.MaxHealth, 2f));
            Assert.That(attacker.TryAttack(enemy.Fighter, out _), Is.True);
            squads.RemoveDeadEnemies();
        }

        private static bool IsComplete(UniTask<IEnemy> task) => task.Status != UniTaskStatus.Pending;

        private static IEnumerator WaitFor(Func<bool> predicate, string expected)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 10;
            while (!predicate())
            {
                if (Time.realtimeSinceStartupAsDouble >= deadline)
                    Assert.Fail($"Timed out waiting for {expected}.");
                yield return null;
            }
        }

        private sealed class ControlledProvider : ResourceProviderBase
        {
            private ProvideHandle _pending;
            public int Loads { get; private set; }
            public int Releases { get; private set; }
            public bool IsPending { get; private set; }
            public object ReleasedAsset { get; private set; }
            public Action OnRelease { get; set; }

            public ControlledProvider(string id) => m_ProviderId = id;

            public override void Provide(ProvideHandle handle)
            {
                Loads++;
                IsPending = true;
                _pending = handle;
            }

            public void Complete(GameObject prefab)
            {
                Assert.That(IsPending, Is.True);
                IsPending = false;
                _pending.Complete(prefab, true, null);
            }

            public override void Release(IResourceLocation location, object asset)
            {
                Releases++;
                ReleasedAsset = asset;
                OnRelease?.Invoke();
            }
        }

        private sealed class ControlledSpawner : IEnemySpawner
        {
            private readonly IEnemyFactory _factory;
            private readonly CombatCatalogSnapshot _expectedCatalog;

            public int Requests { get; private set; }
            public bool WaitCancelled { get; private set; }

            public ControlledSpawner(IEnemyFactory factory, CombatCatalogSnapshot expectedCatalog)
            {
                _factory = factory;
                _expectedCatalog = expectedCatalog;
            }

            public async UniTask<IEnemy> Spawn(Vector3 position, CombatCatalogSnapshot combat,
                CancellationToken cancellationToken)
            {
                Requests++;
                Assert.That(combat, Is.SameAs(_expectedCatalog));
                try
                {
                    return await _factory.CreateEnemy(position, combat.Enemy, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    WaitCancelled = true;
                    throw;
                }
            }
        }

        private sealed class SegmentPositions : ISegmentContainer, IDisposable
        {
            public ReactiveProperty<IRoadController> ActiveRoadRx { get; } = new();
            public ReactiveProperty<float> EdgeSegmentPos { get; } = new();

            public void Dispose()
            {
                ActiveRoadRx.Dispose();
                EdgeSegmentPos.Dispose();
            }
        }

        private sealed class PlayerKeyResources : ResourcesLoadService, IResourceLoadService
        {
            private readonly string _expectedKey;
            private readonly string _fixtureKey;

            public PlayerKeyResources(string expectedKey, string fixtureKey)
            {
                _expectedKey = expectedKey;
                _fixtureKey = fixtureKey;
            }

            UniTask<T> IResourceLoadService.LoadAsync<T>(string key, ILifetime lifetime)
            {
                Assert.That(key, Is.EqualTo(_expectedKey));
                return base.LoadAsync<T>(_fixtureKey, lifetime);
            }
        }

        private sealed class RejectingPlayers : ISquadUnitsProvider
        {
            public IReadOnlyList<IUnit> Units { get; } = Array.Empty<IUnit>();
            public IUnit NearestUnitToEnemyZAxis => null;
            public GameObject RejectedClone { get; private set; }
            public bool WasLiveWhenRejected { get; private set; }
            public Vector3 LocalPosition { get; private set; }
            public Quaternion LocalRotation { get; private set; }

            public bool TryAddUnit(IUnit unit)
            {
                RejectedClone = unit.UnitObject;
                WasLiveWhenRejected = RejectedClone != null && unit.Agent.isOnNavMesh;
                LocalPosition = RejectedClone.transform.localPosition;
                LocalRotation = RejectedClone.transform.localRotation;
                return false;
            }

            public void RemoveDeadUnits() => throw new NotSupportedException();

            public void ResetUnitsPosition() => throw new NotSupportedException();
        }

        private sealed class RejectingSquads : IEnemySquadsProvider
        {
            public IReadOnlyList<IEnemyProvider> EnemySquads { get; } = Array.Empty<IEnemyProvider>();
            public int Attempts { get; private set; }
            public GameObject RejectedClone { get; private set; }
            public bool WasLiveWhenRejected { get; private set; }

            public bool TryAddSquad(IEnemy enemy)
            {
                Attempts++;
                RejectedClone = enemy.EnemyObject;
                WasLiveWhenRejected = RejectedClone != null && enemy.Agent.isOnNavMesh;
                return false;
            }

            public void RemoveDeadEnemies() { }
        }
    }
}
