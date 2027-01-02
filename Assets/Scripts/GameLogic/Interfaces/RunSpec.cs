using System;

namespace GameLogic.Interfaces
{
    public sealed class RunSpec
    {
        public RunSpec(Guid attemptId, ChapterCatalogSnapshot chapters)
        {
            if (attemptId == Guid.Empty)
                throw new ArgumentException("A run must have an attempt ID.", nameof(attemptId));

            AttemptId = attemptId;
            Chapters = chapters ?? throw new ArgumentNullException(nameof(chapters));
        }

        public Guid AttemptId { get; }
        public ChapterCatalogSnapshot Chapters { get; }
        public ChapterDefinition StartChapter => Chapters.Chapters[0];
        public string PlayerKey => "DogPBR";
    }
}
