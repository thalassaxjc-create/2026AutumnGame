using System.Linq;
using NUnit.Framework;
using UnityEngine;

public sealed class VillagerVisualTests
{
    [TestCase("VillageGrandpa")]
    [TestCase("Uncle")]
    [TestCase("XiaoPi")]
    [TestCase("Dog")]
    [TestCase("AuntLi")]
    [TestCase("NightTrader")]
    [TestCase("OfficialSteward")]
    [TestCase("Blacksmith")]
    [TestCase("TeaOwner")]
    [TestCase("GoodsMerchant")]
    [TestCase("Ailin")]
    [TestCase("LaoZhou")]
    public void VisualHasBoundMeshAndBothDialogueStates(string id)
    {
        var prefab = Resources.Load<GameObject>("Villagers/" + id);
        Assert.That(prefab, Is.Not.Null, id);
        Assert.That(prefab.GetComponentsInChildren<Collider>(true), Is.Empty,
            "Movement blocking and interaction belong to the existing world object.");

        var skin = prefab.GetComponentInChildren<SkinnedMeshRenderer>();
        Assert.That(skin, Is.Not.Null);
        Assert.That(skin.sharedMaterial.mainTexture, Is.Not.Null);
        Assert.That(skin.bones, Is.Not.Empty);
        Assert.That(skin.bones.Length, Is.EqualTo(skin.sharedMesh.bindposeCount));
        Assert.That(skin.bones.All(b => b != null), Is.True);
        if (id == "AuntLi") Assert.That(skin.bones.Length, Is.EqualTo(38));
        if (id == "Dog") Assert.That(skin.bones.Any(b => b.name == "head"), Is.True);

        var animator = prefab.GetComponent<Animator>();
        Assert.That(animator, Is.Not.Null);
        Assert.That(animator.applyRootMotion, Is.False);
        var controller = animator.runtimeAnimatorController as UnityEditor.Animations.AnimatorController;
        Assert.That(controller, Is.Not.Null);
        Assert.That(controller.parameters.Any(p => p.name == "Talking"
            && p.type == AnimatorControllerParameterType.Bool), Is.True);
        if (id == "Ailin")
            Assert.That(controller.parameters.Any(p => p.name == "Walking"
                && p.type == AnimatorControllerParameterType.Bool), Is.True);
        var states = id == "Ailin" ? new[] { "Idle", "Talk", "Walk" } : new[] { "Idle", "Talk" };
        foreach (var state in states)
        {
            var clip = controller.animationClips.Single(c => c.name == state);
            Assert.That(clip.isLooping, Is.True, state);
            Assert.That(clip.length, Is.GreaterThan(0f), state);
        }
    }

    [TestCase("MadamXu")]
    [TestCase("AhWang")]
    [TestCase("Clerk")]
    [TestCase("Collector")]
    public void StreetVisitorHasRigAndMatchingClips(string id)
    {
        string path = $"StreetVisitors/{id}/{id}";
        var visitor = Resources.Load<GameObject>(path + "_Bound");
        var coat = Resources.Load<Material>("StreetVisitors/StreetDyes");
        var controller = Resources.Load<UnityEditor.Animations.AnimatorController>(path);
        Assert.That(visitor && coat && coat.mainTexture && controller, Is.True, id);
        Assert.That(UnityEditor.ShaderUtil.ShaderHasError(coat.shader), Is.False);
        Assert.That(visitor.GetComponentsInChildren<Collider>(true), Is.Empty);
        var skin = visitor.GetComponentInChildren<SkinnedMeshRenderer>(true);
        Assert.That(skin && skin.sharedMesh && skin.sharedMesh.HasVertexAttribute(
            UnityEngine.Rendering.VertexAttribute.TexCoord1), Is.True);
        Assert.That(skin.bones.Length, Is.EqualTo(skin.sharedMesh.bindposeCount).And.Positive);
        Assert.That(skin.bones.All(b => b != null), Is.True);
        Assert.That(controller.parameters.Any(p => p.name == "Talking"
            && p.type == AnimatorControllerParameterType.Bool), Is.True);
        foreach (string state in new[] { "Idle", "Talk" })
        {
            var clip = controller.animationClips.Single(c => c && c.name == state);
            Assert.That(clip.isLooping && clip.length > 0f, Is.True);
            Assert.That(UnityEditor.AssetDatabase.GetAssetPath(clip), Is.EqualTo(
                UnityEditor.AssetDatabase.GetAssetPath(visitor)));
        }
    }
}
