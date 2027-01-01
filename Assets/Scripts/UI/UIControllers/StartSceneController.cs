using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UI.Interfaces;
using UI.Services;
using UnityEngine;
using Zenject;

public class StartSceneController : MonoBehaviour
{
    [Inject] private BootInitialization _bootInitialization;
    [Inject] private ISceneLoadService _sceneLoadService;

    private void Start()
    {
        // SceneKernel registers the boot context before this Start runs.
        OpenMenuWhenReadyAsync(destroyCancellationToken).Forget();
    }

    private async UniTask OpenMenuWhenReadyAsync(CancellationToken ownerCancellation)
    {
        try
        {
            await _bootInitialization.EnsureReadyAsync().AttachExternalCancellation(ownerCancellation);
        }
        catch (OperationCanceledException) when (ownerCancellation.IsCancellationRequested)
        {
            return;
        }
        catch (Exception exception)
        {
            if (this != null)
                Debug.LogException(exception, this);
            return;
        }

        if (this != null && isActiveAndEnabled)
            _sceneLoadService.LoadMenuScene();
    }
}
