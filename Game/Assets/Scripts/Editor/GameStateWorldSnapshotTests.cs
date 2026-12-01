using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class GameStateWorldSnapshotTests
{
    [UnityTest]
    public IEnumerator PartialFallingDroppedAndCollectedRestoreWithoutDuplicateMaterials()
    {
        SavePreference(WorkshopPracticeMode.PreferenceKey, "SnapshotTests.Practice");
        SavePreference("BambooHarvest.StartPreview", "SnapshotTests.Preview");
        EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
        yield return new EnterPlayMode();
        yield return null;
        yield return SceneManager.LoadSceneAsync(SceneTransitionState.WorldSceneName);
        yield return null;
        Assert.That(WorkshopOrder.Current, Is.Not.Null, "Story must initialize before the snapshot integration check.");
        var opening = Object.FindFirstObjectByType<OpeningSequence>();
        if (opening != null) opening.CompleteImmediately();
        WorkshopOrder.Current.SetClockSpeed(WorkshopOrder.ClockSpeed.Paused);
        var bamboo = Object.FindObjectsByType<ChopableBamboo>(FindObjectsSortMode.None).First(b => b.enabled);
        Assert.That(bamboo, Is.Not.Null, "resident bamboo");
        Assert.That(bamboo.gameObject, Is.Not.Null, "bamboo game object");
        string id = bamboo.PersistenceId;
        int bag = GreenBambooBag.Count;
        Assert.That(bamboo.TryChop(bamboo.transform.position), Is.True);
        var partial = bamboo.CaptureSnapshot();
        Assert.That(partial.Chops, Is.EqualTo(1));
        for (int i = bamboo.Chops; i < bamboo.ChopsToFell; i++) bamboo.TryChop(bamboo.transform.position);
        Assert.That(bamboo.CurrentStage, Is.EqualTo(ChopableBamboo.Stage.Falling));
        var falling = bamboo.CaptureSnapshot();
        Assert.That(falling.Stage, Is.EqualTo(ChopableBamboo.Stage.Dropped));
        bamboo.RestoreSnapshot(partial);
        Assert.That(bamboo.CanChop, Is.True);
        Assert.That(bamboo.Chops, Is.EqualTo(1));
        bamboo.RestoreSnapshot(falling);
        bamboo.RestoreSnapshot(falling);
        yield return null;
        Assert.That(bamboo.CanPickup, Is.True);
        Assert.That(bamboo.GetComponentsInChildren<Transform>(true).Count(t => t.name == GreenBambooBag.ItemName), Is.EqualTo(1));
        Assert.That(GreenBambooBag.Count, Is.EqualTo(bag));
        Assert.That(bamboo.TryPickup(bamboo.InteractPoint), Is.True);
        var collected = bamboo.CaptureSnapshot();
        bamboo.RestoreSnapshot(collected);
        Assert.That(bamboo.TryPickup(bamboo.InteractPoint), Is.False);
        Assert.That(GreenBambooBag.Count, Is.EqualTo(bag + 1));
        yield return SceneManager.LoadSceneAsync(SceneTransitionState.HomeSceneName);
        yield return SceneManager.LoadSceneAsync(SceneTransitionState.WorldSceneName);
        yield return null;
        // Do not capture id in a lambda: Unity's test runner cannot restore a pre-EnterPlayMode closure across domain reload.
        bamboo = null;
        foreach (var candidate in Object.FindObjectsByType<ChopableBamboo>(FindObjectsSortMode.None))
            if (candidate.PersistenceId == id) bamboo = candidate;
        Assert.That(bamboo, Is.Not.Null);
        Assert.That(bamboo.CurrentStage, Is.EqualTo(ChopableBamboo.Stage.Collected));
        Assert.That(bamboo.TryPickup(bamboo.InteractPoint), Is.False);
        Assert.That(GreenBambooBag.Count, Is.EqualTo(bag + 1));
        yield return new ExitPlayMode();
    }

    static void SavePreference(string key, string backup)
    {
        SessionState.SetString(backup, SessionState.GetBool(key, false).ToString());
        SessionState.SetBool(key, false);
    }

    static void RestorePreference(string key, string backup)
    {
        if (bool.TryParse(SessionState.GetString(backup, ""), out bool old)) SessionState.SetBool(key, old);
        SessionState.EraseString(backup);
    }

    [UnityTearDown]
    public IEnumerator CleanUp()
    {
        try { if (EditorApplication.isPlaying) yield return new ExitPlayMode(); }
        finally
        {
            RestorePreference(WorkshopPracticeMode.PreferenceKey, "SnapshotTests.Practice");
            RestorePreference("BambooHarvest.StartPreview", "SnapshotTests.Preview");
        }
    }
}
