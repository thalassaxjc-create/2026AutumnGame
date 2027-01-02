using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

public class NatureBambooForestTests
{
    [Test]
    public void ExpandedForestHasClumpsClearingsIrregularOutlineAndTexturedSoil()
    {
        EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
        var forest=GameObject.Find("BambooForest").transform;
        Assert.That(forest.childCount,Is.EqualTo(90));
        Assert.That(forest.GetComponentsInChildren<ChopableBamboo>().Count(b=>b.enabled),Is.EqualTo(6));
        var stems=forest.Cast<Transform>().Concat(GameObject.Find("NatureExpandedForest").transform.Cast<Transform>()).ToArray();
        Assert.That(stems.Length,Is.GreaterThan(180));
        Assert.That(stems.All(t=>t.Find("NatureVisual/NatureCanopy")!=null),Is.True);
        var meshes=stems.Select(t=>t.Find("NatureVisual/NatureCanopy").GetComponent<MeshFilter>().sharedMesh).ToArray();
        Assert.That(meshes.All(m=>m && m.name.StartsWith("WestSpray_")),Is.True);
        Assert.That(meshes.Distinct().Count(),Is.EqualTo(6), "六组竹冠共用网格，不为每株竹子复制模型。");
        foreach(var t in stems)
        {
            var body = t.Find("NatureVisual").GetComponent<MeshFilter>().sharedMesh;
            var crown = t.Find("NatureVisual/NatureCanopy").GetComponent<MeshFilter>().sharedMesh;
            Assert.That(body.name.Replace("WestCane_", "WestSpray_"), Is.EqualTo(crown.name));
            Assert.That(body.bounds.min.y, Is.LessThanOrEqualTo(-.25f));
        }
        var nearest = stems.Where(t=>t.parent.name=="NatureExpandedForest")
            .Select(t=>stems.Where(o=>o!=t).Min(o=>Vector3.Distance(t.position,o.position))).ToArray();
        Assert.That(nearest.Max()-nearest.Min(),Is.GreaterThan(.8f),"疏密应有变化。");
        foreach(var t in stems.Where(t=>t.parent.name=="NatureExpandedForest"))
            Assert.That(stems.Where(o=>o!=t).Min(o=>Vector3.Distance(t.position,o.position)),Is.GreaterThanOrEqualTo(1.14f));
        var floor=GameObject.Find("NatureForestSoil");
        Assert.That(floor,Is.Not.Null);
        var material=floor.GetComponent<Renderer>().sharedMaterial;
        Assert.That(material.GetTexture("_BaseMap"),Is.Not.Null);
        Assert.That(material.GetTexture("_BumpMap"),Is.Not.Null);
        var mesh=floor.GetComponent<MeshFilter>().sharedMesh;
        Assert.That(mesh.vertices.Length,Is.EqualTo(65));
        Assert.That(mesh.bounds.size.x,Is.GreaterThan(60));
        Assert.That(mesh.bounds.size.z,Is.GreaterThan(45));
        Assert.That(stems.All(t=>BambooForestLandscape.Contains(t.position)),Is.True);
        Assert.That(BambooForestLandscape.Contains(GameObject.Find("紫斑竹").transform.position),Is.True);
    }

    [Test]
    public void CompactFenceIsClosedByLockedGate()
    {
        EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
        var grove=GameObject.Find("LiSpottedBambooGrove").transform;
        var fence=grove.Find("斑竹围栏");
        Assert.That(fence.GetComponentsInChildren<BoxCollider>().Count(c=>c.name=="围栏连续碰撞"),Is.EqualTo(5));
        var gate=fence.GetComponent<SpottedGroveGate>();
        Assert.That(gate,Is.Not.Null);Assert.That(gate.IsOpen,Is.False);
        Physics.SyncTransforms();
        System.Func<Vector3,Vector3,bool> blocked=(from,to)=>{
            var ray=new Ray(grove.TransformPoint(from),grove.TransformDirection((to-from).normalized));
            return fence.GetComponentsInChildren<Collider>().Where(c=>c.enabled).Any(c=>c.Raycast(ray,out _,Vector3.Distance(from,to)));
        };
        Assert.That(blocked(new Vector3(7,.7f,-2.6f),new Vector3(4,.7f,-2.6f)),Is.True);
        gate.Open();
        Assert.That(blocked(new Vector3(7,.7f,-2.6f),new Vector3(4,.7f,-2.6f)),Is.False);
        Assert.That(gate.TickVisit(grove.TransformPoint(new Vector3(4,0,-2.6f))),Is.False);
        // The new threshold is beyond the old fence. Do not swing the door through a player in the arch.
        Assert.That(gate.TickVisit(grove.TransformPoint(new Vector3(7,0,-2.6f))),Is.False);
        Assert.That(gate.TickVisit(grove.TransformPoint(new Vector3(8,0,-3.35f))),Is.True);
        Assert.That(gate.IsOpen,Is.False);
        for(float z=-4.5f;z<5.8f;z+=.5f)
        {
            Assert.That(blocked(new Vector3(-7,.7f,z),new Vector3(-5,.7f,z)),Is.True);
            Assert.That(blocked(new Vector3(7,.7f,z),new Vector3(5,.7f,z)),Is.True);
        }
        var purple=grove.Find("紫斑竹/两根可砍斑竹").GetComponentsInChildren<Renderer>().Where(r=>r.enabled).ToArray();
        Assert.That(purple.Length,Is.GreaterThan(0));
        Assert.That(purple.All(r=>r.sharedMaterial.color.b>r.sharedMaterial.color.g),Is.True);
    }
}
