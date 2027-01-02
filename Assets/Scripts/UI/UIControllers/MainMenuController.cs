using System;
using Core.ResourceLoader;
using Core.ScreenManager.Interfaces;
using Cysharp.Threading.Tasks;
using UI.Interfaces;
using UI.UIController;
using UnityEngine;
using UnityEngine.UIElements;
using Zenject;

public class MainMenuController : MonoBehaviour
{
    private UIDocument _document;
    private VisualElement _boundRoot;
    private Button _playButton;
    private TabbedMenuController _tabs;
    private MainMenuPresenter _presenter;
    private IScreenManager _screenManager;
    private ISceneLoadService _sceneLoads;
    private Lifetime _binding;
    private IDisposable _inputRegistration;
    private IDisposable _transitionInputBlock;
    private bool _started;
    private bool _updatingTransitionInput;
    private bool _rebinding;
    private bool _panelRetryScheduled;

    [Inject]
    private void Construct(MainMenuPresenter presenter, IScreenManager screenManager,
        ISceneLoadService sceneLoads)
    {
        _presenter = presenter;
        _screenManager = screenManager;
        _sceneLoads = sceneLoads;
    }

    private void OnEnable()
    {
        _sceneLoads.Changed += OnTransitionChanged;
        UpdateTransitionInput();
        RebindDocument();
    }

    private void Start()
    {
        // ScreensContainer creates the input barrier in Awake.
        _started = true;
        UpdateTransitionInput();
    }

    // A UIDocument can recreate its tree while this controller stays enabled.
    private void Update()
    {
        RebindDocument();
        if (_boundRoot == null)
            SchedulePanelRetry();
    }

    private void OnDisable()
    {
        _sceneLoads.Changed -= OnTransitionChanged;
        UnbindDocument();
        ReleaseTransitionInput();
    }

    private void OnTransitionChanged(SceneTransitionSnapshot _) => UpdateTransitionInput();

    private void UpdateTransitionInput()
    {
        if (!_started || !isActiveAndEnabled || _updatingTransitionInput)
            return;

        if (_sceneLoads.Current.Phase == SceneTransitionPhase.Idle)
        {
            ReleaseTransitionInput();
            return;
        }

        if (_transitionInputBlock != null)
            return;

        _updatingTransitionInput = true;
        try
        {
            var block = _screenManager.AcquireInputBlock();
            // Clearing focus can synchronously disable the controller.
            if (isActiveAndEnabled && _sceneLoads.Current.Phase != SceneTransitionPhase.Idle)
                _transitionInputBlock = block;
            else
                block.Dispose();
        }
        finally
        {
            _updatingTransitionInput = false;
        }
    }

    private void ReleaseTransitionInput()
    {
        var block = _transitionInputBlock;
        _transitionInputBlock = null;
        block?.Dispose();
    }

    private void SchedulePanelRetry()
    {
        if (!_panelRetryScheduled && isActiveAndEnabled)
            RetryBeforePanelUpdateAsync().Forget();
    }

    private async UniTask RetryBeforePanelUpdateAsync()
    {
        // A document recreated after Update must be bound before the panel processes layout and input.
        _panelRetryScheduled = true;
        await UniTask.Yield(PlayerLoopTiming.PreLateUpdate);
        _panelRetryScheduled = false;
        if (this != null && isActiveAndEnabled && _boundRoot == null)
            RebindDocument();
    }

    private void RebindDocument()
    {
        // RegisterSceneInputRoot can clear focus and synchronously disable and re-enable this component.
        if (_rebinding || !isActiveAndEnabled)
            return;

        if (_document == null)
            _document = GetComponent<UIDocument>();

        VisualElement root = _document != null && _document.isActiveAndEnabled
            ? _document.rootVisualElement
            : null;
        if (root == _boundRoot)
            return;

        _rebinding = true;
        try
        {
            UnbindDocument();
            if (!isActiveAndEnabled || root?.panel == null || _screenManager == null)
                return;

            _boundRoot = root;
            root.RegisterCallback<DetachFromPanelEvent>(OnRootDetached);
            var registration = _screenManager.RegisterSceneInputRoot(root);
            if (_boundRoot != root)
            {
                registration.Dispose();
                return;
            }

            _inputRegistration = registration;
            _tabs = new TabbedMenuController(root, OnTabSelected);
            _playButton = root.Q<Button>("PlayButton");
            _playButton?.RegisterCallback<ClickEvent>(OnPlayButtonClick);

            _binding = new Lifetime();
            _presenter.SubscribeToTabChanges(RenderTab, _binding);
            RenderTab();
        }
        finally
        {
            _rebinding = false;
        }
    }

    private void UnbindDocument()
    {
        _binding?.Dispose();
        _binding = null;
        _boundRoot?.UnregisterCallback<DetachFromPanelEvent>(OnRootDetached);
        _playButton?.UnregisterCallback<ClickEvent>(OnPlayButtonClick);
        _tabs?.Dispose();
        _playButton = null;
        _tabs = null;
        _boundRoot = null;

        var registration = _inputRegistration;
        _inputRegistration = null;
        registration?.Dispose();
    }

    private void OnRootDetached(DetachFromPanelEvent evt)
    {
        if (evt.target != _boundRoot)
            return;

        UnbindDocument();
        SchedulePanelRetry();
    }

    private void OnTabSelected(MainMenuTab tab)
    {
        _presenter.SelectTab(tab);
        RenderTab();
    }

    private void RenderTab() => _tabs?.Render(_presenter.SelectedTab);

    private void OnPlayButtonClick(ClickEvent evt) => _presenter.Play();
}
