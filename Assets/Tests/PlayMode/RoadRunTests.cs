using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using Core.Events.Interfaces;
using Core.ResourceLoader;
using Core.ScreenManager.Interfaces;
using Cysharp.Threading.Tasks;
using Data.Enums;
using GameInfoModels.Interfaces;
using GameLogic.Controllers;
using GameLogic.Interfaces;
using GameLogic.Services;
using Models;
using Models.Interfaces;
using NUnit.Framework;
using UI.Interfaces;
using UI.UIController;
using UniRx;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Zenject;
using Object = UnityEngine.Object;

namespace IdleCampaign.Tests.PlayMode
{
    public class RoadRunTests
    {
        private static readonly string[] MenuTabs = { "Home", "Squad", "Store" };

        private sealed class EncounterRolls : System.Random
        {
            private readonly bool _firstSucceeds;
            public int Count { get; private set; }

            public EncounterRolls(bool firstSucceeds)
            {
                _firstSucceeds = firstSucceeds;
            }

            public override int Next(int maxValue)
            {
                if (maxValue != 101)
                    throw new InvalidOperationException($"Unexpected roll range [0, {maxValue})");

                Count++;
                // The current game includes 80 in a successful roll. Later segments stay clear.
                return _firstSucceeds && Count == 1 ? 80 : 81;
            }
        }

        private sealed class RecordingSceneLoadService : ISceneLoadService
        {
            public int LevelLoads { get; private set; }

            public SceneTransitionSnapshot Current { get; } = new(Guid.Empty, SceneTransitionPhase.Idle);
            public event Action<SceneTransitionSnapshot> Changed { add { } remove { } }

            public UniTask<SceneTransitionResult> LoadLevelSceneAsync()
            {
                LevelLoads++;
                return UniTask.FromResult(new SceneTransitionResult(SceneTransitionStatus.Ready));
            }

            public UniTask<SceneTransitionResult> LoadMenuSceneAsync(CancellationToken beforeLoadCancellation = default)
                => throw new InvalidOperationException("The menu must request RoadScene.");

            public UniTask<SceneTransitionResult> RetryAsync(Guid transitionId) => throw new NotSupportedException();
            public UniTask<SceneTransitionResult> BackToMenuAsync(Guid transitionId) => throw new NotSupportedException();
            public UniTask<SceneTransitionResult> CancelAsync(Guid transitionId) => throw new NotSupportedException();
        }

        private IUnit _player;
        private IUnitOptions _options;
        private ISegmentContainer _road;
        private IEnemySquadsProvider _enemies;
        private Transform _enemyParent;
        private bool _started;
        private bool _hadDispatcher;

        [UnityTest]
        public IEnumerator BootStartsMarchWithDefaultRandom()
        {
            yield return StartMarch();
        }

        [UnityTest]
        public IEnumerator FailedRollMovesRoadWithoutSpawning()
        {
            var rolls = new EncounterRolls(firstSucceeds: false);
            yield return StartMarch(rolls);

            var scene = SceneManager.GetActiveScene();
            for (int segment = 1; segment <= 2; segment++)
            {
                float previous = _road.EdgeSegmentPos.Value;
                var previousWayPoints = Object.FindObjectsByType<RoadController>()
                    .Where(road => road.gameObject.scene == scene && road.isActiveAndEnabled)
                    .Select(road => (Road: road, WayPoint: road.WayPoint))
                    .ToArray();
                yield return WaitFor(() =>
                {
                    Assert.That(_enemies.EnemySquads, Is.Empty);
                    Assert.That(_enemyParent.childCount, Is.Zero);
                    return _road.EdgeSegmentPos.Value > previous;
                }, $"segment {segment} to move without an enemy");

                Assert.That(rolls.Count, Is.EqualTo(segment));
                float edge = _road.EdgeSegmentPos.Value;
                var movedSegments = previousWayPoints
                    .Where(before => before.Road != null && before.Road.isActiveAndEnabled
                        && before.Road.gameObject.scene == scene
                        && before.Road.WayPoint > before.WayPoint && before.Road.WayPoint == edge)
                    .ToArray();
                Assert.That(movedSegments, Has.Length.EqualTo(1),
                    $"Expected one existing road segment to move forward to edge {edge} on failed roll {segment}.");
                Debug.Log($"Failed roll {segment}, road {movedSegments[0].WayPoint} -> {edge}, no enemies");
            }
        }

        [UnityTest]
        public IEnumerator SuccessfulRollKillsEnemyAndResumesMovement()
        {
            var rolls = new EncounterRolls(firstSucceeds: true);
            yield return StartMarch(rolls);
            yield return WaitFor(() => _enemies.EnemySquads.Count > 0, "enemy squad on the first segment");
            Assert.That(rolls.Count, Is.EqualTo(1));
            Assert.That(_road.EdgeSegmentPos.Value, Is.GreaterThan(0));
            Assert.That(_enemies.EnemySquads, Has.Count.EqualTo(1));
            var squad = _enemies.EnemySquads[0];
            Assert.That(squad.Enemies, Has.Count.EqualTo(1));
            Assert.That(squad.Enemies[0], Is.InstanceOf<Enemy>());
            var enemy = (Enemy)squad.Enemies[0];
            var model = enemy.EnemyObject;
            Assert.That(model.name, Does.StartWith("DogPolyart"));
            Assert.That(model.activeInHierarchy && model.transform.IsChildOf(_enemyParent));
            Assert.That(enemy.Agent.isOnNavMesh);
            float initial = enemy.CurrentHealth;
            Assert.That(initial, Is.EqualTo(enemy.MaxHealth));

            yield return WaitFor(() => enemy.CurrentHealth < initial, "first hit on DogPolyart");
            Assert.That(_player.UnitState, Is.EqualTo(GameState.Attack));
            Assert.That(_player.IsAttacking);
            Assert.That(_player.TargetToPursue, Is.SameAs(enemy));
            Assert.That(enemy.CurrentHealth, Is.EqualTo(initial - _player.Damage));
            Debug.Log($"DogPolyart on NavMesh, first hit {initial} -> {enemy.CurrentHealth}");

            yield return WaitFor(() => enemy.IsDead, "defeat of the same DogPolyart");
            Assert.That(enemy.CurrentHealth, Is.Zero);
            yield return WaitFor(() => model == null && AtMarchSpeed(), "enemy removal and return to march speed");
            yield return CheckForwardMotion();
            Assert.That(_player.IsDead, Is.False);
            Assert.That(_enemyParent.childCount, Is.Zero);
            Debug.Log($"Enemy HP {enemy.CurrentHealth}, rolls {rolls.Count}, resumed at {_options.SquadRigidbody.linearVelocity.z}");
        }

        [UnityTest]
        public IEnumerator MenuButtonsRebindAfterDocumentRecreation()
        {
            yield return OpenMenu();
            var document = GetActiveMenuDocument();
            var owner = document.gameObject;
            var controller = owner.GetComponent<MainMenuController>();
            var sceneLoads = InstallRecordingSceneLoads(controller);
            var menuContainer = GetActiveSceneContainer();
            var screens = menuContainer.Resolve<IScreenManager>();

            var root = document.rootVisualElement;
            yield return WaitFor(() => Visible(root.Q("PlayButton")), "initial menu layout");
            using (screens.AcquireInputBlock())
            {
                Assert.That(root.enabledSelf, Is.False);
                Assert.That(root.Q<Button>("PlayButton").enabledInHierarchy, Is.False);
            }
            Assert.That(root.Q<Button>("PlayButton").enabledInHierarchy, Is.True);

            yield return Click(root, "SquadTab");
            AssertTab(root, "Squad");
            var oldRoot = root;
            var oldStore = root.Q<Button>("StoreTab");
            var oldPlay = root.Q<Button>("PlayButton");
            document.enabled = false;
            yield return null;
            Assert.That(controller.isActiveAndEnabled, Is.True);
            document.enabled = true;
            root = document.rootVisualElement;
            yield return CheckRecreatedMenu(root, ObserveFirstMenuLayout(root), oldStore, oldPlay, sceneLoads,
                "Squad", expectedLoads: 1);
            Assert.That(oldRoot.Q<Button>("SquadTab").ClassListContains("currentlySelectedTab"), Is.True);
            Assert.That(oldRoot.Q<Button>("HomeTab").ClassListContains("currentlySelectedTab"), Is.False);

            oldStore = root.Q<Button>("StoreTab");
            oldPlay = root.Q<Button>("PlayButton");
            var panelSettings = document.panelSettings;
            var visualTreeAsset = document.visualTreeAsset;
            Object.Destroy(document);
            yield return WaitFor(() => document == null, "old UIDocument to be destroyed");
            Assert.That(controller.isActiveAndEnabled, Is.True);

            var replacement = owner.AddComponent<UIDocument>();
            replacement.panelSettings = panelSettings;
            replacement.visualTreeAsset = visualTreeAsset;
            root = replacement.rootVisualElement;
            yield return CheckRecreatedMenu(root, ObserveFirstMenuLayout(root), oldStore, oldPlay, sceneLoads,
                "Home", expectedLoads: 2);

            yield return Click(root, "SquadTab");
            controller.enabled = false;
            yield return Click(root, "HomeTab");
            AssertTab(root, "Squad");
            controller.enabled = true;
            AssertTab(root, "Squad");
            yield return Click(root, "HomeTab");
            yield return Click(root, "PlayButton");
            Assert.That(sceneLoads.LevelLoads, Is.EqualTo(3));

            yield return Click(root, "StoreTab");
            var previousMenuHandle = SceneManager.GetActiveScene().handle;
            var reopen = menuContainer.Resolve<ISceneLoadService>().LoadMenuSceneAsync();
            yield return WaitFor(() => reopen.Status != UniTaskStatus.Pending, "a new menu scene");
            Assert.That(reopen.GetAwaiter().GetResult().Status, Is.EqualTo(SceneTransitionStatus.Ready));
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("StartMenuScene"));
            Assert.That(SceneManager.GetActiveScene().handle, Is.Not.EqualTo(previousMenuHandle));

            var reopenedDocument = GetActiveMenuDocument();
            var reopenedRoot = reopenedDocument.rootVisualElement;
            var reopenedLoads = InstallRecordingSceneLoads(reopenedDocument.GetComponent<MainMenuController>());
            yield return WaitFor(() => Visible(reopenedRoot.Q("PlayButton")), "reopened menu layout");
            Assert.That(GetActiveSceneContainer().Resolve<IScreenManager>(), Is.Not.SameAs(screens));
            AssertTab(reopenedRoot, "Home");
            yield return Click(reopenedRoot, "PlayButton");
            Assert.That(reopenedLoads.LevelLoads, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator MenuSelectionRendersWhenEarlierSubscriberThrows()
        {
            yield return OpenMenu();
            var document = GetActiveMenuDocument();
            var controller = document.GetComponent<MainMenuController>();
            var root = document.rootVisualElement;
            yield return WaitFor(() => Visible(root.Q("PlayButton")), "initial menu layout");

            controller.enabled = false;
            using var lifetime = new Lifetime();
            MainMenuTab? tabDuringPublish = null;
            var bus = GetActiveSceneContainer().Resolve<IEventBus>();
            bus.Subscribe<MainMenuTabChanged>(change =>
            {
                tabDuringPublish = change.Menu.SelectedTab;
                throw new InvalidOperationException("Controlled menu tab subscriber failure");
            }, lifetime);
            controller.enabled = true;

            LogAssert.Expect(LogType.Exception, new Regex("InvalidOperationException: Controlled menu tab subscriber failure"));
            yield return Click(root, "SquadTab");
            Assert.That(tabDuringPublish, Is.EqualTo(MainMenuTab.Squad));
            AssertTab(root, "Squad");
        }

        [UnityTest]
        public IEnumerator MenuReopensDuringFocusLossUnderInputBlock()
        {
            yield return OpenMenu();
            var document = GetActiveMenuDocument();
            var controller = document.GetComponent<MainMenuController>();
            var sceneLoads = InstallRecordingSceneLoads(controller);
            var root = document.rootVisualElement;
            yield return WaitFor(() => Visible(root.Q("PlayButton")), "initial menu layout");

            var play = root.Q<Button>("PlayButton");
            var screens = GetActiveSceneContainer().Resolve<IScreenManager>();
            controller.enabled = false;
            using (screens.AcquireInputBlock())
            {
                play.Focus();
                Assert.That(root.focusController.focusedElement, Is.SameAs(play));

                int blurCount = 0;
                void ReopenOnBlur(BlurEvent evt)
                {
                    blurCount++;
                    controller.enabled = false;
                    controller.enabled = true;
                }

                play.RegisterCallback<BlurEvent>(ReopenOnBlur);
                try
                {
                    controller.enabled = true;
                    Assert.That(blurCount, Is.EqualTo(1), "Core must blur synchronously inside registration");
                    Assert.That(controller.isActiveAndEnabled, Is.True);
                    yield return WaitFor(() => !play.enabledInHierarchy, "the reopened root to honor the held block");
                }
                finally
                {
                    play.UnregisterCallback<BlurEvent>(ReopenOnBlur);
                }
            }

            Assert.That(play.enabledInHierarchy, Is.True);
            Assert.That(sceneLoads.LevelLoads, Is.Zero);
            yield return Click(root, "PlayButton");
            Assert.That(sceneLoads.LevelLoads, Is.EqualTo(1));
        }

        private static RecordingSceneLoadService InstallRecordingSceneLoads(MainMenuController controller)
        {
            var sceneLoads = new RecordingSceneLoadService();
            var fixture = GetActiveSceneContainer().CreateSubContainer();
            fixture.Bind<ISceneLoadService>().FromInstance(sceneLoads);
            fixture.Bind<MainMenuPresenter>().AsSingle();
            controller.enabled = false;
            fixture.Inject(controller);
            controller.enabled = true;
            return sceneLoads;
        }

        private static UIDocument GetActiveMenuDocument() => SceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<UIDocument>()).Single();

        private static DiContainer GetActiveSceneContainer() => SceneManager.GetActiveScene().GetRootGameObjects()
            .Select(root => root.GetComponent<SceneContext>()).Single(context => context != null).Container;

        private static Func<(string[] Selected, string[] Displayed)?> ObserveFirstMenuLayout(VisualElement root)
        {
            (string[] Selected, string[] Displayed)? layout = null;
            var tab = root.Q<Button>("StoreTab");
            tab.RegisterCallback<GeometryChangedEvent>(Capture);
            return () => layout;

            void Capture(GeometryChangedEvent evt)
            {
                if (evt.newRect.width <= 0 || evt.newRect.height <= 0)
                    return;

                var selected = MenuTabs.Where(name =>
                    root.Q(name + "Tab").ClassListContains("currentlySelectedTab")).ToArray();
                var displayed = MenuTabs.Where(name =>
                    root.Q(name + "Content").resolvedStyle.display != DisplayStyle.None).ToArray();
                layout = (selected, displayed);
                tab.UnregisterCallback<GeometryChangedEvent>(Capture);
            }
        }

        private static IEnumerator CheckRecreatedMenu(VisualElement root,
            Func<(string[] Selected, string[] Displayed)?> firstLayout, Button oldStore, Button oldPlay,
            RecordingSceneLoadService sceneLoads, string initialTab, int expectedLoads)
        {
            yield return WaitFor(() => firstLayout().HasValue, "first layout of the recreated menu");
            var layout = firstLayout().Value;
            Assert.That(layout.Selected, Is.EqualTo(new[] { initialTab }), "selected tabs at first layout");
            Assert.That(layout.Displayed, Is.EqualTo(new[] { initialTab }), "displayed content at first layout");
            Assert.That(root.Q("StoreTab"), Is.Not.SameAs(oldStore));
            Assert.That(root.Q("PlayButton"), Is.Not.SameAs(oldPlay));
            Assert.That(oldStore.panel, Is.Null);
            Assert.That(oldPlay.panel, Is.Null);

            SendClickToOldButton(root, oldStore);
            SendClickToOldButton(root, oldPlay);
            Assert.That(oldStore.ClassListContains("currentlySelectedTab"), Is.False);
            Assert.That(sceneLoads.LevelLoads, Is.EqualTo(expectedLoads - 1));

            AssertTab(root, initialTab);
            foreach (string tab in new[] { "Store", "Squad", "Home" })
            {
                yield return Click(root, tab + "Tab");
                AssertTab(root, tab);
            }
            Assert.That(sceneLoads.LevelLoads, Is.EqualTo(expectedLoads - 1));
            yield return Click(root, "PlayButton");
            Assert.That(sceneLoads.LevelLoads, Is.EqualTo(expectedLoads));
        }

        private static void SendClickToOldButton(VisualElement root, Button oldButton)
        {
            // Reattach the old button briefly so the panel can dispatch to any leftover callbacks.
            root.Add(oldButton);
            bool dispatched = false;
            EventCallback<ClickEvent> observeClick = _ => dispatched = true;
            oldButton.RegisterCallback(observeClick);
            try
            {
                using var click = ClickEvent.GetPooled();
                click.target = oldButton;
                oldButton.SendEvent(click);
                Assert.That(dispatched, Is.True, oldButton.name);
            }
            finally
            {
                oldButton.UnregisterCallback(observeClick);
                oldButton.RemoveFromHierarchy();
            }
        }

        private IEnumerator OpenMenu()
        {
            Assert.That(ProjectContext.HasInstance, Is.False, "Expected a fresh Boot");
            _hadDispatcher = MainThreadDispatcher.IsInitialized;
            _started = true;
            SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            yield return WaitFor(() => SceneManager.GetActiveScene().name == "StartMenuScene" &&
                ProjectContext.Instance.Container.Resolve<ISceneLoadService>().Current.Phase == SceneTransitionPhase.Idle,
                "Boot to open menu");
        }

        private IEnumerator StartMarch(EncounterRolls rolls = null)
        {
            yield return OpenMenu();
            var root = GetActiveMenuDocument().rootVisualElement;
            yield return WaitFor(() => Visible(root.Q("PlayButton")), "menu layout");
            AssertTab(root, "Home");
            yield return Click(root, "SquadTab");
            AssertTab(root, "Squad");
            yield return Click(root, "HomeTab");
            AssertTab(root, "Home");

            yield return Click(root, "PlayButton");
            yield return WaitFor(() => SceneManager.GetActiveScene().name == "RoadScene", "Play to load RoadScene");
            var roots = SceneManager.GetActiveScene().GetRootGameObjects();
            var container = roots.Select(rootObject => rootObject.GetComponent<SceneContext>())
                .Single(context => context != null).Container;
            var spawnParents = roots.SelectMany(rootObject => rootObject.GetComponentsInChildren<UIContainer>(true))
                .Single();
            _road = container.Resolve<ISegmentContainer>();
            if (rolls != null)
            {
                Assert.That(_road.EdgeSegmentPos.Value, Is.Zero, "The fixture needs to control the first encounter roll.");
                SetEncounterRolls(container.Resolve<RandomGeneration>(), rolls);
            }

            var units = container.Resolve<ISquadUnitsProvider>();
            _options = container.Resolve<IUnitOptions>();
            _enemies = container.Resolve<IEnemySquadsProvider>();
            _enemyParent = spawnParents.EnemiesParent;
            var transitions = ProjectContext.Instance.Container.Resolve<ISceneLoadService>();
            var panel = Object.FindAnyObjectByType<InitGameSceneController>().LoadPanel;
            yield return WaitFor(() => transitions.Current.Phase == SceneTransitionPhase.Idle &&
                !panel.activeSelf && units.Units.Count > 0, "DogPBR and hidden loading panel");

            Assert.That(units.Units, Has.Count.EqualTo(1));
            _player = units.Units[0];
            Assert.That(_player.UnitObject.name, Does.StartWith("DogPBR"));
            Assert.That(_player.UnitObject.transform.parent, Is.EqualTo(spawnParents.PlayerParent));
            Assert.That(_player.UnitObject.activeInHierarchy && _player.Agent.isOnNavMesh);
            yield return CheckForwardMotion();
            Assert.That(_road.EdgeSegmentPos.Value, Is.Zero);
            Assert.That(_enemies.EnemySquads, Is.Empty);
            Debug.Log("Boot -> Home -> Squad -> Home -> Play -> RoadScene, DogPBR marching after the road transition completed");
        }

        private static void SetEncounterRolls(RandomGeneration generation, EncounterRolls rolls)
        {
            // Replace only the random source of this run's scene singleton before its first roll.
            var field = typeof(RandomGeneration).GetField("rnd",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            Assert.That(field, Is.Not.Null, "The encounter fixture expects a nonpublic RandomGeneration.rnd field.");
            Assert.That(field.FieldType, Is.EqualTo(typeof(System.Random)), "RandomGeneration.rnd must hold a System.Random.");
            Assert.That(field.IsInitOnly, Is.False, "RandomGeneration.rnd must be writable by the fixture.");
            Assert.That(field.GetValue(generation), Is.Not.Null,
                "RandomGeneration.rnd must be initialized by the game before the fixture replaces it.");
            field.SetValue(generation, rolls);
        }

        private bool AtMarchSpeed()
        {
            // Friction on the road reduces the measured velocity slightly after FixedUpdate.
            float speed = _options.Velocity;
            return Mathf.Abs(_options.SquadRigidbody.linearVelocity.z - speed) <= speed * 0.01f;
        }

        private IEnumerator CheckForwardMotion()
        {
            var body = _options.SquadRigidbody;
            float squadZ = body.position.z;
            float unitZ = _player.UnitPosition.z;
            yield return WaitFor(() => AtMarchSpeed() && body.position.z > squadZ + 5f
                && _player.UnitPosition.z > unitZ + 5f, "squad and player to advance at march speed");
            Debug.Log($"Advance: squad {body.position.z - squadZ:F2}, unit {_player.UnitPosition.z - unitZ:F2}, " +
                $"speed {body.linearVelocity.z:F3} of {_options.Velocity}");
        }

        private static IEnumerator WaitFor(Func<bool> ready, string expected)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 45;
            while (!ready())
            {
                if (Time.realtimeSinceStartupAsDouble >= deadline)
                    Assert.Fail($"Timed out waiting for {expected} in {SceneManager.GetActiveScene().name}");
                yield return null;
            }
        }

        private static bool Visible(VisualElement element)
        {
            return element?.panel != null && element.visible && element.resolvedStyle.display != DisplayStyle.None
                && element.worldBound.width > 0 && element.worldBound.height > 0;
        }

        private static void AssertTab(VisualElement root, string selected)
        {
            foreach (string tab in MenuTabs)
            {
                Assert.That(root.Q(tab + "Tab").ClassListContains("currentlySelectedTab"), Is.EqualTo(tab == selected), tab);
                Assert.That(Visible(root.Q(tab + "Content")), Is.EqualTo(tab == selected), tab);
            }
        }

        private static IEnumerator Click(VisualElement root, string name)
        {
            var button = root.Q<Button>(name);
            Assert.That(Visible(button) && button.enabledInHierarchy, name);
            Vector2 point = button.worldBound.center;
            var hit = root.panel.Pick(point);
            Assert.That(hit == button || (hit != null && button.Contains(hit)), $"Blocked {name}");
            var mouse = new Event { type = EventType.MouseDown, button = 0, clickCount = 1, mousePosition = point };
            using (var down = PointerDownEvent.GetPooled(mouse))
                hit.SendEvent(down);
            yield return null;
            mouse.type = EventType.MouseUp;
            using (var up = PointerUpEvent.GetPooled(mouse))
                hit.SendEvent(up);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator UnloadRun()
        {
            if (!_started)
                yield break;

            _started = false;
            var scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene(nameof(RoadRunTests)));
            yield return SceneManager.UnloadSceneAsync(scene);
            if (ProjectContext.HasInstance)
                Object.Destroy(ProjectContext.Instance.gameObject);
            if (!_hadDispatcher && MainThreadDispatcher.IsInitialized)
                Object.Destroy(Object.FindAnyObjectByType<MainThreadDispatcher>().gameObject);
            yield return null;
        }
    }
}
