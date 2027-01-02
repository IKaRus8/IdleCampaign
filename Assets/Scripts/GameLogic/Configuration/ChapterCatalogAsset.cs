using System;
using System.Linq;
using GameLogic.Interfaces;
using UnityEngine;

namespace GameLogic.Configuration
{
    [CreateAssetMenu(menuName = "IdleCampaign/Chapter Catalog", fileName = "ChapterCatalog")]
    public sealed class ChapterCatalogAsset : ScriptableObject
    {
        [Serializable]
        private sealed class ChapterRow
        {
            [SerializeField] private string _chapterId;
            [SerializeField] private string _regionId;
            [SerializeField] private int _startMeters;

            public ChapterDefinition ToDefinition() => new(_chapterId, _regionId, _startMeters);
        }

        [SerializeField] private ChapterRow[] _chapters = Array.Empty<ChapterRow>();

        internal ChapterCatalogSnapshot CreateSnapshot() =>
            new(_chapters.Select(row => row?.ToDefinition()));
    }
}
