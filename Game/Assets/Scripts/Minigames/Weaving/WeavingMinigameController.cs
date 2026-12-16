using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 抄纸竹帘编帘音游：100 根竹丝、F/J 双轨、定期双键打结、结算评级。
/// 处理谱面、判定和订单结果，界面由 WeavingMinigameView 构建。
/// </summary>
[DisallowMultipleComponent]
public sealed class WeavingMinigameController : MonoBehaviour
{
    public enum WeavingGrade
    {
        SPlus = -1,
        S,
        A,
        B,
        C,
        D
    }

    [Serializable]
    public struct WeavingResult
    {
        public WeavingGrade grade;
        public float accuracy;
        public int score;
        public int maxCombo;
        public int perfectCount;
        public int greatCount;
        public int goodCount;
        public int missCount;
        public int consumedThreads;
        public int gameMinutes;
    }

    enum Phase
    {
        Closed,
        Ready,
        Countdown,
        Playing,
        Result
    }

    enum NoteKind
    {
        Left,
        Right,
        Knot
    }

    enum Judgement
    {
        Perfect,
        Great,
        Good,
        Miss
    }

    sealed class NoteSpec
    {
        public NoteKind kind;
        public bool anchor, sustain, returning, finale;
        public CraftRhythm rhythm;
        public float targetTime;
        public int index;
    }

    sealed class ActiveNote
    {
        public NoteSpec spec;
        public RectTransform rect;
        public WeavingSurfaceGraphic surface;
        public CanvasGroup canvasGroup;
    }

    [Header("场景引用")]
    [SerializeField] GameObject canvasRoot;

    [Header("订单")]
    [SerializeField, Min(1)] int requiredThreads = 100;
    [SerializeField, Min(2)] int knotEvery = 5;
    [SerializeField, Min(1)] int gameMinutesCost = 60;

    [Header("节奏")]
    [SerializeField, Min(0.2f)] float spawnInterval = 0.46f;
    [SerializeField, Min(0.5f)] float noteTravelTime = 2.2f;
    bool automaticShuttle;
    bool shortRound;
    bool staged;
    int shownStage = -1;
    int fullCost;
    float excerptStart;
    bool sustainArmed;
    int sustainIndex;
    NoteKind heldSide;
    bool lessonMode;
    bool lessonPupil;
    bool lessonChartStored;
    int storedThreads;
    int storedKnotEvery;
    int storedMinutes;
    internal const float SPlusAccuracy = .98f;
    [SerializeField, Min(0.01f)] float perfectWindow = 0.075f;
    [SerializeField, Min(0.02f)] float greatWindow = 0.145f;
    [SerializeField, Min(0.03f)] float goodWindow = 0.24f;
    [SerializeField, Min(0.04f)] float missWindow = 0.31f;
    [SerializeField, Min(0.03f)] float chordGrace = 0.14f;

    const float SpawnY = 305f;
    const float HitY = -250f;
    const float LeftLaneX = -118f;
    const float RightLaneX = 118f;
    static readonly string[] MusicPaths = { "Audio/Weaving_11_15", "Audio/Weaving/area184", "Audio/Weaving/coronation" };

    [Serializable]
    sealed class SongChart
    {
        public float[] beats;
        public float excerptStart;
        public float[] sprint;
    }

    // 依据缩短版《11月15日(1).wav》的明显起音制作：100 个目标覆盖 66.55 秒音乐。
    // 保留原曲前 66 秒的落点，并在较长间隔补入半拍，避免把未加速的音乐整体压缩。
    static readonly float[] MusicBeatTimes =
    {
        0.511f, 1.045f, 1.579f, 2.415f, 3.135f, 3.808f, 4.330f, 4.853f, 5.550f, 6.072f,
        6.594f, 7.616f, 8.313f, 8.847f, 9.706f, 10.565f, 11.099f, 11.610f, 12.121f, 12.643f,
        13.166f, 13.886f, 14.907f, 15.430f, 15.952f, 16.649f, 17.160f, 17.682f, 18.204f, 19.064f,
        19.760f, 20.282f, 20.805f, 21.664f, 22.198f, 22.709f, 23.313f, 23.917f, 24.439f, 24.961f,
        25.472f, 26.076f, 26.680f, 27.562f, 28.259f, 28.770f, 29.466f, 29.989f, 30.511f, 31.022f,
        31.625f, 32.229f, 33.112f, 33.808f, 34.412f, 35.016f, 35.712f, 36.571f, 37.082f, 37.779f,
        38.638f, 39.358f, 39.962f, 40.565f, 41.087f, 41.610f, 42.121f, 42.655f, 43.328f, 43.850f,
        44.373f, 45.279f, 46.161f, 46.881f, 47.740f, 48.623f, 49.459f, 50.155f, 51.061f, 51.711f,
        52.245f, 52.779f, 53.290f, 54.149f, 54.857f, 55.565f, 56.216f, 56.959f, 57.771f, 58.305f,
        59.025f, 59.547f, 60.070f, 61.092f, 61.765f, 62.462f, 63.181f, 64.087f, 64.853f, 65.620f
    };

    // 每组四个单键后接一次双键打结；轮换型谱面避免长时间只按一侧。
    static readonly string[] MusicLanePatterns =
    {
        "FJFJ", "JFJF", "FFJF", "JJFJ", "FJFF", "JFJJ", "FJJF", "JFFJ"
    };

    // Lower case f/j: tap. Upper case: hold until the opposite tap.
    // r: return to the hand used two beats earlier. +: tie with both hands.
    static readonly string[][] Phrases =
    {
        new[] { "fjfj", "ffjjjffj", "fjfj+jfjf+", "fj+jj+ff++jf", "ffj+fj++jfj+f+" },
        new[] { "fjfjf+jfjf+", "fFjjjJff", "Fjjf+Jffj+", "FjJf+JfFj+fj", "Jf+Fjj+FjJf++fj" },
        new[] { "fjfj+jfjf+fj", "fjrj+jfrf+", "Fjrj+Jfrf+fjr", "fjr++Jfr+Fjr++", "Fjr+Jfr++fjrj+Jfr+Fj++" }
    };
    static readonly string[][] SprintPhrases =
    {
        new[] { "j+fj++ffj+jj+f", "fj++j+ff+jf++jf+" },
        new[] { "JfFj+j+FjJf++", "Fj+Jf++JfFj+jf+Fj+" },
        new[] { "Jfr+Fjr++fjr+Jf+", "Fjr++Jfr+fjr++FjJf+Jfr+" }
    };

    readonly List<NoteSpec> schedule = new List<NoteSpec>(128);
    readonly List<ActiveNote> activeNotes = new List<ActiveNote>(12);

    Phase phase = Phase.Closed;
    Action exitRequested;
    AudioSource audioSource;
    AudioClip leftClip;
    AudioClip rightClip;
    AudioClip knotClip;
    AudioClip missClip;
    AudioClip musicClip;
    AudioSource musicSource;
    float[] beatTimes;
    int musicDay;

    WeavingMinigameView view;

    int nextSpawnIndex;
    int judgedCount;
    int score;
    int combo;
    int maxCombo;
    int perfectCount;
    int greatCount;
    int goodCount;
    int missCount;
    int roundNumber;
    float songTime;
    float countdownRemaining;
    float feedbackRemaining;
    bool initialized;
    bool musicClockActive;
    double musicDspStart;

    ActiveNote pendingChord;
    bool pendingChordFirstWasLeft;
    float pendingChordStartedAt;

    public bool IsOpen => phase != Phase.Closed;
    public bool IsLessonDemo => lessonMode && !lessonPupil && IsOpen;
    public bool IsLessonPupil => lessonMode && lessonPupil && IsOpen;
    public int RequiredThreads => requiredThreads;
    public static int MusicChartNoteCount => MusicBeatTimes.Length;
    public static float MusicChartEndTime => MusicBeatTimes[MusicBeatTimes.Length - 1];
    public event Action<WeavingResult> Completed;
    public event Action<WeavingResult> ResultConfirmed;
    WeavingResult pendingResult;

    void Awake()
    {
        EnsureInitialized();
        if (canvasRoot != null)
            canvasRoot.SetActive(false);
    }

    void Update()
    {
        if (phase == Phase.Closed)
            return;

        UpdateFeedbackFade();
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            RequestExit();
            return;
        }

        switch (phase)
        {
            case Phase.Ready:
                if (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame)
                    BeginCountdown();
                break;

            case Phase.Countdown:
                UpdateCountdown();
                break;

            case Phase.Playing:
                UpdatePlaying(keyboard);
                break;

            case Phase.Result:
                if (keyboard.rKey.wasPressedThisFrame)
                    BeginCountdown();
                else if (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)
                {
                    ResultConfirmed?.Invoke(pendingResult);
                    RequestExit();
                }
                break;
        }
    }

    public void Configure(GameObject root)
    {
        canvasRoot = root;
    }

    public void Open(Action onExitRequested, int day = 1, bool useAutomaticShuttle = false, bool challenge = false)
    {
        EnsureInitialized();
        if (!initialized || canvasRoot == null)
            return;

        if (shortRound) requiredThreads = fullCost;
        shortRound = challenge && !lessonMode;
        fullCost = requiredThreads;
        automaticShuttle = useAutomaticShuttle;
        view.SetDay(day);
        SelectMusic(day);
        exitRequested = onExitRequested;
        canvasRoot.SetActive(true);
        ResetToReady();
    }

    /// <summary>供编辑器运行时预览菜单使用，不需要玩家进入触发器。</summary>
    public void OpenPreview()
    {
        Open(Close, WorkshopOrder.Current?.Days ?? 1, WorkshopOrder.Current?.HasAutomaticShuttle == true);
    }

    public void Close()
    {
        StopMusic();
        if (phase == Phase.Closed && (canvasRoot == null || !canvasRoot.activeSelf))
            return;

        phase = Phase.Closed;
        exitRequested = null;
        if (shortRound) requiredThreads = fullCost;
        shortRound = false;
        lessonMode = false;
        lessonPupil = false;
        if (lessonChartStored)
        {
            requiredThreads = storedThreads;
            knotEvery = storedKnotEvery;
            gameMinutesCost = storedMinutes;
            lessonChartStored = false;
        }
        AilinDanmaku.Stop();
        ClearActiveNotes();
        pendingChord = null;

        if (canvasRoot != null)
            canvasRoot.SetActive(false);
    }

    void OnDisable()
    {
        if (IsOpen)
            RequestExit();
    }

    void OnDestroy()
    {
        Destroy(leftClip);
        Destroy(rightClip);
        Destroy(knotClip);
        Destroy(missClip);
    }

    void RequestExit()
    {
        Action callback = exitRequested;
        if (callback != null)
            callback.Invoke();
        else
            Close();
    }

    void EnsureInitialized()
    {
        if (initialized)
            return;

        ResolveCanvas();
        if (canvasRoot == null)
        {
            Debug.LogError("编帘小游戏找不到 WeavingMinigameCanvas。", this);
            return;
        }

        view = new WeavingMinigameView(canvasRoot, HitY, LeftLaneX, RightLaneX);
        PrepareAudio();
        initialized = true;
    }

    void ResolveCanvas()
    {
        if (canvasRoot != null)
            return;

        Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Canvas canvas in canvases)
        {
            if (canvas != null && canvas.name == "WeavingMinigameCanvas")
            {
                canvasRoot = canvas.gameObject;
                return;
            }
        }
    }

    void ResetToReady()
    {
        StopMusic();
        ClearActiveNotes();
        ResetScore();
        phase = Phase.Ready;
        view.Prepare(knotEvery, automaticShuttle, lessonMode, SPlusAccuracy);
        if (!lessonMode) view.DescribeRound(musicDay, shortRound, staged);
        feedbackRemaining = 0f;
        view.Loom.ResetVisual();
        UpdateHud();
    }

    void BeginCountdown()
    {
        StopMusic();
        ClearActiveNotes();
        ResetScore();
        view.ShowCountdown();
        countdownRemaining = 3.15f;
        feedbackRemaining = 0f;
        phase = Phase.Countdown;
        view.Loom.ResetVisual();
        UpdateHud();
    }

    void UpdateCountdown()
    {
        countdownRemaining -= Time.unscaledDeltaTime;
        if (countdownRemaining <= 0f)
        {
            StartRound();
            return;
        }

        view.SetCountdown(countdownRemaining <= 0.45f
            ? "开始"
            : Mathf.CeilToInt(countdownRemaining).ToString());
    }

    void StartRound()
    {
        view.HideCountdown();
        GenerateSchedule();
        nextSpawnIndex = 0;
        if (!StartMusicChart())
            songTime = 0f;
        phase = Phase.Playing;
        ShowFeedback(lessonMode && lessonPupil ? "艾琳自己编"
            : musicClockActive ? "跟住音乐，听梭落线" : "听梭落线",
            new Color32(255, 237, 190, 255));
    }

    public void OpenLesson(Action onExit)
    {
        if (!lessonChartStored)
        {
            storedThreads = requiredThreads;
            storedKnotEvery = knotEvery;
            storedMinutes = gameMinutesCost;
            lessonChartStored = true;
        }
        requiredThreads = 12;
        knotEvery = 4;
        gameMinutesCost = 0;
        lessonMode = true;
        lessonPupil = false;
        Open(onExit, 1, false);
    }

    void DrivePupil()
    {
        ActiveNote note = FindClosestCandidate();
        if (note == null || Mathf.Abs(songTime - note.spec.targetTime) > perfectWindow)
            return;
        if (note.spec.index % 4 == 1 && note.spec.kind != NoteKind.Knot)
            return;
        if (note.spec.kind == NoteKind.Knot)
            HandlePress(true, true);
        else if (note.spec.kind == NoteKind.Left)
            HandlePress(true, false);
        else
            HandlePress(false, true);
    }

    void GenerateSchedule()
    {
        schedule.Clear();
        roundNumber++;
        if (CanUseMusicChart())
        {
            if (staged) BuildPhrases();
            else BuildLessonOrRepair();
            return;
        }

        var random = new System.Random(20261113 + roundNumber * 31);
        NoteKind previous = NoteKind.Left;
        int repeated = 0;

        for (int i = 0; i < requiredThreads; i++)
        {
            NoteKind kind;
            if ((i + 1) % Mathf.Max(2, knotEvery) == 0)
            {
                kind = NoteKind.Knot;
                repeated = 0;
            }
            else
            {
                kind = random.NextDouble() < 0.5 ? NoteKind.Left : NoteKind.Right;
                if (kind == previous)
                    repeated++;
                else
                    repeated = 0;

                if (repeated >= 2)
                {
                    kind = previous == NoteKind.Left ? NoteKind.Right : NoteKind.Left;
                    repeated = 0;
                }

                previous = kind;
            }

            schedule.Add(new NoteSpec
            {
                kind = kind,
                index = i,
                targetTime = noteTravelTime + i * spawnInterval
            });
        }
    }

    void BuildPhrases()
    {
        int previousStage = -1, slot = 0;
        string keys = null;
        float end = beatTimes[requiredThreads - 1];
        for (int i = 0; i < requiredThreads; i++)
        {
            var rhythm = new CraftRhythm(musicDay, shortRound, beatTimes[i], end);
            if (rhythm.stage != previousStage)
            {
                previousStage = rhythm.stage;
                slot = 0;
                keys = shortRound ? SprintPhrases[musicDay - 1][rhythm.stage - 3] :
                    Phrases[musicDay - 1][rhythm.stage];
            }

            // Never carry half a hold into a different phrase or the final knot.
            char key = keys[slot++ % keys.Length];
            bool last = i == requiredThreads - 1;
            bool hold = (key == 'F' || key == 'J') && i + 2 < requiredThreads &&
                new CraftRhythm(musicDay, shortRound, beatTimes[i + 1], end).stage == rhythm.stage;
            bool back = !last && key == 'r';
            var kind = last || key == '+' ? NoteKind.Knot : back ? schedule[i - 2].kind :
                key == 'f' || key == 'F' ? NoteKind.Left : NoteKind.Right;
            schedule.Add(new NoteSpec
            {
                index = i, targetTime = beatTimes[i], kind = kind, rhythm = rhythm,
                anchor = hold, sustain = i > 0 && schedule[i - 1].anchor, returning = back, finale = last
            });
        }
    }

    // Preserve the fourth-day repair chart and the twelve-beat Ailin demonstration.
    void BuildLessonOrRepair()
    {
        int groupSize = Mathf.Max(2, knotEvery);
        for (int i = 0; i < requiredThreads; i++)
        {
            int group = i / groupSize, slot = i % groupSize;
            string pattern = MusicLanePatterns[(group + (musicDay - 1) * 3) % MusicLanePatterns.Length];
            var kind = (i + 1) % groupSize == 0 ? NoteKind.Knot :
                pattern[slot % pattern.Length] == 'F' ? NoteKind.Left : NoteKind.Right;
            bool back = false, last = !lessonMode && i + 1 == requiredThreads;
            if (!lessonMode)
            {
                int phaseSlot = i % 5;
                bool first = (i / 5) % 2 == 0;
                var side = first ? NoteKind.Left : NoteKind.Right;
                var other = first ? NoteKind.Right : NoteKind.Left;
                float phrase = (i - phaseSlot) / (float)requiredThreads;
                back = phrase >= .30f && phaseSlot == 2;
                kind = phrase < .30f ? (phaseSlot < 2 ? side : phaseSlot == 4 && !first ? NoteKind.Knot : other)
                    : phaseSlot switch { 0 or 2 => side, 4 => NoteKind.Knot, 3 when phrase > .72f => side, _ => other };
            }
            schedule.Add(new NoteSpec { index = i, targetTime = beatTimes[i], returning = back,
                finale = last, kind = last ? NoteKind.Knot : kind });
        }
    }

    void UpdatePlaying(Keyboard keyboard)
    {
        songTime = musicClockActive
            ? (float)(AudioSettings.dspTime - musicDspStart)
            : songTime + Time.unscaledDeltaTime;
        SpawnDueNotes();
        UpdateNotePositions();
        ResolvePendingChordTimeout();

        if (lessonMode && lessonPupil)
            DrivePupil();
        else
        {
            bool leftDown = keyboard.fKey.wasPressedThisFrame;
            bool rightDown = keyboard.jKey.wasPressedThisFrame;
            // A release and the opposite tap can land in the same input update.
            if (sustainArmed)
            {
                var held = heldSide == NoteKind.Left ? keyboard.fKey : keyboard.jKey;
                bool switching = heldSide == NoteKind.Left ? rightDown : leftDown;
                sustainArmed = held.isPressed || (held.wasReleasedThisFrame && switching);
            }
            if (leftDown || rightDown)
                HandlePress(leftDown, rightDown);
        }

        ResolveMissedNotes();

        if (judgedCount >= requiredThreads && activeNotes.Count == 0 &&
            (shortRound || lessonMode || !musicClockActive || songTime >= musicClip.length))
            FinishRound();
    }

    void SpawnDueNotes()
    {
        while (nextSpawnIndex < schedule.Count &&
               songTime >= schedule[nextSpawnIndex].targetTime - noteTravelTime * schedule[nextSpawnIndex].rhythm.Fall)
        {
            SpawnNote(schedule[nextSpawnIndex]);
            nextSpawnIndex++;
        }
    }

    void SpawnNote(NoteSpec spec)
    {
        if (staged && spec.rhythm.stage != shownStage)
        {
            shownStage = spec.rhythm.stage;
            view.DescribePhrase(musicDay, shownStage, shortRound);
        }
        float x = spec.kind == NoteKind.Left ? LeftLaneX : spec.kind == NoteKind.Right ? RightLaneX : 0f;
        var (rect, surface, group) = view.AddNote(spec.index, new Vector2(x, SpawnY),
            spec.kind == NoteKind.Knot, spec.kind == NoteKind.Left,
            spec.finale ? "F + J  金结收梭" : spec.anchor ? (spec.kind == NoteKind.Left ? "按住 F" : "按住 J") :
            spec.sustain ? (spec.kind == NoteKind.Left ? "按 F 松 J" : "按 J 松 F") :
            spec.returning ? (spec.kind == NoteKind.Left ? "回梭 F" : "回梭 J") : null);
        activeNotes.Add(new ActiveNote
        {
            spec = spec,
            rect = rect,
            surface = surface,
            canvasGroup = group
        });
    }

    void UpdateNotePositions()
    {
        for (int i = 0; i < activeNotes.Count; i++)
        {
            ActiveNote note = activeNotes[i];
            float spawnTime = note.spec.targetTime - noteTravelTime * note.spec.rhythm.Fall;
            float travel = Mathf.InverseLerp(spawnTime, note.spec.targetTime, songTime);
            float y = Mathf.Lerp(SpawnY, HitY, travel);
            if (songTime > note.spec.targetTime)
                y -= (songTime - note.spec.targetTime) * 190f;

            note.rect.anchoredPosition = new Vector2(
                note.spec.kind == NoteKind.Left ? LeftLaneX : note.spec.kind == NoteKind.Right ? RightLaneX : 0f,
                y);
            note.canvasGroup.alpha = Mathf.Lerp(0.70f, 1f, Mathf.Clamp01(travel * 2.2f));
        }
    }

    void HandlePress(bool leftDown, bool rightDown)
    {
        if (pendingChord != null)
        {
            bool secondSide = pendingChordFirstWasLeft ? rightDown : leftDown;
            if (secondSide)
            {
                ActiveNote chord = pendingChord;
                pendingChord = null;
                JudgeByTiming(chord);
            }
            else
            {
                ShowFeedback("另一边！", new Color32(255, 222, 150, 255));
            }

            return;
        }

        ActiveNote candidate = FindClosestCandidate();
        if (candidate == null)
        {
            combo = 0;
            ShowFeedback("空拍", new Color32(198, 173, 148, 255));
            UpdateHud();
            return;
        }

        if (candidate.spec.kind == NoteKind.Knot)
        {
            bool bothPressed = (leftDown && rightDown) || (!staged &&
                ((leftDown && Keyboard.current.jKey.isPressed) || (rightDown && Keyboard.current.fKey.isPressed)));
            if (bothPressed)
            {
                JudgeByTiming(candidate);
            }
            else
            {
                pendingChord = candidate;
                pendingChordFirstWasLeft = leftDown;
                pendingChordStartedAt = songTime;
                view.ShowArmedKnot(candidate.surface);
                ShowFeedback("再按另一边打结", new Color32(255, 239, 185, 255));
            }

            return;
        }

        bool correct = candidate.spec.kind == NoteKind.Left ? leftDown : rightDown;
        if (candidate.spec.sustain && (!sustainArmed || sustainIndex != candidate.spec.index))
        {
            Judge(candidate, Judgement.Miss);
            ShowFeedback("上一梭要按住", new Color32(248,175,109,255));
        }
        else if (correct && (!staged || !(leftDown && rightDown)))
            JudgeByTiming(candidate);
        else
            Judge(candidate, Judgement.Miss);
    }

    ActiveNote FindClosestCandidate()
    {
        ActiveNote best = null;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < activeNotes.Count; i++)
        {
            ActiveNote note = activeNotes[i];
            float distance = Mathf.Abs(songTime - note.spec.targetTime);
            if (distance <= missWindow * note.spec.rhythm.Timing && distance < bestDistance)
            {
                best = note;
                bestDistance = distance;
            }
        }

        return best;
    }

    void ResolvePendingChordTimeout()
    {
        if (pendingChord == null || songTime - pendingChordStartedAt <= chordGrace * pendingChord.spec.rhythm.Timing)
            return;

        ActiveNote failed = pendingChord;
        pendingChord = null;
        Judge(failed, Judgement.Miss);
    }

    void ResolveMissedNotes()
    {
        for (int i = activeNotes.Count - 1; i >= 0; i--)
        {
            ActiveNote note = activeNotes[i];
            if (songTime - note.spec.targetTime <= missWindow * note.spec.rhythm.Timing)
                continue;

            if (pendingChord == note)
                pendingChord = null;
            Judge(note, Judgement.Miss);
        }
    }

    void JudgeByTiming(ActiveNote note)
    {
        float distance = Mathf.Abs(songTime - note.spec.targetTime) / note.spec.rhythm.Timing;
        Judgement judgement = distance <= perfectWindow
            ? Judgement.Perfect
            : distance <= greatWindow
                ? Judgement.Great
                : distance <= goodWindow
                    ? Judgement.Good
                    : Judgement.Miss;
        Judge(note, judgement);
    }

    void Judge(ActiveNote note, Judgement judgement)
    {
        if (note == null || !activeNotes.Remove(note))
            return;

        if (pendingChord == note)
            pendingChord = null;

        judgedCount++;
        int points;
        switch (judgement)
        {
            case Judgement.Perfect:
                points = 100;
                perfectCount++;
                combo++;
                ShowFeedback("精准", new Color32(255, 244, 194, 255));
                break;
            case Judgement.Great:
                points = 85;
                greatCount++;
                combo++;
                ShowFeedback("稳", new Color32(196, 224, 174, 255));
                break;
            case Judgement.Good:
                points = 65;
                goodCount++;
                combo++;
                ShowFeedback("擦边", new Color32(219, 189, 134, 255));
                break;
            default:
                points = 0;
                missCount++;
                combo = 0;
                ShowFeedback("漏织", new Color32(222, 116, 92, 255));
                break;
        }

        score += points;
        maxCombo = Mathf.Max(maxCombo, combo);
        float progress = judgedCount / (float)requiredThreads;
        view.Loom.SetProgress(progress);

        if (judgement != Judgement.Miss)
        {
            if (note.spec.kind == NoteKind.Knot)
            {
                view.Arc.PlayKnot();
                view.Loom.PlayKnot();
                PlayClip(knotClip, 0.72f);
            }
            else if (note.spec.kind == NoteKind.Left)
            {
                view.Arc.PlaySweep(1);
                view.Loom.PlayShuttle(1);
                PlayClip(leftClip, 0.52f);
            }
            else
            {
                view.Arc.PlaySweep(-1);
                view.Loom.PlayShuttle(-1);
                PlayClip(rightClip, 0.52f);
            }
        }
        else
        {
            PlayClip(missClip, 0.38f);
        }

        if (note.spec.sustain) sustainArmed = false;
        if (judgement != Judgement.Miss)
        {
            if (note.spec.anchor)
            {
                heldSide = note.spec.kind;
                sustainIndex = note.spec.index + 1;
                sustainArmed = true;
            }
            if (note.spec.finale || note.spec.anchor || note.spec.returning || note.spec.sustain)
                ShowFeedback(note.spec.finale ? "金结 · 收帘" : note.spec.anchor ? "保持按住" :
                    note.spec.returning ? "回梭" : "松开双手", new Color32(255,220,128,255));
        }
        Destroy(note.rect.gameObject);
        UpdateHud();
    }

    void FinishRound()
    {
        if (lessonMode && !lessonPupil)
        {
            lessonPupil = true;
            AilinDanmaku.Play(canvasRoot.transform,
                "这怎么这么快", "两边要一起按吗", "这怎么这么难", "我跟不上梭", "结打在哪儿");
            BeginCountdown();
            return;
        }
        if (lessonMode && lessonPupil)
        {
            string line = missCount > 0
                ? "艾琳，有几根竹丝漏过去了。落到横线上再按，打结要两边一起。"
                : "艾琳，这一道跟着拍子。就这样编。";
            RequestExit();
            AilinLessonTalk.Show(line, () =>
                WorkshopOrder.Current?.CompleteLessonPass(WorkshopOrder.LessonBeat.Weave));
            return;
        }
        phase = Phase.Result;
        if (shortRound) StopMusic();
        float accuracy = score / Mathf.Max(1f, requiredThreads * 100f);
        WeavingGrade grade = CalculateGrade(accuracy, missCount, automaticShuttle);
        string gradeLabel = WorkshopOrder.GradeText((WorkshopOrder.QualityGrade)grade);

        var result = new WeavingResult
        {
            grade = grade,
            accuracy = accuracy,
            score = score,
            maxCombo = maxCombo,
            perfectCount = perfectCount,
            greatCount = greatCount,
            goodCount = goodCount,
            missCount = missCount,
            consumedThreads = shortRound ? fullCost : requiredThreads,
            gameMinutes = gameMinutesCost
        };

        view.ShowResult(result, gradeLabel);
        pendingResult = result;
        Completed?.Invoke(result);
        Debug.Log("编帘完成：评级 " + gradeLabel + "，准确率 " + (accuracy * 100f).ToString("0.0") +
                  "%；消耗 " + result.consumedThreads + " 根竹丝；游戏内用时 " + gameMinutesCost + " 分钟。", this);
    }

    static WeavingGrade CalculateGrade(float accuracy, int misses, bool automaticShuttle)
    {
        if (automaticShuttle && accuracy >= SPlusAccuracy && misses == 0)
            return WeavingGrade.SPlus;
        if (accuracy >= 0.90f && misses <= 5)
            return WeavingGrade.S;
        if (accuracy >= 0.80f)
            return WeavingGrade.A;
        if (accuracy >= 0.68f)
            return WeavingGrade.B;
        if (accuracy >= 0.52f)
            return WeavingGrade.C;
        return WeavingGrade.D;
    }

    void ResetScore()
    {
        sustainArmed = false;
        shownStage = -1;
        schedule.Clear();
        nextSpawnIndex = 0;
        judgedCount = 0;
        score = 0;
        combo = 0;
        maxCombo = 0;
        perfectCount = 0;
        greatCount = 0;
        goodCount = 0;
        missCount = 0;
        songTime = 0f;
        pendingChord = null;
    }

    void ClearActiveNotes()
    {
        for (int i = 0; i < activeNotes.Count; i++)
        {
            if (activeNotes[i]?.rect != null)
                Destroy(activeNotes[i].rect.gameObject);
        }

        activeNotes.Clear();
        pendingChord = null;
    }

    void UpdateHud() => view?.UpdateHud(judgedCount, requiredThreads, score, combo);

    void ShowFeedback(string message, Color color)
    {
        view.ShowFeedback(message, color);
        feedbackRemaining = 0.55f;
    }

    void UpdateFeedbackFade()
    {
        if (feedbackRemaining <= 0f)
            return;

        feedbackRemaining = Mathf.Max(0f, feedbackRemaining - Time.unscaledDeltaTime);
        view.FadeFeedback(Mathf.Clamp01(feedbackRemaining / 0.22f));
    }

    void PrepareAudio()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        audioSource.volume = 0.65f;

        leftClip = CreateTone("Weaving_Left", 510f, 0.075f, 0.04f);
        rightClip = CreateTone("Weaving_Right", 640f, 0.075f, 0.04f);
        knotClip = CreateTone("Weaving_Knot", 790f, 0.13f, 0.02f);
        missClip = CreateTone("Weaving_Miss", 125f, 0.11f, 0.12f);

        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.loop = false;
        musicSource.spatialBlend = 0f;
        musicSource.volume = 0.46f;
        musicSource.priority = 32;
    }

    void SelectMusic(int day)
    {
        staged = !lessonMode && day >= 1 && day <= 3;
        StopMusic();
        musicDay = Mathf.Clamp(day, 1, MusicPaths.Length);
        string path = MusicPaths[musicDay - 1];
        musicClip = Resources.Load<AudioClip>(path);
        excerptStart = 0;
        var chart = staged ? ReadChart(path + "_Stages") : null;
        beatTimes = chart != null && chart.beats.Length == requiredThreads ? chart.beats :
            musicDay == 1 ? MusicBeatTimes : ReadChart(path + "_Chart")?.beats;
        if (shortRound && musicClip && beatTimes?.Length >= 10)
        {
            string key = "Audio/Challenge/Weaving" + musicDay;
            var replacement = Resources.Load<AudioClip>(key);
            float[] custom = replacement ? ReadChart(key + "_Chart")?.beats : null;
            if (custom != null && custom.Length >= 5 && custom[^1] + missWindow < replacement.length)
            {
                musicClip = replacement;
                beatTimes = custom;
            }
            else
            {
                if (chart != null && ValidBeats(chart.sprint) && chart.excerptStart >= 0f &&
                    chart.excerptStart + chart.sprint[^1] + missWindow < musicClip.length)
                {
                    beatTimes = chart.sprint;
                    excerptStart = chart.excerptStart;
                }
                else
                {
                    int first = beatTimes.Length - 1;
                    while (first > 0 && beatTimes[^1] - beatTimes[first - 1] <= 32f) first--;
                    excerptStart = Mathf.Max(0, beatTimes[first] - .68f);
                    float[] cut = new float[beatTimes.Length - first];
                    for (int i = 0; i < cut.Length; i++) cut[i] = beatTimes[first + i] - excerptStart;
                    beatTimes = cut;
                }
                if (replacement && replacement.length > beatTimes[^1] + missWindow)
                {
                    musicClip = replacement;
                    excerptStart = 0;
                }
            }
            requiredThreads = beatTimes.Length;
        }
        musicSource.clip = CanUseMusicChart() ? musicClip : null;
        if (musicSource.clip == null)
            Debug.LogWarning("编帘音乐或谱面无效 " + path, this);
        else if (musicClip.loadState == AudioDataLoadState.Unloaded)
            musicClip.LoadAudioData();
    }

    static SongChart ReadChart(string path)
    {
        TextAsset asset = Resources.Load<TextAsset>(path);
        if (asset == null) return null;
        try
        {
            var chart = JsonUtility.FromJson<SongChart>(asset.text);
            return ValidBeats(chart?.beats) ? chart : null;
        }
        catch (ArgumentException) { return null; }
    }

    static bool ValidBeats(float[] beats)
    {
        if (beats == null || beats.Length == 0) return false;
        float previous = 0f;
        foreach (float beat in beats)
        {
            if (!(beat > previous) || float.IsInfinity(beat)) return false;
            previous = beat;
        }
        return true;
    }

    bool CanUseMusicChart()
    {
        return musicClip != null && musicSource != null && requiredThreads > 0 &&
               beatTimes != null && beatTimes.Length >= requiredThreads &&
               beatTimes[requiredThreads - 1] + missWindow < musicClip.length;
    }

    bool StartMusicChart()
    {
        StopMusic();
        if (!CanUseMusicChart())
            return false;

        musicSource.clip = musicClip;
        musicSource.timeSamples = Mathf.RoundToInt(excerptStart * musicClip.frequency);

        // 在音乐开始前让第一根竹丝从顶部完整下落，首个鼓点仍与谱面精确对齐。
        float leadIn = Mathf.Max(0.1f, noteTravelTime * schedule[0].rhythm.Fall - beatTimes[0]);
        musicDspStart = AudioSettings.dspTime + leadIn;
        songTime = -leadIn;
        musicSource.PlayScheduled(musicDspStart);
        musicClockActive = true;
        return true;
    }

    void StopMusic()
    {
        musicClockActive = false;
        if (musicSource != null)
            musicSource.Stop();
    }

    static AudioClip CreateTone(string name, float frequency, float duration, float noiseAmount)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.CeilToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var random = new System.Random(name.GetHashCode());

        for (int i = 0; i < sampleCount; i++)
        {
            float time = i / (float)sampleRate;
            float envelope = 1f - i / (float)sampleCount;
            float tone = Mathf.Sin(Mathf.PI * 2f * frequency * time) * 0.65f;
            float noise = ((float)random.NextDouble() * 2f - 1f) * noiseAmount;
            samples[i] = (tone + noise) * envelope;
        }

        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    void PlayClip(AudioClip clip, float volume)
    {
        if (audioSource != null && clip != null)
            audioSource.PlayOneShot(clip, volume);
    }

    void OnValidate()
    {
        requiredThreads = Mathf.Max(1, requiredThreads);
        knotEvery = Mathf.Max(2, knotEvery);
        spawnInterval = Mathf.Max(0.2f, spawnInterval);
        noteTravelTime = Mathf.Max(0.5f, noteTravelTime);
        perfectWindow = Mathf.Max(0.01f, perfectWindow);
        greatWindow = Mathf.Max(perfectWindow, greatWindow);
        goodWindow = Mathf.Max(greatWindow, goodWindow);
        missWindow = Mathf.Max(goodWindow, missWindow);
        chordGrace = Mathf.Max(0.03f, chordGrace);
    }
}
