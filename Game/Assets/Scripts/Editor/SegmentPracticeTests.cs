#if UNITY_EDITOR
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine.SceneManagement;

public sealed class SegmentPracticeTests
{
    [Test]
    public void CatalogHasUniqueRestorableEntriesAndPlayableScenes()
    {
        var keys = new HashSet<string>();
        var days = new HashSet<int>();
        foreach (var entry in SegmentPractice.Entries)
        {
            Assert.That(keys.Add(entry.Key), Is.True, entry.Key);
            Assert.That(SegmentPractice.Find(entry.Key), Is.SameAs(entry));
            Assert.That(entry.Day, Is.InRange(1, 5), entry.Key);
            Assert.That(SceneUtility.GetBuildIndexByScenePath(entry.ScenePath), Is.GreaterThanOrEqualTo(0), entry.Key);
            days.Add(entry.Day);
        }
        Assert.That(days, Is.EquivalentTo(new[] { 1, 2, 3, 4, 5 }));
        Assert.That(SegmentPractice.Find("已移除的环节"), Is.Null);
    }
}
#endif
