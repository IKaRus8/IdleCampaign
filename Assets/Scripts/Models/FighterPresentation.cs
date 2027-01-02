using UnityEngine;

namespace Models
{
    internal sealed class FighterPresentation
    {
        public GameObject Instance { get; private set; }

        public FighterPresentation(GameObject instance) => Instance = instance;

        public void Release()
        {
            var instance = Instance;
            Instance = null;
            if (instance != null)
                Object.Destroy(instance);
        }
    }
}
