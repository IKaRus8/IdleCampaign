using System.Threading;
using Cysharp.Threading.Tasks;
using UI.Interfaces;
using UnityEngine;
using Zenject;

public class StartSceneController : MonoBehaviour
{
    [Inject] private ISceneLoadService _sceneLoadService;

    private bool _started;
    private CancellationTokenSource _beforeMenuLoad;

    private void Start()
    {
        // SceneKernel registers the Boot context before this Start runs.
        _started = true;
        RequestMenu();
    }

    private void OnEnable()
    {
        if (_started)
            RequestMenu();
    }

    private void RequestMenu()
    {
        _beforeMenuLoad = new CancellationTokenSource();
        _sceneLoadService.LoadMenuSceneAsync(_beforeMenuLoad.Token).Forget();
    }

    private void OnDisable()
    {
        var request = _beforeMenuLoad;
        _beforeMenuLoad = null;
        request?.Cancel();
        request?.Dispose();
    }
}
