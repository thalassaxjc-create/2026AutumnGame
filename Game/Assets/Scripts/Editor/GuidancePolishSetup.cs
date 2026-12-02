using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Adds only the village guidance and outer playable boundary. It never calls a scene builder or changes rendering assets.
/// Generated content is deterministic, grouped, replaceable, and uses existing scene visuals/materials.
/// </summary>
public static class GuidancePolishSetup
{
    public const string MenuPath = "宣纸帘/优化/应用地图引导";
    public const string GuidanceRootName = "地图引导优化";
    public const string SignpostRootName = "交互路牌";
    public const string BoundaryRootName = "自然森林边界";
    public const string CollisionRootName = "可玩区边界碰撞";

    const string WorldScenePath = "Assets/Scenes/WorldScene.unity";
    const int BoundarySeed = 20261202;
    const float West = -138f;
    const float East = 142f;
    const float South = -92f;
    const float North = 112f;

    readonly struct SignpostSpec
    {
        public readonly string Name;
        public readonly Vector3 Position;
        public readonly float Yaw;
        public readonly string Directions;

        public SignpostSpec(string name, Vector3 position, float yaw, string directions)
        {
            Name = name;
            Position = position;
            Yaw = yaw;
            Directions = directions;
        }
    }

    [MenuItem(MenuPath)]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请先结束 Play Mode，再应用地图引导。");

        Scene scene = SceneManager.GetSceneByPath(WorldScenePath);
        bool openedForSetup = !scene.IsValid() || !scene.isLoaded;
        if (openedForSetup)
            scene = EditorSceneManager.OpenScene(WorldScenePath, OpenSceneMode.Additive);
        try
        {
            if (scene.isDirty)
                throw new InvalidOperationException("WorldScene 存在未保存修改，请先保存或撤销后再生成。");
            SceneManager.SetActiveScene(scene);
            Generate(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("无法保存 WorldScene。");
            Debug.Log(Validate(scene));
        }
        finally
        {
            if (openedForSetup && scene.IsValid() && scene.isLoaded && !scene.isDirty)
                EditorSceneManager.CloseScene(scene, true);
        }
    }

    /// <summary>Batch-mode entry point used by automated setup.</summary>
    public static void ApplyFromCommandLine() => Apply();

    static void Generate(Scene scene)
    {
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("应用地图引导");
        Transform world = Find(scene, "WorldRoot");
        Transform old = FindOptional(scene, GuidanceRootName);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        Transform root = CreateGroup(world, GuidanceRootName);
        Transform signs = CreateGroup(root, SignpostRootName);
        Transform forest = CreateGroup(root, BoundaryRootName);
        Transform collisions = CreateGroup(root, CollisionRootName);

        Transform signTemplate = FindSignTemplate(scene);
        Transform treeTemplate = FindTreeTemplate(scene);
        Transform uncle = Find(scene, "舅舅");
        PlaceSignposts(signs, signTemplate, uncle.position);
        PlaceForestBoundary(forest, treeTemplate);
        PlaceBoundaryColliders(collisions);
        Undo.CollapseUndoOperations(undoGroup);
    }

    static void PlaceSignposts(Transform parent, Transform template, Vector3 unclePosition)
    {
        string entranceDirection = DirectionName(new Vector3(76.2f, 0f, 62f), unclePosition);
        var specs = new[]
        {
            new SignpostSpec("村口路牌", new Vector3(76.2f, 0f, 62f), 190f,
                $"舅舅家在{entranceDirection}方向。向南穿过石桥，沿主路往西南走；到宅院岔路后转向东南可到舅舅家。"),
            new SignpostSpec("石桥西口路牌", new Vector3(49.2f, 0f, 43.5f), 230f,
                "东北：村口牌楼。西北：集市。西南：舅舅家。沿路继续向西可去工坊和竹林。"),
            new SignpostSpec("集市岔路牌", new Vector3(17.5f, 0f, 44f), 145f,
                "东：村口石桥。北：集市。西：工坊。西南：舅舅家。"),
            new SignpostSpec("工坊北岔路牌", new Vector3(-57f, 0f, 29.5f), 25f,
                "西：竹林。南：工坊。东：集市和村口。"),
            new SignpostSpec("宅院岔路牌", new Vector3(-7f, 0f, -24.5f), 325f,
                "东南：舅舅家。西北：工坊。东北：村口与集市。")
        };

        foreach (SignpostSpec spec in specs)
        {
            Transform sign = CreateGroup(parent, spec.Name);
            sign.SetPositionAndRotation(spec.Position, Quaternion.Euler(0f, spec.Yaw, 0f));

            GameObject visual = Object.Instantiate(template.gameObject, sign, false);
            Undo.RegisterCreatedObjectUndo(visual, "生成路牌外观");
            visual.name = "现有路牌外观";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            foreach (MonoBehaviour behaviour in visual.GetComponentsInChildren<MonoBehaviour>(true))
                Object.DestroyImmediate(behaviour);
            foreach (UnityEngine.UI.Text text in visual.GetComponentsInChildren<UnityEngine.UI.Text>(true))
                text.text = "路牌";

            NpcCharacter character = Undo.AddComponent<NpcCharacter>(sign.gameObject);
            character.Configure(spec.Name);
            VillageSignpostDialogue dialogue = Undo.AddComponent<VillageSignpostDialogue>(sign.gameObject);
            dialogue.Configure(spec.Name, spec.Directions);
            NpcDialogueInteraction interaction = Undo.AddComponent<NpcDialogueInteraction>(sign.gameObject);
            interaction.Configure(dialogue, "按 E 查看方向", 2.6f);
            interaction.ConfigureOrdinaryMarker();
            interaction.ConfigureMarkerHeight(2.75f);
        }
    }

    static void PlaceForestBoundary(Transform parent, Transform template)
    {
        var random = new System.Random(BoundarySeed);
        var points = new List<(Vector3 point, Vector3 inward)>();
        AddEdge(points, new Vector3(West, 0f, North), new Vector3(East, 0f, North), Vector3.back, 34f);
        AddEdge(points, new Vector3(East, 0f, North), new Vector3(East, 0f, South), Vector3.left, 36f);
        AddEdge(points, new Vector3(East, 0f, South), new Vector3(West, 0f, South), Vector3.forward, 34f);
        AddEdge(points, new Vector3(West, 0f, South), new Vector3(West, 0f, North), Vector3.right, 36f);

        for (int i = 0; i < points.Count; i++)
        {
            (Vector3 point, Vector3 inward) = points[i];
            float alongJitter = Next(random, -4.5f, 4.5f);
            Vector3 tangent = Vector3.Cross(Vector3.up, inward);
            Vector3 position = point + tangent * alongJitter + inward * Next(random, -2f, 4f);
            Transform cluster = CreateGroup(parent, $"边界林木_{i + 1:D3}");
            cluster.position = position;

            GameObject tree = Object.Instantiate(template.gameObject, cluster, false);
            Undo.RegisterCreatedObjectUndo(tree, "复用现有森林资产");
            tree.name = "现有阔叶林簇外观";
            Renderer renderer = tree.GetComponentInChildren<Renderer>(true);
            if (renderer == null)
                throw new InvalidOperationException("复用的森林资产缺少 Renderer。");
            tree.transform.position += position - renderer.bounds.center;
            cluster.rotation = Quaternion.Euler(0f, Next(random, 0f, 360f), 0f);
            float scale = Next(random, .82f, 1.16f);
            cluster.localScale = new Vector3(scale * Next(random, .94f, 1.06f), scale, scale * Next(random, .94f, 1.06f));
            foreach (MonoBehaviour behaviour in cluster.GetComponentsInChildren<MonoBehaviour>(true))
                Object.DestroyImmediate(behaviour);
            foreach (Collider collider in cluster.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(collider);
        }
    }

    static void AddEdge(List<(Vector3 point, Vector3 inward)> points, Vector3 start, Vector3 end,
        Vector3 inward, float spacing)
    {
        float distance = Vector3.Distance(start, end);
        int count = Mathf.Max(2, Mathf.CeilToInt(distance / spacing));
        for (int i = 0; i < count; i++)
            points.Add((Vector3.Lerp(start, end, i / (float)count), inward));
    }

    static void PlaceBoundaryColliders(Transform parent)
    {
        float width = East - West;
        float depth = North - South;
        AddBoundary(parent, "北边界", new Vector3((West + East) * .5f, 2.5f, North), new Vector3(width, 5f, 2.5f));
        AddBoundary(parent, "南边界", new Vector3((West + East) * .5f, 2.5f, South), new Vector3(width, 5f, 2.5f));
        AddBoundary(parent, "西边界", new Vector3(West, 2.5f, (South + North) * .5f), new Vector3(2.5f, 5f, depth));
        AddBoundary(parent, "东边界", new Vector3(East, 2.5f, (South + North) * .5f), new Vector3(2.5f, 5f, depth));
    }

    static void AddBoundary(Transform parent, string name, Vector3 position, Vector3 size)
    {
        Transform item = CreateGroup(parent, name);
        item.position = position;
        BoxCollider collider = Undo.AddComponent<BoxCollider>(item.gameObject);
        collider.size = size;
    }

    static string DirectionName(Vector3 from, Vector3 to)
    {
        Vector2 delta = new(to.x - from.x, to.z - from.z);
        if (delta.sqrMagnitude < .01f)
            return "附近";
        float angle = Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg;
        int sector = Mathf.RoundToInt(Mathf.Repeat(angle, 360f) / 45f) % 8;
        return new[] { "北", "东北", "东", "东南", "南", "西南", "西", "西北" }[sector];
    }

    static float Next(System.Random random, float min, float max) =>
        min + (float)random.NextDouble() * (max - min);

    static Transform FindSignTemplate(Scene scene)
    {
        Transform template = All(scene).FirstOrDefault(item => item.name.EndsWith("招牌", StringComparison.Ordinal));
        if (template == null)
            throw new InvalidOperationException("WorldScene 缺少可复用的现有招牌外观。");
        return template;
    }

    static Transform FindTreeTemplate(Scene scene)
    {
        Transform template = All(scene).FirstOrDefault(item =>
            item.name.StartsWith("村外地形", StringComparison.Ordinal) &&
            item.GetComponentInChildren<MeshRenderer>(true) != null);
        if (template == null)
            throw new InvalidOperationException("WorldScene 缺少可复用的现有阔叶林簇资产。");
        return template;
    }

    static Transform CreateGroup(Transform parent, string name)
    {
        var item = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(item, "生成地图引导");
        item.transform.SetParent(parent, false);
        return item.transform;
    }

    static Transform Find(Scene scene, string name) => FindOptional(scene, name) ??
        throw new InvalidOperationException($"WorldScene 缺少 {name}。");

    static Transform FindOptional(Scene scene, string name) =>
        All(scene).FirstOrDefault(item => item.name == name);

    static IEnumerable<Transform> All(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform item in root.GetComponentsInChildren<Transform>(true))
                yield return item;
    }

    public static string Validate(Scene scene)
    {
        Transform root = Find(scene, GuidanceRootName);
        Transform signs = root.Find(SignpostRootName);
        Transform forest = root.Find(BoundaryRootName);
        Transform collisions = root.Find(CollisionRootName);
        if (signs == null || forest == null || collisions == null)
            throw new InvalidOperationException("地图引导生成根结构不完整。");
        if (signs.GetComponentsInChildren<VillageSignpostDialogue>(true).Length != 5)
            throw new InvalidOperationException("交互路牌数量应为 5。");
        if (forest.childCount < 24)
            throw new InvalidOperationException("森林边界林木数量不足。");
        if (collisions.GetComponentsInChildren<BoxCollider>(true).Length != 4)
            throw new InvalidOperationException("可玩区应有 4 段边界碰撞。");
        return $"地图引导已应用：{signs.childCount} 个路牌，{forest.childCount} 株复用林木，4 段边界碰撞。";
    }
}
