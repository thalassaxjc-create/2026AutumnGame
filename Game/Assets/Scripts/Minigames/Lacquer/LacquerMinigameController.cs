using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

/// <summary>刷大漆。谱面、变速游标和两色长按共用音乐时钟。</summary>
[DisallowMultipleComponent]
public sealed partial class LacquerMinigameController : MonoBehaviour
{
    const int CurrentDifficultyPresetVersion = 3;
    const float BalancedScanPassDuration = 5.6f;
    const float BalancedPreShowTime = 1.05f;

    public enum LacquerGrade
    {
        S,
        A,
        B,
        C,
        D
    }

    [Serializable]
    public struct LacquerResult
    {
        public LacquerGrade grade;
        public float accuracy;
        public int score;
        public int maxCombo;
        public int perfectCount;
        public int greatCount;
        public int goodCount;
        public int missCount;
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

    enum MarkType
    {
        Tap,
        Stroke
    }

    const Key RedKey = Key.F, GreenKey = Key.J;

    enum PaintColor
    {
        Red,
        Green
    }

    enum Judgement
    {
        Perfect,
        Great,
        Good,
        Miss
    }

    sealed class MarkSpec
    {
        public MarkType type;
        public PaintColor color;
        public float targetTime;
        public float opens, closes;
        public float endTime;
        public int index;
        public bool paired;
        public CraftRhythm rhythm;
        // Keep the beat spacing of faster songs, without shrinking late-game input to a few frames.
        public float Tolerance => Mathf.Lerp(1f, .90f, rhythm.intensity);
        public Vector2 start;
        public Vector2[] path;
    }

    sealed class ActiveMark
    {
        public MarkSpec spec;
        public RectTransform rect;
        public LacquerNoteGraphic graphic;
        public CanvasGroup canvasGroup;
        public bool holding;
        public Judgement startJudgement;
        public float entryError;
    }

    [Header("场景引用")]
    [SerializeField] GameObject canvasRoot;

    [Header("订单")]
    [SerializeField, Min(8)] int totalMarks = 32;
    [SerializeField, Min(2)] int strokeEvery = 4;
    [SerializeField, Min(1)] int gameMinutesCost = 20;

    [Header("扫描与判定")]
    [SerializeField, Min(2f)] float scanPassDuration = BalancedScanPassDuration;
    [SerializeField, Min(0.3f)] float preShowTime = BalancedPreShowTime;
    [SerializeField, HideInInspector] int difficultyPresetVersion;
    [SerializeField, Min(0.03f)] float perfectWindow = .10f;
    [SerializeField, Min(0.05f)] float greatWindow = .17f;
    [Tooltip("提前落笔的最大秒数")]
    [SerializeField, Min(0.08f)] float goodWindow = .235f;
    [Tooltip("拍点后保留的落笔秒数")]
    [SerializeField, Min(0.12f)] float missWindow = .30f;
    [FormerlySerializedAs("dragDeadline")]
    [SerializeField, Min(0.5f)] float fallbackStrokeSeconds = 1.7f;

    const int MarksPerPass = 6;
    const float EarlyStrokeRelease = .16f;
    const float BottomBound = -255f;
    const float TopBound = 255f;

    static readonly Color RedLacquer = new Color32(184, 55, 43, 255);
    static readonly Color GreenLacquer = new Color32(50, 132, 86, 255);

    readonly List<MarkSpec> schedule = new List<MarkSpec>(112);
    readonly Stack<ActiveMark> spares = new(8);
    readonly List<ActiveMark> activeMarks = new List<ActiveMark>(16);
    // Work back through missed areas one layer at a time. A new gap must
    // not make an older one of the same colour permanently unrepairable.
    readonly Stack<(MarkSpec mark, int slot)>[] gaps = { new(12), new(12) };
    readonly float[] liftUntil = new float[2];
    int mended;

    Phase phase = Phase.Closed;
    Action exitRequested;
    LacquerFoley foley;
    LacquerBrushGraphic brush;
    MarkSpec pairContact;
    int perfectRun;
    float sweepSpeed;

    RectTransform playArea;
    RectTransform noteLayer;
    RectTransform scanGlow;
    RectTransform scanLine;
    LacquerCurtainGraphic curtainGraphic;

    int nextSpawnIndex;
    int judgedCount;
    int score;
    int combo;
    int maxCombo;
    int perfectCount;
    int greatCount;
    int goodCount;
    int missCount;
    float songTime;
    float countdownRemaining;
    bool initialized, pauseOnStart;

    CursorLockMode previousCursorLock;
    bool previousCursorVisible;
    bool cursorStateStored;

    public bool IsOpen => phase != Phase.Closed;
    public int TotalMarks => schedule.Count > 0 ? schedule.Count : totalMarks;
    public float ScanPassDuration => musicChart?.sweepSeconds ?? scanPassDuration;
    public float PreShowTime => preShowTime;
    public static int MarksPerScanPass => MarksPerPass;
    public event Action<LacquerResult> Completed;
    public event Action<LacquerResult> ResultConfirmed;
    readonly CraftKeyStream hands = new();
    CraftPause pause;
    LacquerResult pendingResult;

    void Awake()
    {
        ApplyDifficultyPreset();
        EnsureInitialized();
        if (canvasRoot != null)
            canvasRoot.SetActive(false);
    }

    void Update()
    {
        if (phase == Phase.Closed)
            return;

        Keyboard keyboard = Keyboard.current;
        if (phase == Phase.Playing && pause.Active)
        {
            var decision = pause.Poll(keyboard, TotalMarks - judgedCount, ref musicDspStart);
            if (decision == CraftPause.Decision.Resume)
            {
                leaveLabel.enabled = true;
                hands.Begin(songTime);
                if (guide?.Waiting != true) foley.Resume();
            }
            else if (decision == CraftPause.Decision.Finish)
            {
                if (ResultConfirmed == null) RequestExit();
                else
                {
                    missCount += Mathf.Max(0, TotalMarks - judgedCount);
                    judgedCount = TotalMarks;
                    ClearActiveMarks();
                    UpdateHud();
                    FinishRound();
                }
            }
            return;
        }
        UpdateFeedbackFade();
        if (phase == Phase.Ready && HandleCalibration(keyboard))
        {
            if (samples[0].Visible || samples[1].Visible) ClearSpareBrushes();
            return;
        }
        if (phase != Phase.Result && keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            if (phase == Phase.Playing && ResultConfirmed != null)
            {
                PauseWork();
                return;
            }
            RequestExit();
            return;
        }

        switch (phase)
        {
            case Phase.Ready:
                if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
                    BeginCountdown();
                else if (keyboard != null) TrialInput(keyboard);
                break;

            case Phase.Countdown:
                UpdateCountdown();
                break;

            case Phase.Playing:
                UpdatePlaying(keyboard);
                break;

            case Phase.Result:
                UpdateFinish();
                if (revealTime >= .85f && Mouse.current?.leftButton.wasPressedThisFrame == true)
                    receiptArmed = true;
                if (receiptArmed && Mouse.current?.leftButton.wasReleasedThisFrame == true)
                {
                    receiptArmed = false;
                    UIClickAudio.PlayClick();
                    RequestExit();
                }
                break;
        }
    }

    void PauseWork()
    {
        leaveLabel.enabled = false;
        int held = 0;
        foreach (var mark in activeMarks)
            if (mark.holding)
                held |= mark.spec.color == PaintColor.Red ? CraftKeyStream.F : CraftKeyStream.J;
        hands.Stop();
        foley.Pause();
        pause.Begin(musicClockActive ? musicSource : null, musicDspStart - musicLead, guide?.Waiting == true,
            held, ResultConfirmed != null, TotalMarks - judgedCount);
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused && phase == Phase.Countdown) pauseOnStart = true;
        if (!focused && phase == Phase.Playing) PauseWork();
    }

    void OnApplicationPause(bool paused)
    {
        if (paused) OnApplicationFocus(false);
    }

    public void Configure(GameObject root)
    {
        ApplyDifficultyPreset();
        canvasRoot = root;
    }

    const string GuideKey = "lacquer.liveGuide";
    FirstCraftGuide guide;
    int firstStroke, firstPair;

    public void Open(Action onExitRequested, int day = 1, bool challenge = false, bool story = false)
    {
        if (IsOpen) return;
        EnsureInitialized();
        if (!initialized || canvasRoot == null)
            return;

        shortRound = challenge;
        pauseOnStart = false;
        guideText.enabled = false;
        firstLesson = story && day == 1 && !challenge && !TutorialProgress.IsCompleted(GuideKey);
        guide = firstLesson ? new FirstCraftGuide() : null;
        helpOption.text = HandTrial.Tip(guide != null);
        ClearSpareBrushes();
        SelectMusic(day);
        exitRequested = onExitRequested;
        HideCursor();
        canvasRoot.SetActive(true);
        ResetToReady();
        gesture.text = "白线过圆心时按下　·　长条按到尾端亮金再松手";
    }

    public void OpenPreview()
    {
        Open(Close, WorkshopOrder.Current?.Days ?? 1);
    }

    public void Close()
    {
        hands.Stop();
        pause?.Clear();
        StopMusic();
        if (phase == Phase.Closed && (canvasRoot == null || !canvasRoot.activeSelf))
            return;

        phase = Phase.Closed;
        ResetPresentation();
        exitRequested = null;
        ClearActiveMarks();
        RestoreCursor();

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
        hands.Stop();
        foley?.Dispose();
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
            Debug.LogError("刷大漆小游戏找不到 LacquerMinigameCanvas。", this);
            return;
        }

        BuildUi();
        foley = new LacquerFoley(gameObject);
        PrepareMusic();
        initialized = true;
    }

    void ResolveCanvas()
    {
        if (canvasRoot != null)
            return;

        Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Canvas canvas in canvases)
        {
            if (canvas != null && canvas.name == "LacquerMinigameCanvas")
            {
                canvasRoot = canvas.gameObject;
                return;
            }
        }
    }

    void ResetToReady()
    {
        StopMusic();
        ClearActiveMarks();
        ResetScore();
        GenerateSchedule();
        phase = Phase.Ready;
        introPanel.SetActive(true);
        resultPanel.SetActive(false);
        countdownPanel.SetActive(false);
        ClearFeedback();
        curtainGraphic.ResetVisual();
        UpdateScanLine(0f);
        UpdateHud();
    }

    void BeginCountdown()
    {
        if (guide != null)
        {
            firstStroke = schedule.FindIndex(m => m.type == MarkType.Stroke);
            firstPair = schedule.FindIndex(m => m.paired);
        }
        StopMusic();
        ClearActiveMarks();
        ResetScore();
        introPanel.SetActive(false);
        resultPanel.SetActive(false);
        countdownPanel.SetActive(true);
        ClearFeedback();
        countdownRemaining = 3f;
        countdownText.text = "3";
        phase = Phase.Countdown;
        curtainGraphic.ResetVisual();
        UpdateScanLine(0f);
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

        countdownText.text = Mathf.CeilToInt(countdownRemaining).ToString();
    }

    void StartRound()
    {
        introPanel.SetActive(false);
        countdownPanel.SetActive(false);
        nextSpawnIndex = 0;
        songTime = 0f;
        StartMusic();
        hands.Begin(songTime);
        leaveLabel.text = ResultConfirmed == null ? "Esc  返回工位" : "Esc  暂停";
        leaveLabel.enabled = true;
        phase = Phase.Playing;
        UpdateScanLine(songTime);
        if (pauseOnStart)
        {
            pauseOnStart = false;
            PauseWork();
        }
    }

    // Each pattern is a phrase from the existing song. Red and green always
    // occupy different halves of the curtain, including at scan reversals.
    static readonly string[][] Colours =
    {
        new[] { "RRGG", "RG", "RRGGRG", "RGGRGR", "RGRGGRGR" },
        new[] { "RG", "RRGG", "GRRGRG", "GRGGRRGR", "GRGRRGRG" },
        new[] { "GRGRRG", "RGRG", "GRRGRG", "RGRGGRG", "GRGGRGRRGR" }
    };

    void GenerateSchedule()
    {
        schedule.Clear();
        int count = musicChart?.cues.Length ?? totalMarks;
        int taps = 0, strokes = 0;
        float extra = 0f;
        float duration = musicChart != null ? chartDuration :
            count * scanPassDuration / MarksPerPass + count / strokeEvery * fallbackStrokeSeconds;
        for (int i = 0; i < count; i++)
        {
            float start, end;
            if (musicChart != null)
            {
                var cue = musicChart.cues[i];
                start = cue.start;
                end = cue.end;
            }
            else
            {
                start = (i + 1f) * scanPassDuration / MarksPerPass + extra;
                end = (i + 1) % strokeEvery == 0 ? start + fallbackStrokeSeconds : 0f;
                if (end > start) extra += fallbackStrokeSeconds;
            }

            var rhythm = new CraftRhythm(trackIndex + 1, shortRound, start, duration);
            bool stroke = end > start;
            int number = stroke ? ++strokes : ++taps;
            int interval = shortRound ? 2 : Mathf.Max(2, 6 - trackIndex - rhythm.stage);
            bool pair = i > 0 && (stroke ? number % 2 == 0 : number >= 3 && number % interval == 0);
            string pattern = Colours[trackIndex][rhythm.stage];
            var color = pattern[i % pattern.Length] == 'R' ? PaintColor.Red : PaintColor.Green;
            var other = color == PaintColor.Red ? PaintColor.Green : PaintColor.Red;
            AddMark(start, end, i, rhythm, color, pair);
            if (pair) AddMark(start, end, i, rhythm, other, true);

            // 原谱的重拍和收笔时间不动。单手长按中，另一手可在半拍上点漆。
            if (!pair && end - start >= .78f && (rhythm.stage >= 2 || trackIndex > 0))
                Accent((start + end) * .5f, other);

            if (i + 1 == count) continue;
            float tail = Mathf.Max(start, end);
            float next = musicChart != null ? musicChart.cues[i + 1].start :
                (i + 2f) * scanPassDuration / MarksPerPass + extra;
            float rest = next - tail;
            if (rest < (shortRound ? .49f : .64f)) continue;
            // Give both hands time to release before the next subdivision.
            bool triplet = rhythm.stage > 0 && rest >= (shortRound && rhythm.stage == 4 ? .95f : 1.75f);
            if (triplet)
            {
                Accent(tail + rest / 3f, other);
                Accent(tail + rest * (2f / 3f), color);
            }
            else Accent(tail + rest * .5f, other);
        }

        // Divide overlapping windows at the closest beat on the same hand. A tap must
        // never light two rings or let a skipped dot reappear after its successor.
        MarkSpec lastRed = null, lastGreen = null;
        foreach (var mark in schedule)
        {
            mark.opens = mark.targetTime - goodWindow * mark.Tolerance;
            mark.closes = mark.targetTime + missWindow * mark.Tolerance;
            MarkSpec prior = mark.color == PaintColor.Red ? lastRed : lastGreen;
            if (prior != null && prior.closes > mark.opens)
            {
                float split = (prior.targetTime + mark.targetTime) * .5f;
                prior.closes = mark.opens = Mathf.Clamp(split, mark.opens, prior.closes);
            }
            if (mark.color == PaintColor.Red) lastRed = mark;
            else lastGreen = mark;
        }

        void Accent(float time, PaintColor color)
        {
            var rhythm = new CraftRhythm(trackIndex + 1, shortRound, time, duration);
            AddMark(time, 0f, schedule.Count, rhythm, color, false);
        }
    }

    void AddMark(float time, float endTime, int beat, CraftRhythm rhythm, PaintColor color, bool pair)
    {
        bool stroke = endTime > time;
        float side = color == PaintColor.Red ? -1f : 1f;
        // Reserve three separated positions per hand. When the scanner turns,
        // new notes must not cover the previous dot or the end of a held stroke.
        float near = 122f + 17f * Mathf.Sin(beat * 2.1f);
        float far = 447f + 17f * Mathf.Sin(beat * 1.7f);
        int column = beat % 2 == 0 ? 0 : 2;
        int used = 0;
        for (int j = schedule.Count - 1; j >= 0; --j)
        {
            var previous = schedule[j];
            if (previous.color != color) continue;
            if (time - Mathf.Max(previous.targetTime, previous.endTime) > preShowTime) break;
            var last = previous.path == null ? previous.start : previous.path[^1];
            int prior = Mathf.Abs(last.x) < 200f ? 0 : Mathf.Abs(last.x) > 365f ? 2 : 1;
            if (used == 0) column = prior == 0 ? 2 : 0;
            used |= 1 << prior;
            if ((used & (1 << column)) == 0) continue;
            if (used == 7) break;
            column = (used & 2) == 0 ? 1 : (used & 1) == 0 ? 0 : 2;
        }
        bool outer = column == 2;
        float x = side * (outer ? far : column == 0 ? near : 283f);
        var spec = new MarkSpec {
            index = schedule.Count, type = stroke ? MarkType.Stroke : MarkType.Tap,
            targetTime = time, endTime = endTime, color = color, rhythm = rhythm, paired = pair,
            start = new Vector2(x, ScanYAt(time, out _))
        };
        if (stroke)
        {
            // The bright tip, the drawn track and the dry print all use the
            // same time-sampled path. It follows the scanner even on a U-turn.
            int steps = Mathf.Clamp(Mathf.CeilToInt((endTime - time) * 24f), 16, 96);
            spec.path = new Vector2[steps + 1];
            for (int k = 0; k <= steps; k++)
            {
                float t = k / (float)steps;
                float across = trackIndex switch {
                    1 => Mathf.SmoothStep(0f, 1f, t),
                    2 when rhythm.stage >= 3 => t + .105f * Mathf.Sin(4f * Mathf.PI * t),
                    2 => t + .12f * Mathf.Sin(2f * Mathf.PI * t),
                    _ => t
                };
                spec.path[k] = new Vector2(Mathf.Lerp(x, side * (outer ? near : far), across),
                    ScanYAt(Mathf.Lerp(time, endTime, t), out _));
            }
        }
        schedule.Add(spec);
    }

    void UpdatePlaying(Keyboard keyboard)
    {
        float endTime = guide?.Waiting == true ? songTime :
            musicClockActive ? (float)(AudioSettings.dspTime - musicDspStart) : songTime + Time.unscaledDeltaTime;

        // Apply every press/release at its own time first. A late frame must not
        // expire a good dot or turn an early release into a complete brushstroke.
        if (musicClockActive && guide?.Waiting != true)
            endTime = hands.FollowAudio(Time.realtimeSinceStartupAsDouble, endTime, Time.unscaledDeltaTime);
        else hands.Sync(endTime, guide?.Waiting == true);
        while (hands.TryPop(out var edge, out float stamp))
        {
            if (guide?.Waiting != true) songTime = stamp;
            PaintInput(edge.pressed, edge.down, edge.released, false);
        }
        if (guide?.Waiting != true) songTime = endTime;
        PaintInput(0, CraftKeyStream.Held(keyboard), 0, true);

        if (guide != null && nextSpawnIndex > Mathf.Max(3, Mathf.Max(firstStroke, firstPair + 1)))
        {
            int lastGuidedMark = Mathf.Max(3, Mathf.Max(firstStroke, firstPair < 0 ? -1 : firstPair + 1));
            if (activeMarks.Count == 0 || activeMarks[0].spec.index > lastGuidedMark)
            {
                if (firstLesson) TutorialProgress.MarkCompleted(GuideKey);
                guide = null;
                guideText.enabled = false;
            }
        }
        if (judgedCount >= schedule.Count && activeMarks.Count == 0 &&
            !CanStillLift(0) && !CanStillLift(1) &&
            (shortRound || !musicClockActive || songTime >= musicClip.length - musicLead))
            FinishRound();
    }

    bool CanStillLift(int hand) => gaps[hand].Count > 0 && songTime <= liftUntil[hand];

    ActiveMark GuidedMark()
    {
        if (guide == null || activeMarks.Count == 0) return null;
        var first = activeMarks[0];
        return Protected(first.spec) ? first : null;
    }

    bool Protected(MarkSpec spec) => guide != null && (spec.index < 4 ||
        spec.index == firstStroke || spec.index == firstPair ||
        (spec.paired && spec.index == firstPair + 1));

    void PaintInput(int pressed, int down, int released, bool present)
    {
        SpawnDueMarks();
        var target = GuidedMark();
        if (target != null && target.holding)
        {
            // Give the first stroke the same patient demonstration as the first dot.
            int held = target.spec.paired ? CraftKeyStream.Both :
                target.spec.color == PaintColor.Red ? CraftKeyStream.F : CraftKeyStream.J;
            if ((down & held) != held &&
                !CanLift(target.spec))
            {
                if (!guide.Waiting) foley.Pause();
                guide.Wait(musicClockActive ? musicSource : null);
                ShowLiveGuide(target);
                return;
            }
            if (guide.Waiting)
            {
                foley.Resume();
                pressed &= ~held;
            }
            guide.Continue(musicClockActive ? musicSource : null, ref musicDspStart);
        }
        if (target != null && !target.holding && songTime >= target.spec.targetTime)
        {
            songTime = target.spec.targetTime;
            guide.Wait(musicClockActive ? musicSource : null);
        }
        if (present)
        {
            ShowLiveGuide(target);
            UpdateScanLine(songTime);
            UpdateMarkVisuals();
        }
        UpdateHeldMarks(down, present);
        ResolveMissedMarks();
        if (released != 0) Lift(released);
        if (pressed == 0) return;
        bool left = (pressed & CraftKeyStream.F) != 0;
        bool right = (pressed & CraftKeyStream.J) != 0;
        if (target != null && !target.holding && target.spec != null)
        {
            var spec = target.spec;
            if (!CanStrike(spec) || (spec.paired && down != CraftKeyStream.Both)) return;
            guide.Continue(musicClockActive ? musicSource : null, ref musicDspStart);
            guideText.enabled = false;
            if (spec.paired) HandleKeys(true, true);
            else if (left && right) Judge(target, Judgement.Miss, "漏漆 · 多按");
            else if (left == (spec.color == PaintColor.Red)) Strike(target);
            else Judge(target, Judgement.Miss, "漏漆 · 错色");
        }
        else HandleKeys(left, right);
    }

    void ShowLiveGuide(ActiveMark target)
    {
        guideText.enabled = target != null;
        if (guide == null) return;
        foreach (var mark in activeMarks)
            mark.graphic.Highlight(target != null && mark.spec.targetTime == target.spec.targetTime);
        if (target == null) return;
        var spec = target.spec;
        bool red = spec.color == PaintColor.Red;
        bool approach = !target.holding && Offset(spec) < -perfectWindow;
        guideText.text = approach ? "等白圈变金" : spec.paired ?
            (spec.type == MarkType.Stroke ? "按住 F + J" : "同时按 F + J") :
            target.holding ? (red ? "按住 F 不放" : "按住 J 不放") :
            spec.type == MarkType.Stroke ? (red ? "长按 F" : "长按 J") : red ? "按 F" : "按 J";
        var point = target.holding ? LacquerImprint.At(spec.path, target.graphic.Painted) : spec.start;
        guideText.rectTransform.anchoredPosition = new Vector2(spec.paired ? 0 : Mathf.Clamp(point.x, -410, 410),
            point.y + (point.y > 165 ? -108 : 108));
    }

    void SpawnDueMarks()
    {
        while (nextSpawnIndex < schedule.Count &&
               songTime >= schedule[nextSpawnIndex].targetTime - preShowTime * schedule[nextSpawnIndex].rhythm.Approach)
        {
            SpawnMark(schedule[nextSpawnIndex]);
            nextSpawnIndex++;
        }
    }

    void SpawnMark(MarkSpec spec)
    {
        if (!spares.TryPop(out var mark))
        {
            var rect = CreateRect(noteLayer, "LacquerMark", Vector2.zero, Vector2.zero);
            mark = new ActiveMark {
                rect = rect,
                graphic = rect.gameObject.AddComponent<LacquerNoteGraphic>(),
                canvasGroup = rect.gameObject.AddComponent<CanvasGroup>()
            };
            mark.canvasGroup.blocksRaycasts = false;
        }
        bool tap = spec.type == MarkType.Tap;
        mark.spec = spec;
        mark.holding = false;
        mark.entryError = 0f;
        mark.rect.anchoredPosition = tap ? spec.start : Vector2.zero;
        mark.rect.sizeDelta = tap ? Vector2.one * 150f : playArea.sizeDelta;
        mark.rect.SetAsFirstSibling();
        mark.graphic.Configure(GetPaintColor(spec.color), spec.path);
        mark.canvasGroup.alpha = .24f;
        mark.rect.gameObject.SetActive(true);
        activeMarks.Add(mark);
    }

    void Recycle(ActiveMark mark)
    {
        mark.rect.gameObject.SetActive(false);
        mark.spec = null;
        spares.Push(mark);
    }

    // A single signed time axis for the ring, the input event and expiry.
    // Leave a little more room after contact: a closed ring still accepts a brush.
    float Offset(MarkSpec spec) => (songTime - spec.targetTime) / spec.Tolerance;
    bool CanStrike(MarkSpec spec) => songTime > spec.opens && songTime <= spec.closes;

    void UpdateMarkVisuals()
    {
        for (int i = 0; i < activeMarks.Count; i++)
        {
            ActiveMark mark = activeMarks[i];
            if (mark.holding) continue;
            float beforeTarget = mark.spec.targetTime - songTime;
            float approach = 1f - Mathf.Clamp01(beforeTarget / Mathf.Max(0.01f, preShowTime * mark.spec.rhythm.Approach));
            float offset = Offset(mark.spec);
            bool inWindow = CanStrike(mark.spec);
            mark.graphic.SetApproach(approach, inWindow, inWindow && Mathf.Abs(offset) <= perfectWindow, inWindow && offset > perfectWindow);
            float alpha = Mathf.Lerp(.24f, 1f, Mathf.Clamp01(approach * 1.7f));
            mark.canvasGroup.alpha = inWindow ? 1f : Mathf.Min(alpha, .70f);
        }
    }

    void HandleKeys(bool redPressed, bool greenPressed)
    {
        ActiveMark red = redPressed ? Nearest(PaintColor.Red) : null;
        ActiveMark green = greenPressed ? Nearest(PaintColor.Green) : null;
        if (red == null && green == null)
        {
            // An early press must not consume the upcoming note.
            var other = Nearest(redPressed ? PaintColor.Green : PaintColor.Red);
            if (other != null) Judge(other, Judgement.Miss, "漏漆 · 错色");
            return;
        }
        // In the faster sections two adjacent timing windows may overlap.
        // A chord cannot claim two different beats.
        if (red != null && green != null && red.spec.targetTime != green.spec.targetTime)
        {
            if (Mathf.Abs(red.spec.targetTime - songTime) < Mathf.Abs(green.spec.targetTime - songTime))
                green = null;
            else red = null;
        }
        if (redPressed && greenPressed && (red == null || green == null))
        {
            var single = red ?? green;
            if (!single.spec.paired)
            {
                Judge(single, Judgement.Miss, "漏漆 · 多按");
                return;
            }
        }
        if (red != null) Strike(red);
        if (green != null) Strike(green);
    }

    ActiveMark Nearest(PaintColor color)
    {
        // Schedule construction guarantees at most one open window per hand.
        foreach (var mark in activeMarks)
            if (!mark.holding && mark.spec.color == color && CanStrike(mark.spec)) return mark;
        return null;
    }

    void Strike(ActiveMark mark)
    {
        var spec = mark.spec;
        mark.entryError = Offset(spec);
        var timing = GetJudgement(Mathf.Abs(mark.entryError));
        bool balanced = EvenWetStroke(mark, ref timing);
        foley.Touch((int)spec.color, spec.type == MarkType.Stroke, spec.paired);
        if (spec.paired)
        {
            if (pairContact != null && pairContact.targetTime == spec.targetTime && pairContact.color != spec.color)
            {
                brush.Join(pairContact.start.x, spec.start.x);
                foley.Pair();
                pairContact = null;
            }
            else pairContact = spec;
        }
        if (spec.type == MarkType.Tap)
        {
            Judge(mark, timing);
            if (balanced) ShowFeedback(spec, spec.start, "分笔匀漆", new Color32(255, 224, 140, 255));
            return;
        }
        mark.holding = true;
        mark.canvasGroup.alpha = 1f;
        mark.startJudgement = timing;
        // The leading edge is felt on key-down. Do not score a stroke until it reaches the tail.
        mark.graphic.BeginStroke(timing == Judgement.Perfect);
        if (timing == Judgement.Perfect) foley.Accent();
        PaintHeld(mark);
        if (balanced)
        {
            ShowFeedback(spec, spec.start, "双笔匀漆", new Color32(255, 224, 140, 255));
        }
    }

    // A second light touch can even wet lacquer before it dries. This only
    // improves a rough start; lifting the long brush early still loses it.
    bool EvenWetStroke(ActiveMark mark, ref Judgement timing)
    {
        var spec = mark.spec;
        bool split = trackIndex == 1 && spec.type == MarkType.Tap &&
            timing == Judgement.Perfect && !spec.paired;
        bool pair = trackIndex == 2 && spec.paired && spec.type == MarkType.Stroke;
        if (!split && !pair) return false;
        foreach (var other in activeMarks)
        {
            if (!other.holding || other.spec.color == spec.color || other.spec.paired != pair) continue;
            if (split)
            {
                if (spec.targetTime <= other.spec.targetTime || spec.targetTime >= other.spec.endTime) continue;
                float at = Mathf.InverseLerp(other.spec.targetTime, other.spec.endTime, songTime);
                brush.Join(LacquerImprint.At(other.spec.path, at).x, spec.start.x);
                foley.Pair();
            }
            else if (spec.targetTime != other.spec.targetTime ||
                (timing != Judgement.Perfect && other.startJudgement != Judgement.Perfect)) continue;
            if (other.startJudgement == Judgement.Good) other.startJudgement = Judgement.Great;
            if (timing == Judgement.Good) timing = Judgement.Great;
            return true;
        }
        return false;
    }

    bool CanLift(MarkSpec spec) => spec.endTime - songTime <= EarlyStrokeRelease * spec.Tolerance;

    void PaintHeld(ActiveMark mark)
    {
        var spec = mark.spec;
        int hand = (int)spec.color;
        float fraction = Mathf.InverseLerp(spec.targetTime, spec.endTime, songTime);
        mark.graphic.SetStrokeProgress(fraction, CanLift(spec));
        int points = mark.startJudgement == Judgement.Perfect ? 100 : mark.startJudgement == Judgement.Great ? 85 : 65;
        brush.Brush(hand, new LacquerImprint(spec.start, spec.path, GetPaintColor(spec.color), points, fraction));
        foley.Brush(hand, sweepSpeed, spec.paired);
    }

    void UpdateHeldMarks(int down, bool present)
    {
        for (int i = activeMarks.Count - 1; i >= 0; i--)
        {
            var mark = activeMarks[i];
            if (!mark.holding) continue;
            var spec = mark.spec;
            int hand = spec.color == PaintColor.Red ? CraftKeyStream.F : CraftKeyStream.J;
            bool interrupted = (down & hand) == 0;
            float remaining = spec.endTime - songTime;
            if (interrupted && !CanLift(spec))
            {
                Judge(mark, Judgement.Miss);
                continue;
            }
            if (remaining <= 0f || interrupted)
            {
                liftUntil[(int)spec.color] = spec.endTime + .22f;
                Judge(mark, mark.startJudgement);
                continue;
            }
            if (present) PaintHeld(mark);
        }
    }

    // Stop on the glint at the end of a stroke to feather a previous dry spot
    // of the same colour. Holding too long still completes the original stroke.
    void Lift(int released)
    {
        int covered = 0;
        for (int hand = 0; hand < 2; hand++)
        {
            if ((released & (1 << hand)) == 0 || songTime > liftUntil[hand]) continue;
            liftUntil[hand] = float.NegativeInfinity;
            if (!gaps[hand].TryPop(out var area)) continue;
            var gap = area.mark;
            var patch = new LacquerImprint(gap.start, gap.path, GetPaintColor(gap.color), 65, 1f);
            curtainGraphic.Cover(area.slot, patch);
            brush.Deposit(hand, patch, false, 0);
            // Retain actual misses for high-grade thresholds and uninterrupted runs.
            score += 65;
            mended++;
            covered++;
            ShowFeedback(gap, patch.Tip, "补匀", new Color32(255, 224, 140, 255));
        }
        if (covered == 0) return;
        curtainGraphic.SetProgress(score / (TotalMarks * 100f));
        UpdateHud();
        foley.Pair();
    }

    void ResolveMissedMarks()
    {
        for (int i = activeMarks.Count - 1; i >= 0; i--)
        {
            var mark = activeMarks[i];
            if (!mark.holding && !Protected(mark.spec) &&
                songTime > mark.spec.closes)
                Judge(mark, Judgement.Miss);
        }
    }

    Judgement GetJudgement(float distance)
    {
        if (distance <= perfectWindow)
            return Judgement.Perfect;
        if (distance <= greatWindow)
            return Judgement.Great;
        // Strike is gated by CanStrike. Rechecking after dividing by Tolerance
        // could turn an accepted key at the closing instant into a miss by rounding.
        return Judgement.Good;
    }

    void Judge(ActiveMark mark, Judgement judgement, string fault = null)
    {
        if (mark == null || !activeMarks.Remove(mark))
            return;

        var spec = mark.spec;
        Vector2 point = spec.path == null ? spec.start : spec.path[Mathf.RoundToInt(
            Mathf.InverseLerp(spec.targetTime, spec.endTime, songTime) * (spec.path.Length - 1))];
        judgedCount++;
        int points;
        switch (judgement)
        {
            case Judgement.Perfect:
                points = 100;
                perfectCount++;
                combo++;
                ShowFeedback(spec, point, "完美", new Color32(255, 222, 111, 255), Impact.Perfect);
                break;
            case Judgement.Great:
                points = 85;
                greatCount++;
                combo++;
                ShowFeedback(spec, point, mark.entryError < 0 ? "稍早" : "稍晚", new Color32(214, 242, 198, 255));
                break;
            case Judgement.Good:
                points = 65;
                goodCount++;
                combo++;
                ShowFeedback(spec, point, mark.entryError < 0 ? "偏早" : "偏晚", new Color32(255, 205, 146, 255));
                break;
            default:
                points = 0;
                missCount++;
                combo = 0;
                ShowFeedback(spec, point, fault ?? (mark.holding ? "漏漆 · 松早了" : "漏漆"),
                    new Color32(255, 121, 99, 255), Impact.Miss);
                break;
        }

        score += points;
        maxCombo = Mathf.Max(maxCombo, combo);
        bool missed = judgement == Judgement.Miss;
        bool perfect = judgement == Judgement.Perfect;
        perfectRun = perfect ? perfectRun + 1 : 0;
        int hand = (int)spec.color;
        float amount = missed ? (mark.holding ? mark.graphic.Painted : 0f) : 1f;
        var print = new LacquerImprint(spec.start, spec.path, GetPaintColor(spec.color), points, amount);
        foley.EndMark(hand, mark.holding, missed, perfect);
        brush.Deposit(hand, print, mark.holding, perfectRun);
        curtainGraphic.SetProgress(score / (TotalMarks * 100f));
        int slot = curtainGraphic.LeaveMark(print);
        if (missed) gaps[hand].Push((spec, slot));

        Recycle(mark);
        UpdateHud();
    }

    void FinishRound()
    {
        if (phase != Phase.Playing && phase != Phase.Ready) return;
        hands.Stop();
        foley.LiftBrushes();
        pause.Clear();
        StopMusic();
        phase = Phase.Result;
        receiptArmed = false;
        Cursor.visible = true;
        float accuracy = score / Mathf.Max(1f, TotalMarks * 100f);
        LacquerGrade grade = CalculateGrade(accuracy, missCount);

        var result = new LacquerResult
        {
            grade = grade,
            accuracy = accuracy,
            score = score,
            maxCombo = maxCombo,
            perfectCount = perfectCount,
            greatCount = greatCount,
            goodCount = goodCount,
            missCount = missCount,
            gameMinutes = gameMinutesCost
        };

        pendingResult = result;
        ShowResultDetails(result);
        BeginFinish();
        ResultConfirmed?.Invoke(result);
        Completed?.Invoke(result);
    }

    static LacquerGrade CalculateGrade(float accuracy, int misses)
    {
        if (accuracy >= 0.90f && misses <= 2)
            return LacquerGrade.S;
        if (accuracy >= 0.80f)
            return LacquerGrade.A;
        if (accuracy >= 0.68f)
            return LacquerGrade.B;
        if (accuracy >= 0.52f)
            return LacquerGrade.C;
        return LacquerGrade.D;
    }

    void ResetScore()
    {
        ResetPresentation();
        pairContact = null;
        mended = 0;
        gaps[0].Clear();
        gaps[1].Clear();
        liftUntil[0] = liftUntil[1] = float.NegativeInfinity;
        perfectRun = 0;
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
    }

    void ClearActiveMarks()
    {
        for (int i = 0; i < activeMarks.Count; i++)
        {
            if (activeMarks[i]?.rect != null)
                Recycle(activeMarks[i]);
        }

        activeMarks.Clear();
    }

    void UpdateScanLine(float time)
    {
        if (scanLine == null || scanGlow == null)
            return;

        float y = ScanYAt(time, out _);
        float travel = y - scanLine.anchoredPosition.y;
        float velocity = phase == Phase.Playing
            ? Mathf.Clamp(travel / (Mathf.Max(.001f, Time.unscaledDeltaTime) * 225f), -1f, 1f) : 0f;
        sweepSpeed = Mathf.Abs(velocity);
        brush.Sweep(y, velocity);
        scanLine.anchoredPosition = new Vector2(0f, y);
        scanGlow.anchoredPosition = new Vector2(0f, y);
    }

    float ScanYAt(float time, out bool movingUp)
    {
        float passDuration = Mathf.Max(0.01f, ScanPassDuration);
        float passPosition = Mathf.Max(0f, time) / passDuration;
        // Time warping keeps all beats fixed to the music. Both sine terms have
        // a combined derivative below one, so only the ends can reverse direction.
        float initial = (shortRound ? 1.60f : 1.10f) + Mathf.Max(0, trackIndex) * .105f;
        float ramp = (shortRound ? .45f : .72f) * Mathf.Clamp01(time / Mathf.Max(1f, chartDuration));
        float travel = passPosition * (initial + .5f * ramp);
        // Predictable sweep between reversals. Only the song's gradual acceleration changes speed.
        passPosition = travel;
        int pass = Mathf.FloorToInt(passPosition);
        float progress = passPosition - pass;
        movingUp = pass % 2 == 0;
        float inset = musicChart == null ? 0f : 36f;
        return Mathf.Lerp(BottomBound + inset, TopBound - inset, movingUp ? progress : 1f - progress);
    }

    void UpdateHud()
    {
        if (progressText == null)
            return;

        progressText.text = $"{judgedCount} / {TotalMarks}";
        scoreText.text = (judgedCount - missCount + mended).ToString();
        comboText.text = combo.ToString();

        float normalized = judgedCount / (float)Mathf.Max(1, TotalMarks);
        progressFill.anchorMax = new Vector2(normalized, 1f);
        progressFill.offsetMin = Vector2.zero;
        progressFill.offsetMax = Vector2.zero;
    }

    static Color GetPaintColor(PaintColor paint)
    {
        return paint == PaintColor.Red ? RedLacquer : GreenLacquer;
    }

    void HideCursor()
    {
        if (!cursorStateStored)
        {
            previousCursorLock = Cursor.lockState;
            previousCursorVisible = Cursor.visible;
            cursorStateStored = true;
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = false;
    }

    void RestoreCursor()
    {
        if (!cursorStateStored)
            return;

        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
        cursorStateStored = false;
    }

    void ApplyDifficultyPreset()
    {
        if (difficultyPresetVersion >= CurrentDifficultyPresetVersion)
            return;

        if (difficultyPresetVersion < 1)
        {
            scanPassDuration = BalancedScanPassDuration;
            preShowTime = BalancedPreShowTime;
        }
        // Migrate the timing fields stored in existing workshop scenes too.
        perfectWindow = .10f;
        greatWindow = .17f;
        goodWindow = .235f;
        missWindow = .30f;
        difficultyPresetVersion = CurrentDifficultyPresetVersion;
    }

    void OnValidate()
    {
        ApplyDifficultyPreset();
        totalMarks = Mathf.Max(8, totalMarks);
        strokeEvery = Mathf.Max(2, strokeEvery);
        scanPassDuration = Mathf.Max(2f, scanPassDuration);
        preShowTime = Mathf.Max(0.3f, preShowTime);
        perfectWindow = Mathf.Max(0.03f, perfectWindow);
        greatWindow = Mathf.Max(perfectWindow, greatWindow);
        goodWindow = Mathf.Max(greatWindow, goodWindow);
        missWindow = Mathf.Max(goodWindow, missWindow);
        fallbackStrokeSeconds = Mathf.Max(0.5f, fallbackStrokeSeconds);
    }
}
