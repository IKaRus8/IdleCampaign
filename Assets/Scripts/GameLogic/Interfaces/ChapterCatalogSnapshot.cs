using System;
using System.Collections.Generic;
using System.Linq;

namespace GameLogic.Interfaces
{
    public sealed class ChapterCatalogSnapshot
    {
        public ChapterCatalogSnapshot(IEnumerable<ChapterDefinition> chapters)
        {
            if (chapters == null)
                throw new ArgumentNullException(nameof(chapters));

            var orderedChapters = chapters.ToArray();
            if (orderedChapters.Length == 0)
                throw new ArgumentException("The chapter catalog must contain at least one chapter.", nameof(chapters));

            var chapterIds = new HashSet<string>(StringComparer.Ordinal);
            int previousStart = -1;
            for (int index = 0; index < orderedChapters.Length; index++)
            {
                var chapter = orderedChapters[index];
                if (chapter == null)
                    throw new ArgumentException($"Chapter {index + 1} is missing.", nameof(chapters));
                if (index == 0 && chapter.StartMeters != 0)
                    throw new ArgumentException("The first chapter must start at 0 m.", nameof(chapters));
                if (chapter.StartMeters <= previousStart)
                    throw new ArgumentException($"Chapter '{chapter.ChapterId}' must start after {previousStart} m.",
                        nameof(chapters));
                if (!chapterIds.Add(chapter.ChapterId))
                    throw new ArgumentException($"Chapter ID '{chapter.ChapterId}' is duplicated.", nameof(chapters));

                previousStart = chapter.StartMeters;
            }

            Chapters = Array.AsReadOnly(orderedChapters);
        }

        public IReadOnlyList<ChapterDefinition> Chapters { get; }

        public ChapterDefinition GetChapterAt(int meters)
        {
            if (meters < 0)
                throw new ArgumentOutOfRangeException(nameof(meters));

            for (int index = 1; index < Chapters.Count; index++)
            {
                if (Chapters[index].StartMeters > meters)
                    return Chapters[index - 1];
            }

            return Chapters[Chapters.Count - 1];
        }
    }
}
