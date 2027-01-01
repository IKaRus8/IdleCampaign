using System;
using System.Threading;
using Core.Events.Interfaces;
using Core.ResourceLoader;
using Core.ScreenManager.Interfaces;
using Cysharp.Threading.Tasks;
using UI.Services;
using UnityEngine;
using Zenject;

public class InitGameSceneController : MonoBehaviour
{
    public GameObject LoadPanel;

    private RoadLoadingState _loading;
    private IEventBus _events;
    private IScreenManager _screens;
    private Lifetime _binding;
    private IDisposable _inputBlock;
    private bool _started;

    [Inject]
    private void Construct(RoadLoadingState loading, IEventBus events, IScreenManager screens)
    {
        _events = events;
        _screens = screens;
        _loading = loading;
    }

    // SceneContext injects before the ScreensContainer initializes its input barrier in Awake.
    private void Start()
    {
        _started = true;
        Bind();
    }

    private void OnEnable()
    {
        if (_started)
            Bind();
    }

    private void OnDisable()
    {
        var binding = _binding;
        _binding = null;
        binding?.Dispose();
        HidePanel();
    }

    private void Bind()
    {
        var binding = new Lifetime();
        var token = binding.CancellationToken;
        _binding = binding;
        _events.Subscribe<RoadLoadingChanged>(OnLoadingChanged, binding);
        Render();

        if (binding.IsOngoing && _loading.Status == RoadLoadingStatus.Loading)
            ObserveCompletionAsync(token).Forget();
    }

    private void OnLoadingChanged(RoadLoadingChanged change)
    {
        if (change.State == _loading)
            Render();
    }

    private async UniTask ObserveCompletionAsync(CancellationToken token)
    {
        // The bus may stop dispatching before this view sees the notification.
        await _loading.Completion.AttachExternalCancellation(token).SuppressCancellationThrow();
        if (!token.IsCancellationRequested)
            Render();
    }

    private void Render()
    {
        if (_binding == null || _loading.Status != RoadLoadingStatus.Loading)
        {
            HidePanel();
            return;
        }

        if (_inputBlock == null)
        {
            var binding = _binding;
            var block = _screens.AcquireInputBlock();
            // Clearing focus in Core can synchronously disable this view.
            if (_binding != binding || _loading.Status != RoadLoadingStatus.Loading)
            {
                block.Dispose();
                return;
            }
            _inputBlock = block;
        }

        LoadPanel.SetActive(true);
    }

    private void HidePanel()
    {
        var block = _inputBlock;
        _inputBlock = null;
        if (LoadPanel != null)
            LoadPanel.SetActive(false);
        block?.Dispose();
    }
}
