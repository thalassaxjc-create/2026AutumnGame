using System;
using System.IO;
using NUnit.Framework;
using UnityEngine.SceneManagement;

public sealed class LegacySceneToolSafetyTests
{
    [Test]
    public void HistoricalRebuildersRejectBeforeChangingScenesOrBuildSettings()
    {
        string[] paths =
        {
            "Assets/Scenes/WorldScene.unity",
            "Assets/Scenes/WorkshopScene.unity",
            "Assets/Scenes/HomeScene.unity",
            "ProjectSettings/EditorBuildSettings.asset"
        };
        var before = new byte[paths.Length][];
        for (int i = 0; i < paths.Length; i++) before[i] = File.ReadAllBytes(paths[i]);
        var active = SceneManager.GetActiveScene();
        bool wasDirty = active.isDirty;

        Func<string>[] actions =
        {
            WhiteboxSceneSetup.SetupPhaseOne,
            WorldWhiteboxBuilder.BuildWorldMap,
            WorkshopWhiteboxBuilder.BuildWorkshop,
            HomeWhiteboxBuilder.BuildHome,
            SceneTransitionSetup.ConfigureTransitions
        };
        foreach (var action in actions)
        {
            var error = Assert.Throws<InvalidOperationException>(() => action());
            Assert.That(error.Message, Does.Contain("正式场景").And.Contain("已停用"));
            Assert.That(SceneManager.GetActiveScene().handle, Is.EqualTo(active.handle));
            Assert.That(active.isDirty, Is.EqualTo(wasDirty));
        }
        Action[] artActions = { CurtainVillageArt.VillageArtSetup.Apply, CurtainVillageArt.CourtyardHouseSetup.Apply };
        foreach (var action in artActions)
        {
            var error = Assert.Throws<InvalidOperationException>(() => action());
            Assert.That(error.Message, Does.Contain("正式场景").And.Contain("已停用"));
            Assert.That(SceneManager.GetActiveScene().handle, Is.EqualTo(active.handle));
            Assert.That(active.isDirty, Is.EqualTo(wasDirty));
        }
        for (int i = 0; i < paths.Length; i++)
            Assert.That(File.ReadAllBytes(paths[i]), Is.EqualTo(before[i]), paths[i]);
    }
}
