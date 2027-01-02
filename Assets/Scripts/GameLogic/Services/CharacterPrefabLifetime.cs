using Core.ResourceLoader;
using UnityEngine;

namespace GameLogic.Services
{
    internal sealed class CharacterPrefabLifetime : MonoBehaviour
    {
        private Lifetime _lifetime;

        internal void Hold(Lifetime lifetime)
        {
            _lifetime = lifetime;
        }

        private void OnDestroy()
        {
            _lifetime?.Dispose();
        }
    }
}
