using System.Linq;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class GuidancePolishTests
{
    const string WorldScenePath = "Assets/Scenes/WorldScene.unity";

    [Test]
    public void GeneratedMapGuidanceUsesExistingSystemsAndAssets()
    {
        Scene scene = EditorSceneManager.OpenScene(WorldScenePath, OpenSceneMode.Single);
        Assert.That(GuidancePolishSetup.Validate(scene), Does.Contain("5 个路牌").And.Contain("4 段边界碰撞"));

        GameObject root = GameObject.Find(GuidancePolishSetup.GuidanceRootName);
        Assert.That(root, Is.Not.Null);
        var signs = root.GetComponentsInChildren<VillageSignpostDialogue>(true);
        Assert.That(signs.Length, Is.EqualTo(5));
        Assert.That(signs.Select(sign => sign.name).Distinct().Count(), Is.EqualTo(signs.Length));
        Assert.That(signs.All(sign => sign.GetComponent<NpcDialogueInteraction>() != null &&
            sign.GetComponent<NpcCharacter>() != null), Is.True);
        Assert.That(signs.Single(sign => sign.name == "村口路牌").DirectionInformation,
            Does.Contain("西南").And.Contain("舅舅家"));

        Transform forest = root.transform.Find(GuidancePolishSetup.BoundaryRootName);
        Assert.That(forest.childCount, Is.EqualTo(30));
        var existingMeshes = new HashSet<Mesh>(Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,
            FindObjectsSortMode.None).Where(item => item.name.StartsWith("村外地形"))
            .SelectMany(item => item.GetComponentsInChildren<MeshFilter>(true)).Select(filter => filter.sharedMesh));
        Assert.That(forest.GetComponentsInChildren<MeshFilter>(true).All(filter => existingMeshes.Contains(filter.sharedMesh)), Is.True);

        Transform collisionRoot = root.transform.Find(GuidancePolishSetup.CollisionRootName);
        var boundaries = collisionRoot.GetComponentsInChildren<BoxCollider>(true);
        Assert.That(boundaries.Length, Is.EqualTo(4));
        BoxCollider north = boundaries.Single(item => item.name == "北边界");
        Assert.That(north.transform.position.z, Is.EqualTo(112f).Within(.01f));
        Assert.That(north.size.x, Is.GreaterThan(250f));
    }
}
