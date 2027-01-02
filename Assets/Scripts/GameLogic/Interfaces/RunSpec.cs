using System;

namespace GameLogic.Interfaces
{
    public sealed class RunSpec
    {
        public RunSpec(Guid attemptId, ChapterCatalogSnapshot chapters, CombatCatalogSnapshot combat)
        {
            if (attemptId == Guid.Empty)
                throw new ArgumentException("A run must have an attempt ID.", nameof(attemptId));

            AttemptId = attemptId;
            Chapters = chapters ?? throw new ArgumentNullException(nameof(chapters));
            Combat = combat ?? throw new ArgumentNullException(nameof(combat));
        }

        public Guid AttemptId { get; }
        public ChapterCatalogSnapshot Chapters { get; }
        public ChapterDefinition StartChapter => Chapters.Chapters[0];
        public CombatCatalogSnapshot Combat { get; }
    }
}
