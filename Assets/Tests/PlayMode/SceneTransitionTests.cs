using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Combat;
using Core.ResourceLoader;
using Core.ResourceLoader.Interfaces;
using Cysharp.Threading.Tasks;
using GameInfoModels.Interfaces;
using GameLogic.Interfaces;
using GameLogic.Services;
using NUnit.Framework;
using UI.Interfaces;
using UI.Services;
using UniRx;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Zenject;
using Object = UnityEngine.Object;

namespace IdleCampaign.Tests.PlayMode
{
    public class SceneTransitionTests
    {
        private const string Boot = "Boot";
        private const string Menu = "StartMenuScene";
        private const string Road = "RoadScene";
        private const string Player = "DogPBR";
        private const string Enemy = "DogPolyart";
        private const string PlayButton = "PlayButton";
        private const string RetryButton = "RetryButton";
        private const string BackButton = "BackToMenuButton";
        private const string CancelButton = "CancelButton";
        private const string MenuFailure = "Could not load the main menu.";
        private const string RoadFailure = "Could not load the road.";
        private const string FighterFailure = "Could not prepare your fighter.";

        private sealed class ControlledSceneTransport : ISceneTransport
        {
            private readonly AddressableSceneTransport _production = new();

            public readonly List<string> Requests = new();
            public UniTaskCompletionSource BeforeRoad;
            public UniTaskCompletionSource AfterRoad;
            public string MissingScene;
            public Scene LoadedRoad;

            public async UniTask<Scene> LoadSingleAsync(string sceneKey)
            {
                Requests.Add(sceneKey);
                if (sceneKey == Road && BeforeRoad != null)
                    await BeforeRoad.Task;

                if (sceneKey == MissingScene)
                    return await LoadMissingAsync<Scene>(sceneKey, _production.LoadSingleAsync);
                if (sceneKey != Road)
                    return await _production.LoadSingleAsync(sceneKey);

                Assert.That(SceneContext.ExtraBindingsLateInstallMethod, Is.Null);
                Action<DiContainer> installRolls = container =>
                    container.Rebind<System.Random>().FromInstance(new RecordingEncounterRolls());
                SceneContext.ExtraBindingsLateInstallMethod = installRolls;
                Scene scene;
                try
                {
                    scene = await _production.LoadSingleAsync(sceneKey);
                }
                finally
                {
                    if (SceneContext.ExtraBindingsLateInstallMethod == installRolls)
                        SceneContext.ExtraBindingsLateInstallMethod = null;
                }

                LoadedRoad = scene;
                if (AfterRoad != null)
                    await AfterRoad.Task;

                return scene;
            }
        }

        private sealed class PlayerResponse
        {
            public readonly UniTaskCompletionSource Release = new();
            public bool PrefabLoaded;
            public bool Returned;
            public bool Fail;
        }

        private sealed class ControlledPlayerResources : ResourcesLoadService, IResourceLoadService
        {
            private readonly IResourceLoadService _production;
            // The transport can deliver a real prefab even after the game's request lifetime ends.
            private readonly Lifetime _heldPrefabs = new();

            public readonly List<PlayerResponse> Responses = new();
            public bool MissingPlayer;
            public bool MissingEnemy;
            public int PlayerRequests { get; private set; }

            public ControlledPlayerResources(IResourceLoadService production) => _production = production;

            async UniTask<T> IResourceLoadService.LoadAsync<T>(string key, ILifetime lifetime)
            {
                if (key == Enemy && MissingEnemy)
                    return await LoadMissingAsync<T>(key, missing => _production.LoadAsync<T>(missing, lifetime));
                if (key != Player)
                    return await _production.LoadAsync<T>(key, lifetime);

                int index = PlayerRequests++;
                if (MissingPlayer)
                    return await LoadMissingAsync<T>(key, missing => _production.LoadAsync<T>(missing, lifetime));
                if (index >= Responses.Count)
                    return await _production.LoadAsync<T>(key, lifetime);

                var response = Responses[index];
                try
                {
                    var prefab = await _production.LoadAsync<T>(key, _heldPrefabs);
                    response.PrefabLoaded = true;
                    await response.Release.Task;
                    if (response.Fail)
                        throw new InvalidOperationException("Delayed DogPBR request failed.");
                    return prefab;
                }
                finally
                {
                    response.Returned = true;
                }
            }

            public void ReleaseAll()
            {
                foreach (var response in Responses)
                    response.Release.TrySetResult();
            }

            public void DisposeHeldPrefabs() => _heldPrefabs.Dispose();
        }

        private sealed class RecordingChapters : IChapterCatalogSource
        {
            private readonly IChapterCatalogSource _production;
            public readonly List<ChapterCatalogSnapshot> Snapshots = new();

            public RecordingChapters(IChapterCatalogSource production) => _production = production;
            public ChapterCatalogSnapshot ReadCatalog() => _production.CreateSnapshot();

            public ChapterCatalogSnapshot CreateSnapshot()
            {
                var snapshot = ReadCatalog();
                Snapshots.Add(snapshot);
                return snapshot;
            }
        }

        private sealed class ConfigurableCombat : ICombatCatalogSource
        {
            private readonly ICombatCatalogSource _production;
            public CombatCatalogSnapshot Next;

            public ConfigurableCombat(ICombatCatalogSource production) => _production = production;
            public CombatCatalogSnapshot CreateSnapshot() => Next ?? _production.CreateSnapshot();
        }

        private sealed class RecordingEncounterRolls : System.Random
        {
            public int Count { get; private set; }

            public override int Next(int maxValue)
            {
                Assert.That(maxValue, Is.EqualTo(100));
                Count++;
                return 99;
            }
        }

        private ControlledSceneTransport _transport;
        private ControlledPlayerResources _resources;
        private RecordingChapters _chapters;
        private ConfigurableCombat _combat;
        private ISceneLoadService _transitions;
        private ProjectContext _project;
        private AsyncOperation _bootLoad;
        private bool _hadDispatcher;

        [UnityTest]
        public IEnumerator TwoFastPlayClicksReserveOneRoadAndActivateOneFighter()
        {
            var beforeRoad = new UniTaskCompletionSource();
            var fighter = new PlayerResponse();
            yield return OpenBoot(new ControlledSceneTransport { BeforeRoad = beforeRoad }, fighter);
            yield return WaitForMenu();

            var play = MenuButton();
            yield return WaitFor(() => CanClick(play), "Play input");
            var expectedChapters = ChapterValues(_chapters.ReadCatalog());
            SendClick(play);
            // The first click acquires input. Dispatch the second at the same panel position.
            SendClickAt(play.panel, play.worldBound.center, clickCount: 2);

            yield return WaitFor(() => _transport.Requests.Count >= 2, "the reserved road");
            var attempt = _transitions.Current.TransitionId;
            Assert.That(attempt, Is.Not.EqualTo(Guid.Empty));
            Assert.That(_transitions.Current.Phase, Is.EqualTo(SceneTransitionPhase.LoadingRoad));
            Assert.That(CanClick(play), Is.False);
            Assert.That(_transport.Requests, Is.EqualTo(new[] { Menu, Road }));
            Assert.That(_chapters.Snapshots, Has.Count.EqualTo(1));
            Assert.That(ChapterValues(_chapters.Snapshots.Single()), Is.EqualTo(expectedChapters));
            var busy = _transitions.LoadLevelSceneAsync();
            Assert.That(busy.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(busy.GetAwaiter().GetResult().Status, Is.EqualTo(SceneTransitionStatus.Busy));
            Assert.That(_transitions.Current.TransitionId, Is.EqualTo(attempt));
            Assert.That(_transport.Requests, Is.EqualTo(new[] { Menu, Road }));

            beforeRoad.TrySetResult();
            yield return WaitFor(() => fighter.PrefabLoaded, "the held DogPBR response");
            var road = RoadContainer();
            yield return AssertSimulationWaiting(road);
            fighter.Release.TrySetResult();

            yield return AssertMarching(road, attempt);
            Assert.That(_transport.Requests, Is.EqualTo(new[] { Menu, Road }));
            Assert.That(_resources.PlayerRequests, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator MissingStartMenuShowsCauseAndRetryOpensMenuInSameProject()
        {
            yield return OpenBoot(new ControlledSceneTransport { MissingScene = Menu });
            yield return WaitForFailure(MenuFailure);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(Boot));
            Assert.That(IsVisible(OverlayButton(BackButton)), Is.False);
            Assert.That(_resources.PlayerRequests, Is.Zero);
            var failedAttempt = _transitions.Current.TransitionId;

            _transport.MissingScene = null;
            yield return ClickWhenReady(() => OverlayButton(RetryButton), RetryButton);
            yield return WaitForMenu();

            Assert.That(_transitions.Current.TransitionId, Is.Not.EqualTo(failedAttempt));
            Assert.That(_transport.Requests, Is.EqualTo(new[] { Menu, Menu }));
            AssertSameProject();
            yield return WaitFor(() => CanClick(MenuButton()), "Play to become clickable after menu Retry");
        }

        [UnityTest]
        public IEnumerator MissingRoadShowsCauseAndRetryReachesOneFighter()
        {
            yield return OpenBoot(new ControlledSceneTransport { MissingScene = Road });
            yield return WaitForMenu();
            var menu = SceneManager.GetActiveScene();
            yield return ClickWhenReady(MenuButton, PlayButton);
            yield return WaitForFailure(RoadFailure);
            Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(menu));
            Assert.That(_resources.PlayerRequests, Is.Zero);
            var failedAttempt = _transitions.Current.TransitionId;

            _transport.MissingScene = null;
            yield return ClickWhenReady(() => OverlayButton(RetryButton), RetryButton);
            yield return WaitForRoadReady();
            var retry = _transitions.Current.TransitionId;
            Assert.That(retry, Is.Not.EqualTo(failedAttempt));

            yield return AssertMarching(RoadContainer(), retry);
            Assert.That(_transport.Requests, Is.EqualTo(new[] { Menu, Road, Road }));
            Assert.That(_resources.PlayerRequests, Is.EqualTo(1));
            AssertSameProject();
        }

        [UnityTest]
        public IEnumerator MissingDogAfterMenuUnloadLeavesEmptySquadAndRetryStartsFreshRoad()
        {
            yield return OpenBoot(new ControlledSceneTransport());
            yield return OpenRoadWithMissingDog();
            var failedRoad = SceneManager.GetActiveScene();
            var failedAttempt = _transitions.Current.TransitionId;

            _resources.MissingPlayer = false;
            yield return ClickWhenReady(() => OverlayButton(RetryButton), RetryButton);
            yield return WaitForRoadReady();
            var retry = _transitions.Current.TransitionId;
            Assert.That(retry, Is.Not.EqualTo(failedAttempt));
            Assert.That(SceneManager.GetActiveScene(), Is.Not.EqualTo(failedRoad));
            Assert.That(failedRoad.isLoaded, Is.False);

            yield return AssertMarching(RoadContainer(), retry);
            Assert.That(_transport.Requests, Is.EqualTo(new[] { Menu, Road, Road }));
            Assert.That(_resources.PlayerRequests, Is.EqualTo(2));
            AssertSameProject();
        }

        [UnityTest]
        public IEnumerator MissingEnemyAddressFailsBeforeCreatingPlayer()
        {
            yield return OpenBoot(new ControlledSceneTransport());
            yield return WaitForMenu();
            _resources.MissingEnemy = true;

            yield return ClickWhenReady(MenuButton, PlayButton);
            yield return WaitForFailure(FighterFailure);

            Assert.That(_resources.PlayerRequests, Is.Zero);
            AssertEmptyRoad(RoadContainer());
        }

        [UnityTest]
        public IEnumerator CombatSettingsChangeOnNextPlayOnly()
        {
            var heldPlayer = new PlayerResponse();
            yield return OpenBoot(new ControlledSceneTransport(), heldPlayer);
            yield return WaitForMenu();
            var original = _combat.CreateSnapshot();
            var player = original.Player;
            var nextPlayer = new CombatantDefinition(player.Id, player.PrefabKey, new FighterStats(135f, 12f, 1.5f),
                180f, player.SquadAttackRadius, player.AttackRadius);
            var next = new CombatCatalogSnapshot(nextPlayer, original.Enemy, original.EncounterChance);

            yield return ClickWhenReady(MenuButton, PlayButton);
            yield return WaitFor(() => heldPlayer.PrefabLoaded, "the first player prefab to be held");
            _combat.Next = next;
            heldPlayer.Release.TrySetResult();
            yield return WaitForRoadReady();
            AssertPlayerConfiguration(RoadContainer(), player);

            _transitions.LoadMenuSceneAsync().Forget();
            yield return WaitForMenu();
            yield return ClickWhenReady(MenuButton, PlayButton);
            yield return WaitForRoadReady();
            AssertPlayerConfiguration(RoadContainer(), nextPlayer);
        }

        private static void AssertPlayerConfiguration(DiContainer road, CombatantDefinition expected)
        {
            var fighter = road.Resolve<ISquadUnitsProvider>().Units.Single();
            Assert.That(fighter.MaxHealth, Is.EqualTo(expected.Stats.MaxHealth));
            Assert.That(fighter.Damage, Is.EqualTo(expected.Stats.Damage));
            Assert.That(fighter.TimeBetweenAttack, Is.EqualTo(expected.Stats.AttackInterval));
            Assert.That(road.Resolve<IUnitOptions>().SquadChaseRadius, Is.EqualTo(expected.ChaseRadius));
        }

        [UnityTest]
        public IEnumerator BackToMenuAfterFighterFailureAllowsAnotherPlay()
        {
            yield return OpenBoot(new ControlledSceneTransport());
            yield return OpenRoadWithMissingDog();
            var failedRoad = SceneManager.GetActiveScene();
            var failedAttempt = _transitions.Current.TransitionId;

            yield return ClickWhenReady(() => OverlayButton(BackButton), BackButton);
            yield return WaitForMenu();
            Assert.That(failedRoad.isLoaded, Is.False);
            Assert.That(_transitions.Current.TransitionId, Is.Not.EqualTo(failedAttempt));
            Assert.That(_transport.Requests, Is.EqualTo(new[] { Menu, Road, Menu }));
            AssertSameProject();

            _resources.MissingPlayer = false;
            yield return ClickWhenReady(MenuButton, PlayButton);
            yield return WaitForRoadReady();
            yield return AssertMarching(RoadContainer(), _transitions.Current.TransitionId);
            Assert.That(_transport.Requests, Is.EqualTo(new[] { Menu, Road, Menu, Road }));
            Assert.That(_resources.PlayerRequests, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator CancelKeepsSingleReservedUntilActivatedRoadReturns()
        {
            var beforeRoad = new UniTaskCompletionSource();
            var afterRoad = new UniTaskCompletionSource();
            yield return OpenBoot(new ControlledSceneTransport { BeforeRoad = beforeRoad, AfterRoad = afterRoad });
            yield return WaitForMenu();
            var menu = SceneManager.GetActiveScene();
            yield return ClickWhenReady(MenuButton, PlayButton);
            var cancelled = _transitions.Current.TransitionId;

            yield return ClickWhenReady(() => OverlayButton(CancelButton), CancelButton);
            Assert.That(_transitions.Current.Phase, Is.EqualTo(SceneTransitionPhase.LoadingMenu));
            beforeRoad.TrySetResult();
            yield return WaitFor(() => _transport.LoadedRoad.IsValid(), "Single to activate its real road");
            var abandoned = _transport.LoadedRoad;
            Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(abandoned));
            Assert.That(menu.isLoaded, Is.False);
            Assert.That(_transitions.Current.TransitionId, Is.EqualTo(cancelled));
            Assert.That(_transport.Requests, Is.EqualTo(new[] { Menu, Road }));
            Assert.That(_resources.PlayerRequests, Is.Zero);
            Assert.That(IsVisible(Overlay()), Is.True);
            yield return AssertSimulationWaiting(RoadContainer());

            afterRoad.TrySetResult();
            yield return WaitForMenu();
            Assert.That(abandoned.isLoaded, Is.False);
            Assert.That(_resources.PlayerRequests, Is.Zero);
            Assert.That(_transport.Requests, Is.EqualTo(new[] { Menu, Road, Menu }));
            Assert.That(_transitions.Current.TransitionId, Is.EqualTo(cancelled));
            AssertSameProject();

            yield return ClickWhenReady(MenuButton, PlayButton);
            yield return WaitForRoadReady();
            var next = _transitions.Current.TransitionId;
            Assert.That(next, Is.Not.EqualTo(cancelled));
            yield return AssertMarching(RoadContainer(), next);
            Assert.That(_transport.Requests, Is.EqualTo(new[] { Menu, Road, Menu, Road }));
            Assert.That(_resources.PlayerRequests, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator LateDogSuccessCannotCompleteNextAttempt()
            => CompleteLateFighter(fail: false);

        [UnityTest]
        public IEnumerator LateDogFailureCannotCompleteNextAttempt()
            => CompleteLateFighter(fail: true);

        private IEnumerator CompleteLateFighter(bool fail)
        {
            var first = new PlayerResponse { Fail = fail };
            var second = new PlayerResponse();
            yield return OpenBoot(new ControlledSceneTransport(), first, second);
            yield return WaitForMenu();
            var menu = SceneManager.GetActiveScene();
            yield return ClickWhenReady(MenuButton, PlayButton);
            yield return WaitFor(() => first.PrefabLoaded, "the first DogPBR to be held");
            var abandoned = SceneManager.GetActiveScene();
            var cancelled = _transitions.Current.TransitionId;
            Assert.That(menu.isLoaded, Is.False);
            Assert.That(first.Returned, Is.False);
            AssertEmptyRoad(RoadContainer());

            yield return ClickWhenReady(() => OverlayButton(CancelButton), CancelButton);
            yield return WaitForMenu();
            Assert.That(abandoned.isLoaded, Is.False);
            Assert.That(_transitions.Current.TransitionId, Is.EqualTo(cancelled));
            Assert.That(first.Returned, Is.False, "menu restoration must not await the canceled resource");

            yield return ClickWhenReady(MenuButton, PlayButton);
            yield return WaitFor(() => second.PrefabLoaded, "the second DogPBR to be held");
            var next = _transitions.Current.TransitionId;
            var road = RoadContainer();
            Assert.That(next, Is.Not.EqualTo(cancelled));
            AssertSecondAttemptWaiting(next, road);
            var message = OverlayMessage().text;

            first.Release.TrySetResult();
            yield return WaitFor(() => first.Returned, "the canceled DogPBR result to be delivered");
            yield return AssertSimulationWaiting(road);
            AssertSecondAttemptWaiting(next, road);
            Assert.That(OverlayMessage().text, Is.EqualTo(message));

            second.Release.TrySetResult();
            yield return AssertMarching(road, next);
            Assert.That(_transport.Requests, Is.EqualTo(new[] { Menu, Road, Menu, Road }));
            Assert.That(_resources.PlayerRequests, Is.EqualTo(2));
            AssertSameProject();
        }

        private IEnumerator OpenBoot(ControlledSceneTransport transport, params PlayerResponse[] responses)
        {
            Assert.That(ProjectContext.HasInstance, Is.False, "Expected a fresh Boot");
            _transport = transport;
            _hadDispatcher = MainThreadDispatcher.IsInitialized;

            void InstallBoundaries()
            {
                _project = ProjectContext.Instance;
                var container = _project.Container;
                _resources = new ControlledPlayerResources(container.Resolve<IResourceLoadService>());
                _resources.Responses.AddRange(responses);
                _chapters = new RecordingChapters(container.Resolve<IChapterCatalogSource>());
                _combat = new ConfigurableCombat(container.Resolve<ICombatCatalogSource>());
                container.Rebind<ISceneTransport>().FromInstance(transport);
                container.Rebind<IResourceLoadService>().FromInstance(_resources);
                container.Rebind<IChapterCatalogSource>().FromInstance(_chapters);
                container.Rebind<ICombatCatalogSource>().FromInstance(_combat);
            }

            ProjectContext.PostInstall += InstallBoundaries;
            try
            {
                _bootLoad = SceneManager.LoadSceneAsync(Boot, LoadSceneMode.Single);
                yield return WaitFor(() => _project != null, "Boot ProjectContext");
            }
            finally
            {
                ProjectContext.PostInstall -= InstallBoundaries;
            }

            _transitions = _project.Container.Resolve<ISceneLoadService>();
        }

        private IEnumerator OpenRoadWithMissingDog()
        {
            yield return WaitForMenu();
            var menu = SceneManager.GetActiveScene();
            _resources.MissingPlayer = true;
            yield return ClickWhenReady(MenuButton, PlayButton);
            yield return WaitForFailure(FighterFailure);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(Road));
            Assert.That(menu.isLoaded, Is.False);
            Assert.That(_resources.PlayerRequests, Is.EqualTo(1));
            AssertEmptyRoad(RoadContainer());
            yield return WaitFor(() => CanClick(OverlayButton(BackButton)), "Back to menu after the fighter failure");
        }

        private IEnumerator WaitForMenu() => WaitFor(() =>
            SceneManager.GetActiveScene().name == Menu && _transitions.Current.Phase == SceneTransitionPhase.Idle &&
            !IsVisible(Overlay()), "menu ready and project overlay closed");

        private IEnumerator WaitForRoadReady() => WaitFor(() =>
            SceneManager.GetActiveScene().name == Road && _transitions.Current.Phase == SceneTransitionPhase.Idle &&
            !IsVisible(Overlay()), "road ready and project overlay closed");

        private IEnumerator WaitForFailure(string expectedReason)
        {
            yield return WaitFor(() => _transitions.Current.Phase == SceneTransitionPhase.Failed &&
                IsVisible(Overlay()) && IsVisible(OverlayMessage()) && CanClick(OverlayButton(RetryButton)),
                "visible failure reason and working Retry");
            Assert.That(_transitions.Current.Reason, Is.EqualTo(expectedReason));
            Assert.That(OverlayMessage().text, Does.Contain(expectedReason));
        }

        private void AssertSameProject() => Assert.That(ProjectContext.Instance, Is.SameAs(_project));

        private void AssertSecondAttemptWaiting(Guid attempt, DiContainer road)
        {
            Assert.That(_transitions.Current.TransitionId, Is.EqualTo(attempt));
            Assert.That(_transitions.Current.Phase, Is.EqualTo(SceneTransitionPhase.LoadingRoad));
            Assert.That(IsVisible(Overlay()), Is.True);
            Assert.That(CanClick(OverlayButton(CancelButton)), Is.True);
            AssertEmptyRoad(road);
        }

        private static void AssertEmptyRoad(DiContainer road)
        {
            Assert.That(road.Resolve<RunSession>().IsActive, Is.False);
            Assert.That(road.Resolve<ISquadUnitsProvider>().Units, Is.Empty);
            Assert.That(road.Resolve<IEnemySquadsProvider>().EnemySquads, Is.Empty);
            Assert.That(SpawnRoots().PlayerParent.childCount, Is.Zero);
            Assert.That(SpawnRoots().EnemiesParent.childCount, Is.Zero);
        }

        private static IEnumerator AssertSimulationWaiting(DiContainer road)
        {
            AssertEmptyRoad(road);
            var body = road.Resolve<IUnitOptions>().SquadRigidbody;
            float startZ = body.position.z;
            var segments = road.Resolve<ISegmentContainer>();
            Assert.That(segments.ActiveRoadRx.Value, Is.Null);
            Assert.That(segments.EdgeSegmentPos.Value, Is.Zero);

            // Exercise the real enemy manager with a segment signal while the attempt is gated.
            var rolls = (RecordingEncounterRolls)road.Resolve<System.Random>();
            try
            {
                segments.EdgeSegmentPos.Value = 100;
                double fixedTime = Time.fixedTimeAsDouble;
                yield return WaitFor(() => Time.fixedTimeAsDouble > fixedTime, "a physics step with loading held");

                Assert.That(rolls.Count, Is.Zero);
                Assert.That(segments.ActiveRoadRx.Value, Is.Null);
                Assert.That(segments.EdgeSegmentPos.Value, Is.EqualTo(100));
                Assert.That(body.position.z, Is.EqualTo(startZ).Within(0.001f));
                Assert.That(body.linearVelocity.z, Is.EqualTo(0f).Within(0.001f));
                AssertEmptyRoad(road);
            }
            finally
            {
                segments.EdgeSegmentPos.Value = 0;
            }
        }

        private IEnumerator AssertMarching(DiContainer road, Guid attempt)
        {
            yield return WaitForRoadReady();
            Assert.That(_transitions.Current.TransitionId, Is.EqualTo(attempt));
            Assert.That(road.Resolve<RunSession>().IsActive, Is.True);
            var units = road.Resolve<ISquadUnitsProvider>().Units;
            Assert.That(units, Has.Count.EqualTo(1));
            var fighter = units.Single();
            Assert.That(fighter, Is.Not.Null);
            Assert.That(fighter.UnitObject.name, Does.StartWith(Player));
            Assert.That(fighter.UnitObject.activeInHierarchy && fighter.Agent.isOnNavMesh, Is.True);
            var playerParent = SpawnRoots().PlayerParent;
            Assert.That(playerParent.childCount, Is.EqualTo(1));
            Assert.That(fighter.UnitObject.transform.parent, Is.SameAs(playerParent));
            var body = road.Resolve<IUnitOptions>().SquadRigidbody;
            float squadStart = body.position.z;
            float fighterStart = fighter.UnitPosition.z;
            yield return WaitFor(() => body.position.z > squadStart + 1f && fighter.UnitPosition.z > fighterStart + 1f,
                "the squad and registered fighter to march");
            Assert.That(units, Has.Count.EqualTo(1));
            Assert.That(playerParent.childCount, Is.EqualTo(1));
        }

        private static async UniTask<T> LoadMissingAsync<T>(string originalKey, Func<string, UniTask<T>> load)
        {
            string missingKey = "__SceneTransitionTests_" + originalKey + "_" + Guid.NewGuid().ToString("N");
            LogAssert.Expect(LogType.Exception, new Regex("InvalidKeyException:.*" + Regex.Escape(missingKey),
                RegexOptions.Singleline));

            var previous = ResourceManager.ExceptionHandler;
            Action<AsyncOperationHandle, Exception> filteringHandler = (handle, exception) =>
            {
                if (exception is InvalidKeyException invalid && Equals(invalid.Key, missingKey))
                    return; // SceneLoadService logs the same exception. Expect that separately above.

                if (previous != null)
                    previous(handle, exception);
                else
                    Debug.LogException(exception);
            };

            ResourceManager.ExceptionHandler = filteringHandler;
            try
            {
                return await load(missingKey);
            }
            finally
            {
                if (ResourceManager.ExceptionHandler == filteringHandler)
                    ResourceManager.ExceptionHandler = previous;
            }
        }

        private static (string, string, int)[] ChapterValues(ChapterCatalogSnapshot snapshot) =>
            snapshot.Chapters.Select(chapter => (chapter.ChapterId, chapter.RegionId, chapter.StartMeters)).ToArray();

        private static DiContainer RoadContainer() => SceneManager.GetActiveScene().GetRootGameObjects()
            .Select(root => root.GetComponent<SceneContext>()).Single(context => context != null).Container;

        private static UIContainer SpawnRoots() => SceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<UIContainer>(true)).Single();

        private static Button MenuButton() => SceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<UIDocument>())
            .Select(document => document.rootVisualElement?.Q<Button>(PlayButton)).SingleOrDefault(button => button != null);

        private VisualElement Overlay() => _project.GetComponentsInChildren<UIDocument>(true)
            .Select(document => document.rootVisualElement?.Q("RunLoadingOverlay")).SingleOrDefault(element => element != null);

        private Label OverlayMessage() => Overlay()?.Q<Label>("RunLoadingMessage");

        private Button OverlayButton(string name) => Overlay()?.Q<Button>(name);

        private static bool IsVisible(VisualElement element)
        {
            if (element?.panel == null || element.worldBound.width <= 0 || element.worldBound.height <= 0)
                return false;

            for (var ancestor = element; ancestor != null; ancestor = ancestor.parent)
            {
                if (!ancestor.visible || ancestor.resolvedStyle.display == DisplayStyle.None)
                    return false;
            }

            return true;
        }

        private static bool CanClick(Button button)
        {
            if (!IsVisible(button) || !button.enabledInHierarchy)
                return false;

            var hit = button.panel.Pick(button.worldBound.center);
            return hit == button || (hit != null && button.Contains(hit));
        }

        private static IEnumerator ClickWhenReady(Func<Button> findButton, string name)
        {
            yield return WaitFor(() => CanClick(findButton()), name + " input");
            SendClick(findButton());
            yield return null;
        }

        private static void SendClick(Button button)
        {
            Assert.That(CanClick(button), Is.True, button.name);
            SendClickAt(button.panel, button.worldBound.center, clickCount: 1);
        }

        private static void SendClickAt(IPanel panel, Vector2 position, int clickCount)
        {
            var hit = panel.Pick(position);
            if (hit == null)
                return;

            var mouse = new Event
            {
                type = EventType.MouseDown, button = 0, clickCount = clickCount, mousePosition = position
            };
            using (var down = PointerDownEvent.GetPooled(mouse))
                hit.SendEvent(down);
            mouse.type = EventType.MouseUp;
            using (var up = PointerUpEvent.GetPooled(mouse))
                hit.SendEvent(up);
        }

        private static IEnumerator WaitFor(Func<bool> condition, string expected)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 45;
            while (!condition())
            {
                if (Time.realtimeSinceStartupAsDouble >= deadline)
                    Assert.Fail($"Timed out waiting for {expected} in {SceneManager.GetActiveScene().name}.");
                yield return null;
            }
        }

        [UnityTearDown]
        public IEnumerator ResetBoot()
        {
            if (_bootLoad == null)
                yield break;

            _transport.BeforeRoad?.TrySetResult();
            _transport.AfterRoad?.TrySetResult();
            _resources?.ReleaseAll();
            if (_bootLoad.isDone && _transitions?.Current.CanCancel == true)
                _transitions.CancelAsync(_transitions.Current.TransitionId).Forget();

            double deadline = Time.realtimeSinceStartupAsDouble + 15;
            while (Time.realtimeSinceStartupAsDouble < deadline &&
                (!_bootLoad.isDone || (_transitions != null && _transitions.Current.Phase != SceneTransitionPhase.Idle &&
                    _transitions.Current.Phase != SceneTransitionPhase.Failed)))
            {
                yield return null;
            }

            var scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene(nameof(SceneTransitionTests)));
            if (scene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(scene);
            _resources?.DisposeHeldPrefabs();
            if (ProjectContext.HasInstance)
                Object.Destroy(ProjectContext.Instance.gameObject);
            if (!_hadDispatcher && MainThreadDispatcher.IsInitialized)
                Object.Destroy(Object.FindAnyObjectByType<MainThreadDispatcher>().gameObject);
            yield return null;

            _bootLoad = null;
            _project = null;
            _transitions = null;
            _resources = null;
        }
    }
}
