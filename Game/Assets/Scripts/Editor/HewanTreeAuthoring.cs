using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Batch = HewanForestImporter.Batch;
using Tree = HewanForestImporter.Tree;
using Object = UnityEngine.Object;

// Conversion is deliberately separate from ordinary scene opening, imports and Play.
// After the first placement, instance overrides belong to the scene artist.
internal sealed class HewanTreeAuthoring
{
    const string Folder = "Assets/Art/HewanVillage/Trees";
    const string Yard = "Assets/Art/HewanVillage/Buildings/舅舅家.prefab";
    const string Stand = "可编辑乔木";
    const string UndoTitle = "整理河湾乔木";
    static readonly string[] Forms = { "高挑型", "横展型", "偏斜型", "分叉型", "矮胖型", "层叠型" };
    static readonly string[] Tips = { "01 顶冠", "02 侧冠 A", "03 侧冠 B", "04 侧冠 C", "05 侧冠 D" };
    readonly Dictionary<string, Mesh> meshes;
    readonly Dictionary<string, GameObject> prefabs = new();
    readonly HewanForestImporter.Layout plan;
    readonly Material wood = Resources.Load<Material>("Rendering/TradePigment");
    readonly Material leaves = Resources.Load<Material>("Rendering/HuiOrchardPaint");
    readonly Scene scene;
    readonly Transform layout, plants;
    readonly Dictionary<string, MeshFilter> filters;
    readonly List<string> report = new();
    static string Prototype(Tree t) => Forms[t.form] + (t.pink ? " · 花树" : " · 绿树");

    [MenuItem("宣纸帘/河湾场景/定位可编辑树木")]
    static void Locate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var world = SceneManager.GetSceneByPath(SceneTransitionState.WorldScenePath);
        if (!world.isLoaded)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            world = EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
        }
        var town = FindLayout(world);
        var group = town ? town.transform.Find("03 植被/" + Stand) : null;
        if (!group) { Debug.LogWarning("未找到可编辑乔木层级。"); return; }
        var all = group.GetComponentsInChildren<Transform>(true);
        var tree = all.FirstOrDefault(t => t.name.EndsWith("Orchard_-3_-2_12", StringComparison.Ordinal));
        if (!tree) tree = all.FirstOrDefault(t => PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject));
        Select(tree ? tree : group);
    }

    [MenuItem("宣纸帘/河湾场景/选中所属整棵树")]
    static void SelectTree()
    {
        for (var t = Selection.activeTransform; t; t = t.parent)
            if (t.Find("树冠") && t.Find("树干")) { Select(t); return; }
        Debug.Log("先在 Hierarchy 或 Scene 中选中树干或任意一簇树冠。");
    }

    static void Select(Transform t)
    {
        Selection.activeGameObject = t.gameObject;
        EditorGUIUtility.PingObject(t.gameObject);
        if (SceneView.lastActiveSceneView) SceneView.lastActiveSceneView.FrameSelected();
    }

    static HewanVillageLayout FindLayout(Scene s) => s.GetRootGameObjects()
        .Select(r => r.GetComponentInChildren<HewanVillageLayout>(true)).FirstOrDefault(t => t);

    HewanTreeAuthoring(Scene s)
    {
        scene = s;
        var assets = AssetDatabase.LoadAllAssetsAtPath(HewanForestImporter.Source);
        plan = JsonUtility.FromJson<HewanForestImporter.Layout>(assets.OfType<TextAsset>().Single().text);
        meshes = assets.OfType<Mesh>().ToDictionary(m=>m.name);
        layout = FindLayout(s).transform;
        plants = layout.Find("03 植被");
        filters = layout.GetComponentsInChildren<MeshFilter>(true)
            .Where(t => t.name.StartsWith("Town_",StringComparison.Ordinal))
            .GroupBy(t=>t.name).ToDictionary(g=>g.Key,g=>g.First());
        if (!wood || !leaves || !plants) throw new InvalidDataException("河湾材质或层级缺失");
    }

    static Transform Group(Transform parent, string label)
    {
        var t = new GameObject(label).transform;
        t.SetParent(parent,false);
        return t;
    }

    static void Part(Transform parent, string label, Mesh mesh, Material material)
    {
        var t = Group(parent,label);
        t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
    }

    void Assign(Transform t, Mesh mesh, Vector3 local, bool existing)
    {
        var f = t.GetComponent<MeshFilter>();
        t.localPosition = local;
        f.sharedMesh = mesh;
        if (!existing) return;
        PrefabUtility.RecordPrefabInstancePropertyModifications(f);
        PrefabUtility.RecordPrefabInstancePropertyModifications(t);
    }

    void Shape(Transform root, Tree tree, bool existing)
    {
        var crown = root.Find("树冠");
        Vector3 pivot = Vector3.zero;
        foreach (var tip in tree.tips) pivot += tip * .2f;
        crown.localPosition = pivot;
        if (existing) PrefabUtility.RecordPrefabInstancePropertyModifications(crown);
        Assign(root.Find("树干"),meshes[tree.id+"_Trunk"],Vector3.zero,existing);
        for (int i = 0; i < 5; i++)
            Assign(crown.GetChild(i),meshes[tree.id+"_Crown"+i],tree.tips[i]-pivot,existing);
    }

    void Prototypes(bool create)
    {
        if (!AssetDatabase.IsValidFolder(Folder))
        {
            if (!create) throw new DirectoryNotFoundException(Folder);
            AssetDatabase.CreateFolder("Assets/Art/HewanVillage", "Trees");
        }
        foreach (var tree in plan.batches.SelectMany(b=>b.trees).Where(t=>t.sample))
        {
            string label = Prototype(tree);
            string path = Folder+"/"+label+".prefab";
            if (create && !File.Exists(path))
            {
                var root = Group(null,label);
                try
                {
                    Part(root,"树干",meshes[tree.id+"_Trunk"],wood);
                    var crowns = Group(root,"树冠");
                    for (int i=0; i<5; i++) Part(crowns,Tips[i],meshes[tree.id+"_Crown"+i],leaves);
                    Shape(root,tree,false);
                    // Default for freshly dragged assets. Existing sites keep their exact original colliders.
                    var collider = root.gameObject.AddComponent<BoxCollider>();
                    float h = tree.tips[0].y;
                    collider.size = new Vector3(.087f*h,.39f*h,.087f*h);
                    collider.center = Vector3.up * (collider.size.y*.5f);
                    PrefabUtility.SaveAsPrefabAsset(root.gameObject,path,out bool ok);
                    if (!ok) throw new IOException(path);
                }
                finally { Object.DestroyImmediate(root.gameObject); }
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab || !prefab.GetComponent<BoxCollider>() || prefab.transform.Find("树冠")?.childCount != 5)
                throw new InvalidDataException(path);
            prefabs.Add(label,prefab);
        }
        if (prefabs.Count != 12) throw new InvalidDataException("原型数量不符");
    }

    MeshFilter Source(Batch b, bool foliage) => filters["Town_"+b.key+(foliage?"_Leaves":"")];

    static long Tris(Mesh m) => m.subMeshCount == 0 ? 0 : m.GetIndexCount(0)/3;

    void Preflight()
    {
        if (plants.Find(Stand)) throw new InvalidOperationException("已拆分，禁止覆盖场景编辑。");
        foreach (var b in plan.batches)
        {
            var oldWood = Source(b,false);
            var oldLeaf = Source(b,true);
            if (!oldWood.GetComponent<MeshRenderer>().enabled || !oldLeaf.GetComponent<MeshRenderer>().enabled)
                throw new InvalidOperationException("场景物件已经隐藏 " + b.key);
            if (oldWood.transform.localToWorldMatrix != oldLeaf.transform.localToWorldMatrix)
                throw new InvalidOperationException("树冠有独立调整 " + b.key);
            long wt = Tris(meshes[b.key+"_Scenery"]), lt = Tris(meshes[b.key+"_Ground"]);
            if (b.far)
            {
                wt += Tris(meshes[b.key+"_Forest"]);
                lt += Tris(meshes[b.key+"_Leaves"]);
            }
            else foreach (var t in b.trees)
            {
                wt += Tris(meshes[t.id+"_Trunk"]);
                for (int i=0; i<5; i++) lt += Tris(meshes[t.id+"_Crown"+i]);
            }
            long dw = wt-Tris(oldWood.sharedMesh), dl = lt-Tris(oldLeaf.sharedMesh);
            report.Add($"{b.key} trees={b.trees.Count} triangles={wt}/{lt} delta={dw}/{dl}");
            if (dw != 0 || dl != 0) throw new InvalidDataException(report.Last());
        }
    }

    static void Swap(MeshFilter f, Mesh mesh)
    {
        Undo.RecordObject(f,UndoTitle);
        f.sharedMesh = mesh;
        if (PrefabUtility.IsPartOfPrefabInstance(f)) PrefabUtility.RecordPrefabInstancePropertyModifications(f);
    }

    static Transform Create(Transform parent, string label)
    {
        Transform t = Group(parent,label);
        Undo.RegisterCreatedObjectUndo(t.gameObject,UndoTitle);
        return t;
    }

    void Far(Batch b, Transform distant)
    {
        var original = Source(b,false).transform;
        var root = Create(distant,"远林 · "+b.key);
        root.position = original.parent.position;
        foreach (bool foliage in new[]{false,true})
        {
            var old = Source(b,foliage);
            Part(root,foliage ? "远景树冠" : "远景树干",meshes[b.key+(foliage?"_Leaves":"_Forest")],
                old.GetComponent<MeshRenderer>().sharedMaterial);
            var node = root.GetChild(root.childCount-1);
            node.SetPositionAndRotation(old.transform.position,old.transform.rotation);
            node.localScale = old.transform.lossyScale;
        }
    }

    static void Record(Object o) => PrefabUtility.RecordPrefabInstancePropertyModifications(o);

    void Place(Tree tree, Transform parent, Matrix4x4 frame, List<BoxCollider> sites)
    {
        var root = ((GameObject)PrefabUtility.InstantiatePrefab(prefabs[Prototype(tree)],parent)).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject,UndoTitle);
        root.name = (tree.pink ? "花树 · " : "绿树 · ")+tree.id;
        root.SetPositionAndRotation(frame.MultiplyPoint3x4(tree.root),frame.rotation);
        root.localScale = frame.lossyScale;
        Record(root.gameObject);
        Record(root);
        Shape(root,tree,true);

        var col = root.GetComponent<BoxCollider>();
        var site = sites.SingleOrDefault(c => Mathf.Abs(c.transform.position.x-tree.root.x)<.02f
            && Mathf.Abs(c.transform.position.z-tree.root.z)<.02f);
        if (site)
        {
            // Keep the actual scene component, its references, layer, scale and enabled state.
            Undo.DestroyObjectImmediate(col);
            Undo.SetTransformParent(site.transform,root,UndoTitle);
            if (site.name == "树干")
            {
                Undo.RecordObject(site.gameObject, UndoTitle);
                site.gameObject.name = "树干碰撞";
            }
            sites.Remove(site);
        }
        else
        {
            col.enabled = false;
            Record(col);
        }
        report.Add($"{tree.id}\t{Prototype(tree)}\t{root.position:F3}\t{(site ? site.gameObject.activeInHierarchy.ToString() : "-")}");
    }

    // Update the two courtyard submeshes in the building prefab as well, so
    // dragging a fresh house into the scene does not bring a second tree with it.
    void Courtyard()
    {
        var contents = PrefabUtility.LoadPrefabContents(Yard);
        try
        {
            var a = contents.transform.Find("Town_Yard").GetComponent<MeshFilter>();
            var b = contents.transform.Find("Town_Yard_Leaves").GetComponent<MeshFilter>();
            if (a.sharedMesh == meshes["Yard_Scenery"] && b.sharedMesh == meshes["Yard_Ground"]) return;
            if (a.sharedMesh.name!="Town_Yard" || b.sharedMesh.name!="Town_Yard_Leaves")
                throw new InvalidOperationException("院子模型已由其他操作更换");
            a.sharedMesh = meshes["Yard_Scenery"];
            b.sharedMesh = meshes["Yard_Ground"];
            PrefabUtility.SaveAsPrefabAsset(contents,Yard,out bool ok);
            if (!ok) throw new IOException(Yard);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
    }

    void Apply()
    {
        var sites = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BoxCollider>(true))
            .Where(c=>(c.name is "树干" or "树干碰撞") && c.transform.parent &&
                c.transform.parent.name.StartsWith("果树 ",StringComparison.Ordinal)).ToList();
        int siteCount = sites.Count;
        Physics.SyncTransforms();
        var all = scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Collider>(true))
            .ToDictionary(c=>c,c=>(c.enabled, c.gameObject.activeInHierarchy, c.bounds));
        var sourceModels = new[] { HewanForestImporter.World, HewanForestImporter.Lots }
            .SelectMany(asset=>AssetDatabase.LoadAssetAtPath<GameObject>(asset).GetComponentsInChildren<MeshFilter>(true))
            .GroupBy(f=>f.name).ToDictionary(g=>g.Key,g=>g.First().transform);

        Undo.IncrementCurrentGroup();
        int undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(UndoTitle);
        try
        {
            var editable = Create(plants,Stand);
            editable.SetAsFirstSibling();
            var groups = Forms.Select(label=>Create(editable,label)).ToArray();
            var distant = Create(plants,"远景乔木 · 合并");
            var orchard = plants.Find("乔木与花树");
            if (!orchard) throw new InvalidOperationException("找不到果林");
            Undo.RecordObject(orchard.gameObject,UndoTitle);
            orchard.name = "果林地表 · 草与落叶";
            foreach (var b in plan.batches)
            {
                var source = Source(b,false);
                var leaf = Source(b,true);
                if (b.far) Far(b,distant);
                else
                {
                    // Respect placements made in the editor since the geometry was exported.
                    var authored = Matrix4x4.Rotate(Quaternion.Euler(0,180,0)) * sourceModels[source.name].localToWorldMatrix;
                    var frame = source.transform.localToWorldMatrix * authored.inverse;
                    if ((frame.GetColumn(3)-Matrix4x4.identity.GetColumn(3)).sqrMagnitude < .000001f &&
                        Quaternion.Angle(frame.rotation,Quaternion.identity)<.01f && (frame.lossyScale-Vector3.one).sqrMagnitude<.000001f)
                        frame = Matrix4x4.identity;
                    foreach (var tree in b.trees) Place(tree,groups[tree.form],frame,sites);
                }
                if (b.key == "Yard") continue;
                Swap(source,meshes[b.key+"_Scenery"]);
                Swap(leaf,meshes[b.key+"_Ground"]);
            }
            Physics.SyncTransforms();
            foreach (var pair in all)
            {
                var c = pair.Key;
                var (enabled,active,box) = pair.Value;
                if (!c || c.enabled!=enabled || c.gameObject.activeInHierarchy!=active ||
                    (box.center-c.bounds.center).sqrMagnitude>.000001f || (box.extents-c.bounds.extents).sqrMagnitude>.000001f)
                    throw new InvalidDataException("原场景碰撞改变 " + c);
            }
            report.Add($"preserved {all.Count} colliders, moved {siteCount-sites.Count} / {siteCount} legacy sites");
            if (scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Collider>())
                .Count(c=>c.enabled) != all.Count(p=>p.Value.enabled && p.Value.activeInHierarchy))
                throw new InvalidDataException("新增了未指定的碰撞");
            Inspect();
            Courtyard();
            if (Source(plan.batches.Single(b=>b.key=="Yard"),false).sharedMesh != meshes["Yard_Scenery"])
                throw new InvalidDataException("院树重复");
            Undo.CollapseUndoOperations(undo);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException(scene.path);
        }
        catch
        {
            Undo.RevertAllDownToGroup(undo);
            throw;
        }
    }

    void Inspect()
    {
        var editable = plants.Find(Stand);
        int count = 0, crowns = 0;
        foreach (Transform section in editable)
        foreach (Transform root in section)
        {
            if (!PrefabUtility.IsOutermostPrefabInstanceRoot(root.gameObject) ||
                !root.Find("树干").GetComponent<MeshFilter>().sharedMesh)
                throw new InvalidDataException(root.name);
            var c = root.Find("树冠");
            if (c.childCount != 5) throw new InvalidDataException(root.name);
            foreach (Transform tip in c)
            {
                if (!tip.GetComponent<MeshFilter>().sharedMesh || !tip.GetComponent<MeshRenderer>().sharedMaterial)
                    throw new InvalidDataException(tip.name);
                crowns++;
            }
            count++;
        }
        if (count != plan.batches.Where(b=>!b.far).Sum(b=>b.trees.Count)) throw new InvalidDataException("树木数量");
        report.Add($"linked trees {count} independent crowns {crowns} far groups {plants.Find("远景乔木 · 合并").childCount}");
    }

    public static void Run(string op, Scene s, string reports)
    {
        if (s.path!=SceneTransitionState.WorldScenePath || s!=SceneManager.GetActiveScene() ||
            EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("WorldScene only");
        var job = new HewanTreeAuthoring(s);
        try
        {
            if (op=="inspect") { job.Inspect(); return; }
            job.Preflight();
            job.Prototypes(op=="build");
            if (op=="apply") job.Apply();
        }
        finally { File.WriteAllLines(Path.Combine(reports,op+".tsv"),job.report); }
    }
}
