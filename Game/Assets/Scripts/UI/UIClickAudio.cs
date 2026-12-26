using UnityEngine;
using UnityEngine.UI;

/// <summary>跨场景共享的界面点击音源，自动接入活动按钮。</summary>
[DefaultExecutionOrder(-10000)]
[DisallowMultipleComponent]
public sealed class UIClickAudio : MonoBehaviour
{
    public const string ResourcePath = "Audio/Audio/UI/UIClick";
    static UIClickAudio instance;
    Selectable[] selectables = new Selectable[64];
    AudioSource source;
    int lastClickFrame = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSession() => instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bootstrap() => EnsureInstance();

    static void EnsureInstance()
    {
        if (!Application.isPlaying || instance != null) return;
        var root = new GameObject("UIClickAudio");
        root.AddComponent<UIClickAudio>();
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = true;
        source.priority = 32;
        source.volume = .9f;
        source.pitch = 1f;
        source.clip = Resources.Load<AudioClip>(ResourcePath);
    }

    public static void PlayClick()
    {
        if (!Application.isPlaying) return;
        EnsureInstance();
        if (instance.source == null || instance.source.clip == null || instance.lastClickFrame == Time.frameCount)
            return;
        instance.lastClickFrame = Time.frameCount;
        // One source bounds rapid clicks and survives buttons closing or changing scenes.
        instance.source.Play();
    }

    public static void Bind(Button button)
    {
        if (!Application.isPlaying || button == null) return;
        if (!button.TryGetComponent<UIButtonClickSound>(out var binding))
            binding = button.gameObject.AddComponent<UIButtonClickSound>();
        binding.Bind(button);
    }

    void Update()
    {
        int needed = Selectable.allSelectableCount;
        if (selectables.Length < needed)
            selectables = new Selectable[Mathf.Max(needed, selectables.Length * 2)];
        int count = Selectable.AllSelectablesNoAlloc(selectables);
        for (int i = 0; i < count; i++)
        {
            if (selectables[i] is Button button && !button.TryGetComponent<UIButtonClickSound>(out _))
                Bind(button);
            selectables[i] = null;
        }
    }

    void OnDisable()
    {
        if (source != null) source.Stop();
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        // Unity owns the shared imported clip; the GameObject owns the AudioSource.
    }
}
