using System;

namespace GameLogic.Interfaces
{
    public sealed class ChapterDefinition
    {
        public ChapterDefinition(string chapterId, string regionId, int startMeters)
        {
            if (string.IsNullOrWhiteSpace(chapterId))
                throw new ArgumentException("A chapter must have an ID.", nameof(chapterId));
            if (string.IsNullOrWhiteSpace(regionId))
                throw new ArgumentException($"Chapter '{chapterId}' must have a region ID.", nameof(regionId));
            if (startMeters < 0)
                throw new ArgumentOutOfRangeException(nameof(startMeters), "A chapter cannot start before 0 m.");

            ChapterId = chapterId;
            RegionId = regionId;
            StartMeters = startMeters;
        }

        public string ChapterId { get; }
        public string RegionId { get; }
        public int StartMeters { get; }
    }
}
