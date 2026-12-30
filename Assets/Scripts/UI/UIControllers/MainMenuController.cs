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
    private TabbedMenuController _tabbedMenuController;
    private ISceneLoadService _sceneLoadService;

    [Inject]
    void Construct(ISceneLoadService sceneLoadService)
    {
        _sceneLoadService = sceneLoadService;
    }

    private void OnEnable() => RebindDocument();

    // A UIDocument can recreate its tree while this controller stays enabled.
    private void Update() => RebindDocument();

    private void OnDisable() => UnbindDocument();

    private void RebindDocument()
    {
        if (_document == null)
            _document = GetComponent<UIDocument>();

        VisualElement root = _document != null && _document.isActiveAndEnabled
            ? _document.rootVisualElement
            : null;
        if (root == _boundRoot)
            return;

        UnbindDocument();
        if (root == null)
            return;

        _boundRoot = root;
        _tabbedMenuController = new(root);
        _playButton = root.Q<Button>("PlayButton");
        if (_playButton != null)
            _playButton.RegisterCallback<ClickEvent>(OnPlayButtonClick);
        else
            Debug.Log("PlayButton null!");
    }

    private void UnbindDocument()
    {
        _playButton?.UnregisterCallback<ClickEvent>(OnPlayButtonClick);
        _tabbedMenuController?.UnregisterTabCallbacks();
        _playButton = null;
        _tabbedMenuController = null;
        _boundRoot = null;
    }

    private void OnPlayButtonClick(ClickEvent evt)
    {
        _sceneLoadService.LoadLevelScene();
    }
}
