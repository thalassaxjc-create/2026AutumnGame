using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Places voxelbunny's Nature bamboo onto the existing harvest stalks and
/// purple spotted grove without changing chop / fall / pickup logic.
/// </summary>
public static class NatureBambooForestSetup
{
    const string ArtFolder = "Assets/Art/NatureBamboo/";
    const string CulmPath = ArtFolder + "MEbamboo.obj";
    const string ClusterPath = ArtFolder + "MEbamboo1.001.obj";
    const string LeafPath = ArtFolder + "MEleaf.obj";
    const string CulmMatPath = ArtFolder + "NatureBambooCulm.mat";
    const string LeafMatPath = ArtFolder + "NatureBambooLeaf.mat";
    const string SpottedMatPath = ArtFolder + "NatureSpottedCulm.mat";
    const string SpottedLeafMatPath = ArtFolder + "NatureSpottedLeaf.mat";
    const float SourceHeight = 6f;
    const float SourceBase = 0.25f;
    static Mesh canopy;

    [MenuItem("宣纸帘/导入自然竹林模型")]
    public static void Configure()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请先退出 Play Mode。");

        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != SceneTransitionState.WorldScenePath)
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            scene = EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
        }

        ImportModels();
        Mesh culm = LoadMesh(CulmPath);
        Mesh cluster = LoadMesh(ClusterPath);
        Mesh leaf = LoadMesh(LeafPath);
        canopy = BuildCanopy(leaf);
        Material culmMat = EnsureMaterial(CulmMatPath, new Color(0.45f, 0.62f, 0.28f), 0.22f);
        Material leafMat = EnsureMaterial(LeafMatPath, new Color(0.27f, 0.52f, 0.16f), 0.08f);
        Material spottedMat = EnsureMaterial(SpottedMatPath, new Color(0.47f, 0.22f, 0.62f), 0.18f);
        Material spottedLeafMat = EnsureMaterial(SpottedLeafMatPath, new Color(0.38f, 0.14f, 0.55f), 0.06f);
        leafMat.SetFloat("_Cull", 0f);
        spottedLeafMat.SetFloat("_Cull", 0f);

        GameObject forest = GameObject.Find("BambooForest");
        if (forest == null)
            throw new InvalidOperationException("WorldScene 缺少 BambooForest。");

        int dressed = 0;
        foreach (Transform child in forest.transform)
        {
            if (child == null || !child.name.StartsWith("Bamboo_"))
                continue;
            DressHarvestStalk(child, culm, leaf, culmMat, leafMat);
            dressed++;
        }

        PlaceFill(forest.transform.parent, cluster, leaf, culmMat, leafMat);
        DressSpottedGrove(culm, cluster, leaf, spottedMat, spottedLeafMat);
        SurroundGrove(culm, leaf, culmMat, leafMat);
        BambooForestLandscape.Configure(forest.transform, culm, culmMat, leafMat, canopy);

        int harvestable = BambooHarvest.EnsureHarvestStalks(forest.transform, BambooHarvest.HarvestCount);
        if (Camera.main != null && Camera.main.GetComponent<BambooOcclusionFade>() == null)
            Camera.main.gameObject.AddComponent<BambooOcclusionFade>();
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"自然竹林已接到现有砍伐点：{dressed} 根青竹换模，可砍 {harvestable} 根；斑竹已改为紫色并加围栏。模型来源：voxelbunny（CC-BY 3.0）。");
    }

    static void ImportModels()
    {
        foreach (string path in new[] { CulmPath, ClusterPath, LeafPath })
        {
            if (!File.Exists(path))
                throw new InvalidOperationException("缺少竹模型 " + path);
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                importer = AssetImporter.GetAtPath(path) as ModelImporter;
            }
            if (importer == null)
                continue;
            importer.globalScale = 1f;
            importer.useFileScale = false;
            importer.addCollider = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.SaveAndReimport();
        }
    }

    static Mesh LoadMesh(string path)
    {
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            if (asset is Mesh mesh)
                return mesh;
        throw new InvalidOperationException("没有从 " + path + " 读到网格。");
    }

    static Material EnsureMaterial(string path, Color color, float smoothness)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (material == null)
        {
            material = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.SetColor("_BaseColor", color);
        material.color = color;
        material.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(material);
        return material;
    }

    static void DressHarvestStalk(Transform root, Mesh culm, Mesh leaf, Material culmMat, Material leafMat)
    {
        Transform stalk = root.Find("Stalk");
        float height = stalk != null ? stalk.localScale.y * 2f : 4.6f;
        HidePrimitives(root);
        Transform visual = ReplaceChild(root, "NatureVisual");
        visual.localRotation = Quaternion.Euler(0f, Hash(root.name) * 360f, 0f);
        PlaceCulm(visual, culm, culmMat, height, 1f);
        PlaceLeaves(visual, leaf, leafMat, height, Hash(root.name + "leaf"), 4, 1f);
        if (stalk != null)
        {
            var renderer = stalk.GetComponent<Renderer>();
            if (renderer != null)
                renderer.enabled = false;
        }
    }

    static void PlaceFill(Transform world, Mesh cluster, Mesh leaf, Material culmMat, Material leafMat)
    {
        Transform fill = world.Find("BambooForestDressing");
        if (fill != null)
            Object.DestroyImmediate(fill.gameObject);
        fill = new GameObject("BambooForestDressing").transform;
        fill.SetParent(world, false);
        Vector3[] spots =
        {
            new(-108.4f, 0f, 33.2f), new(-111.6f, 0f, 47.8f), new(-104.2f, 0f, 61.4f),
            new(-92.6f, 0f, 64.8f), new(-86.1f, 0f, 52.2f), new(-101.5f, 0f, 41.6f)
        };
        for (int i = 0; i < spots.Length; i++)
        {
            Transform clump = new GameObject("NatureClump_" + i).transform;
            clump.SetParent(fill, false);
            clump.position = spots[i];
            clump.localRotation = Quaternion.Euler(0f, i * 47f, 0f);
            float height = 5.2f + i * 0.18f;
            var filter = clump.gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = cluster;
            var renderer = clump.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = culmMat;
            float scale = height / SourceHeight;
            clump.localScale = Vector3.one * scale;
            clump.localPosition += Vector3.up * SourceBase * scale;
            PlaceLeaves(clump, leaf, leafMat, height, 0.31f + i, 7, 1.35f);
        }
    }

    static void DressSpottedGrove(Mesh culm, Mesh cluster, Mesh leaf, Material culmMat, Material leafMat)
    {
        Transform grove = GameObject.Find("LiSpottedBambooGrove")?.transform;
        if (grove == null)
            throw new InvalidOperationException("缺少 LiSpottedBambooGrove。");

        Transform harvest = grove.Find("紫斑竹/两根可砍斑竹");
        if (harvest != null)
        {
            HidePrimitives(harvest);
            for (int side = -1; side <= 1; side += 2)
            {
                Transform stalk = ReplaceChild(harvest, side < 0 ? "NatureSpottedWest" : "NatureSpottedEast");
                stalk.localPosition = new Vector3(side * 0.57f, 0f, 0f);
                float height = side < 0 ? 4.4f : 4.9f;
                PlaceCulm(stalk, culm, culmMat, height, 1.15f);
                PlaceLeaves(stalk, leaf, leafMat, height, 0.6f + side, 5, 1.2f);
            }
        }

        Transform backdrop = grove.Find("斑竹地背景竹丛");
        if (backdrop != null)
        {
            foreach (Transform stem in backdrop)
            {
                HidePrimitives(stem);
                Transform visual = ReplaceChild(stem, "NatureVisual");
                float height = 3.8f + stem.GetSiblingIndex() % 3 * 0.45f;
                visual.localRotation = Quaternion.Euler(0f, stem.GetSiblingIndex() * 40f, 0f);
                var filter = visual.gameObject.AddComponent<MeshFilter>();
                filter.sharedMesh = cluster;
                var renderer = visual.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = culmMat;
                float scale = height / SourceHeight;
                visual.localScale = Vector3.one * scale * 0.72f;
                visual.localPosition = Vector3.up * SourceBase * scale;
                PlaceLeaves(visual, leaf, leafMat, height, stem.GetSiblingIndex() * 0.17f, 6, 1.1f);
            }
        }

        BuildFence(grove);
    }

    static void BuildFence(Transform grove)
    {
        Transform fence = grove.Find("斑竹围栏");
        if (fence != null)
            Object.DestroyImmediate(fence.gameObject);
        fence = new GameObject("斑竹围栏").transform;
        fence.SetParent(grove, false);
        Material wood = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/WhiteboxShop.mat")
            ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/WhiteboxHouse.mat");
        Vector3 entrance = Vector3.one * 10000f;
        grove.Find("斑竹地入口").localPosition = new Vector3(6.5f, .08f, -2.6f);
        const float xMin = -5.7f, xMax = 5.7f, zMin = -4.9f, zMax = 6f;
        PlaceFenceRun(fence, wood, new Vector3(xMin, 0f, zMin), new Vector3(xMin, 0f, zMax), entrance);
        PlaceFenceRun(fence, wood, new Vector3(xMax, 0f, -1.4f), new Vector3(xMax, 0f, zMax), entrance);
        PlaceFenceRun(fence, wood, new Vector3(xMax, 0f, zMin), new Vector3(xMax, 0f, -3.8f), entrance);
        PlaceFenceRun(fence, wood, new Vector3(xMin, 0f, zMax), new Vector3(xMax, 0f, zMax), entrance);
        // The south wall is continuous. The only opening is on the east side.
        PlaceFenceRun(fence, wood, new Vector3(xMin, 0f, zMin), new Vector3(xMax, 0f, zMin), Vector3.one * 10000f);
        Transform pivot = new GameObject("竹门转轴").transform;
        pivot.SetParent(fence, false);
        pivot.localPosition = new Vector3(xMax, 0, -3.8f);
        for (int i = 0; i <= 8; i++) Post(pivot, wood, new Vector3(0,0,i * .3f), 1.25f);
        Rail(pivot, wood, new Vector3(0,.3f,0),new Vector3(0,.3f,2.4f));
        Rail(pivot, wood, new Vector3(0,1f,0),new Vector3(0,1f,2.4f));
        foreach(var collider in pivot.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(collider);
        var block = new GameObject("关闭竹门碰撞");
        block.transform.SetParent(fence, false);
        block.transform.localPosition = new Vector3(xMax,.75f,-2.6f);
        var barrier = block.AddComponent<BoxCollider>();
        barrier.size = new Vector3(.2f,1.5f,2.4f);
        var padlock = GameObject.CreatePrimitive(PrimitiveType.Cube);
        padlock.name = "门锁";
        padlock.transform.SetParent(pivot,false);
        padlock.transform.localPosition = new Vector3(.14f,.8f,2.05f);
        padlock.transform.localScale = new Vector3(.18f,.28f,.22f);
        Object.DestroyImmediate(padlock.GetComponent<Collider>());
        padlock.GetComponent<Renderer>().sharedMaterial = wood;
        fence.gameObject.AddComponent<SpottedGroveGate>().Configure(pivot,padlock,barrier,grove);
        var sign = grove.Find("李婶的斑竹地招牌");
        if(sign != null) sign.localPosition = new Vector3(6.1f,1.78f,-4.35f);
        foreach(string oldName in new[]{"斑竹地土路","斑竹小径"})
        { var old = grove.Find(oldName); if(old != null) old.gameObject.SetActive(false); }
    }

    static void PlaceFenceRun(Transform parent, Material wood, Vector3 start, Vector3 end, Vector3 gate)
    {
        float length = Vector3.Distance(start, end);
        var barrier = new GameObject("围栏连续碰撞");
        barrier.transform.SetParent(parent, false);
        barrier.transform.localPosition = (start + end) * 0.5f + Vector3.up * 0.6f;
        barrier.transform.localRotation = Quaternion.LookRotation(end - start);
        barrier.AddComponent<BoxCollider>().size = new Vector3(0.14f, 1.2f, length);
        int posts = Mathf.Max(2, Mathf.CeilToInt(length / 0.78f));
        Vector3 previous = start;
        bool previousKept = false;
        for (int i = 0; i <= posts; i++)
        {
            Vector3 point = Vector3.Lerp(start, end, i / (float)posts);
            bool keep = Flat(point, gate) > 1.85f;
            if (keep)
            {
                Post(parent, wood, point, 0.92f + Mathf.Sin(i * 3.1f) * 0.08f);
                if (previousKept)
                {
                    Rail(parent, wood, previous + Vector3.up * 0.32f, point + Vector3.up * 0.32f);
                    Rail(parent, wood, previous + Vector3.up * 0.72f, point + Vector3.up * 0.72f);
                }
            }
            previous = point;
            previousKept = keep;
        }
    }

    static void Post(Transform parent, Material wood, Vector3 at, float height)
    {
        GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        post.name = "栏杆柱";
        post.transform.SetParent(parent, false);
        post.transform.localPosition = at + Vector3.up * height * 0.5f;
        post.transform.localScale = new Vector3(0.11f, height * 0.5f, 0.11f);
        post.GetComponent<Renderer>().sharedMaterial = wood;
    }

    static void Rail(Transform parent, Material wood, Vector3 a, Vector3 b)
    {
        GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rail.name = "横栏";
        rail.transform.SetParent(parent, false);
        rail.transform.localPosition = (a + b) * 0.5f;
        rail.transform.localRotation = Quaternion.LookRotation(b - a);
        rail.transform.localScale = new Vector3(0.07f, 0.08f, Vector3.Distance(a, b));
        rail.GetComponent<Renderer>().sharedMaterial = wood;
    }

    static void PlaceCulm(Transform parent, Mesh mesh, Material material, float height, float girth)
    {
        var filter = parent.gameObject.GetComponent<MeshFilter>();
        if (filter == null)
            filter = parent.gameObject.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        var renderer = parent.gameObject.GetComponent<MeshRenderer>();
        if (renderer == null)
            renderer = parent.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        float scale = height / SourceHeight;
        parent.localScale = new Vector3(scale * girth, scale, scale * girth);
        Vector3 pos = parent.localPosition;
        pos.y = SourceBase * scale;
        parent.localPosition = pos;
    }

    static void PlaceLeaves(Transform parent, Mesh leaf, Material material, float height, float seed, int count, float spread)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            if (parent.GetChild(i).name.StartsWith("Leaf_Nature"))
                Object.DestroyImmediate(parent.GetChild(i).gameObject);
        }
        Transform crown = ReplaceChild(parent, "NatureCanopy");
        crown.localRotation = Quaternion.Euler(0, seed * 360f, 0);
        crown.localScale = new Vector3(spread, 1f, spread);
        crown.gameObject.AddComponent<MeshFilter>().sharedMesh = canopy;
        crown.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
    }

    static Mesh BuildCanopy(Mesh leaf)
    {
        // Reuse the supplied leaf at natural leaf size, grouped into lateral sprays.
        // One shared mesh avoids hundreds of leaf GameObjects per bamboo.
        var pieces = new System.Collections.Generic.List<CombineInstance>();
        for (int branch = 0; branch < 12; branch++)
        {
            float angle = branch * 2.39996f;
            Vector3 outward = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            Vector3 lateral = Vector3.Cross(Vector3.up, outward);
            float y = 3.25f + branch * 0.19f;
            float length = Mathf.Lerp(1.9f, 0.75f, branch / 11f);
            for (int j = 0; j < 9; j++)
            {
                float t = 0.18f + j * 0.09f;
                Vector3 at = outward * (length * t) + Vector3.up * (y - t * t * 0.5f);
                Vector3 direction = (outward * 0.4f + lateral * (j % 2 == 0 ? 0.85f : -0.85f) + Vector3.down * 0.35f).normalized;
                pieces.Add(new CombineInstance { mesh = leaf, transform = Matrix4x4.TRS(at,
                    Quaternion.FromToRotation(Vector3.down, direction), new Vector3(2.5f, 2.1f, 2.5f)) });
            }
        }
        const string path = ArtFolder + "NatureCanopy.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null) { mesh = new Mesh { name = "Nature bamboo leafy sprays" }; AssetDatabase.CreateAsset(mesh, path); }
        else mesh.Clear();
        mesh.CombineMeshes(pieces.ToArray(), true, true);
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    static void SurroundGrove(Mesh culm, Mesh leaf, Material stemMat, Material leafMat)
    {
        Transform grove = GameObject.Find("LiSpottedBambooGrove").transform;
        Transform ring = ReplaceChild(grove, "NatureGreenSurround");
        int index = 0;
        // Two staggered layers outside the fence; keep the southeast approach clear.
        for (int layer = 0; layer < 2; layer++)
        for (int side = 0; side < 4; side++)
        for (int i = 0; i < 7; i++)
        {
            float along = -8f + i * 2.6f + layer * 0.65f;
            Vector3 at = side == 0 ? new Vector3(-8.5f - layer * 2f, 0, along) :
                side == 1 ? new Vector3(along, 0, 8.5f + layer * 2f) :
                side == 2 ? new Vector3(8.8f + layer * 2f, 0, along) :
                new Vector3(along, 0, -11.5f - layer * 2f);
            if ((side == 2 && along < -3f) || (side == 3 && along > 1f)) continue;
            Transform root = new GameObject("NatureGreen_" + index++).transform;
            root.SetParent(ring, false);
            root.localPosition = at;
            Transform visual = new GameObject("NatureVisual").transform;
            visual.SetParent(root, false);
            float seed = Hash(root.name);
            PlaceCulm(visual, culm, stemMat, 5.8f + seed * 2.3f, 1f);
            visual.localRotation = Quaternion.Euler(seed * 3f, seed * 360f, (seed - 0.5f) * 5f);
            PlaceLeaves(visual, leaf, leafMat, 6f, seed, 8, 1.15f);
        }
    }

    static Transform ReplaceChild(Transform parent, string name)
    {
        Transform existing = parent.Find(name);
        if (existing != null)
            Object.DestroyImmediate(existing.gameObject);
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    static void HidePrimitives(Transform root)
    {
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null || KeepAuthored(renderer.transform))
                continue;
            renderer.enabled = false;
        }
    }

    static bool KeepAuthored(Transform current)
    {
        while (current != null)
        {
            if (current.name.StartsWith("Nature") || current.name.StartsWith("Leaf_Nature") ||
                current.name == "斑竹围栏")
                return true;
            current = current.parent;
        }
        return false;
    }

    static float Hash(string value)
    {
        uint hash = 2166136261;
        for (int i = 0; i < value.Length; i++)
            hash = (hash ^ value[i]) * 16777619;
        return (hash & 1023) / 1024f;
    }

    static float Flat(Vector3 a, Vector3 b)
    {
        a.y = b.y = 0f;
        return Vector3.Distance(a, b);
    }
}
