using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Row = WeavingTablePreview.Row;
using Side = WeavingTablePreview.KeySide;

/// <summary>编帘工位负责排梭、订单和艾琳的课程，俯视编帘桌负责落梭和判定。</summary>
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

    enum Phase { Closed, Ready, Loading, Playing, Result }

    [Header("场景引用")]
    [SerializeField] GameObject canvasRoot;

    [Header("订单")]
    [SerializeField, Min(1)] int requiredThreads = 100;
    [SerializeField, Min(2)] int knotEvery = 5;
    [SerializeField, Min(1)] int gameMinutesCost = 60;

    [Header("节奏")]
    [SerializeField, Min(0.2f)] float spawnInterval = 0.46f;
    internal const float SPlusAccuracy = .98f;
    const float TailMargin = .31f;
    const int LessonRows = 12;
    const int LessonKnotEvery = 4;
    static readonly string[] MusicPaths = { "Audio/Weaving_11_15", "Audio/Weaving/area184", "Audio/Weaving/coronation" };

    [Serializable]
    sealed class SongChart
    {
        public float[] beats;
        public float excerptStart;
        public float[] sprint;
    }

    // 依据缩短版《11月15日(1).wav》的明显起音制作：100 个目标覆盖 66.55 秒音乐。
    // 保留音频前 66 秒的落点，并在较长间隔补入半拍，避免把未加速的音乐整体压缩。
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

    // 艾琳的三组示范，每组最后一拍双键打结。
    static readonly string[] MusicLanePatterns =
    {
        "FJFJ", "JFJF", "FFJF", "JJFJ", "FJFF", "JFJJ", "FJJF", "JFFJ"
    };

    // One symbol per music beat. Each group covers ten successive rows.
    // B ties both ends. Lowercase strokes pull through part of a longer gap.
    static readonly string[] Phrases = {
        // Day 1: single shuttles, long open beats, then alternating runs and paired knots.
        "FJBFJFFJJF fJFJBFJjFB FJfJBJFjFB FjFBJFJFJB fJFBFjFJBF FJBBFJFJFB FJfJBFjFJB fJFJBBFJFJ FJfJFBjFJB BJfJFJFJBB",
        // Day 2: change hands after a pull and repeat the same hand off the beat.
        "JFFJBfJjFJ JfBFjJFJFJ fJJBFJBfJB FFBjFJFFBB JfJBJBjFBF BBFJFJfBJF JFBJFjBFJB fJBFJBBJFJ BjFJFBFJBF BBjFJFJFBB",
        // Day 3: short alternating phrases separated by quick double knots.
        "FJBjFJfBJF jFfBJFjBFJ fBFJFBjFJB BFJfBBJFJF jFJBBfFJJF JFJBFjBBJF JfFJFJBBFJ FJBjFBfJFJ jFBJFBfJBB FjFJBJFJBB"
    };

    // Same notation as the full songs. R returns to the hand used two beats ago.
    static readonly string[][] SprintPhrases =
    {
        new[] { "JBFJBBFFJBJJBF", "FJBBJBFFBJFBBJFB" },
        new[] { "jFfJBJBfJjFBB", "fJBjFBBjFfJBJFBfJB" },
        new[] { "jFRBfjRBBFJRBjFB", "fJRBBjFRBFJRBBfJjFBjFRB" }
    };

    Phase phase;
    Action exitRequested;
    WeavingTablePreview table;
    AudioClip musicClip;
    Row[] schedule;
    float[] beatTimes;
    float excerptStart;
    int musicDay;
    bool musicClockActive, pauseOnStart;
    bool automaticShuttle, shortRound, staged, lessonMode, lessonPupil;

    public bool IsOpen => phase != Phase.Closed;
    public bool IsLessonDemo => lessonMode && !lessonPupil && IsOpen;
    public bool IsLessonPupil => lessonMode && lessonPupil && IsOpen;
    public int RequiredThreads => lessonMode ? LessonRows : shortRound && beatTimes != null ? beatTimes.Length : requiredThreads;
    public static int MusicChartNoteCount => MusicBeatTimes.Length;
    public static float MusicChartEndTime => MusicBeatTimes[MusicBeatTimes.Length - 1];
    public event Action<WeavingResult> Completed;
    public event Action<WeavingResult> ResultConfirmed;

    void Awake()
    {
        ResolveCanvas();
        if (canvasRoot) canvasRoot.SetActive(false);
    }

    public void Configure(GameObject root) => canvasRoot = root;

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

    bool guide, firstLesson;
    const string GuideKey = "weaving.liveGuide";

    public void Open(Action onExitRequested, int day = 1, bool useAutomaticShuttle = false, bool challenge = false, bool story = false)
    {
        if (IsOpen) return;
        ResolveCanvas();
        if (!canvasRoot)
        {
            Debug.LogError("编帘小游戏找不到 WeavingMinigameCanvas。", this);
            lessonMode = false;
            onExitRequested?.Invoke();
            return;
        }

        shortRound = challenge && !lessonMode;
        pauseOnStart = false;
        firstLesson = guide = story && day == 1 && !challenge && !lessonMode && !TutorialProgress.IsCompleted(GuideKey);
        automaticShuttle = useAutomaticShuttle;
        exitRequested = onExitRequested;
        phase = Phase.Ready;
        try
        {
            SelectMusic(day);
            GenerateSchedule();
            if (!table) table = canvasRoot.GetComponent<WeavingTablePreview>() ??
                canvasRoot.AddComponent<WeavingTablePreview>();
            canvasRoot.SetActive(true);
            table.Prepare(day, schedule, musicClip, excerptStart, shortRound, lessonMode, automaticShuttle);
            table.OfferHelp(guide);
        }
        catch
        {
            // Let the station release the order and restore control on setup failure.
            RequestExit();
            throw;
        }
    }

    public void OpenPreview() =>
        Open(Close, WorkshopOrder.Current?.Days ?? 1, WorkshopOrder.Current?.HasAutomaticShuttle == true);

    public void OpenLesson(Action onExit)
    {
        if (IsOpen) return;
        lessonMode = true;
        Open(onExit, WorkshopOrder.Current?.Days ?? 5);
    }

    public void Close()
    {
        if (!IsOpen) return;
        phase = Phase.Closed;
        exitRequested = null;
        musicClockActive = false;
        shortRound = lessonMode = lessonPupil = false;
        AilinDanmaku.Stop();
        if (canvasRoot) canvasRoot.SetActive(false);
    }

    bool receiptArmed;

    void RequestExit()
    {
        if (exitRequested != null) exitRequested();
        else Close();
    }

    void OnDisable()
    {
        if (IsOpen) RequestExit();
    }

    void Update()
    {
        if (!IsOpen) return;
        if (!table || !table.isActiveAndEnabled)
        {
            RequestExit();
            return;
        }
        if (phase == Phase.Result)
        {
            table.UpdateReceipt();
            var click = Mouse.current?.leftButton;
            if (click?.wasPressedThisFrame == true) receiptArmed = true;
            if (receiptArmed && click?.wasReleasedThisFrame == true)
            {
                receiptArmed = false;
                UIClickAudio.PlayClick();
                RequestExit();
            }
            return;
        }
        var keyboard = Keyboard.current;
        if (phase == Phase.Playing && table.Paused)
        {
            if (table.PollPause(keyboard) == CraftPause.Decision.Finish)
            {
                if (ResultConfirmed != null && !lessonMode) FinishRound();
                else RequestExit();
            }
            return;
        }
        if (keyboard != null)
        {
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                if (phase == Phase.Playing && ResultConfirmed != null && !lessonMode)
                {
                    table.Pause(musicClockActive, true);
                    return;
                }
                RequestExit();
                return;
            }
            bool confirm = keyboard.spaceKey.wasPressedThisFrame;
            if (!lessonMode && phase == Phase.Ready && !confirm)
            {
                if (keyboard.hKey.wasPressedThisFrame)
                {
                    guide = !guide;
                    table.OfferHelp(guide);
                }
                table.FeelShuttle(keyboard);
            }
            if (!lessonPupil && phase == Phase.Ready && confirm)
            {
                phase = Phase.Loading;
                table.HideIntro();
                if (table.AudioReady) StartRound();
                return;
            }
        }
        if (phase == Phase.Loading && table.AudioReady) StartRound();
        if (phase == Phase.Playing)
        {
            bool finished = table.Tick(keyboard, musicClockActive, lessonPupil);
            if (guide && table.LiveGuideCompleted)
            {
                if (firstLesson) TutorialProgress.MarkCompleted(GuideKey);
                guide = false;
            }
            if (finished) FinishRound();
        }
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused && phase == Phase.Loading) pauseOnStart = true;
        if (!focused && phase == Phase.Playing && table)
            table.Pause(musicClockActive, ResultConfirmed != null && !lessonMode);
    }

    void OnApplicationPause(bool paused)
    {
        if (paused) OnApplicationFocus(false);
    }

    void StartRound()
    {
        phase = Phase.Playing;
        musicClockActive = table.Begin(lessonPupil, guide, ResultConfirmed != null && !lessonMode);
        if (pauseOnStart)
        {
            pauseOnStart = false;
            table.Pause(musicClockActive, ResultConfirmed != null && !lessonMode);
        }
    }

    void FinishRound()
    {
        if (phase != Phase.Playing && phase != Phase.Ready) return;
        table.End();
        musicClockActive = false;
        if (lessonMode)
        {
            if (!lessonPupil)
            {
                lessonPupil = true;
                StartRound();
                return;
            }
            string line = table.Woven < schedule.Length
                ? "艾琳，第二梭别急。看它落进环里，再接住。刚才的结你已经会打了。"
                : "艾琳，我只替你接了三次梭。这三个结，都是你自己打的。";
            RequestExit();
            AilinLessonTalk.Show(line, () =>
                WorkshopOrder.Current?.CompleteLessonPass(WorkshopOrder.LessonBeat.Weave));
            return;
        }

        receiptArmed = false;
        phase = Phase.Result;
        var result = new WeavingResult
        {
            score = table.Score,
            maxCombo = table.Best,
            accuracy = table.Score / (schedule.Length * 100f),
            // A shorter chart still produces a complete curtain.
            consumedThreads = requiredThreads,
            gameMinutes = gameMinutesCost
        };
        foreach (var row in schedule)
        {
            switch (row.points)
            {
                case 100: result.perfectCount++; break;
                case 85: result.greatCount++; break;
                case 65: result.goodCount++; break;
                default: result.missCount++; break;
            }
        }
        result.grade = CalculateGrade(result.accuracy, result.missCount, automaticShuttle);
        table.ShowResult(result, ResultConfirmed != null);
        // Settle once at the end. Closing the receipt is navigation only.
        ResultConfirmed?.Invoke(result);
        Completed?.Invoke(result);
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

    void SelectMusic(int day)
    {
        staged = !lessonMode && day >= 1 && day <= 3;
        musicDay = lessonMode ? 1 : Mathf.Clamp(day, 1, MusicPaths.Length);
        string path = MusicPaths[musicDay - 1];
        musicClip = Resources.Load<AudioClip>(path);
        excerptStart = 0;
        var chart = staged ? ReadChart(path + "_Stages") : null;
        beatTimes = chart != null && chart.beats.Length == requiredThreads ? chart.beats :
            musicDay == 1 ? MusicBeatTimes : ReadChart(path + "_Chart")?.beats;
        if (shortRound && beatTimes?.Length >= 10)
        {
            string key = "Audio/Challenge/Weaving" + musicDay;
            var replacement = Resources.Load<AudioClip>(key);
            float[] custom = replacement ? ReadChart(key + "_Chart")?.beats : null;
            if (custom != null && custom.Length >= 5 && custom[^1] + TailMargin < replacement.length)
            {
                musicClip = replacement;
                beatTimes = custom;
            }
            else
            {
                if (chart != null && ValidBeats(chart.sprint) && chart.excerptStart >= 0f &&
                    (!musicClip || chart.excerptStart + chart.sprint[^1] + TailMargin < musicClip.length))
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
                if (replacement && replacement.length > beatTimes[^1] + TailMargin)
                {
                    musicClip = replacement;
                    excerptStart = 0;
                }
            }
        }

        // Keep the station usable if a replacement recording is missing or
        // malformed. Time the same gestures with the unscaled game clock.
        int count = RequiredThreads;
        if (beatTimes == null || beatTimes.Length < count)
        {
            beatTimes = new float[count];
            for (int i = 0; i < count; i++) beatTimes[i] = .65f + i * spawnInterval;
            musicClip = null;
        }
        if (!musicClip || excerptStart + beatTimes[count - 1] + TailMargin >= musicClip.length)
        {
            Debug.LogWarning("编帘音频或落梭数据无效 " + path, this);
            musicClip = null;
        }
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

    void GenerateSchedule()
    {
        int count = RequiredThreads;
        schedule = new Row[count];
        string phrase = Phrases[musicDay - 1].Replace(" ", "");
        int slot = 0, previousStage = -1;
        for (int i = 0; i < count; i++)
        {
            bool last = i == count - 1;
            float gap = last ? 0f : beatTimes[i + 1] - beatTimes[i];
            float previousGap = i == 0 ? 1f : beatTimes[i] - beatTimes[i - 1];
            var rhythm = new CraftRhythm(musicDay, shortRound, beatTimes[i], beatTimes[count - 1]);
            if (shortRound && previousStage != rhythm.stage)
            {
                previousStage = rhythm.stage;
                phrase = SprintPhrases[musicDay - 1][rhythm.stage - 3];
                slot = 0;
            }

            char symbol = phrase[slot++ % phrase.Length];
            bool back = false;
            Side side;
            if (!staged) side = LessonOrRepair(i, out back);
            else if (symbol == 'R' && i >= 2)
            {
                side = schedule[i - 2].kind;
                back = true;
            }
            else side = symbol == 'B' ? Side.Both : symbol == 'F' || symbol == 'f' ? Side.F : Side.J;
            if (last) side = Side.Both;
            // In the red-edge order, alternating three-shuttle runs fold back
            // to the original hand. Preserve both the chart and its timings.
            if (staged && musicDay == 3 && !shortRound && i >= 2 && rhythm.stage >= 2 &&
                side != Side.Both && schedule[i-2].kind == side && schedule[i-1].kind != side &&
                schedule[i-1].kind != Side.Both) back = true;

            // A pull must end before the next attack, including short-chart
            // runs. Give the full songs the same wrist travel as the preview.
            // The paper mill tests the two edges on the fourth day. Stretch
            // the last strand before a knot only when there is room to let go.
            bool edge = !staged && !lessonMode && !last &&
                (i == count - 2 || LessonOrRepair(i + 1, out _) == Side.Both);
            bool pull = side != Side.Both && gap >= WeavingTablePreview.MinPullGap &&
                (edge || (staged && char.IsLower(symbol)));
            float lead = shortRound ? .59f * rhythm.Approach :
                Mathf.Lerp(.63f, .47f, i / (float)count) - (musicDay - 1) * .02f;
            schedule[i] = new Row
            {
                beat = beatTimes[i], kind = side, rhythm = rhythm,
                lead = Mathf.Min(lead, previousGap + .12f),
                pullSeconds = pull ? Mathf.Min(.94f, gap * .68f) : 0f,
                returning = back && !last, finale = last
            };

            // A hand change after a held stroke is a two-beat phrase, but
            // each beat is still judged independently on its own ring.
            if (i > 0 && schedule[i - 1].pullSeconds > 0f && schedule[i - 1].kind != side &&
                (!staged || schedule[i - 1].rhythm.stage == rhythm.stage))
            {
                schedule[i - 1].anchor = true;
                schedule[i].sustain = true;
            }
        }
    }

    Side LessonOrRepair(int i, out bool back)
    {
        back = false;
        if (lessonMode)
        {
            int slot = i % LessonKnotEvery;
            string pattern = MusicLanePatterns[(i / LessonKnotEvery) % MusicLanePatterns.Length];
            return slot == LessonKnotEvery - 1 ? Side.Both : pattern[slot % pattern.Length] == 'F' ? Side.F : Side.J;
        }

        int size = Mathf.Max(2, knotEvery);
        int phaseSlot = i % size;
        bool first = (i / size) % 2 == 0;
        var side = first ? Side.F : Side.J;
        var other = first ? Side.J : Side.F;
        float phrase = (i - phaseSlot) / (float)requiredThreads;
        back = phrase >= .30f && phaseSlot == 2;
        if (phaseSlot == size - 1 && (phrase >= .30f || !first)) return Side.Both;
        if (phrase < .30f) return phaseSlot < 2 ? side : other;
        return phaseSlot == 0 || phaseSlot == 2 || (phaseSlot == 3 && phrase > .72f) ? side : other;
    }
}
