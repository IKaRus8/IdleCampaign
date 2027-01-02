using System;
using GameLogic.Interfaces;

namespace GameLogic.Configuration
{
    public sealed class CombatCatalogSource : ICombatCatalogSource
    {
        private readonly CombatCatalogAsset _catalog;

        public CombatCatalogSource(CombatCatalogAsset catalog) => _catalog = catalog;

        public CombatCatalogSnapshot CreateSnapshot()
        {
            if (_catalog == null)
                throw new InvalidOperationException("Assign a combat catalog to ProjectInstaller before starting a run.");

            return _catalog.CreateSnapshot();
        }
    }
}
