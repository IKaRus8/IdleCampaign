using Cysharp.Threading.Tasks;
using UI.Interfaces;
using UnityEngine;
using UnityEngine.UIElements;
using Zenject;

namespace UI.UIController
{
    public sealed class RunLoadingOverlay : MonoBehaviour
    {
        [SerializeField] private UIDocument _document;

        private ISceneLoadService _sceneLoads;
        private VisualElement _root;
        private VisualElement _safeArea;
        private Label _message;
        private Button _retry;
        private Button _backToMenu;
        private Button _cancel;
        private SceneTransitionSnapshot _displayed;
        private Rect _lastSafeArea;
        private Vector2Int _lastScreenSize;

        [Inject]
        private void Construct(ISceneLoadService sceneLoads) => _sceneLoads = sceneLoads;

        private void OnEnable()
        {
            _sceneLoads.Changed += OnTransitionChanged;
            RenderCurrent();
        }

        private void OnDisable()
        {
            _sceneLoads.Changed -= OnTransitionChanged;
            Hide();
        }

        private void OnTransitionChanged(SceneTransitionSnapshot _) => RenderCurrent();

        // The panel can recreate its tree, and the device safe area can change while open.
        private void Update()
        {
            if (_sceneLoads.Current.Phase != SceneTransitionPhase.Idle)
                RenderCurrent();
        }

        private void RenderCurrent()
        {
            if (!isActiveAndEnabled)
                return;

            var snapshot = _sceneLoads.Current;
            if (snapshot.Phase == SceneTransitionPhase.Idle)
            {
                Hide();
                return;
            }

            if (!_document.gameObject.activeSelf)
                _document.gameObject.SetActive(true);

            var root = _document.rootVisualElement;
            if (_root != root)
            {
                Unbind();
                _root = root;
                _safeArea = root.Q("RunLoadingSafeArea");
                _message = root.Q<Label>("RunLoadingMessage");
                _retry = root.Q<Button>("RetryButton");
                _backToMenu = root.Q<Button>("BackToMenuButton");
                _cancel = root.Q<Button>("CancelButton");
                _retry.clicked += Retry;
                _backToMenu.clicked += BackToMenu;
                _cancel.clicked += Cancel;
            }

            UpdateSafeArea();
            if (ReferenceEquals(_displayed, snapshot))
                return;

            _displayed = snapshot;
            _message.text = snapshot.Phase switch
            {
                SceneTransitionPhase.LoadingRoad => "Loading…",
                SceneTransitionPhase.Failed => snapshot.Reason,
                _ => "Loading menu…"
            };

            SetActionVisible(_retry, snapshot.CanRetry);
            SetActionVisible(_backToMenu, snapshot.CanGoBackToMenu);
            SetActionVisible(_cancel, snapshot.CanCancel);

            VisualElement initialFocus = snapshot.CanRetry ? _retry
                : snapshot.CanGoBackToMenu ? _backToMenu
                : snapshot.CanCancel ? _cancel
                : root.Q("RunLoadingOverlay");
            root.schedule.Execute(() =>
            {
                if (_root == root && IsCurrent(snapshot))
                    initialFocus.Focus();
            });
        }

        private static void SetActionVisible(Button button, bool visible)
        {
            if (!visible)
            {
                // End a pointer press that started on an action from the previous state.
                for (var pointerId = 0; pointerId < PointerId.maxPointers; pointerId++)
                {
                    if (button.HasPointerCapture(pointerId))
                        button.ReleasePointer(pointerId);
                }
            }

            button.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void UpdateSafeArea()
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            var area = Screen.safeArea;
            if (size == _lastScreenSize && area == _lastSafeArea)
                return;

            _lastScreenSize = size;
            _lastSafeArea = area;
            _safeArea.style.left = Length.Percent(100f * area.xMin / size.x);
            _safeArea.style.right = Length.Percent(100f * (size.x - area.xMax) / size.x);
            _safeArea.style.top = Length.Percent(100f * (size.y - area.yMax) / size.y);
            _safeArea.style.bottom = Length.Percent(100f * area.yMin / size.y);
        }

        private void Retry()
        {
            var snapshot = _displayed;
            if (IsCurrent(snapshot) && snapshot.CanRetry)
                _sceneLoads.RetryAsync(snapshot.TransitionId).Forget();
        }

        private void BackToMenu()
        {
            var snapshot = _displayed;
            if (IsCurrent(snapshot) && snapshot.CanGoBackToMenu)
                _sceneLoads.BackToMenuAsync(snapshot.TransitionId).Forget();
        }

        private void Cancel()
        {
            var snapshot = _displayed;
            if (IsCurrent(snapshot) && snapshot.CanCancel)
                _sceneLoads.CancelAsync(snapshot.TransitionId).Forget();
        }

        private bool IsCurrent(SceneTransitionSnapshot snapshot) =>
            isActiveAndEnabled && snapshot != null && ReferenceEquals(snapshot, _sceneLoads.Current);

        private void Hide()
        {
            Unbind();
            _document.gameObject.SetActive(false);
        }

        private void Unbind()
        {
            if (_root == null)
                return;

            _retry.clicked -= Retry;
            _backToMenu.clicked -= BackToMenu;
            _cancel.clicked -= Cancel;
            _root = null;
            _safeArea = null;
            _message = null;
            _retry = null;
            _backToMenu = null;
            _cancel = null;
            _displayed = null;
            _lastScreenSize = default;
        }
    }
}
