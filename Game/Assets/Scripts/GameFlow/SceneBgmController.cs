using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

/// <summary>固定的 2D 音源管理场景 BGM、任务变体及曲间环境声，不随工序或界面重新播放。</summary>
[DisallowMultipleComponent]
public sealed class SceneBgmController : MonoBehaviour
{
    public const string VolumeKey = "AutumnGame.Audio.BGMVolume";
    const int None = -1, Night = 0, Workshop = 1, Day = 2, WorkshopAmbient = 3, DayAmbient = 4;
    static SceneBgmController instance;
    static float musicVolume = -1f;
    readonly AudioSource[] sources = new AudioSource[5];
    readonly float[] gains = new float[5], initialGains = new float[5];
    readonly bool[] observedPlayback = new bool[5];
    readonly SceneBgmSequence sequence = new SceneBgmSequence();
    readonly SceneBgmEntrySilence entrySilence = new SceneBgmEntrySilence();
    readonly HashSet<string> villageCues = new HashSet<string>();
    SceneBgmSettings settings;
    AudioMixerGroup rhythmGroup;
    int selected = None;
    string selectedScene;
    float elapsed, duration = 1.5f, lastRhythmDb = float.NaN;
    float dayClockGain = 1f, nightClockGain = 1f;
    WorkshopOrder clockOrder;
    WorkshopOrder sequenceOrder, cueOrder;
    int sequenceArea = None, sequenceDay, cueDay;
    bool pendingVillageOriginal;
    bool workshopDeparturePending;
    float rhythmGain, rhythmInitial, rhythmTarget, rhythmElapsed, rhythmDuration = 1.5f;
    bool started;

    public static float MusicVolume
    {
        get
        {
            if (musicVolume < 0f) musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1f));
            return musicVolume;
        }
    }

    public static void SetMusicVolume(float value)
    {
        musicVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(VolumeKey, musicVolume);
        PlayerPrefs.Save();
        if (instance != null && instance.started) instance.ApplyMasterVolume();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSession() { instance = null; musicVolume = -1f; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void EnsureCreated()
    {
        if (!Application.isPlaying || instance != null) return;
        instance = FindFirstObjectByType<SceneBgmController>(FindObjectsInactive.Include);
        if (instance != null) return;
        new GameObject("SceneBgmController").AddComponent<SceneBgmController>();
    }

    public static void RouteRhythmMusic(AudioSource source)
    {
        if (!Application.isPlaying || source == null) return;
        EnsureCreated();
        if (instance != null && instance.rhythmGroup != null)
            source.outputAudioMixerGroup = instance.rhythmGroup;
    }

    public static void NotifyVillageStoryBeat(string cueId, WorkshopOrder order)
    {
        if (!Application.isPlaying || order == null || !ReferenceEquals(order, WorkshopOrder.Current) ||
            order.DayEnded || string.IsNullOrEmpty(cueId) || SceneTransitionState.IsLoading ||
            GamePersistence.GameSessionBootstrap.IsSwitching || !VillageNightMusic.IsDayTimeAt(order.TimeOfDayHours)) return;
        EnsureCreated();
        if (instance == null) return;
        instance.PrepareCueSession(order);
        if (instance.villageCues.Add(cueId)) instance.pendingVillageOriginal = true;
    }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);
        settings = Resources.Load<SceneBgmSettings>(SceneBgmSettings.ResourcePath);
        if (settings == null || settings.mixer == null)
        {
            Debug.LogWarning("缺少场景音乐配置，请执行“配置工坊与场景音乐”。", this);
            enabled = false;
            return;
        }
        var sceneGroups = settings.mixer.FindMatchingGroups("SceneMusic");
        var rhythmGroups = settings.mixer.FindMatchingGroups("RhythmMusic");
        rhythmGroup = rhythmGroups.Length > 0 ? rhythmGroups[0] : null;
        for (int i = 0; i < sources.Length; i++)
        {
            var source = sources[i] = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = i == Night;
            source.spatialBlend = 0f;
            source.pitch = 1f;
            source.volume = 0f;
            source.priority = 128;
            source.clip = i == Night ? settings.villageNight : i == Workshop ? settings.workshop
                : i == Day ? settings.villageDay : i == WorkshopAmbient ? settings.workshopAmbient : settings.villageDayAmbient;
            if (sceneGroups.Length > 0) source.outputAudioMixerGroup = sceneGroups[0];
        }
    }

    void OnEnable()
    {
        if (!settings || (instance && instance != this)) return;
        instance = this;
        // A Play Mode script reload resets readonly managed arrays but keeps the
        // five native components. Awake will not run again on this object.
        if (sources[0]) return;
        var attached = GetComponents<AudioSource>();
        if (attached.Length != sources.Length)
        {
            enabled = false;
            Debug.LogError("场景音乐音源数量异常，无法恢复播放。", this);
            return;
        }
        attached.CopyTo(sources, 0);
    }

    void Start() { started = true; ApplyMasterVolume(); }

    void ApplyMasterVolume()
    {
        if (settings != null && settings.mixer != null)
            settings.mixer.SetFloat("BGMVolume", ToDecibels(MusicVolume));
    }

    static float ToDecibels(float linear) => linear <= .0001f ? -80f : 20f * Mathf.Log10(linear);

    static bool IsWorkshopTrack(int track) => track == Workshop || track == WorkshopAmbient;
    static bool IsDayTrack(int track) => track == Day || track == DayAmbient;

    void PrepareCueSession(WorkshopOrder order)
    {
        int day = order != null ? order.Days : 0;
        if (ReferenceEquals(cueOrder, order) && cueDay == day) return;
        cueOrder = order;
        cueDay = day;
        pendingVillageOriginal = false;
        villageCues.Clear();
    }

    int PlaylistTrack(int area)
    {
        if (sequence.IsWaiting) return None;
        if (area == Workshop)
            return sequenceOrder != null && sequenceOrder.UseOriginalWorkshopMusic && settings.workshop != null ||
                settings.workshopAmbient == null ? Workshop : WorkshopAmbient;
        return sequence.Original && settings.villageDay != null || settings.villageDayAmbient == null ? Day : DayAmbient;
    }

    bool OutgoingMusicIsSilent()
    {
        for (int i = 0; i < sources.Length; i++)
            if (gains[i] > 0f || sources[i].isPlaying) return false;
        return true;
    }

    void Update()
    {
        if (settings == null || AudioListener.pause) return;
        // Keep the outgoing song alive during loading, including save rollback.
        bool stable = !SceneTransitionState.IsLoading && !GamePersistence.GameSessionBootstrap.IsSwitching;
        if (stable)
        {
            var order = WorkshopOrder.Current;
            if (order != null)
            {
                dayClockGain = VillageNightMusic.DayEnvelopeAt(order.TimeOfDayHours);
                nightClockGain = VillageNightMusic.NightEnvelopeAt(order.TimeOfDayHours);
            }
            PrepareCueSession(order);
            if (order == null || order.DayEnded || !VillageNightMusic.IsDayTimeAt(order.TimeOfDayHours))
                pendingVillageOriginal = false;
            string scene = SceneManager.GetActiveScene().path;
            int area = scene == SceneTransitionState.WorkshopScenePath && (settings.workshop != null || settings.workshopAmbient != null)
                ? Workshop : VillageNightMusic.ShouldPlay() && settings.villageNight != null ? Night
                : VillageNightMusic.ShouldPlayDay() && (settings.villageDay != null || settings.villageDayAmbient != null)
                    ? Day : None;
            int day = order != null ? order.Days : 0;
            bool sameWorkshopVisit = area == Workshop && sequenceArea == Workshop && ReferenceEquals(order, sequenceOrder);
            if (!sameWorkshopVisit) workshopDeparturePending = false;
            // Settlement changes rival balances while the player is still in
            // the workshop. Neither that change nor advancing the date is an
            // entrance: keep the current song, but do not start another one
            // before the actual departure (including a rest or stopped song).
            if (area == Workshop && order != null &&
                (order.DayEnded || sameWorkshopVisit && sequenceDay != day))
                workshopDeparturePending = true;
            if (workshopDeparturePending) entrySilence.Cancel();
            bool contextChanged = area != sequenceArea || !ReferenceEquals(order, sequenceOrder) || sequenceDay != day;
            if (contextChanged)
            {
                // Only an Ambient village visit carries this entry rest into the
                // workshop. Loading another save/day must never inherit it.
                bool ambientEntry = area == Workshop && sequenceArea == Day &&
                    ReferenceEquals(order, sequenceOrder) && sequenceDay == day &&
                    (selected == DayAmbient || selected == None && sequence.IsWaiting) &&
                    (order == null || !order.UseOriginalWorkshopMusic || settings.workshop == null) &&
                    settings.workshopAmbient != null;
                entrySilence.Cancel();
                sequence.Reset(false);
                sequenceArea = area;
                sequenceOrder = order;
                sequenceDay = day;
                if (ambientEntry) entrySilence.Begin(settings.workshopAmbientEntrySilenceSeconds);
            }
            if ((area == Workshop || area == Day) && !workshopDeparturePending)
            {
                bool resumed = sequence.Tick(Time.unscaledDeltaTime);
                bool belongsToArea = area == Workshop ? IsWorkshopTrack(selected) : IsDayTrack(selected);
                if (!contextChanged && !resumed && belongsToArea && observedPlayback[selected] &&
                    !sources[selected].isPlaying && !sequence.IsWaiting)
                {
                    float min = Mathf.Clamp(settings.silenceMinSeconds, 8f, 20f);
                    float max = Mathf.Clamp(settings.silenceMaxSeconds, min, 20f);
                    sequence.Complete(Random.Range(min, max));
                    observedPlayback[selected] = false;
                }
                if (area == Day && pendingVillageOriginal)
                {
                    sequence.RequestOriginal();
                    pendingVillageOriginal = false;
                }
            }
            int target = area == Workshop || area == Day ? PlaylistTrack(area) : area;
            if (workshopDeparturePending)
                target = IsWorkshopTrack(selected) && sources[selected].isPlaying ? selected : None;
            if (entrySilence.IsPending)
            {
                if (area != Workshop || target != WorkshopAmbient) entrySilence.Cancel();
                else if (!entrySilence.Tick(Time.unscaledDeltaTime, OutgoingMusicIsSilent())) target = None;
            }
            if (target != selected || scene != selectedScene)
            {
                // A normal clock transition already has its own long envelope.
                // Scene changes, loads and interrupted workshop fades still use
                // the existing real-time crossfade.
                bool clockTransition = target == Night && scene == selectedScene &&
                    ReferenceEquals(order, clockOrder) && !IsWorkshopTrack(selected) &&
                    gains[Workshop] == 0f && gains[WorkshopAmbient] == 0f &&
                    (elapsed >= duration || selected == None && gains[Night] == 0f);
                Select(target, scene, clockTransition);
            }
            clockOrder = order;
        }
        elapsed = Mathf.Min(duration, elapsed + Time.unscaledDeltaTime);
        float blend = Mathf.SmoothStep(0f, 1f, elapsed / Mathf.Max(.1f, duration));
        for (int i = 0; i < sources.Length; i++)
        {
            gains[i] = Mathf.Sqrt(Mathf.Lerp(initialGains[i] * initialGains[i], i == selected ? 1f : 0f, blend));
            float clockGain = IsDayTrack(i) ? dayClockGain : i == Night ? nightClockGain : 1f;
            float volume = IsWorkshopTrack(i) ? settings.workshopVolume : IsDayTrack(i) ? settings.villageDayVolume : VillageNightMusic.Volume;
            float relativeGain = i == WorkshopAmbient ? settings.workshopAmbientGain : i == DayAmbient ? settings.villageDayAmbientGain : 1f;
            sources[i].volume = gains[i] * clockGain * volume * relativeGain;
            if (i != selected && (gains[i] == 0f || clockGain == 0f) && sources[i].isPlaying)
            {
                sources[i].Stop();
                observedPlayback[i] = false;
            }
            if (i == selected && sources[i].isPlaying) observedPlayback[i] = true;
        }
        // Keep the rhythm DSP clock and tutorial Pause/UnPause; mute only its
        // music bus inside the workshop. Action sounds use separate sources.
        // Keep rhythm music muted throughout workshop rests as well as songs.
        // The separate action-sound sources are never routed through this bus.
        float nextRhythm = sequenceArea == Workshop ? 1f : 0f;
        if (nextRhythm != rhythmTarget)
        {
            rhythmInitial = rhythmGain;
            rhythmTarget = nextRhythm;
            rhythmElapsed = 0f;
            rhythmDuration = Mathf.Max(.1f, duration);
        }
        rhythmElapsed = Mathf.Min(rhythmDuration, rhythmElapsed + Time.unscaledDeltaTime);
        float rhythmBlend = Mathf.SmoothStep(0f, 1f, rhythmElapsed / rhythmDuration);
        rhythmGain = Mathf.Sqrt(Mathf.Lerp(rhythmInitial * rhythmInitial, rhythmTarget * rhythmTarget, rhythmBlend));
        float rhythmDb = ToDecibels(1f - rhythmGain);
        if (float.IsNaN(lastRhythmDb) || Mathf.Abs(rhythmDb - lastRhythmDb) > .01f)
        {
            settings.mixer.SetFloat("RhythmVolume", rhythmDb);
            lastRhythmDb = rhythmDb;
        }
    }

    void Select(int target, string scene, bool clockTransition)
    {
        bool sceneChanged = scene != selectedScene;
        duration = IsDayTrack(target) ? settings.villageDayFadeSeconds
            : sceneChanged || IsWorkshopTrack(target) || IsWorkshopTrack(selected) ? settings.crossfadeSeconds
            : IsDayTrack(selected) && target == None ? settings.villageDayFadeSeconds
            : target == Night ? VillageNightMusic.FadeInSeconds : VillageNightMusic.FadeOutSeconds;
        for (int i = 0; i < sources.Length; i++) initialGains[i] = gains[i];
        elapsed = clockTransition ? duration : 0f;
        selected = target;
        selectedScene = scene;
        if (target != None && !sources[target].isPlaying)
        {
            observedPlayback[target] = false;
            // A naturally completed streaming source can retain its end cursor.
            // Reset it only when starting a stopped song, never on normal updates.
            sources[target].Stop();
            sources[target].timeSamples = 0;
            sources[target].Play();
        }
    }

    void OnDisable()
    {
        for (int i = 0; i < sources.Length; i++)
        {
            if (sources[i] != null) { sources[i].Stop(); sources[i].volume = 0f; }
            gains[i] = initialGains[i] = 0f;
            observedPlayback[i] = false;
        }
        if (started && settings != null && settings.mixer != null) settings.mixer.SetFloat("RhythmVolume", 0f);
        selected = None;
        selectedScene = null;
        lastRhythmDb = float.NaN;
        dayClockGain = nightClockGain = 1f;
        clockOrder = null;
        sequenceOrder = cueOrder = null;
        sequenceArea = None;
        sequenceDay = cueDay = 0;
        pendingVillageOriginal = false;
        workshopDeparturePending = false;
        villageCues.Clear();
        sequence.Reset(false);
        entrySilence.Cancel();
        rhythmGain = rhythmInitial = rhythmTarget = rhythmElapsed = 0f;
    }

    void OnDestroy() { if (instance == this) instance = null; }
}
