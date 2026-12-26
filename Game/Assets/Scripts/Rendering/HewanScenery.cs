using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Visual layers surveyed against the village, with a single lifetime for scene and preview.</summary>
internal sealed class HewanScenery : IDisposable
{
    static readonly int Surface = Shader.PropertyToID("_HuiKind");
    static readonly int Room = Shader.PropertyToID("_HuiRoom");
    static readonly int Weave = Shader.PropertyToID("_HuiMaterials");
    readonly List<Renderer> replaced = new();
    readonly List<(Renderer target, MaterialPropertyBlock old)> surfaces = new();
    readonly GameObject set;
    readonly HewanTreeBatches trees, grass;
    readonly Texture2D atlas;
    readonly int room;
    public bool Ready => set;
    public bool SceneOwned { get; }
    readonly Dictionary<Transform, CourtyardOcclusion> halls;
    internal bool HallObstructsView { get; private set; }

    public HewanScenery(Scene scene, bool preview = false)
    {
        room = scene.path == SceneTransitionState.WorkshopScenePath ? 2 :
            scene.path == SceneTransitionState.HomeScenePath ? 1 : 0;
        if (room == 0 && scene.path != SceneTransitionState.WorldScenePath) return;
        atlas = Resources.Load<Texture2D>("Rendering/HuiMaterials");
        var roots = scene.GetRootGameObjects();
        if (room == 0 && !preview) halls = new Dictionary<Transform, CourtyardOcclusion>();
        if (room == 0)
        {
            foreach (var root in roots)
            {
                var layout = root.GetComponentInChildren<HewanVillageLayout>(true);
                if (!layout) continue;
                // The saved exterior is authoritative, including deleted and duplicated lots.
                SceneOwned = true;
                set = layout.gameObject;
                BindSurfaces(roots, false, false, false, new MaterialPropertyBlock());
                if (!preview && Application.IsPlaying(set) && layout.combineTreesAtRuntime)
                {
                    var stand = layout.transform.Find("03 植被/可编辑乔木");
                    try { trees = new HewanTreeBatches(stand, layout.treeBatchCellSize); }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"树木合并失败，已保留原始树木渲染。{ex}", layout);
                    }
                }
                if (!preview && Application.IsPlaying(set) && layout.combineGrassAtRuntime)
                {
                    var patches = layout.transform.Find("03 植被/可编辑散草");
                    try { grass = new HewanTreeBatches(patches, 16f, grass: true); }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"散草合并失败，已保留原始草丛渲染。{ex}", layout);
                    }
                }
                return;
            }
        }
        if (preview) return;
        var model = Resources.Load<GameObject>("Rendering/HewanScenery");
        var pigment = Resources.Load<Material>("Rendering/TradePigment");
        var orchard = Resources.Load<Material>("Rendering/HuiOrchardPaint");
        if (!model || !pigment || !orchard || !atlas) return;
        string district = room == 0 ? "Town_" : room == 1 ? "Home_" : "Workshop_";
        set = Object.Instantiate(model, Vector3.zero, Quaternion.identity);
        set.name = "河湾 · " + district.TrimEnd('_');
        set.hideFlags = HideFlags.DontSave;
        if (set.scene != scene) SceneManager.MoveGameObjectToScene(set, scene);
        var parts = set.GetComponentsInChildren<MeshRenderer>(true);
        // Only exchange the legacy buildings when this import includes the full new street set.
        bool hasHouses = room == 0 && Array.Exists(parts, p => p.name == "Town_StewardsHouse")
            && Array.Exists(parts, p => p.name == "Town_RiverHouse")
            && Array.Exists(parts, p => p.name == "Town_LanternLane");
        bool hasCutaway = room == 2 && Array.Exists(parts, p => p.name == "Workshop_SouthSill");
        bool hasKitchen = room == 1 && Array.Exists(parts, p => p.name == "Home_Kitchen");
        var draper = Array.Find(parts, p => p.name == "Town_Brocade");
        if (draper && draper.bounds.center.x > 0) set.transform.Rotate(0,180,0);
        var settings = new MaterialPropertyBlock();
        foreach (var piece in parts)
        {
            // The old bracken blade batches sit underneath the replacement
            // grass cards. Keep the _Leaves batches, including the forest edge.
            bool oldBracken = piece.name.StartsWith("Town_Bracken_", StringComparison.Ordinal)
                && !piece.name.EndsWith("_Leaves", StringComparison.Ordinal);
            if (oldBracken || !piece.name.StartsWith(district, StringComparison.Ordinal))
            {
                piece.gameObject.SetActive(false);
                Release(piece.gameObject);
                continue;
            }
            if (piece.name == "Workshop_Dust" || piece.name.StartsWith("Town_Ridge_", StringComparison.Ordinal))
                piece.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            piece.sharedMaterial = piece.name.EndsWith("_Leaves", StringComparison.Ordinal) ? orchard : pigment;
            if (piece.name == "Town_CherryBank")
            {
                settings.SetFloat(Surface, 13);
                piece.SetPropertyBlock(settings);
                settings.Clear();
            }
            if (piece.name == "Town_StoveWing") BindHall(piece);
        }
        BindSurfaces(roots, hasHouses, hasCutaway, hasKitchen, settings);
    }

    void BindHall(Renderer part)
    {
        if (halls == null) return;
        // The chimney is a direct child of each house. Use that common frame so a renamed
        // or duplicated prefab fades independently of the original courtyard.
        Transform frame = set.transform;
        if (SceneOwned)
        {
            for (var t = part.transform.parent; t; t = t.parent)
                if (t.Find("Town_StoveWing"))
                {
                    frame = t;
                    break;
                }
        }
        if (!halls.TryGetValue(frame, out var hall))
            halls.Add(frame, hall = new CourtyardOcclusion());
        hall.Bind(part);
    }

    internal void UpdateSightline(Vector3 eye, Vector3 player, float seconds)
    {
        if (halls == null) return;
        HallObstructsView = false;
        foreach (var pair in halls)
        {
            pair.Value.Evaluate(eye, player, seconds);
            HallObstructsView |= pair.Value.Obstructing;
        }
    }

    void BindSurfaces(GameObject[] roots, bool hasHouses, bool hasCutaway, bool hasKitchen, MaterialPropertyBlock settings)
    {
        // Keep all old colliders and quest anchors. Don't enable anything hidden before the swap.
        foreach (var root in roots)
        foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
        {
            if (!renderer.enabled || !renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
            var id = filter.sharedMesh.name;
            if ((SceneOwned && id == "Town_StoveWing") ||
                id is "V4_Roofs" or "V4_DoorsAndWindows" or "V4_HouseWalls" or "HomeWallWithWicket")
                BindHall(renderer);
            if ((!SceneOwned && room == 0 && HewanVillageLayout.SupersededExterior(renderer, id, hasHouses))
                // Only replace the visible face of the south wall. Preserve the solid wall,
                // door trigger and the original scene's choice of low or high collider.
                || (hasCutaway && (id == "墙裙石脚和木压条" ||
                    (renderer.transform.parent && renderer.transform.parent.name is "SouthFull" or "SouthLow")))
                || (hasKitchen && (renderer.name is "CrockA" or "CrockB" or "Sink")
                    && renderer.transform.parent && renderer.transform.parent.name == "Kitchen")
                || (room == 2 && (renderer.name is "DoorASill" or "DoorBSill") && renderer.bounds.center.sqrMagnitude < .1f))
            {
                replaced.Add(renderer);
                renderer.enabled = false;
                continue;
            }
            float kind = SurfaceKind(renderer, id);
            if (kind == 0) continue;
            MaterialPropertyBlock old = null;
            if (renderer.HasPropertyBlock())
            {
                old = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(old);
            }
            surfaces.Add((renderer,old));
            renderer.GetPropertyBlock(settings);
            settings.SetFloat(Surface,kind);
            renderer.SetPropertyBlock(settings);
        }
    }

    float SurfaceKind(Renderer renderer, string id)
    {
        if (room != 0) return 0;
        if (id == "Town_CherryBank") return 13;
        if (renderer.sharedMaterial)
        {
            switch (renderer.sharedMaterial.name)
            {
                case "NatureBambooCulm": return 6;
                case "NatureBambooLeaf": return 7;
                case "NatureSpottedCulm": return 8;
                case "NatureSpottedLeaf": return 9;
                case "ForestSoil": return 10;
                case "MarketPlum" when renderer.name == "木牌": return 11;
            }
        }
        if (id == "BendingStream") return 3;
        if (id is "SouthValley" or "VillageLand" or "WesternFoothills" || id.StartsWith("Peak",StringComparison.Ordinal)) return 2;
        if (id == "Footbridge") return 4;
        if (id is "House_Optimized" or "House_Textured" or "House_Clean_Closed" or "V4_HouseWalls" or "HomeWallWithWicket") return 5;
        if (!renderer.sharedMaterial || renderer.sharedMaterial.name != "CourtyardStone") return 0;
        // The narrow paving and treads share a material with the larger
        // terrace slabs. Keep their warmer limestone independent of the yards.
        var parent = renderer.transform.parent;
        var group = parent && parent.parent ? parent.parent.name : null;
        return group is "街巷 · 石板路" or "石阶" ? 12 : 1;
    }

    public void Bind()
    {
        Shader.SetGlobalTexture(Weave, atlas);
        Shader.SetGlobalFloat(Room, Ready ? room+1 : 0);
    }

    public static void Reset()
    {
        Shader.SetGlobalTexture(Weave, null);
        Shader.SetGlobalFloat(Room, 0);
    }

    public void Dispose()
    {
        grass?.Dispose();
        trees?.Dispose();
        if (halls != null)
        {
            foreach (var pair in halls) pair.Value.Dispose();
            halls.Clear();
        }
        foreach (var pair in surfaces) if (pair.target) pair.target.SetPropertyBlock(pair.old);
        foreach (var r in replaced) if (r) r.enabled = true;
        surfaces.Clear();
        replaced.Clear();
        if (SceneOwned || !set) return;
        set.SetActive(false);
        Release(set);
    }

    static void Release(GameObject item)
    {
        if (Application.isPlaying) Object.Destroy(item);
        else Object.DestroyImmediate(item);
    }
}
