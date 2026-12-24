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
    readonly Texture2D atlas;
    readonly int room;
    public bool Ready => set;
    internal readonly CourtyardOcclusion hall;

    public HewanScenery(Scene scene)
    {
        room = scene.path == SceneTransitionState.WorkshopScenePath ? 2 :
            scene.path == SceneTransitionState.HomeScenePath ? 1 : 0;
        if (room == 0 && scene.path != SceneTransitionState.WorldScenePath) return;
        var model = Resources.Load<GameObject>("Rendering/HewanScenery");
        var pigment = Resources.Load<Material>("Rendering/TradePigment");
        var orchard = Resources.Load<Material>("Rendering/HuiOrchardPaint");
        atlas = Resources.Load<Texture2D>("Rendering/HuiMaterials");
        if (!model || !pigment || !orchard || !atlas) return;
        if (room == 0) hall = new CourtyardOcclusion();
        var roots = scene.GetRootGameObjects();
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
        foreach (var piece in parts)
        {
            if (!piece.name.StartsWith(district, StringComparison.Ordinal))
            {
                piece.gameObject.SetActive(false);
                Release(piece.gameObject);
                continue;
            }
            if (piece.name == "Workshop_Dust" || piece.name.StartsWith("Town_Ridge_", StringComparison.Ordinal))
                piece.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            piece.sharedMaterial = piece.name.EndsWith("_Leaves", StringComparison.Ordinal) ? orchard : pigment;
            if (piece.name == "Town_StoveWing") hall?.Bind(piece);
        }
        // Keep all old colliders and quest anchors. Don't enable anything hidden before the swap.
        var settings = new MaterialPropertyBlock();
        foreach (var root in roots)
        foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
        {
            if (!renderer.enabled || !renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
            var id = filter.sharedMesh.name;
            if (id is "V4_Roofs" or "V4_DoorsAndWindows" or "V4_HouseWalls" or "HomeWallWithWicket") hall?.Bind(renderer);
            // The loose shore model overlaps both the wash yard and the river, and has no collider.
            bool oldWharf = renderer.name == "20261202162826_f0e3e022" && id == "material";
            if ((hasHouses && (oldWharf || id is "House_Optimized" or "House_Textured" or "RiverApron1" or "RiverApron2" or "GardenPotPair"))
                // Only replace the visible face of the south wall. Preserve the solid wall,
                // door trigger and the original scene's choice of low or high collider.
                || (hasCutaway && (id == "墙裙石脚和木压条" ||
                    (renderer.transform.parent && renderer.transform.parent.name is "SouthFull" or "SouthLow")))
                || (hasKitchen && (renderer.name is "CrockA" or "CrockB" or "Sink")
                    && renderer.transform.parent && renderer.transform.parent.name == "Kitchen")
                || (room == 2 && (renderer.name is "DoorASill" or "DoorBSill") && renderer.bounds.center.sqrMagnitude < .1f)
                || (room == 0 && (id.StartsWith("D | ", StringComparison.Ordinal) || id.StartsWith("E | ", StringComparison.Ordinal)
                || id.StartsWith("B | six red ivory", StringComparison.Ordinal)
                || (renderer.name == "木牌" && renderer.transform.parent &&
                    renderer.transform.parent.name is "铁匠铺招牌" or "杂货摊招牌" or "李婶家招牌")
                || id is "V4_Tree" or "V4_Tree_ContinuousWood"
                || id.StartsWith("OrchardTree", StringComparison.Ordinal)
                || id.StartsWith("StoneVerge", StringComparison.Ordinal))))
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
        return renderer.sharedMaterial && renderer.sharedMaterial.name == "CourtyardStone" ? 1 : 0;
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
        hall?.Dispose();
        foreach (var pair in surfaces) if (pair.target) pair.target.SetPropertyBlock(pair.old);
        foreach (var r in replaced) if (r) r.enabled = true;
        surfaces.Clear();
        replaced.Clear();
        if (!set) return;
        set.SetActive(false);
        Release(set);
    }

    static void Release(GameObject item)
    {
        if (Application.isPlaying) Object.Destroy(item);
        else Object.DestroyImmediate(item);
    }
}
