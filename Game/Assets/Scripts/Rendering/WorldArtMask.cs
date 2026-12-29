using System;
using UnityEngine;
using UnityEngine.SceneManagement;

// Pixel centers are in world XZ, +Z up. No scene objects or material instances are needed.
public sealed class WorldArtMask : ScriptableObject
{
    public const string Resource = "Rendering/WorldArtMask";
    public const int Width = 1536, Height = 1152;
    public static readonly Rect Area = new Rect(-240, -104, 384, 288);
    [SerializeField, HideInInspector] byte[] png;
    public bool HasPaint => png != null && png.Length > 0;

    static readonly int MapId = Shader.PropertyToID("_VillageArtMask");
    static readonly int UvId = Shader.PropertyToID("_VillageArtUV");
    static readonly int ViewId = Shader.PropertyToID("_VillageArtView");
    static Texture2D runtimeMap;

    public static void Bind(Texture2D texture, int view = 1)
    {
        Shader.SetGlobalVector(UvId, new Vector4(Area.x, Area.y, 1f / Area.width, 1f / Area.height));
        Shader.SetGlobalTexture(MapId, texture);
        Shader.SetGlobalFloat(ViewId, texture ? view : 0);
    }

    public Texture2D Decode(bool editable)
    {
        if (!HasPaint && !editable) return null;
        var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false, true)
        {
            name = "WorldScene Art Mask", hideFlags = HideFlags.HideAndDontSave,
            filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
        };
        if (!HasPaint)
        {
            var pixels = texture.GetPixelData<Color32>(0);
            var neutral = new Color32(128, 128, 128, 255);
            for (int i = 0; i < pixels.Length; ++i) pixels[i] = neutral;
            texture.Apply(false);
        }
        else if (!texture.LoadImage(png, !editable) || texture.width != Width || texture.height != Height)
        {
            Release(texture);
            throw new InvalidOperationException("Art Mask 数据或尺寸异常，已停止载入以保护原图。");
        }
        else if (editable && texture.format != TextureFormat.RGBA32)
        {
            // The PNG decoder can pick ARGB32. GetPixelData<Color32> requires RGBA byte order.
            var colors = texture.GetPixels32();
            texture.Reinitialize(Width, Height, TextureFormat.RGBA32, false);
            texture.SetPixels32(colors);
            texture.Apply(false);
        }
        return texture;
    }

#if UNITY_EDITOR
    public void Store(Texture2D texture)
    {
        if (texture.width != Width || texture.height != Height || texture.format != TextureFormat.RGBA32)
            throw new ArgumentException("Art Mask 纹理格式不匹配。");
        // A compact Unity Undo snapshot per stroke. Never encode during mouse drags.
        var bytes = texture.EncodeToPNG();
        if (bytes == null || bytes.Length == 0) throw new InvalidOperationException("Art Mask 编码失败。");
        png = bytes;
    }
#endif

    static void Release(Texture2D texture)
    {
        if (!texture) return;
        if (Application.isPlaying) Destroy(texture);
        else DestroyImmediate(texture);
    }

    static void OnActiveScene(Scene previous, Scene current)
    {
        if (current.path == SceneTransitionState.WorldScenePath)
        {
            if (!runtimeMap)
            {
                var mask = Resources.Load<WorldArtMask>(Resource);
                if (mask) runtimeMap = mask.Decode(false);
            }
        }
        else
        {
            Release(runtimeMap);
            runtimeMap = null;
        }
        Bind(runtimeMap);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Shutdown()
    {
        SceneManager.activeSceneChanged -= OnActiveScene;
        Application.quitting -= Shutdown;
        Bind(null);
        Release(runtimeMap);
        runtimeMap = null;
    }

#if UNITY_EDITOR
    [UnityEditor.Callbacks.DidReloadScripts]
    static void ResumeAfterCompile()
    {
        if (Application.isPlaying) StartSession();
    }
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartSession()
    {
        SceneManager.activeSceneChanged -= OnActiveScene;
        SceneManager.activeSceneChanged += OnActiveScene;
        Application.quitting -= Shutdown;
        Application.quitting += Shutdown;
        OnActiveScene(default, SceneManager.GetActiveScene());
    }
}
