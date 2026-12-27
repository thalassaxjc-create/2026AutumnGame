using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// The menu locates saved instances. The legacy conversion below is intentionally one-shot.
internal sealed class HewanVillageAuthoring
{
    const string Art = "Assets/Art/HewanVillage";
    const string Prefabs = Art + "/Buildings";
    const string World = "Assets/Resources/Rendering/HewanScenery.fbx";
    const string Lots = Art + "/HewanBuildingLots.fbx";
    const string Trades = "Assets/Resources/Rendering/RiverTrades.fbx";
    const string Display = "河湾 · Town";
    internal const string HouseModels = Prefabs + "/共用房型";
    const string Props = Art + "/Props";

    [MenuItem("宣纸帘/河湾场景/打开摆件预制体")]
    static void ShowProps()
    {
        var folder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(Props);
        Selection.activeObject = folder;
        EditorGUIUtility.PingObject(folder);
    }

    [MenuItem("宣纸帘/河湾场景/定位下一件同款摆件")]
    static void LocateProp()
    {
        var selected = Selection.activeGameObject;
        if (!selected) { ShowProps(); return; }
        if (!EditorUtility.IsPersistent(selected))
            selected = PrefabUtility.GetNearestPrefabInstanceRoot(selected) ?? selected;
        var original = PrefabUtility.GetCorrespondingObjectFromOriginalSource(selected);
        var model = original ? original : selected;
        var path = AssetDatabase.GetAssetPath(model);
        if (string.IsNullOrEmpty(path) || !path.StartsWith(Props + "/", StringComparison.Ordinal))
        {
            ShowProps();
            return;
        }
        var scene = SceneManager.GetSceneByPath(SceneTransitionState.WorldScenePath);
        if (!scene.isLoaded || PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            Debug.Log("请在 WorldScene 中定位摆件。");
            return;
        }
        var matches = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
            .Where(t => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) &&
                        PrefabUtility.GetCorrespondingObjectFromOriginalSource(t.gameObject) == model)
            .Select(t => t.gameObject).ToList();
        if (matches.Count == 0)
        {
            Debug.Log($"场景中没有放置「{model.name}」。", model);
            return;
        }
        Selection.activeGameObject = matches[(matches.IndexOf(selected) + 1) % matches.Count];
        EditorGUIUtility.PingObject(Selection.activeGameObject);
        SceneView.lastActiveSceneView?.FrameSelected();
    }

    [MenuItem("宣纸帘/河湾场景/切换摆件组合")]
    static void ChoosePropStyle()
    {
        var selected = Selection.activeGameObject;
        var root = selected && !EditorUtility.IsPersistent(selected)
            ? PrefabUtility.GetNearestPrefabInstanceRoot(selected) : null;
        var menu = root ? PropMenu(root) : null;
        if (menu == null)
        {
            Debug.Log("请在场景里选择陶罐、竹筐、食盆、花盆、晒盘、纸灯笼或宫灯。");
            return;
        }
        menu.ShowAsContext();
    }

    internal static GenericMenu PropMenu(GameObject root)
    {
        var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(root);
        if (!source || !AssetDatabase.GetAssetPath(source).StartsWith(Props + "/", StringComparison.Ordinal))
            return null;
        string kind = source.name;
        if (kind is not ("陶罐" or "竹筐" or "花盆" or "食盆" or "晒盘" or "纸灯笼" or "宫灯"))
            return null;

        // Match authored children even if the instance was renamed. Ignore added objects.
        var parts = root.transform.Cast<Transform>()
            .Select(t => (instance: t.gameObject, original: PrefabUtility.GetCorrespondingObjectFromOriginalSource(t)))
            .Where(p => p.original && p.original.parent == source.transform).ToArray();
        var menu = new GenericMenu();
        void Option(string label, params string[] enabled)
        {
            bool Active(Transform part) => enabled.Contains(part.name);
            bool current = parts.All(p => p.instance.activeSelf == Active(p.original));
            menu.AddItem(new GUIContent(label), current, () =>
            {
                foreach (var (item, part) in parts)
                {
                    if (!item || !part || item.activeSelf == Active(part)) continue;
                    Undo.RecordObject(item, "切换摆件组合");
                    item.SetActive(Active(part));
                    PrefabUtility.RecordPrefabInstancePropertyModifications(item);
                }
            });
        }

        if (kind is not ("纸灯笼" or "宫灯")) Option("空");
        foreach (var part in parts)
        {
            var label = part.original.name;
            if (kind == "花盆" && label == "花朵") Option("绿叶和花朵", "绿叶", "花朵");
            else Option(label, label);
        }

        if (kind is "陶罐" or "花盆" or "食盆" or "晒盘")
        {
            var target = kind == "晒盘" ? parts.FirstOrDefault(p => p.original.name == "晾晒物").instance : root;
            if (!target || !target.TryGetComponent<MeshRenderer>(out var renderer)) return menu;
            foreach (var id in AssetDatabase.FindAssets("t:Material", new[] { Art + "/PropMaterials" }))
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(id));
                if (!mat) continue;
                menu.AddItem(new GUIContent("配色/" + mat.name), renderer.sharedMaterial == mat, () =>
                {
                    if (!renderer || !mat) return;
                    Undo.RecordObject(renderer, "切换摆件配色");
                    renderer.sharedMaterial = mat;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                });
            }
        }
        return menu;
    }

    // An exterior keeps the lot's own colliders and decorations. Edit the nested
    // model asset to change the same elevation on all the other lots as well.
    internal static GameObject SharedHouseModel(GameObject selected)
    {
        if (!selected) return null;
        var root = PrefabUtility.GetCorrespondingObjectFromOriginalSource(selected);
        root = (root ? root : selected).transform.root.gameObject;
        string path = AssetDatabase.GetAssetPath(root);
        if (string.IsNullOrEmpty(path) || !path.StartsWith(Prefabs + "/", StringComparison.Ordinal)) return null;
        if (path.StartsWith(HouseModels + "/", StringComparison.Ordinal)) return root;

        foreach (Transform child in root.transform)
        {
            var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(child.gameObject);
            if (source && AssetDatabase.GetAssetPath(source).StartsWith(HouseModels + "/", StringComparison.Ordinal))
                return source;
        }
        return null;
    }

    [MenuItem("宣纸帘/河湾场景/打开共用房型")]
    static void OpenSharedHouseModel()
    {
        var model = SharedHouseModel(Selection.activeGameObject);
        if (model)
        {
            AssetDatabase.OpenAsset(model);
            return;
        }
        var folder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(HouseModels);
        Selection.activeObject = folder;
        EditorGUIUtility.PingObject(folder);
    }

    [MenuItem("宣纸帘/河湾场景/定位可编辑建筑")]
    static void LocateBuildings()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var scene = SceneManager.GetSceneByPath(SceneTransitionState.WorldScenePath);
        if (!scene.isLoaded)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
        }
        var layout = scene.GetRootGameObjects().Select(r => r.GetComponentInChildren<HewanVillageLayout>(true))
            .FirstOrDefault(t => t);
        var group = layout ? layout.transform.Find("01 建筑") : null;
        if (!group)
        {
            Debug.LogWarning("请检查 WorldScene 中的河湾村建筑层级。");
            return;
        }
        var house = group.Find("中街/建筑 · 药草人家");
        if (!house) house = group.GetComponentsInChildren<Transform>(true)
            .FirstOrDefault(t => PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject));
        Selection.activeGameObject = (house ? house : group).gameObject;
        EditorGUIUtility.PingObject(Selection.activeGameObject);
        if (house && SceneView.lastActiveSceneView) SceneView.lastActiveSceneView.FrameSelected();
    }

    static readonly HashSet<string> Split = new()
    {
        "LanternLane", "TeaHills", "RiverHouse", "Cove", "MillTerrace", "StewardsHouse",
        "WashYard", "TwinCreeks", "TeaCourt", "LotusCourt", "FirstLight", "Balcony"
    };

    sealed class Part
    {
        public MeshFilter source;
        public Quaternion correction;
        public Vector3 Centre => correction * source.GetComponent<MeshRenderer>().bounds.center;
    }

    readonly Dictionary<string, List<Part>> pieces = new();
    readonly Dictionary<string, Transform> sections = new();
    readonly List<string> report = new();
    readonly HashSet<Transform> usedSites = new();
    readonly Transform[] nodes;
    readonly Scene scene;
    readonly Material ink = Resources.Load<Material>("Rendering/TradePigment");
    readonly Material leaves = Resources.Load<Material>("Rendering/HuiOrchardPaint");
    Transform buildings, props, plants;
    int count;

    HewanVillageAuthoring(Scene scene)
    {
        this.scene = scene;
        nodes = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
    }

    static Transform Group(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    Transform Section(Transform category, string title)
    {
        string key = category.name + title;
        if (!sections.TryGetValue(key, out var t)) sections.Add(key, t = Group(category, title));
        return t;
    }

    Transform Site(string name)
    {
        var matches = nodes.Where(t => t.name == name).ToArray();
        if (matches.Length != 1) throw new InvalidDataException($"{name} 有 {matches.Length} 个同名锚点");
        return matches[0];
    }

    void Load(string file, string reference, bool flipPositive)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(file);
        if (!model) throw new FileNotFoundException(file);
        var filters = model.GetComponentsInChildren<MeshFilter>(true);
        var sample = filters.Single(f => f.name == reference);
        bool flip = (sample.GetComponent<Renderer>().bounds.center.x > 0f) == flipPositive;
        var fix = flip ? Quaternion.Euler(0, 180, 0) : Quaternion.identity;
        foreach (var f in filters)
        {
            if (file == Trades)
            {
                if (f.name == "Arcade") continue;
            }
            else if (!f.name.StartsWith("Town_",StringComparison.Ordinal)) continue;
            bool foliage = f.name.EndsWith("_Leaves",StringComparison.Ordinal);
            string key = file == Trades ? f.name : f.name.Substring(5);
            if (foliage) key = key.Substring(0, key.Length - "_Leaves".Length);
            if (file == World && Split.Contains(key)) continue;
            if (!foliage && key.StartsWith("Bracken_", StringComparison.Ordinal)) continue;
            if (!f.sharedMesh || !AssetDatabase.Contains(f.sharedMesh)) throw new InvalidDataException(f.name);
            if (foliage && !f.sharedMesh.HasVertexAttribute(VertexAttribute.TexCoord1))
                throw new InvalidDataException("植被尚未导入 " + f.name);
            if (!pieces.TryGetValue(key, out var list)) pieces.Add(key, list = new List<Part>());
            list.Add(new Part { source = f, correction = fix });
        }
    }

    // Use the imported subassets directly. Foliage reimports update the same mesh references.
    void Attach(Transform parent, string key, Transform local = null)
    {
        if (!pieces.TryGetValue(key, out var parts)) throw new InvalidDataException("缺少网格 " + key);
        pieces.Remove(key);
        foreach (var part in parts)
        {
            var source = part.source;
            var t = Group(parent, source.name);
            var position = part.correction * source.transform.position;
            var rotation = part.correction * source.transform.rotation;
            if (local)
            {
                t.SetParent(local, false);
                t.SetLocalPositionAndRotation(position, rotation);
            }
            else t.SetPositionAndRotation(position, rotation);
            t.localScale = source.transform.lossyScale;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = source.name.EndsWith("_Leaves", StringComparison.Ordinal) ? leaves : ink;
            if (source.name.StartsWith("Town_Ridge_", StringComparison.Ordinal)) r.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    // Keep the unique world objects outside prefab instances. A duplicate house then has
    // walls and collision, but never another NPC, door transition or spawn identifier.
    static void Follow(Transform site, Transform model)
    {
        var link = Group(site.parent, "联动 · " + site.name);
        link.SetPositionAndRotation(model.position, model.rotation);
        site.SetParent(link, true);
        var source = new ConstraintSource { sourceTransform = model, weight = 1 };
        var pose = link.gameObject.AddComponent<ParentConstraint>();
        pose.AddSource(source);
        pose.translationAtRest = link.localPosition;
        pose.rotationAtRest = link.localEulerAngles;
        pose.SetTranslationOffset(0, Vector3.zero);
        pose.SetRotationOffset(0, Vector3.zero);
        pose.weight = 1;
        pose.locked = true;
        pose.constraintActive = true;
        var scale = link.gameObject.AddComponent<ScaleConstraint>();
        scale.AddSource(source);
        scale.scaleAtRest = Vector3.one;
        // ScaleConstraint multiplies by this offset. Zero collapses the NPCs and triggers.
        scale.scaleOffset = Vector3.one;
        scale.weight = 1;
        scale.locked = true;
        scale.constraintActive = true;
    }

    // Preserve the original nonuniform local frames. Moving a collider directly through
    // a scaled parent would change its footprint and the edge of the player's path.
    static void CarrySolids(Transform site, Transform target)
    {
        Transform group = null;
        foreach (var child in site.Cast<Transform>().ToArray())
        {
            // The tea owner and notice, hall spawns, shopkeepers and approach triggers
            // are scene-specific. Unity keeps references to the moved static tea model.
            if (child.GetComponentsInChildren<MonoBehaviour>(true).Any(b =>
                    b && b.GetType().Assembly == typeof(HewanVillageLayout).Assembly)) continue;
            if (child.GetComponentsInChildren<Collider>(true).Any(c => c.isTrigger)) continue;
            bool solid = child.GetComponentsInChildren<Collider>().Any(c => c.enabled);
            bool visible = child.GetComponentsInChildren<MeshRenderer>().Any(r => r.enabled);
            if (!solid && !visible) continue;
            if (!group)
            {
                group = Group(target, "原构件 · " + site.name);
                group.SetPositionAndRotation(site.position, site.rotation);
                group.localScale = site.lossyScale;
            }
            child.SetParent(group, false);
        }
    }

    Transform Make(string section, string label, Vector3 position, Quaternion rotation, string models,
        string sites = "", string trade = "", string mount = "")
    {
        var root = Group(Section(buildings,section), "建筑 · " + label);
        root.SetPositionAndRotation(position, rotation);
        foreach (string key in models.Split(new[]{','}, StringSplitOptions.RemoveEmptyEntries)) Attach(root, key);
        var anchors = sites.Split(new[]{'|'}, StringSplitOptions.RemoveEmptyEntries).Select(Site).ToArray();
        if (trade.Length > 0)
        {
            var anchor = Site(mount);
            var socket = Group(root, "附饰 · " + trade);
            socket.SetPositionAndRotation(anchor.position, anchor.rotation);
            socket.localScale = anchor.lossyScale;
            Attach(root, trade, socket);
        }
        foreach (var anchor in anchors)
        {
            if (!usedSites.Add(anchor)) throw new InvalidOperationException(anchor.name);
            CarrySolids(anchor, root);
        }

        if (root.GetComponentsInChildren<MonoBehaviour>(true).Any(c => c && c.GetType().Assembly == typeof(HewanVillageLayout).Assembly)
            || root.GetComponentsInChildren<Collider>(true).Any(c => c.isTrigger))
            throw new InvalidDataException("预制体带有交互 " + label);
        if (!root.GetComponentsInChildren<MeshRenderer>().Any(r=>r.enabled)) throw new InvalidDataException(label);
        var path = Prefabs + "/" + label + ".prefab";
        root.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        var prefab = PrefabUtility.SaveAsPrefabAssetAndConnect(root.gameObject, path, InteractionMode.AutomatedAction, out bool ok);
        if (!ok || !prefab) throw new IOException(path);
        root.SetPositionAndRotation(position,rotation);
        root.name = "建筑 · " + label;
        PrefabUtility.RecordPrefabInstancePropertyModifications(root);
        PrefabUtility.RecordPrefabInstancePropertyModifications(root.gameObject);
        foreach (var anchor in anchors)
            if (anchor.GetComponentsInChildren<MonoBehaviour>(true).Any(b => b && b.GetType().Assembly == typeof(HewanVillageLayout).Assembly)
                    || anchor.name is "杂货摊" or "铁匠铺外炉" or "王老板茶摊")
                Follow(anchor, root);
        report.Add($"{label}\t{position:F3}\t{root.GetComponentsInChildren<Collider>().Length}\t{path}");
        count++;
        return root;
    }

    void AtSite(string section, string site, string models, string trade = "", string socket = "", string extra = "", string title = "")
    {
        var t = Site(site);
        Make(section, title.Length == 0 ? site : title, t.position, t.rotation, models,
             site + (extra.Length > 0 ? "|" + extra : ""), trade, socket);
    }

    void Place(string section, string title, string key, float x, float z, float y, float angle)
        => Make(section, title, new Vector3(x,y,z), Quaternion.Euler(0, -angle, 0), key);

    void Houses()
    {
        const string town = "中街", south = "南街", north = "北市", gate = "村口", bank = "沿溪", hill = "远山";
        AtSite(gate, "桥东村口", "GateWalls", "EastGate", "悬灯牌楼", title:"村口牌楼");
        AtSite(south, "舅舅家", "Yard,CourtPorch,StoveWing", "Doorstep", "门前双灯");
        AtSite(south, "宣纸帘工坊 · 南门与竹林侧门", "BambooHouse,PaperEaves", "Weaver", "篾帘展架", title:"宣纸帘工坊");
        AtSite(south, "南门人家", "SouthernGate");
        AtSite(north, "北市楼 · 朱白布幌", "MarketTerrace", title:"北市楼");
        AtSite(north, "王老板茶摊", "TeaGarden", "Teahouse", "王老板茶摊", "王家茶铺", "王家茶铺");
        AtSite(north, "杂货摊", "Brocade", title:"杂货铺");
        AtSite(north, "铁匠铺外炉", "Forgemaster", extra:"铁匠铺", title:"铁匠铺");
        AtSite(town, "李婶家 · 斑竹地外巷", "LiBamboo", title:"李婶家");
        AtSite(town, "府上管事宅", "Steward");
        Place(town, "管事宅后厨", "StewardKitchen", -11.953f,39.738f,2.267f,-6);
        AtSite(town, "药草人家", "Herbalist");
        AtSite(town, "双溪人家", "TwinHome");
        AtSite(town, "溪边后屋", "CreekBack");
        AtSite(town, "河埠人家", "QuayHouse");
        AtSite(town, "南溪染坊", "DyeHouse");
        AtSite(town, "巷尾小屋", "AlleyEnd");
        AtSite(town, "巷中民居", "AlleyHome");
        AtSite(south, "晒茶人家", "SunTea");
        AtSite(south, "荷塘小院", "LotusHome");
        AtSite(south, "溪畔民居", "CreekHome");
        AtSite(south, "南埠人家", "SouthHome");
        AtSite(south, "林中小筑", "ForestHome");
        AtSite(south, "西园老屋", "WestHome");
        Place(gate, "灯巷正屋", "LanternCourt", 4.305f,72.05f,1.894f,4);
        var kitchen = new Vector3(4.305f,1.894f,72.05f) + Quaternion.Euler(0,-4,0) * new Vector3(-5.371f,-.021f,-1.285f);
        Place(gate, "灯巷小厨", "LanternKitchen", kitchen.x,kitchen.z,kitchen.y,4);
        Place(gate, "灯巷东屋", "LanternEast", 15.32f,72.146f,1.934f,-77);
        Place(gate, "灯巷北屋", "LanternNorth", 11.41f,82.238f,1.505f,17);
        Place(gate, "灯巷后宅一", "LanternBackA", 4.145f,81.063f,1.527f,-8);
        Place(gate, "灯巷后宅二", "LanternBackB", 18.48f,79.53f,2.461f,36);
        Place(gate, "灯巷后宅三", "LanternBackC", 22.1f,68.707f,2.23f,53);
        Place(gate, "灯巷后宅四", "LanternBackD", -4.45f,78.61f,-.524f,3);
        Place(bank, "芦苇埠凉棚", "ReedQuay", 8.648f,11.202f,-.404f,-76);
        Place(bank, "近岸竹棚", "CoveShed", -8.743f,4.056f,.96f,-13);
        Place(bank, "水岸布庄", "RiversideA", 11.928f,22.697f,-.39f,-87);
        Place(bank, "水岸柴屋", "RiversideB", 12.921f,29.898f,-.408f,1);
        Place(bank, "水岸茶舍", "RiversideC", 10.12f,39.94f,-.431f,-104);
        Place(bank, "溪湾瓷坊", "CoveA", 8.987f,3.794f,-.433f,-69);
        Place(bank, "溪湾小屋", "CoveB", 5.677f,-3.77f,-.436f,-68);
        Place(bank, "溪湾老屋", "CoveC", -5.059f,-14.794f,-.44f,-137);
        Place(bank, "溪湾木楼", "CoveD", -19.865f,-24.393f,-.441f,-143);
        Place(bank, "溪湾南屋", "CoveE", -31.679f,-33.776f,-.421f,-114);
        Place(hill, "茶山一", "RidgeA", -45,71,.16f,-6);
        Place(hill, "茶山二", "RidgeB", -51.92f,70.79f,.16f,3);
        Place(hill, "茶山三", "RidgeC", -41,76,.16f,85);
        Place(hill, "茶山四", "RidgeD", -25.65f,73.93f,.16f,22);
        Place(hill, "磨坊木楼", "MillA", -94.3f,-50.178f,-.275f,159);
        Place(hill, "磨坊窑屋", "MillB", -86.81f,-51.353f,-.275f,176);
        Place(hill, "磨坊院落", "MillC", -69.337f,-52.72f,-.275f,-177);
        Place(hill, "磨坊老屋", "MillD", -60.526f,-51.31f,-.275f,-163);
    }

    void Surroundings()
    {
        foreach (var key in pieces.Keys.OrderBy(t => t, StringComparer.Ordinal).ToArray())
        {
            var section = key.Split('_')[0] switch
            {
                "Orchard" => Section(plants, "乔木与花树"),
                "Bracken" => Section(plants, "林下草地"),
                "Glen" or "SpottedGarden" => Section(plants, "竹林与庭园"),
                "Gardens" or "CherryBank" or "LiGarden" => Section(plants, "花圃与灌木"),
                "Hills" or "Ridge" => Section(plants, "山坡与远林"),
                "Quay" or "QuayLane" or "WashSteps" or "BridgeLights" => Section(props, "水岸与桥灯"),
                "Moss" => Section(props, "林间山石"),
                "NorthRoof" or "Rest" => Section(props, "街景与院墙"),
                _ => throw new InvalidDataException("未分配的建筑组件 " + key)
            };
            var pivot = Group(section, key);
            pivot.position = pieces[key][0].Centre;
            Attach(pivot, key);
        }
    }

    static void Hide(MeshRenderer renderer)
    {
        renderer.enabled = false;
        if (PrefabUtility.IsPartOfPrefabInstance(renderer)) PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
    }

    public static void Convert(Scene scene, string reportPath)
    {
        if (scene.path != SceneTransitionState.WorldScenePath || !scene.isLoaded || scene.isDirty ||
            EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene() != scene)
            throw new InvalidOperationException("需要已保存的 WorldScene。");
        new HewanVillageAuthoring(scene).Build(reportPath);
    }

    void Build(string reportPath)
    {
        if (nodes.Any(t => t.GetComponent<HewanVillageLayout>())) throw new InvalidOperationException("场景已经拆分，保留现有摆放。");
        if (Directory.Exists(Prefabs) && Directory.EnumerateFiles(Prefabs, "*.prefab").Any())
            throw new InvalidOperationException("已有建筑预制体，取消旧场景转换以保留现有编辑。");
        if (!ink || !leaves) throw new InvalidDataException("缺少河湾材质。");
        Load(World, "Town_Brocade", true);
        Load(Lots, "Town_GateWalls", false);
        Load(Trades, "Arcade", false);
        if (!AssetDatabase.IsValidFolder(Prefabs)) AssetDatabase.CreateFolder(Art, "Buildings");
        foreach (var t in nodes)
        {
            if (!t.TryGetComponent<MeshRenderer>(out var r) || !r.enabled || !t.TryGetComponent<MeshFilter>(out var f) || !f.sharedMesh) continue;
            if (HewanVillageLayout.SupersededExterior(r, f.sharedMesh.name, true)) Hide(r);
        }
        var root = Group(null, Display);
        root.SetParent(Site("河湾山村"), true);
        buildings = Group(root, "01 建筑");
        props = Group(root, "02 装饰");
        plants = Group(root, "03 植被");
        Houses();
        Surroundings();
        root.gameObject.AddComponent<HewanVillageLayout>();
        root.SetAsFirstSibling();
        report.Insert(0, $"建筑 {count}，装饰 {props.GetComponentsInChildren<MeshRenderer>().Length}，植被 {plants.GetComponentsInChildren<MeshRenderer>().Length}");
        File.WriteAllLines(reportPath, report);
        EditorSceneManager.MarkSceneDirty(scene);
    }
}
