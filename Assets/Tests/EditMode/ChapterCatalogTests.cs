using System;
using GameLogic.Configuration;
using GameLogic.Interfaces;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace IdleCampaign.Tests.EditMode
{
    public class ChapterCatalogTests
    {
        private ChapterCatalogAsset _asset;
        private ChapterCatalogSource _source;

        [SetUp]
        public void SetUp()
        {
            _asset = ScriptableObject.CreateInstance<ChapterCatalogAsset>();
            _source = new ChapterCatalogSource(_asset);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_asset);

        [Test]
        public void MissingAssetFailsWhenCreatingSnapshot()
        {
            var source = new ChapterCatalogSource(null);
            Assert.That(() => source.CreateSnapshot(),
                Throws.TypeOf<InvalidOperationException>().With.Message.Contains("chapter catalog"));
        }

        [Test]
        public void EmptyAssetFailsWhenCreatingSnapshot()
        {
            Assert.That(() => _source.CreateSnapshot(),
                Throws.TypeOf<ArgumentException>().With.Message.Contains("at least one chapter"));
        }

        [Test]
        public void FirstMarkMustBeZero()
        {
            SetChapters(("first", "forest", 1));
            Assert.That(() => _source.CreateSnapshot(),
                Throws.TypeOf<ArgumentException>().With.Message.Contains("first chapter must start at 0 m"));
        }

        [Test]
        public void FollowingMarksMustIncreaseInAuthoredOrder()
        {
            SetChapters(("first", "forest", 0), ("second", "desert", 400), ("third", "mountains", 400));
            Assert.That(() => _source.CreateSnapshot(),
                Throws.TypeOf<ArgumentException>().With.Message.Contains("must start after 400 m"));

            SetChapters(("first", "forest", 0), ("second", "desert", 900), ("third", "mountains", 400));
            Assert.That(() => _source.CreateSnapshot(),
                Throws.TypeOf<ArgumentException>().With.Message.Contains("must start after 900 m"));
        }

        [Test]
        public void DuplicateChapterIdIsRejected()
        {
            SetChapters(("same", "forest", 0), ("same", "desert", 400));
            Assert.That(() => _source.CreateSnapshot(),
                Throws.TypeOf<ArgumentException>().With.Message.Contains("Chapter ID 'same' is duplicated"));
        }

        [Test]
        public void BlankChapterIdIsRejected()
        {
            SetChapters((" ", "forest", 0));
            Assert.That(() => _source.CreateSnapshot(),
                Throws.TypeOf<ArgumentException>().With.Message.Contains("must have an ID"));
        }

        [Test]
        public void BlankRegionIdIsRejected()
        {
            SetChapters(("first", "", 0));
            Assert.That(() => _source.CreateSnapshot(),
                Throws.TypeOf<ArgumentException>().With.Message.Contains("must have a region ID"));
        }

        [Test]
        public void ChapterChangesAtEachMarkAndLastChapterHasNoEnd()
        {
            SetExampleChapters();
            var snapshot = _source.CreateSnapshot();

            Assert.That(snapshot.GetChapterAt(0).ChapterId, Is.EqualTo("first"));
            Assert.That(snapshot.GetChapterAt(399).ChapterId, Is.EqualTo("first"));
            Assert.That(snapshot.GetChapterAt(400).ChapterId, Is.EqualTo("second"));
            Assert.That(snapshot.GetChapterAt(899).RegionId, Is.EqualTo("desert"));
            Assert.That(snapshot.GetChapterAt(900).ChapterId, Is.EqualTo("third"));
            Assert.That(snapshot.GetChapterAt(int.MaxValue).StartMeters, Is.EqualTo(900));
        }

        [Test]
        public void RunKeepsItsSnapshotWhenTheAssetIsEdited()
        {
            SetExampleChapters();
            var snapshot = _source.CreateSnapshot();
            var attemptId = Guid.NewGuid();
            var catalog = AssetDatabase.LoadAssetAtPath<CombatCatalogAsset>("Assets/Settings/Campaign/CombatCatalog.asset");
            var combat = new CombatCatalogSource(catalog).CreateSnapshot();
            var run = new RunSpec(attemptId, snapshot, combat);

            SetChapters(("different", "coast", 0), ("second", "desert", 500));

            Assert.That(run.AttemptId, Is.EqualTo(attemptId));
            Assert.That(run.Combat, Is.SameAs(combat));
            Assert.That(run.Chapters, Is.SameAs(snapshot));
            Assert.That(run.StartChapter.ChapterId, Is.EqualTo("first"));
            Assert.That(run.Chapters.GetChapterAt(400).ChapterId, Is.EqualTo("second"));
            Assert.That(_source.CreateSnapshot().GetChapterAt(400).ChapterId, Is.EqualTo("different"));
        }

        [Test]
        public void NegativeDistanceIsRejected()
        {
            SetExampleChapters();
            var snapshot = _source.CreateSnapshot();

            Assert.That(() => snapshot.GetChapterAt(-1), Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        private void SetExampleChapters() =>
            SetChapters(("first", "forest", 0), ("second", "desert", 400), ("third", "mountains", 900));

        private void SetChapters(params (string chapterId, string regionId, int meters)[] definitions)
        {
            using var serialized = new SerializedObject(_asset);
            var chapters = serialized.FindProperty("_chapters");
            chapters.arraySize = definitions.Length;

            for (int index = 0; index < definitions.Length; index++)
            {
                var chapter = chapters.GetArrayElementAtIndex(index);
                var definition = definitions[index];
                chapter.FindPropertyRelative("_chapterId").stringValue = definition.chapterId;
                chapter.FindPropertyRelative("_regionId").stringValue = definition.regionId;
                chapter.FindPropertyRelative("_startMeters").intValue = definition.meters;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
