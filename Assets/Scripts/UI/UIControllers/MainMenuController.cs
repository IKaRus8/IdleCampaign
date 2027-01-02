using System;
using Core.ResourceLoader;
using Core.ScreenManager.Interfaces;
using Cysharp.Threading.Tasks;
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
    private Lifetime _binding;
    private IDisposable _inputRegistration;
    private bool _rebinding;
    private bool _panelRetryScheduled;

    [Inject]
    private void Construct(MainMenuPresenter presenter, IScreenManager screenManager)
    {
        _presenter = presenter;
        _screenManager = screenManager;
    }

    private void OnEnable() => RebindDocument();

    // A UIDocument can recreate its tree while this controller stays enabled.
    private void Update()
    {
        RebindDocument();
        if (_boundRoot == null)
            SchedulePanelRetry();
    }

    private void OnDisable() => UnbindDocument();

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
