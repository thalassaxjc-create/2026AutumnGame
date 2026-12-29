using UnityEngine;
using UnityEngine.SceneManagement;

// Both textures are imported subassets. No per-camera or per-renderer allocation.
public sealed class WorldAmbientOcclusion : ScriptableObject
{
    public const string Resource = "Rendering/WorldAmbientOcclusion";
    public Texture3D index, atlas;
    public Vector3 origin;
    public float spacing;
    public int brickSize;
    public float strength = .5f;
    static readonly int Index = Shader.PropertyToID("_VillageAOIndex");
    static readonly int Atlas = Shader.PropertyToID("_VillageAOAtlas");
    static readonly int Origin = Shader.PropertyToID("_VillageAOOrigin");
    static readonly int Grid = Shader.PropertyToID("_VillageAOGrid");
    static readonly int Strength = Shader.PropertyToID("_VillageAOStrength");

    public static void Bind(WorldAmbientOcclusion data)
    {
        bool valid = data && data.index && data.atlas && SystemInfo.supports3DTextures;
        Shader.SetGlobalFloat(Strength, valid ? Mathf.Clamp01(data.strength) : 0);
        Shader.SetGlobalTexture(Index, valid ? data.index : null);
        Shader.SetGlobalTexture(Atlas, valid ? data.atlas : null);
        if (!valid) return;
        var p = data.origin;
        Shader.SetGlobalVector(Origin, new Vector4(p.x, p.y, p.z, 1f / data.spacing));
        Shader.SetGlobalVector(Grid, new Vector4(data.index.width, data.index.height, data.index.depth, data.brickSize));
        Shader.SetGlobalVector("_VillageAOInvSize", new Vector4(1f/data.atlas.width, 1f/data.atlas.height, 1f/data.atlas.depth, 0));
    }

    public static void Refresh()
    {
        Bind(SceneManager.GetActiveScene().path == SceneTransitionState.WorldScenePath
            ? Resources.Load<WorldAmbientOcclusion>(Resource) : null);
    }

    static void Changed(Scene previous, Scene next) => Refresh();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Shutdown()
    {
        SceneManager.activeSceneChanged -= Changed;
        Application.quitting -= Shutdown;
        Bind(null);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartSession()
    {
        Shutdown();
        SceneManager.activeSceneChanged += Changed;
        Application.quitting += Shutdown;
        Refresh();
    }

#if UNITY_EDITOR
    [UnityEditor.Callbacks.DidReloadScripts]
    static void Resume()
    {
        if (Application.isPlaying) StartSession();
    }
#endif
}
