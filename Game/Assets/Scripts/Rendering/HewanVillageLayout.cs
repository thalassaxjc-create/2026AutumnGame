using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
#endif

/// <summary>Identifies the scene-owned exterior. The scene, not the daylight rig, owns the prefabs.</summary>
[ExecuteAlways, DisallowMultipleComponent]
public sealed class HewanVillageLayout : MonoBehaviour
{
    [Tooltip("进入游戏时按区域合并可编辑乔木。关闭后可对比渲染开销，或在运行时移动单独的树冠。")]
    public bool combineTreesAtRuntime = true;

    [Range(6, 24), Tooltip("合并区域边长（米）。小区域便于剔除视野外的树，大区域减少绘制次数。进入游戏时生效。")]
    public float treeBatchCellSize = 12f;

    [Tooltip("进入游戏时按区域合并可编辑散草。关闭后可在运行时移动单丛。林下大片保持独立。")]
    public bool combineGrassAtRuntime = true;

    public static bool SupersededExterior(MeshRenderer renderer, string id, bool houses)
    {
        var parent = renderer.transform.parent;
        return (houses && (id is "House_Optimized" or "House_Textured" or "RiverApron1" or "RiverApron2" or "GardenPotPair"
                    || (renderer.name == "20261202162826_f0e3e022" && id == "material")))
            || id.StartsWith("D | ", System.StringComparison.Ordinal)
            || id.StartsWith("E | ", System.StringComparison.Ordinal)
            || id.StartsWith("B | six red ivory", System.StringComparison.Ordinal)
            || (renderer.name == "木牌" && parent && parent.name is "铁匠铺招牌" or "杂货摊招牌" or "李婶家招牌")
            || id is "V4_Tree" or "V4_Tree_ContinuousWood"
            || id.StartsWith("OrchardTree", System.StringComparison.Ordinal)
            || id.StartsWith("StoneVerge", System.StringComparison.Ordinal);
    }

#if UNITY_EDITOR
    // The normal game lighting component owns these bindings in Play Mode.
    // In Edit Mode only bind the street atlas while a view of the exterior is rendering.
    static readonly int Room = Shader.PropertyToID("_HuiRoom");
    static readonly int Weave = Shader.PropertyToID("_HuiMaterials");
    HewanScenery preview;
    Texture previousAtlas;
    bool bound;

    void OnEnable()
    {
        EditorApplication.playModeStateChanged += OnPlayMode;
        AssemblyReloadEvents.beforeAssemblyReload += Stop;
        EditorApplication.delayCall += StartPreview;
    }

    void OnDisable()
    {
        EditorApplication.playModeStateChanged -= OnPlayMode;
        AssemblyReloadEvents.beforeAssemblyReload -= Stop;
        Stop();
    }

    void OnPlayMode(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode) Stop();
        if (state == PlayModeStateChange.EnteredEditMode) StartPreview();
    }

    void StartPreview()
    {
        if (!this || !isActiveAndEnabled || preview != null || EditorApplication.isPlayingOrWillChangePlaymode ||
            !gameObject.scene.isLoaded || gameObject.scene.path != SceneTransitionState.WorldScenePath) return;
        preview = new HewanScenery(gameObject.scene, true);
        RenderPipelineManager.beginCameraRendering += BeginView;
        RenderPipelineManager.endCameraRendering += EndView;
        SceneView.RepaintAll();
    }

    void BeginView(ScriptableRenderContext context, Camera camera)
    {
        if (bound || !this || Application.isPlaying || gameObject.scene != SceneManager.GetActiveScene() ||
            (camera.cameraType != CameraType.SceneView && camera.cameraType != CameraType.Game) ||
            Shader.GetGlobalFloat(Room) != 0) return;
        previousAtlas = Shader.GetGlobalTexture(Weave);
        preview.Bind();
        bound = true;
    }

    void EndView(ScriptableRenderContext context, Camera camera) => Restore();

    void Restore()
    {
        if (!bound) return;
        Shader.SetGlobalFloat(Room, 0);
        Shader.SetGlobalTexture(Weave, previousAtlas);
        previousAtlas = null;
        bound = false;
    }

    void Stop()
    {
        EditorApplication.delayCall -= StartPreview;
        RenderPipelineManager.beginCameraRendering -= BeginView;
        RenderPipelineManager.endCameraRendering -= EndView;
        Restore();
        preview?.Dispose();
        preview = null;
    }
#endif
}
