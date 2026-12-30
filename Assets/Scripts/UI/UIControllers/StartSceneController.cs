using UI.Interfaces;
using UnityEngine;
using Zenject;

public class StartSceneController : MonoBehaviour
{
    [Inject] private ISceneLoadService _sceneLoadService;

    private void Start()
    {
        // SceneKernel registers the boot context before this Start runs.
        _sceneLoadService.LoadMenuScene();
    }
}