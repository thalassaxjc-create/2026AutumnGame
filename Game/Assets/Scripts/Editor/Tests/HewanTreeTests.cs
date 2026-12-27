using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class HewanTreeTests
{
    [Test]
    public void TreeBatchesRespectEditedCrownsCellsAndRendererState()
    {
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/HewanVillage/Trees/横展型 · 绿树 B.prefab");
            Transform Tree() => ((GameObject)PrefabUtility.InstantiatePrefab(prefab,scene)).transform;
            // Reuse the root of a spare prefab as the preview scene's grove.
            var stand = Tree();
            foreach (Transform part in stand) part.gameObject.SetActive(false);
            stand.SetPositionAndRotation(new Vector3(3,1,3), Quaternion.Euler(0,23,0));
            var a = Tree();
            var b = Tree();
            var far = Tree();
            a.SetParent(stand,false);
            b.SetParent(stand,false);
            far.SetParent(stand,false);
            b.localPosition = Vector3.right * 2;
            far.localPosition = Vector3.right * 48;
            var edited = a.Find("树冠/01 顶冠");
            edited.localScale = new Vector3(1.31f,.78f,1.1f);
            edited.localRotation = Quaternion.Euler(7,32,-6);
            edited.localPosition += Vector3.up * .3f;
            var source = edited.GetComponent<MeshFilter>().sharedMesh;
            var off = a.Find("树冠/02 侧冠 A").GetComponent<MeshRenderer>();
            off.enabled = false;
            var special = b.Find("树冠/02 侧冠 A").GetComponent<MeshRenderer>();
            var block = new MaterialPropertyBlock();
            block.SetFloat("_HuiKind", 5);
            special.SetPropertyBlock(block);
            var collider = a.GetComponent<BoxCollider>();
            var center = collider.transform.TransformPoint(collider.center);
            var material = edited.GetComponent<MeshRenderer>().sharedMaterial;
            MeshRenderer[] Visible() => stand.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToArray();
            long Triangles() => Visible().Sum(r => (long)r.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) / 3);
            var original = Visible();
            var triangles = Triangles();
            for (int i = 0; i < 2; i++)
            {
                Mesh combined;
                using (new HewanTreeBatches(stand,12))
                {
                    // Two crowns, one paired trunk, one standalone trunk and one custom renderer.
                    var renderers = Visible();
                    Assert.AreEqual(5, renderers.Length);
                    Assert.AreEqual(triangles, Triangles());
                    Assert.IsTrue(special.enabled && special.HasPropertyBlock());
                    Assert.IsFalse(off.enabled);
                    Assert.IsTrue(collider.enabled);
                    Assert.AreEqual(center,collider.transform.TransformPoint(collider.center));
                    var canopy = renderers.Single(r => r.sharedMaterial == material && !r.HasPropertyBlock()
                        && r.bounds.Contains(edited.TransformPoint(source.vertices[0])));
                    combined = canopy.GetComponent<MeshFilter>().sharedMesh;
                    Assert.AreEqual(1,combined.subMeshCount);
                    Assert.AreEqual(source.colors32[0],combined.colors32[0]);
                    Assert.AreEqual(source.uv[0],combined.uv[0]);
                    Assert.AreEqual(source.uv2[0],combined.uv2[0]);
                    var p = canopy.transform.TransformPoint(combined.vertices[0]);
                    Assert.Less(Vector3.Distance(edited.TransformPoint(source.vertices[0]),p),.0001f);
                    var n = canopy.worldToLocalMatrix.transpose.MultiplyVector(combined.normals[0]);
                    var expected = edited.worldToLocalMatrix.transpose.MultiplyVector(source.normals[0]);
                    Assert.Less(Vector3.Angle(expected,n),.1f);
                }
                Assert.IsTrue(combined == null);
                CollectionAssert.AreEquivalent(original,Visible());
                Assert.IsFalse(off.enabled);
            }
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    [Test]
    public void MergedFarTreesShareTonesBetweenBarkAndCrownsOnly()
    {
        var meshes = AssetDatabase.LoadAllAssetsAtPath(HewanForestImporter.Source)
            .OfType<Mesh>().ToDictionary(m => m.name);
        var tones = new System.Collections.Generic.HashSet<byte>();
        foreach (var batch in HewanForestImporter.ReadBatches(HewanForestImporter.Source).Where(b => b.far))
        {
            var wood = meshes[batch.key + "_Forest"];
            var bark = wood.uv3;
            Assert.AreEqual(wood.vertexCount, bark.Length, wood.name);
            Assert.IsTrue(bark.All(t => t.y == -8f), wood.name);
            var leaves = meshes[batch.key + "_Leaves"];
            var tags = leaves.colors32.Select(c => c.a).ToHashSet();
            Assert.IsFalse(tags.Contains(255), leaves.name);
            Assert.IsTrue(bark.All(t => tags.Contains((byte)Mathf.RoundToInt(255f * t.x))), leaves.name);
            tones.UnionWith(tags);
            Assert.IsFalse(meshes[batch.key + "_Scenery"].HasVertexAttribute(
                UnityEngine.Rendering.VertexAttribute.TexCoord2), batch.key);
        }
        Assert.That(tones.Min(), Is.LessThan(80));
        Assert.That(tones.Max(), Is.GreaterThan(174));
        Assert.IsTrue(meshes.Values.Where(m => m.name.Contains("_Crown"))
            .All(m => m.colors32.All(c => c.a == 255)));
    }

    [Test]
    public void CanopyEditsStayOnTheChosenInstanceAndNeverCarryGrass()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<TextAsset>(HewanForestImporter.Source);
        Assert.IsNotNull(catalog);
        var plan = JsonUtility.FromJson<HewanForestImporter.Layout>(catalog.text);
        var library = HewanForestImporter.Library.Read();
        Assert.AreEqual(30, library.basic.Length);
        Assert.AreEqual(10, library.landmarks.Length);
        var ids = library.basic.Concat(library.landmarks).ToHashSet();
        var samples = plan.batches.Where(b => !b.far).SelectMany(b => b.trees).Where(t => ids.Contains(t.id)).ToArray();
        Assert.AreEqual(40, samples.Length);
        var preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var assets = AssetDatabase.FindAssets("t:Prefab", new[] {"Assets/Art/HewanVillage/Trees"})
                .Select(id => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(id)))
                .Where(g => g && g.transform.Find("树冠")).ToArray();
            foreach (var example in samples)
            {
                var prefab = assets.FirstOrDefault(g => g.transform.Find("树干") &&
                    g.transform.Find("树干").GetComponent<MeshFilter>().sharedMesh.name == example.id+"_Trunk");
                Assert.IsNotNull(prefab,example.id);
                var a = ((GameObject)PrefabUtility.InstantiatePrefab(prefab,preview)).transform;
                var b = ((GameObject)PrefabUtility.InstantiatePrefab(prefab,preview)).transform;
                var trunk = a.Find("树干");
                var crown = a.Find("树冠");
                Assert.AreEqual(5,crown.childCount);
                Assert.AreEqual(6,a.GetComponentsInChildren<MeshFilter>(true).Length);
                Assert.IsNotNull(a.GetComponent<BoxCollider>());
                foreach (Transform tip in crown)
                {
                    var mesh = tip.GetComponent<MeshFilter>().sharedMesh;
                    Assert.IsTrue(mesh.name.StartsWith(example.id+"_Crown"),mesh.name);
                    Assert.IsTrue(mesh.uv2.All(uv => uv.x >= 0 && Mathf.Abs(uv.y) > .875f),mesh.name);
                }
                var other = b.Find("树冠").GetChild(1);
                var side = crown.GetChild(1);
                foreach (var filter in a.GetComponentsInChildren<MeshFilter>())
                {
                    var otherPart = b.GetComponentsInChildren<MeshFilter>().Single(f => f.name == filter.name);
                    Assert.AreSame(filter.sharedMesh, otherPart.sharedMesh, filter.name);
                }
                var before = other.position;
                var top = crown.GetChild(0).position;
                var stem = trunk.position;
                side.localPosition += Vector3.right;
                side.localScale *= 1.25f;
                Assert.AreEqual(before,other.position);
                Assert.AreEqual(top,crown.GetChild(0).position);
                Assert.AreEqual(stem,trunk.position);
                a.Rotate(0,43,0);
                a.position += Vector3.right*8;
                Assert.AreEqual(before,other.position);
                Assert.IsTrue(Vector3.Distance(stem,trunk.position)>7.99f);
            }
        }
        finally { EditorSceneManager.ClosePreviewScene(preview); }
    }
}
