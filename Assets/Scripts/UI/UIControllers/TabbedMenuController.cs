using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace UI.UIController
{
    internal sealed class TabbedMenuController : IDisposable
    {
        private const string SelectedTabClass = "currentlySelectedTab";
        private const string HiddenContentClass = "unselectedContent";

        private readonly Action<MainMenuTab> _selectTab;
        private readonly List<(MainMenuTab Tab, Button Button, VisualElement Content)> _tabs = new();

        public TabbedMenuController(VisualElement root, Action<MainMenuTab> selectTab)
        {
            _selectTab = selectTab;
            foreach (MainMenuTab tab in Enum.GetValues(typeof(MainMenuTab)))
            {
                var button = root.Q<Button>(tab + "Tab");
                var content = root.Q(tab + "Content");
                if (button == null || content == null)
                    continue;

                _tabs.Add((tab, button, content));
                button.RegisterCallback<ClickEvent, MainMenuTab>(OnTabClick, tab);
            }
        }

        public void Render(MainMenuTab selectedTab)
        {
            foreach (var (tab, button, content) in _tabs)
            {
                bool selected = tab == selectedTab;
                button.EnableInClassList(SelectedTabClass, selected);
                content.EnableInClassList(HiddenContentClass, !selected);
            }
        }

        public void Dispose()
        {
            foreach (var (_, button, _) in _tabs)
                button.UnregisterCallback<ClickEvent, MainMenuTab>(OnTabClick);
        }

        private void OnTabClick(ClickEvent evt, MainMenuTab tab) => _selectTab(tab);
    }
}
