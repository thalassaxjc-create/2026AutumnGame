using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class VillageCollisionTests
{
    [Test]
    public void SavedSolidsFollowTrunksWallsAndOpenSheds()
    {
        EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
        Physics.SyncTransforms();
        var stand = GameObject.Find("可编辑乔木").transform;
        var trunks = stand.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled && r.name == "树干").ToArray();
        Assert.IsNotEmpty(trunks);
        foreach (var r in trunks)
        {
            var tree = r.transform.parent;
            // A copied tree can itself have another tree nested under it.
            var solid = tree.GetComponentsInChildren<Collider>().Single(c => c.enabled && !c.isTrigger &&
                (c.transform == tree || c.transform.parent == tree && c.name == "树干碰撞"));
            Assert.IsTrue(solid.bounds.Contains(r.transform.position + Vector3.up * .22f), tree.name);
            Assert.AreEqual(0, tree.Find("树冠").GetComponentsInChildren<Collider>().Length);
        }

        var walls = Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)
            .Where(f => f.sharedMesh && f.GetComponent<MeshRenderer>() && f.GetComponent<MeshRenderer>().enabled).ToArray();
        foreach (var f in walls)
        {
            if (f.sharedMesh.name is "SQ_01_Plaster" or "Bicycle")
                Assert.IsTrue(f.GetComponent<BoxCollider>().enabled, f.name);
            if (f.sharedMesh.name != "shed_Frame") continue;
            var posts = f.GetComponents<BoxCollider>();
            Assert.AreEqual(3, posts.Length);
            foreach (var post in posts)
                Assert.IsFalse(new Bounds(post.center, post.size).Contains(Vector3.up), "棚下要留出通路");
        }
        Assert.AreEqual(3, Object.FindObjectsByType<DoorTransition>(FindObjectsSortMode.None).Length);
    }

    [Test]
    public void ApproachingDoorsKeepsFacadeSolidAndReversingFadeIsContinuous()
    {
        EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
        var camera = Camera.main;
        var follow = camera.GetComponent<CameraFollow>();
        var body = follow.Target.GetComponent<CharacterController>();
        var initial = follow.Target.position;
        var eye = camera.transform.position;
        var rotation = camera.transform.rotation;
        var roof = GameObject.Find("ShaiQiu").transform.Find("SQ_02_RoofTile").GetComponent<MeshRenderer>();
        var original = roof.sharedMaterial;
        var workshop = GameObject.Find("House_Clean_Closed").GetComponent<MeshRenderer>();
        var shopMaterial = workshop.sharedMaterial;
        var hall = GameObject.Find("V4_Roofs").GetComponent<MeshRenderer>();
        var hallMaterial = hall.sharedMaterial;
        var block = new MaterialPropertyBlock();
        using var rig = new VillageLighting(camera);
        void Move(Vector3 point)
        {
            follow.Target.position = point;
            follow.SnapToTarget();
        }
        float Advance(float seconds)
        {
            rig.UpdateSightline(seconds);
            if (roof.sharedMaterial == original) return 1;
            roof.GetPropertyBlock(block);
            return block.GetColor("_BaseColor").a;
        }
        try
        {
            body.enabled = false;
            Move(new Vector3(-49.40f, 3.47f, 7.61f));
            Advance(1);
            Assert.AreSame(hallMaterial, hall.sharedMaterial, "堂屋正门");
            Move(new Vector3(-74.04f, 1.1f, 10.83f));
            Advance(1);
            Assert.AreSame(shopMaterial, workshop.sharedMaterial, "工坊正门");
            Move(new Vector3(-35.35f, 3.36f, 22.1f));
            Assert.AreEqual(1, Advance(1), "晒秋楼门前");
            var behind = new Vector3(-34.95f, 3.27f, 32.12f);
            Move(behind);
            float first = Advance(.1f);
            float halfway = Advance(.14f);
            Assert.That(first, Is.InRange(.85f, .999f));
            Assert.That(halfway, Is.InRange(.65f, first - .05f));
            Move(initial);
            Assert.That(Advance(.1f), Is.InRange(halfway + .01f, .99f));
            Move(behind);
            Assert.That(Advance(1), Is.InRange(.43f, .55f));
            Move(initial);
            Assert.That(Advance(.3f), Is.InRange(.65f, .85f));
            Assert.AreEqual(1, Advance(.4f));
            Assert.AreSame(original, roof.sharedMaterial);
        }
        finally
        {
            follow.Target.position = initial;
            body.enabled = true;
            camera.transform.SetPositionAndRotation(eye, rotation);
            Physics.SyncTransforms();
        }
    }

    [UnityTest]
    public IEnumerator ForegroundFadesIndependentlyAndReleasesOnSceneChange()
    {
        EditorSceneManager.OpenScene(SceneTransitionState.HomeScenePath);
        yield return new EnterPlayMode();
        SceneTransitionState.FailLoad();
        yield return SceneManager.LoadSceneAsync(SceneTransitionState.WorldSceneName);
        yield return null;
        yield return null;
        var opening = Object.FindFirstObjectByType<OpeningSequence>();
        if (opening) opening.CompleteImmediately();
        WorkshopOrder.Current.CloseIntroduction(WorkshopOrder.Phase.Village);
        WorkshopOrder.Current.SetClockSpeed(WorkshopOrder.ClockSpeed.Paused);
        yield return null;
        Assert.IsNotNull(Camera.main);
        var tree = GameObject.Find("绿树 · Orchard_-3_0_01").transform;
        var crown = tree.Find("树冠").GetChild(0).GetComponent<MeshRenderer>();
        var trunk = tree.Find("树干").GetComponent<MeshRenderer>();
        var other = GameObject.Find("花树 · Orchard_-3_0_03").transform.Find("树冠").GetChild(0).GetComponent<MeshRenderer>();
        var roof = GameObject.Find("ShaiQiu").transform.Find("SQ_02_RoofTile").GetComponent<MeshRenderer>();
        var leaves = crown.sharedMaterial;
        var bark = trunk.sharedMaterial;
        var tile = roof.sharedMaterial;
        bool batched = !crown.enabled;
        var block = new MaterialPropertyBlock();

        static IEnumerator Visit(Vector3 p)
        {
            var follow = Camera.main.GetComponent<CameraFollow>();
            var body = follow.Target.GetComponent<CharacterController>();
            body.enabled = false;
            follow.Target.position = p;
            body.enabled = true;
            Physics.SyncTransforms();
            follow.SnapToTarget();
            for (float elapsed = 0; elapsed < .72f; elapsed += Mathf.Min(.05f, Time.unscaledDeltaTime))
                yield return null;
        }

        int CountPaints() => Resources.FindObjectsOfTypeAll<Material>().Count(m => m.name.EndsWith(" (occlusion)"));
        var count = CountPaints();
        foreach (float z in new[] { 2.8f, 3.25f })
        {
            yield return Visit(tree.position + new Vector3(0, 1.1f, -.85f));
            Assert.AreSame(leaves, crown.sharedMaterial, "树冠在头顶但没有遮住身体时，应保持不透明");
            Assert.AreSame(bark, trunk.sharedMaterial);
            yield return Visit(tree.position + new Vector3(0, 1.1f, z));
            Assert.IsTrue(crown.enabled && trunk.enabled);
            Assert.AreNotSame(leaves, crown.sharedMaterial);
            Assert.AreNotSame(bark, trunk.sharedMaterial);
            crown.GetPropertyBlock(block);
            Assert.That(block.GetFloat("_Veil"), Is.EqualTo(.095f).Within(.005f), "Overlapping leaves clear the player's face");
            trunk.GetPropertyBlock(block);
            Assert.That(block.GetFloat("_Veil"), Is.EqualTo(.28f).Within(.005f), "Tree trunk keeps its silhouette");
            Assert.IsTrue(tree.GetComponentsInChildren<Collider>().Any(c => c.enabled));
            Assert.AreSame(leaves, other.sharedMaterial);
            yield return Visit(new Vector3(-34.95f, 3.27f, 32.12f));
            Assert.AreNotSame(tile, roof.sharedMaterial);
            Assert.AreSame(leaves, crown.sharedMaterial);
            Assert.AreEqual(batched, !crown.enabled);
            yield return Visit(new Vector3(-34.8f, 3.27f, 20.2f));
            Assert.AreSame(tile, roof.sharedMaterial);
            Assert.AreEqual(count, CountPaints());
        }
        yield return Visit(tree.position + new Vector3(0, 1.1f, 2.8f));
        yield return SceneManager.LoadSceneAsync(SceneTransitionState.HomeSceneName);
        // Destroy is deferred until the end of the frame that unloads the old camera.
        yield return null;
        yield return null;
        var remaining = Resources.FindObjectsOfTypeAll<Material>().Where(m => m.name.EndsWith(" (occlusion)")).ToArray();
        Assert.IsEmpty(remaining, string.Join(", ", remaining.Select(m => m.name)));
        yield return new ExitPlayMode();
    }
}
