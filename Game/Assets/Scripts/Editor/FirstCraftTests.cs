using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public class FirstCraftTests
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [Test]
    public void ShiftKeepsCadenceOnBriefGroundLoss()
    {
        var probe = new GameObject("Step timing");
        try
        {
            var player = probe.AddComponent<PlayerController>();
            var method = typeof(PlayerController).GetMethod("StepDue", Private);
            bool Step(float distance, bool ground, bool sprint) =>
                (bool)method.Invoke(player, new object[] { distance, ground, sprint, .02f });
            for (int i = 0; i < 8; i++) Assert.IsFalse(Step(.14f, true, false));
            Assert.IsTrue(Step(.21f, false, true));
            int count = 0;
            for (int i = 0; i < 50; i++)
                if (Step(.21f, i % 3 == 0, true)) count++;
            Assert.That(count, Is.InRange(5, 6));
            for (int i = 0; i < 20; i++) Assert.IsFalse(Step(0, true, true));
            for (int i = 0; i < 25; i++) Assert.IsFalse(Step(.21f, false, true));
        }
        finally { Object.DestroyImmediate(probe); }
    }

    [Test]
    public void VillagePavingUsesActualStreetMesh()
    {
        var scene = SceneManager.GetSceneByPath(SceneTransitionState.WorldScenePath);
        bool opened = !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath, OpenSceneMode.Additive);
        var probe = new GameObject("Footstep probe");
        try
        {
            SceneManager.MoveGameObjectToScene(probe, scene);
            var player = probe.AddComponent<PlayerController>();
            var type = typeof(PlayerController);
            type.GetMethod("CachePaving", Private).Invoke(player, null);
            bool Stone(Vector3 p) => (bool)type.GetMethod("OnStone", Private).Invoke(player, new object[] { p });
            var road = GameObject.Find("石板主街").GetComponentInChildren<MeshFilter>();
            var mesh = road.sharedMesh;
            var v = mesh.vertices;
            var t = mesh.triangles;
            bool found = false;
            for (int i = 0; i < t.Length && !found; i += 3)
            {
                Vector3 a = v[t[i]], b = v[t[i+1]], c = v[t[i+2]];
                if (Vector3.Cross(b-a,c-a).y > .01f)
                    found = Stone(road.transform.TransformPoint((a+b+c)/3));
            }
            Assert.IsTrue(found);
            Assert.IsTrue(Stone(road.transform.TransformPoint(v[t[0]])));
            var edge = type.GetMethod("NearEdge", BindingFlags.Static | BindingFlags.NonPublic);
            bool Near(float z) => (bool)edge.Invoke(null, new object[] { Vector3.zero, Vector3.right, new Vector3(.5f,0,z) });
            Assert.IsTrue(Near(.07f));
            Assert.IsFalse(Near(.3f));
            Assert.IsFalse(Stone(new Vector3(500,0,500)));
        }
        finally
        {
            Object.DestroyImmediate(probe);
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }
    }

    [Test]
    public void FootstepsHaveDistinctAudibleSamples()
    {
        var make = typeof(PlayerController).GetMethod("MakeStep", BindingFlags.Static | BindingFlags.NonPublic);
        float[] previous = null;
        foreach (var surface in System.Enum.GetValues(make.GetParameters()[0].ParameterType))
        {
            var clip = (AudioClip)make.Invoke(null, new[] { surface });
            try
            {
                var samples = new float[512];
                Assert.IsTrue(clip.GetData(samples, 0));
                Assert.IsTrue(System.Array.Exists(samples, x => Mathf.Abs(x) > .02f));
                if (previous != null) CollectionAssert.AreNotEqual(previous, samples);
                previous = samples;
            }
            finally { Object.DestroyImmediate(clip); }
        }
    }
}
