using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>Install or refresh the tea stand in the open WorldScene without regenerating the market.</summary>
public static class WangTeaBuilder
{
    const string Folder = "Assets/Art/Riverside/Tea/";
    const string SceneFile = "Assets/Scenes/WorldScene.unity";
    const string Stand = "王家茶棚";

    static Material Shared(string file, string shaderName)
    {
        var shader = Shader.Find(shaderName);
        if (!shader || ShaderUtil.ShaderHasError(shader))
            throw new System.InvalidOperationException("Shader unavailable " + shaderName);
        string path = Folder + file + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = shader;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void Reference(Object instance, string field, Object value)
    {
        var serialized = new SerializedObject(instance);
        serialized.FindProperty(field).objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    static void Solid(Transform parent, string label, float x, float z, float w, float depth, float height)
    {
        Transform t = parent.Find(label);
        if (!t)
        {
            t = new GameObject(label).transform;
            t.SetParent(parent, false);
        }
        t.localPosition = new Vector3(x, height*.5f, z);
        var box = t.GetComponent<BoxCollider>();
        if (!box) box = t.gameObject.AddComponent<BoxCollider>();
        box.center = Vector3.zero;
        box.size = new Vector3(w, height, depth);
    }

    static void Deactivate(GameObject old)
    {
        if (!old || !old.activeSelf) return;
        old.SetActive(false);
        if (PrefabUtility.IsPartOfPrefabInstance(old))
            PrefabUtility.RecordPrefabInstancePropertyModifications(old);
    }

    [MenuItem("宣纸帘/场景/更新北街茶棚")]
    public static void Install()
    {
        if (EditorApplication.isPlaying || SceneManager.GetActiveScene().path != SceneFile)
            throw new System.InvalidOperationException("请在编辑状态的 WorldScene 更新茶棚。");
        var tea = GameObject.Find("王老板茶摊").transform;
        var boss = tea.Find("王老板");
        var follow = Camera.main.GetComponent<CameraFollow>();
        var market = GameObject.Find("Model_market").transform;
        var old = market.GetComponentsInChildren<Transform>(true).Single(t => t.name == "C | MODULE ROOT");
        if (!boss || !follow || !boss.TryGetComponent<VillageMarketDialogue>(out var role) ||
            role.MerchantRole != VillageMarketDialogue.Role.TeaOwner)
            throw new System.InvalidOperationException("茶摊缺少原有摊主或跟随镜头。");

        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "WangTea.fbx");
        var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "WangSurfaces.png");
        if (!model || !atlas) throw new System.InvalidOperationException("缺少茶棚模型或贴图。");
        const string map = Folder + "CourtyardAO.png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(map);
        if (importer.sRGBTexture || importer.npotScale != TextureImporterNPOTScale.None)
        {
            importer.sRGBTexture = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        var surface = Shared("TeaSurfaces", "Riverside/Tea surfaces");
        surface.SetTexture("_Atlas", atlas);
        surface.SetTexture("_Courtyard", AssetDatabase.LoadAssetAtPath<Texture2D>(map));
        var steam = Shared("TeaSteam", "Riverside/Kettle steam");
        AssetDatabase.SaveAssetIfDirty(surface);
        AssetDatabase.SaveAssetIfDirty(steam);

        var steps = Shared("TeaSteps", "Riverside/Tea surfaces");
        steps.SetTexture("_Atlas", atlas);
        steps.SetFloat("_Steps", 1f);
        steps.EnableKeyword("TEA_STEPS");
        AssetDatabase.SaveAssetIfDirty(steps);
        var dyes = Shared("WangByLantern", "GuiLian/Ink Figures");
        dyes.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Characters/Villagers/RiverDyes.png"));
        dyes.SetFloat("_PaperUV", 1f);
        dyes.SetFloat("_Lamplight", 1f);
        AssetDatabase.SaveAssetIfDirty(dyes);

        Transform roof = tea.Find(Stand);
        if (!roof)
        {
            roof = ((GameObject)PrefabUtility.InstantiatePrefab(model, tea)).transform;
            roof.name = Stand;
        }
        // Nested props have their own materials and can repeat the same child names.
        var parts = roof.GetComponentsInChildren<MeshRenderer>(true)
            .Where(r => r.TryGetComponent<MeshFilter>(out var f) &&
                        AssetDatabase.GetAssetPath(f.sharedMesh) == Folder + "WangTea.fbx")
            .ToDictionary(r => r.name);
        roof.localPosition = Vector3.zero;
        roof.localRotation = Quaternion.identity;
        roof.localScale = Vector3.one;
        // FBX axes differ between exporter versions. The kiln is always on the left.
        if (tea.InverseTransformPoint(parts["Hearth"].bounds.center).x > 0)
            roof.localRotation = Quaternion.Euler(0, 180, 0);
        var center = tea.InverseTransformPoint(parts["Hearth"].bounds.center);
        if (Vector3.Distance(center, new Vector3(-1.962f,.55f,-1.996f)) > .15f)
            throw new System.InvalidOperationException($"茶炉导入坐标有误 {center:F3}");
        PrefabUtility.RecordPrefabInstancePropertyModifications(roof.gameObject);
        PrefabUtility.RecordPrefabInstancePropertyModifications(roof);
        foreach (var pair in parts)
        {
            var r = pair.Value;
            bool vapor = pair.Key == "Steam";
            r.sharedMaterial = vapor ? steam : surface;
            r.shadowCastingMode = vapor ? ShadowCastingMode.Off : ShadowCastingMode.TwoSided;
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        }
        foreach (string stair in new[] { "茶棚长阶", "市楼门阶" })
        {
            var stone = GameObject.Find(stair).transform.Find("Model").GetComponent<MeshRenderer>();
            // BuildStonework owns the separate wall and tread slots on modern stairs.
            if (stone.sharedMaterials.Length > 1) continue;
            stone.sharedMaterial = steps;
            if (PrefabUtility.IsPartOfPrefabInstance(stone))
                PrefabUtility.RecordPrefabInstancePropertyModifications(stone);
        }
        var actor = boss.Find("人物模型/TeaOwner").GetComponentInChildren<SkinnedMeshRenderer>(true);
        actor.sharedMaterial = dyes;
        if (PrefabUtility.IsPartOfPrefabInstance(actor))
            PrefabUtility.RecordPrefabInstancePropertyModifications(actor);
        // Replace just the two old, oversized hedge meshes at the corners. Their bases stay.
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name is "草石花境 22" or "阶畔灌丛 56" && (tea.position-t.position).sqrMagnitude < 36f)
                Deactivate(t.Find("Model")?.gameObject);
        Deactivate(old.gameObject);
        Deactivate(tea.Find("Model")?.gameObject);
        Deactivate(tea.Find("茶客长凳")?.gameObject);
        Deactivate(tea.Find("茶摊招牌/木牌")?.gameObject);
        Deactivate(parts["Notice"].gameObject);

        boss.localPosition = new Vector3(-.546f, .042f, -1.903f);
        Solid(tea, "柜台碰撞", -.215f, .288f, 5.85f, 2.816f, 2.24f);
        Solid(tea, "茶炉与西柱", -2.254f, -1.728f, 1.562f, 1.346f, 1.49f);
        Solid(tea, "茶桌与东柱", 1.378f, -1.713f, 2.744f, 1.28f, .82f);
        Solid(tea, "茶凳", 1.25f, -2.696f, 1.746f, .626f, .60f);
        Solid(tea, "茶树", -4.04f, -1.415f, .387f, .425f, 1.63f);
        var stand = tea.GetComponent<WangTeaStall>();
        if (!stand) stand = tea.gameObject.AddComponent<WangTeaStall>();
        Reference(stand, "owner", boss);
        Reference(stand, "bowl", parts["Celadon"].transform);
        Reference(stand, "notice", parts["Notice"].gameObject);
        Reference(follow, "teaStall", stand);
        EditorSceneManager.MarkSceneDirty(tea.gameObject.scene);
    }

    public static void SaveLocal()
    {
        if (!Application.isBatchMode) throw new System.InvalidOperationException();
        var scene = EditorSceneManager.OpenScene(SceneFile);
        Install();
        if (!EditorSceneManager.SaveScene(scene)) throw new System.IO.IOException("WorldScene 保存失败");
    }
}
