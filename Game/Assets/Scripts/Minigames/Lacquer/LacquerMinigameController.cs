using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

/// <summary>刷大漆。谱面、变速游标和两色长按共用音乐时钟。</summary>
[DisallowMultipleComponent]
public sealed partial class LacquerMinigameController : MonoBehaviour
{
    const int CurrentDifficultyPresetVersion = 2;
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
        public float endTime;
        public int index;
        public bool paired;
        public CraftRhythm rhythm;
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
    [SerializeField, Min(0.03f)] float perfectWindow = .05f;
    [SerializeField, Min(0.05f)] float greatWindow = .10f;
    [SerializeField, Min(0.08f)] float goodWindow = .155f;
    [SerializeField, Min(0.12f)] float missWindow = .20f;
    [FormerlySerializedAs("dragDeadline")]
    [SerializeField, Min(0.5f)] float fallbackStrokeSeconds = 1.7f;

    const int MarksPerPass = 6;
    const float EarlyStrokeRelease = .07f;
    const float BottomBound = -255f;
    const float TopBound = 255f;

    static readonly Color RedLacquer = new Color32(184, 55, 43, 255);
    static readonly Color GreenLacquer = new Color32(50, 132, 86, 255);

    readonly List<MarkSpec> schedule = new List<MarkSpec>(112);
    readonly Stack<ActiveMark> spares = new(8);
    readonly List<ActiveMark> activeMarks = new List<ActiveMark>(16);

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
    const float FeedbackDuration = .48f;
    Vector2 feedbackOrigin;
    float feedbackRemaining;
    bool initialized;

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
    float earlyUntil;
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

        UpdateFeedbackFade();
        Keyboard keyboard = Keyboard.current;
        if (phase == Phase.Ready && HandleCalibration(keyboard)) return;

        if (earlyUntil > 0 && Time.unscaledTime > earlyUntil)
        {
            earlyUntil = 0;
            earlyExit.enabled = false;
        }
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            if (phase == Phase.Playing && ResultConfirmed != null)
            {
                if (earlyUntil > 0)
                {
                    missCount += Mathf.Max(0, TotalMarks - judgedCount);
                    judgedCount = TotalMarks;
                    ClearActiveMarks();
                    UpdateHud();
                    FinishRound();
                }
                else
                {
                    earlyUntil = Time.unscaledTime + 2.5f;
                    earlyExit.enabled = true;
                }
                return;
            }
            RequestExit();
            return;
        }

        switch (phase)
        {
            case Phase.Ready:
                if (keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame))
                    BeginCountdown();
                break;

            case Phase.Countdown:
                UpdateCountdown();
                break;

            case Phase.Playing:
                UpdatePlaying(keyboard);
                break;

            case Phase.Result:
                UpdateFinish();
                if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame))
                    RequestExit();
                break;
        }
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
        EnsureInitialized();
        if (!initialized || canvasRoot == null)
            return;

        shortRound = challenge;
        guideText.enabled = false;
        guide = story && day == 1 && !challenge && !TutorialProgress.IsCompleted(GuideKey)
            ? new FirstCraftGuide() : null;
        SelectMusic(day);
        earlyUntil = 0;
        earlyExit.enabled = false;
        exitRequested = onExitRequested;
        HideCursor();
        canvasRoot.SetActive(true);
        ResetToReady();
    }

    /// <summary>供编辑器运行时预览菜单使用，不要求玩家先进入触发器。</summary>
    public void OpenPreview()
    {
        Open(Close, WorkshopOrder.Current?.Days ?? 1);
    }

    public void Close()
    {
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
        phase = Phase.Playing;
        UpdateScanLine(songTime);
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
        if (guide?.Waiting != true) songTime = musicClockActive ? (float)(AudioSettings.dspTime - musicDspStart)
            : songTime + Time.unscaledDeltaTime;
        SpawnDueMarks();
        ActiveMark target = null;
        if (guide != null && activeMarks.Count > 0)
        {
            var first = activeMarks[0];
            int index = first.spec.index;
            if (index < 4 || index == firstStroke || index == firstPair ||
                (first.spec.paired && index == firstPair + 1))
            {
                target = first;
                if (!target.holding && songTime >= target.spec.targetTime)
                {
                    songTime = target.spec.targetTime;
                    guide.Wait(musicClockActive ? musicSource : null);
                }
            }
        }
        ShowLiveGuide(target);
        UpdateScanLine(songTime);
        UpdateMarkVisuals();
        UpdateHeldMarks(keyboard);
        ResolveMissedMarks();

        if (keyboard != null)
        {
            bool left = keyboard[RedKey].wasPressedThisFrame;
            bool right = keyboard[GreenKey].wasPressedThisFrame;
            if (target != null && !target.holding && target.spec != null)
            {
                var spec = target.spec;
                bool correct = spec.paired ? keyboard[RedKey].isPressed && keyboard[GreenKey].isPressed &&
                    (left || right) : spec.color == PaintColor.Red ? left && !right : right && !left;
                if (correct && Mathf.Abs(songTime - spec.targetTime) <= goodWindow * spec.rhythm.Timing)
                {
                    guide.Continue(musicClockActive ? musicSource : null, ref musicDspStart);
                    HandleKeys(spec.paired || left, spec.paired || right);
                    guideText.enabled = false;
                }
            }
            else if (left || right) HandleKeys(left, right);
        }
        if (guide != null && nextSpawnIndex > Mathf.Max(3, Mathf.Max(firstStroke, firstPair + 1)))
        {
            int lastGuidedMark = Mathf.Max(3, Mathf.Max(firstStroke, firstPair < 0 ? -1 : firstPair + 1));
            if (!activeMarks.Exists(mark => mark.spec.index <= lastGuidedMark))
            {
                TutorialProgress.MarkCompleted(GuideKey);
                guide = null;
                guideText.enabled = false;
            }
        }
        if (judgedCount >= schedule.Count && activeMarks.Count == 0 &&
            (shortRound || !musicClockActive || songTime >= musicClip.length - musicLead))
            FinishRound();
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
        guideText.text = spec.paired ? $"同时按 {RedKey} + {GreenKey}" : target.holding ? (red ? $"按住 {RedKey} 不放" : $"按住 {GreenKey} 不放") :
            spec.type == MarkType.Stroke ? (red ? $"长按 {RedKey}" : $"长按 {GreenKey}") : red ? $"按 {RedKey}" : $"按 {GreenKey}";
        var point = spec.start;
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

    void UpdateMarkVisuals()
    {
        for (int i = 0; i < activeMarks.Count; i++)
        {
            ActiveMark mark = activeMarks[i];
            float beforeTarget = mark.spec.targetTime - songTime;
            float approach = 1f - Mathf.Clamp01(beforeTarget / Mathf.Max(0.01f, preShowTime * mark.spec.rhythm.Approach));
            bool inWindow = Mathf.Abs(beforeTarget) <= goodWindow * mark.spec.rhythm.Timing;
            mark.graphic.SetApproach(approach, inWindow);
            float alpha = Mathf.Lerp(.24f, 1f, Mathf.Clamp01(approach * 1.7f));
            if (!mark.holding)
                alpha = inWindow ? 1f : Mathf.Min(alpha, .76f);
            mark.canvasGroup.alpha = alpha;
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
            if (other != null) Judge(other, Judgement.Miss);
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
                Judge(single, Judgement.Miss);
                return;
            }
        }
        if (red != null) Strike(red);
        if (green != null) Strike(green);
    }

    ActiveMark Nearest(PaintColor color)
    {
        ActiveMark best = null;
        float nearest = float.PositiveInfinity;
        foreach (var mark in activeMarks)
        {
            if (mark.holding || mark.spec.color != color) continue;
            float distance = Mathf.Abs(mark.spec.targetTime - songTime);
            if (distance > goodWindow * mark.spec.rhythm.Timing || distance >= nearest) continue;
            best = mark;
            nearest = distance;
        }
        return best;
    }

    void Strike(ActiveMark mark)
    {
        var spec = mark.spec;
        var timing = GetJudgement(Mathf.Abs(songTime - spec.targetTime) / spec.rhythm.Timing);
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
            return;
        }
        mark.holding = true;
        mark.startJudgement = timing;
        PaintHeld(mark);
    }

    void PaintHeld(ActiveMark mark)
    {
        var spec = mark.spec;
        int hand = (int)spec.color;
        float fraction = Mathf.InverseLerp(spec.targetTime, spec.endTime, songTime);
        mark.graphic.SetStrokeProgress(fraction);
        int points = mark.startJudgement == Judgement.Perfect ? 100 : mark.startJudgement == Judgement.Great ? 85 : 65;
        brush.Brush(hand, new LacquerImprint(spec.start, spec.path, GetPaintColor(spec.color), points, fraction));
        foley.Brush(hand, sweepSpeed, spec.paired);
    }

    void UpdateHeldMarks(Keyboard keyboard)
    {
        for (int i = activeMarks.Count - 1; i >= 0; i--)
        {
            var mark = activeMarks[i];
            if (!mark.holding) continue;
            var spec = mark.spec;
            var key = keyboard?[spec.color == PaintColor.Red ? RedKey : GreenKey];
            bool interrupted = key == null || !key.isPressed || key.wasReleasedThisFrame;
            float remaining = spec.endTime - songTime;
            if (interrupted && remaining > EarlyStrokeRelease * spec.rhythm.Timing)
            {
                Judge(mark, Judgement.Miss);
                continue;
            }
            if (remaining <= 0f || interrupted)
            {
                Judge(mark, mark.startJudgement);
                continue;
            }
            PaintHeld(mark);
        }
    }

    void ResolveMissedMarks()
    {
        for (int i = activeMarks.Count - 1; i >= 0; i--)
        {
            var mark = activeMarks[i];
            if (!mark.holding && songTime - mark.spec.targetTime > missWindow * mark.spec.rhythm.Timing)
                Judge(mark, Judgement.Miss);
        }
    }

    Judgement GetJudgement(float distance)
    {
        if (distance <= perfectWindow)
            return Judgement.Perfect;
        if (distance <= greatWindow)
            return Judgement.Great;
        if (distance <= goodWindow)
            return Judgement.Good;
        return Judgement.Miss;
    }

    void Judge(ActiveMark mark, Judgement judgement)
    {
        if (mark == null || !activeMarks.Remove(mark))
            return;

        var spec = mark.spec;
        Vector2 point = spec.path == null ? spec.start : spec.path[Mathf.RoundToInt(
            Mathf.InverseLerp(spec.targetTime, spec.endTime, songTime) * (spec.path.Length - 1))];
        feedbackOrigin = new Vector2(spec.paired ? 0 : Mathf.Clamp(point.x, -480, 480),
            point.y > 110 ? point.y - 135 : point.y + 90);
        // Keep the next note and its tutorial text readable during quick runs.
        if (activeMarks.Count > 0)
        {
            var next = activeMarks[0].spec.start;
            if (Mathf.Abs(next.x - feedbackOrigin.x) < 220)
                feedbackOrigin.x = next.x < 0 ? next.x + 250 : next.x - 250;
        }
        judgedCount++;
        int points;
        switch (judgement)
        {
            case Judgement.Perfect:
                points = 100;
                perfectCount++;
                combo++;
                ShowFeedback("细润", new Color32(255, 239, 190, 255));
                break;
            case Judgement.Great:
                points = 85;
                greatCount++;
                combo++;
                ShowFeedback("匀顺", new Color32(187, 225, 188, 255));
                break;
            case Judgement.Good:
                points = 65;
                goodCount++;
                combo++;
                ShowFeedback("不匀", new Color32(223, 188, 127, 255));
                break;
            default:
                points = 0;
                missCount++;
                combo = 0;
                ShowFeedback("漏漆", new Color32(225, 107, 84, 255));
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
        curtainGraphic.LeaveMark(print);

        Recycle(mark);
        UpdateHud();
    }

    void FinishRound()
    {
        if (phase != Phase.Playing && phase != Phase.Ready) return;
        StopMusic();
        phase = Phase.Result;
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
        earlyUntil = 0;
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
        float wave = Mathf.PI * 2f * travel;
        passPosition = travel + (.36f * Mathf.Sin(wave) + .11f * Mathf.Sin(wave * 1.6f)) / (2f * Mathf.PI);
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
        scoreText.text = (judgedCount - missCount).ToString();
        comboText.text = combo.ToString();

        float normalized = judgedCount / (float)Mathf.Max(1, TotalMarks);
        progressFill.anchorMax = new Vector2(normalized, 1f);
        progressFill.offsetMin = Vector2.zero;
        progressFill.offsetMax = Vector2.zero;
    }

    void ShowFeedback(string message, Color color)
    {
        feedbackText.text = message;
        feedbackText.color = color;
        feedbackGroup.alpha = 1f;
        feedbackRemaining = FeedbackDuration;
        feedbackText.rectTransform.anchoredPosition = feedbackOrigin;
        feedbackText.rectTransform.localScale = Vector3.one * .91f;
    }

    void ClearFeedback()
    {
        feedbackRemaining = 0f;
        feedbackGroup.alpha = 0f;
        feedbackText.text = "";
    }

    void UpdateFeedbackFade()
    {
        if (feedbackRemaining <= 0f || feedbackText == null)
            return;

        feedbackRemaining = Mathf.Max(0f, feedbackRemaining - Time.unscaledDeltaTime);
        float t = 1f - feedbackRemaining / FeedbackDuration;
        float rise = 1f - (1f - t) * (1f - t);
        feedbackText.rectTransform.anchoredPosition = feedbackOrigin + Vector2.up * (46f * rise);
        float pop = Mathf.Clamp01((FeedbackDuration - feedbackRemaining) / .115f);
        feedbackText.rectTransform.localScale = Vector3.one *
            (Mathf.Lerp(.91f, 1f, pop) + Mathf.Sin(pop * Mathf.PI) * .095f);
        feedbackGroup.alpha = Mathf.SmoothStep(0, 1, feedbackRemaining / .21f);
        if (feedbackRemaining <= 0f) feedbackText.text = "";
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
        perfectWindow = .05f;
        greatWindow = .10f;
        goodWindow = .155f;
        missWindow = .20f;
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
