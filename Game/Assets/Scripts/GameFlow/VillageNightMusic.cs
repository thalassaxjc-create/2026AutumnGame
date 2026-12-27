using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>保留夜间音乐的时间和音量配置，实际音源由 SceneBgmController 统一管理。</summary>
[DisallowMultipleComponent]
public sealed class VillageNightMusic : MonoBehaviour
{
    public const string ResourcePath = "Audio/Audio/BGM/VillageNight";
    const float DefaultDayFadeStart = 18f, DefaultDayFadeEnd = 19f;
    const float DefaultNightStart = 19f + 5f / 60f, DefaultNightFadeEnd = 19f + 20f / 60f;
    [SerializeField, Range(0f, 1f)] float volume = .35f;
    [SerializeField, Range(0f, 24f), Tooltip("白天音乐开始渐弱的游戏内时间。")]
    float dayFadeOutStartHour = DefaultDayFadeStart;
    [SerializeField, Range(0f, 24f), Tooltip("白天音乐完全静音的游戏内时间。")]
    float dayFadeOutEndHour = DefaultDayFadeEnd;
    [SerializeField, Range(0f, 24f), Tooltip("夜晚音乐开始渐强的游戏内时间。")]
    float nightStartHour = DefaultNightStart;
    [SerializeField, Range(0f, 24f), Tooltip("夜晚音乐达到设定音量的游戏内时间。")]
    float nightFadeInEndHour = DefaultNightFadeEnd;
    [SerializeField, Range(0f, 24f)] float nightEndHour = 6f;
    [SerializeField, Min(.1f)] float fadeInSeconds = 2f;
    [SerializeField, Min(.1f)] float fadeOutSeconds = 3f;

    static VillageNightMusic instance;

    internal static float Volume => instance != null ? instance.volume : .35f;
    internal static float FadeInSeconds => instance != null ? instance.fadeInSeconds : 2f;
    internal static float FadeOutSeconds => instance != null ? instance.fadeOutSeconds : 3f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSession() => instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bootstrap()
    {
        if (instance == null)
            instance = FindFirstObjectByType<VillageNightMusic>(FindObjectsInactive.Include);
        if (instance == null) new GameObject("VillageNightMusic").AddComponent<VillageNightMusic>();
        SceneBgmController.EnsureCreated();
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
    }

    internal static bool ShouldPlay()
    {
        return IsVillageExploration() && IsNightTime();
    }

    internal static bool ShouldPlayDay()
    {
        var order = WorkshopOrder.Current;
        return IsVillageExploration() && IsDayTimeAt(order.TimeOfDayHours);
    }

    // Clock envelopes multiply the existing scene fades and configured volumes.
    // Selection is separate, so the silent interval cannot restart the day song.
    internal static float DayEnvelopeAt(float hour)
    {
        hour = Mathf.Repeat(hour, 24f);
        float start = instance != null ? instance.dayFadeOutStartHour : DefaultDayFadeStart;
        float end = instance != null ? instance.dayFadeOutEndHour : DefaultDayFadeEnd;
        return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, hour));
    }

    internal static float NightEnvelopeAt(float hour)
    {
        hour = Mathf.Repeat(hour, 24f);
        float dayFadeStart = instance != null ? instance.dayFadeOutStartHour : DefaultDayFadeStart;
        // Preserve the outgoing night song's level during the dawn scene fade.
        if (hour < dayFadeStart) return 1f;
        float start = instance != null ? instance.nightStartHour : DefaultNightStart;
        float end = instance != null ? instance.nightFadeInEndHour : DefaultNightFadeEnd;
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, hour));
    }

    internal static bool IsDayTimeAt(float hour)
    {
        return !IsNightTimeAt(hour) && DayEnvelopeAt(hour) > 0f;
    }

    internal static bool IsVillageExploration()
    {
        var order = WorkshopOrder.Current;
        return order != null && !order.DayEnded && order.CurrentPhase != WorkshopOrder.Phase.Opening &&
            SceneManager.GetActiveScene().path == SceneTransitionState.WorldScenePath;
    }

    internal static bool IsNightTime()
    {
        var order = WorkshopOrder.Current;
        return order != null && IsNightTimeAt(order.TimeOfDayHours);
    }

    internal static bool IsNightTimeAt(float hour)
    {
        hour = Mathf.Repeat(hour, 24f);
        float start = instance != null ? instance.nightStartHour : DefaultNightStart;
        float end = instance != null ? instance.nightEndHour : 6f;
        return start > end ? hour >= start || hour < end : hour >= start && hour < end;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
