using System;
using GameLogic.Interfaces;

namespace GameLogic.Configuration
{
    public sealed class ChapterCatalogSource : IChapterCatalogSource
    {
        private readonly ChapterCatalogAsset _catalog;

        public ChapterCatalogSource(ChapterCatalogAsset catalog) => _catalog = catalog;

        public ChapterCatalogSnapshot CreateSnapshot()
        {
            if (_catalog == null)
                throw new InvalidOperationException("Assign a chapter catalog to ProjectInstaller before starting a run.");

            return _catalog.CreateSnapshot();
        }
    }
}
