using System;
using Core.Events.Interfaces;
using Core.ResourceLoader.Interfaces;
using Cysharp.Threading.Tasks;
using UI.Interfaces;
using UnityEngine;

namespace UI.UIController
{
    public enum MainMenuTab
    {
        Home,
        Store,
        Squad
    }

    public readonly struct MainMenuTabChanged
    {
        public MainMenuPresenter Menu { get; }

        internal MainMenuTabChanged(MainMenuPresenter menu) => Menu = menu;
    }

    public sealed class MainMenuPresenter
    {
        private readonly ISceneLoadService _sceneLoadService;
        private readonly IEventBus _events;

        public MainMenuPresenter(ISceneLoadService sceneLoadService, IEventBus events)
        {
            _sceneLoadService = sceneLoadService;
            _events = events;
        }

        public MainMenuTab SelectedTab { get; private set; } = MainMenuTab.Home;

        public void Play() => _sceneLoadService.LoadLevelSceneAsync().Forget();

        internal void SubscribeToTabChanges(Action render, ILifetime lifetime)
        {
            _events.Subscribe<MainMenuTabChanged>(change =>
            {
                if (change.Menu == this)
                    render();
            }, lifetime);
        }

        internal void SelectTab(MainMenuTab tab)
        {
            if (SelectedTab == tab)
                return;

            SelectedTab = tab;
            try
            {
                _events.Publish(new MainMenuTabChanged(this));
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }
    }
}
