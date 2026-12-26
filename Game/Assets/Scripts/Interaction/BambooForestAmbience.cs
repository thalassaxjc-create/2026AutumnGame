using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>竹林鸟鸣区域。独立音源跨场景完成淡出，再释放自身。</summary>
[DisallowMultipleComponent]
public sealed class BambooForestAmbience : MonoBehaviour
{
    public const string ResourcePath = "Audio/Audio/Ambience/BambooForestBirds";
    [SerializeField, Range(0f, 1f)] float volume = .6f;
    [SerializeField, Min(.1f)] float fadeSeconds = 2f;
    static BambooForestAmbience instance;
    readonly Vector2[] outline = new Vector2[64];
    Scene worldScene;
    PlayerController player;
    AudioSource source;
    float gain, nextPlayerSearch;
    bool playing;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSession() => instance = null;

    public static void EnsureForScene(Scene scene)
    {
        if (!Application.isPlaying || scene.name != SceneTransitionState.WorldSceneName) return;
        if (instance == null)
        {
            var root = new GameObject("BambooForestAmbience");
            DontDestroyOnLoad(root);
            instance = root.AddComponent<BambooForestAmbience>();
        }
        instance.worldScene = scene;
        instance.player = null;
        instance.nextPlayerSearch = 0f;
    }

    void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0f;
        source.volume = 0f;
        source.priority = 200;
        source.clip = Resources.Load<AudioClip>(ResourcePath);
        // Match the authored irregular boundary in BambooForestLandscape.Outline.
        // Cache it once; player movement does not allocate geometry or audio resources.
        for (int i = 0; i < outline.Length; i++)
        {
            float angle = i * Mathf.PI * 2f / outline.Length;
            float radius = 1f + .10f * Mathf.Sin(angle * 3f + .6f) + .065f * Mathf.Sin(angle * 5f + 1.2f);
            outline[i] = new Vector2(-87f + Mathf.Cos(angle) * 34f * radius,
                46f + Mathf.Sin(angle) * 27f * radius);
        }
    }

    bool InForest(Vector3 position)
    {
        bool inside = false;
        for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++)
        {
            Vector2 a = outline[i], b = outline[j];
            if ((a.y > position.z) != (b.y > position.z) &&
                position.x < (b.x - a.x) * (position.z - a.y) / (b.y - a.y) + a.x)
                inside = !inside;
        }
        return inside;
    }

    void Update()
    {
        bool worldLoaded = worldScene.IsValid() && worldScene.isLoaded;
        if (worldLoaded && player == null && Time.unscaledTime >= nextPlayerSearch)
        {
            player = FindFirstObjectByType<PlayerController>();
            nextPlayerSearch = Time.unscaledTime + .5f;
        }
        bool audible = worldLoaded && !SceneTransitionState.IsLoading && player != null &&
            player.gameObject.scene == worldScene && InForest(player.transform.position);
        float target = audible ? 1f : 0f;
        if (audible && !playing && source.clip != null)
        {
            source.volume = 0f;
            source.Play();
            playing = true;
        }
        gain = Mathf.MoveTowards(gain, target, Time.unscaledDeltaTime / Mathf.Max(.1f, fadeSeconds));
        source.volume = volume * Mathf.SmoothStep(0f, 1f, gain);
        if (gain == 0f && playing)
        {
            source.Stop();
            playing = false;
        }
        if (!worldLoaded && gain == 0f) Destroy(gameObject);
    }

    void OnDisable()
    {
        if (source != null) source.Stop();
        gain = 0f;
        playing = false;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        // The AudioClip is a shared imported asset. The GameObject owns its AudioSource.
    }
}
