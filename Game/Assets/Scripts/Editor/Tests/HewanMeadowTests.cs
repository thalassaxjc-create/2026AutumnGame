using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class HewanMeadowTests
{
    const string Folder = HewanMeadowImporter.Library;

    [Test]
    public void GrassPrefabsShareTheOrchardMaterialAndKeepTheirOwnGroundPivots()
    {
        var paint = Resources.Load<Material>("Rendering/HuiOrchardPaint");
        Assert.IsNotNull(paint);
        var paths = AssetDatabase.FindAssets("t:Prefab", new[] { Folder })
            .Select(AssetDatabase.GUIDToAssetPath).ToArray();
        var grove = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/08 林下整片.prefab");
        var tiles = grove.GetComponentsInChildren<MeshFilter>(true);
        Assert.AreEqual(17, tiles.Length);
        Assert.AreEqual(17, tiles.Select(f => f.sharedMesh).Distinct().Count());
        var bases = tiles.Select(t => PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject))
            .Select(o => AssetDatabase.GetAssetPath(o)).Distinct();
        CollectionAssert.AreEquivalent(new[] { Folder + "/06 林缘草地.prefab", Folder + "/07 林下密草.prefab" }, bases);
        foreach (var name in HewanMeadowImporter.Courtyard.Keys)
            Assert.IsTrue(paths.Any(p => p.EndsWith(" " + name + ".prefab")), name);
        foreach (var path in paths)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsEmpty(asset.GetComponentsInChildren<Collider>(true), path);
            if (asset == grove) continue;
            var mesh = asset.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(HewanMeadowImporter.Source, AssetDatabase.GetAssetPath(mesh), path);
            Assert.AreSame(paint, asset.GetComponent<MeshRenderer>().sharedMaterial, path);
            Assert.IsTrue(mesh.isReadable && mesh.vertexCount > 0 && mesh.subMeshCount == 1, path);
            Assert.AreEqual(mesh.vertexCount, mesh.uv2.Length, path);
            Assert.IsTrue(mesh.uv2.All(s => s.x is -1 or -2 or -3), path);
            Assert.That(mesh.bounds.min.y, Is.LessThan(.02f), path);
            Assert.That(mesh.bounds.max.y, Is.GreaterThan(0), path);
            if (mesh.name.StartsWith("Grass_Bracken_")) Assert.IsTrue(tiles.Any(t => t.sharedMesh == mesh), path);
            if (!HewanMeadowImporter.Courtyard.Keys.Any(name => mesh.name == "Grass_" + name)) continue;
            Assert.That(mesh.bounds.size.x, Is.LessThan(2.4f), path);
            Assert.That(mesh.bounds.size.y, Is.LessThan(.6f), path);
            Assert.IsFalse(mesh.uv2.Any(s => s.x == -2), path);
        }
    }

    [Test]
    public void IndividualPatchesMoveIndependentlyAndBatchesReleaseTheirMeshes()
    {
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/08 林下整片.prefab"), scene);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/02 三两丛.prefab");
            MeshRenderer Place(float x)
            {
                var item = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
                item.transform.SetParent(root.transform, false);
                item.transform.localPosition = new Vector3(x, 0, 2);
                return item.GetComponent<MeshRenderer>();
            }

            var first = Place(1);
            var other = Place(3);
            var hidden = Place(5);
            hidden.enabled = false;
            var source = first.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreSame(source, other.GetComponent<MeshFilter>().sharedMesh);
            var original = other.transform.position;
            first.transform.position += Vector3.forward;
            first.transform.Rotate(0, 39, 0);
            first.transform.localScale = Vector3.one * .8f;
            Assert.AreEqual(original, other.transform.position);
            var renderers = root.GetComponentsInChildren<MeshRenderer>();
            for (int i = 0; i < 2; ++i)
            {
                Mesh merged;
                using (new HewanTreeBatches(root.transform, 16, grass: true))
                {
                    var batch = root.GetComponentsInChildren<MeshRenderer>().Except(renderers).Single();
                    merged = batch.GetComponent<MeshFilter>().sharedMesh;
                    Assert.AreEqual(source.vertexCount * 2, merged.vertexCount);
                    Assert.AreEqual(merged.uv2[0], source.uv2[0]);
                    Assert.IsFalse(first.enabled || other.enabled || hidden.enabled);
                    Assert.AreEqual(17, renderers.Count(r => r.enabled));
                }
                Assert.IsTrue(merged == null);
                Assert.IsTrue(first.enabled && other.enabled && !hidden.enabled);
                CollectionAssert.AreEquivalent(renderers, root.GetComponentsInChildren<MeshRenderer>());
            }
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }
}
