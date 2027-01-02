using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Shared overhead loom for the workshop and the editor's direct-play menu.
/// The workshop trigger owns the player and the modal lock in both cases.</summary>
[DisallowMultipleComponent]
public sealed class WeavingTablePreview : MonoBehaviour
{
    internal const float HoldNotice = 1.4f;
    internal const float MinPullGap = .60f;
    const string TutorialKey = "weaving.firstSwing";
    const string HoldTutorialKey = "weaving.firstPull";
    const float ChordGrace = .085f;
    const float KnotSettle = .18f;
    const float MusicLevel = .62f, UnderKnock = .43f;
    const float KnockAttack = .04f, MusicRecovery = .115f;
    internal enum KeySide { F = 1, J = 2, Both = 3 }
    internal struct Row
    {
        public float beat;
        public KeySide kind;
        public CraftRhythm rhythm;
        public bool anchor, sustain, returning, finale;
        public bool mended, gilded, laced;
        public float lead;
        public float pullSeconds;
        public float notice => pullSeconds > 0f ? HoldNotice : lead + .24f;
        public int points;
        public float resolvedAt;
    }

    internal Row[] Rows { get; private set; }
    internal float Clock { get; private set; }
    internal float Scroll { get; private set; }
    internal int Next { get; private set; }
    internal int Partial { get; private set; }
    internal bool Ready { get; private set; }
    internal bool Pulling => pullPoints > 0;
    internal int Score => score;
    internal int Best => best;
    internal int Woven => woven;
    internal int Repaired { get; private set; }
    internal int PressedKnot { get; private set; } = -1;
    internal float KnotPressure => PressedKnot < 0 ? 0f :
        Mathf.Clamp01((Clock - Rows[PressedKnot].resolvedAt) / KnotSettle);
    int looseRow = -1;
    bool pupilRound;
    internal bool AudioReady => !music.clip || music.clip.loadState == AudioDataLoadState.Loaded ||
        music.clip.loadState == AudioDataLoadState.Failed;
    int pullPoints;
    int firstPull = -1;
    bool holdHintShown;
    float firstKeyTime, excerptStart, duckRemaining;
    bool sprint, lesson, tutorial;
    int day, score, combo, best, woven;
    double origin;
    AudioSource music, clicks;
    AudioClip[] taps;
    WeavingMinigameView view;
    readonly CraftKeyStream hands = new();
    CraftPause pause;
    Text hint;

#if UNITY_EDITOR
    const string PreviewKey = "GuiLian.LoomPreview.Seen";
    static string PreviewFlag(string key) => key == TutorialKey ? PreviewKey : PreviewKey + "." + key;
    bool exitPlayOnClose;

    public static bool Open(int day, bool standalone)
    {
        if (!WorkshopPracticeMode.Enabled || GameFlowModalState.IsInteractionBlocked || SceneTransitionState.IsLoading)
            return false;
        var station = FindFirstObjectByType<WeavingStationTrigger>();
        if (!station) return false;
        station.OpenForPractice(Mathf.Clamp(day, 1, 3));
        if (!station.IsMinigameOpen) return false;
        var table = FindFirstObjectByType<WeavingTablePreview>();
        if (!table)
        {
            station.CloseMinigame();
            return false;
        }
        table.exitPlayOnClose = standalone;
        return true;
    }
#endif

    internal void Prepare(int number, Row[] rows, AudioClip song, float offset,
        bool shortRound, bool teaching, bool automaticShuttle)
    {
        day = number;
        Rows = rows;
        excerptStart = offset;
        sprint = shortRound;
        lesson = teaching;
        if (view == null)
        {
            music = gameObject.AddComponent<AudioSource>();
            clicks = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = clicks.playOnAwake = false;
            SceneBgmController.RouteRhythmMusic(music);
            music.priority = 32;
            clicks.priority = 16;
            taps = new[] { WoodSound(422), WoodSound(553), WoodSound(463, true), WoodSound(774), WoodSound(212) };
            view = new WeavingMinigameView(this, out hint);
            pause = new CraftPause((RectTransform)transform, true);
        }
        music.clip = song;
        Ready = true;
        spareLeft = spareRight = default;
        tutorial = false;
        liveGuide = null;
        ResetRound();
        view.Prepare(number, lesson, automaticShuttle, sprint);
    }

    // A short broadband attack, two inharmonic wood resonances and a quieter string.
    // The slightly offset second impact gives the two-handed knot its own sound.
    static AudioClip WoodSound(int pitch, bool pair = false)
    {
        const int rate = 24000;
        var samples = new float[rate / 5];
        var noise = new System.Random(pitch);
        for (int hit = 0; hit < (pair ? 2 : 1); hit++)
        {
            int offset = hit * 384;
            float frequency = hit == 0 ? pitch : pitch * 1.32f;
            for (int i = offset; i < samples.Length; i++)
            {
                float t = (i - offset) / (float)rate;
                float a = Mathf.PI * 2f * frequency * t;
                float knock = (.48f * Mathf.Sin(a) + .26f * Mathf.Sin(2.46f * a)) * Mathf.Exp(-72f * t);
                float attack = ((float)noise.NextDouble() - .5f) * .86f * Mathf.Exp(-410f * t);
                float ring = .16f * Mathf.Sin(1.503f * a) * Mathf.Exp(-32f * t);
                samples[i] += (knock + attack + ring) * Mathf.Min(1f, (i - offset) / 7f) * (pair ? .67f : .82f);
            }
        }
        var clip = AudioClip.Create("落梭_" + pitch, samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    // 落梭声只跟手上的动作走，不受后段收窄的判定窗口影响。
    void PlayWood(AudioClip clip, float gain)
    {
        if (music.clip)
        {
            music.volume = UnderKnock;
            duckRemaining = KnockAttack + MusicRecovery;
        }
        clicks.PlayOneShot(clip, gain);
    }

    void ResetRound()
    {
        music.volume = MusicLevel;
        duckRemaining = 0f;
        Next = Partial = pullPoints = score = combo = best = woven = 0;
        looseRow = PressedKnot = -1;
        Repaired = 0;
        for (int i = 0; i < Rows.Length; i++)
        {
            Rows[i].points = 0;
            Rows[i].mended = Rows[i].gilded = Rows[i].laced = false;
        }
        Clock = Rows[0].beat - 1.25f;
        Scroll = -1.4f;
        hint.enabled = false;
        view.Reset();
        UpdateScore();
    }

    internal bool Paused => pause?.Active == true;

    internal void Pause(bool timedByMusic, bool ordered)
    {
        view.SetPaused(true);
        hands.Stop();
        clicks.Stop();
        int held = Pulling ? (int)Rows[Next].kind : 0;
        pause.Begin(timedByMusic ? music : null, origin, liveGuide?.Waiting == true, held,
            ordered, Rows.Length - Next);
    }

    internal CraftPause.Decision PollPause(Keyboard keyboard)
    {
        var decision = pause.Poll(keyboard, Rows.Length - Next, ref origin);
        if (decision == CraftPause.Decision.Resume)
        {
            // Regripping is not a second strike. An unfinished knot may be
            // struck again within its original time window after the count-in.
            Partial = 0;
            view.SetPaused(false);
            hands.Begin(Clock);
        }
        return decision;
    }

    internal HandTrial spareLeft, spareRight;

    internal void OfferHelp(bool guided) => view.OfferHelp(guided,lesson);

    internal void FeelShuttle(Keyboard keyboard)
    {
        bool wasActive = spareLeft.Visible || spareRight.Visible;
        bool left = spareLeft.Read(keyboard.fKey);
        bool right = spareRight.Read(keyboard.jKey);
        if (left || right) PlayWood(taps[(left ? 1 : 0) + (right ? 2 : 0) - 1], .76f);
        if (wasActive || left || right) view.RefreshTrial();
    }

    internal void HideIntro()
    {
        spareLeft = spareRight = default;
        view.RefreshTrial();
        view.HideIntro();
    }

    FirstCraftGuide liveGuide;
    internal bool LiveGuideCompleted => liveGuide != null && Next >= Mathf.Min(Rows.Length, Mathf.Max(4, firstPull + 1));
    internal bool Highlight(int index) => tutorial && index == Next && index < Rows.Length &&
        (index < 4 || index == firstPull) && Rows[index].beat - Clock <= Rows[index].notice;
    internal bool PupilNeedsHelp(int index) => pupilRound && index % 4 == 1 &&
        Rows[index].kind != KeySide.Both;

    // Only offer a second turn of the silk where there is room to release
    // both hands before the next row. A plain tap still ties the usual knot.
    internal bool CanSetKnot(int i) => !lesson && Rows[i].kind == KeySide.Both &&
        (Rows[i].finale || (i + 1 < Rows.Length && Rows[i+1].beat - Rows[i].beat >= .55f &&
        (looseRow >= 0 || sprint || i >= 15)));

    internal bool Begin(bool pupil, bool guided = false, bool ordered = false)
    {
        music.Stop();
        clicks.Stop();
        Ready = false;
        pupilRound = pupil;
        ResetRound();
        liveGuide = guided ? new FirstCraftGuide() : null;
        tutorial = guided || (WorkshopPracticeMode.Enabled && day == 1 && !sprint && !lesson && !TutorialSeen());
        holdHintShown = false;
        firstPull = !tutorial || (!guided && TutorialSeen(HoldTutorialKey))
            ? -1 : System.Array.FindIndex(Rows, row => row.pullSeconds > 0f);
        view.Play(pupil, ordered);
        bool useMusic = music.clip && music.clip.loadState == AudioDataLoadState.Loaded;
        if (useMusic)
        {
            music.timeSamples = Mathf.RoundToInt(excerptStart * music.clip.frequency);
            Clock = Mathf.Min(-.1f, Clock);
            origin = AudioSettings.dspTime - Clock;
            music.PlayScheduled(origin);
        }
        hands.Begin(Clock);
        RefreshTable();
        return useMusic;
    }

    internal bool Tick(Keyboard keyboard, bool timedByMusic, bool pupil)
    {
        float endTime = liveGuide?.Waiting == true ? Clock :
            timedByMusic ? (float)(AudioSettings.dspTime - origin) : Clock + Time.unscaledDeltaTime;
        if (duckRemaining > 0f)
        {
            duckRemaining = Mathf.Max(0f, duckRemaining - Time.unscaledDeltaTime);
            music.volume = Mathf.SmoothStep(MusicLevel, UnderKnock, duckRemaining / MusicRecovery);
        }
        if (pupil)
        {
            hands.Sync(endTime, false);
            while (hands.TryPop(out var edge, out float stamp))
            {
                Clock = stamp;
                DrivePupil();
                if (Next >= Rows.Length || !PupilNeedsHelp(Next)) continue;
                var row = Rows[Next];
                if (edge.pressed != (int)row.kind || Mathf.Abs(Clock - row.beat) > .22f) continue;
                PlayWood(taps[edge.pressed - 1], .9f);
                Resolve(100);
                view.Accent("接住了", Clock);
            }
            Clock = endTime;
            DrivePupil();
        }
        else
        {
            hands.Sync(endTime, liveGuide?.Waiting == true);
            while (hands.TryPop(out var edge, out float stamp))
            {
                if (liveGuide?.Waiting != true) Clock = stamp;
                PlayHands(edge.pressed, edge.down, timedByMusic);
            }
            if (liveGuide?.Waiting != true) Clock = endTime;
            PlayHands(0, CraftKeyStream.Held(keyboard), timedByMusic);
        }
        RefreshTable();
        return Next == Rows.Length && Clock - Rows[^1].resolvedAt >= .48f &&
            (sprint || lesson || !timedByMusic || Clock >= music.clip.length);
    }

    void PlayHands(int pressed, int down, bool timedByMusic)
    {
        if (liveGuide == null || !Highlight(Next))
        {
            Evaluate(pressed, down);
            return;
        }
        var row = Rows[Next];
        int expected = (int)row.kind;
        if (Pulling)
        {
            // The very first long pull is a demonstration. A released shuttle
            // stays where it is until the player picks that same hand up again.
            if ((down & expected) == 0 && row.beat + row.pullSeconds - Clock > .055f)
            {
                liveGuide.Wait(timedByMusic ? music : null);
                return;
            }
            liveGuide.Continue(timedByMusic ? music : null, ref origin);
            Evaluate(0, down);
            return;
        }
        if (Clock >= row.beat)
        {
            Clock = row.beat;
            liveGuide.Wait(timedByMusic ? music : null);
        }
        if (row.beat - Clock <= Window && (down & expected) == expected &&
            (pressed & expected) != 0 && (expected == CraftKeyStream.Both || pressed == expected))
        {
            liveGuide.Continue(timedByMusic ? music : null, ref origin);
            Evaluate(expected, down);
        }
    }

    void DrivePupil()
    {
        // Ailin hesitates on the second stroke of each phrase, but ties the knots herself.
        while (Next < Rows.Length && Clock >= Rows[Next].beat + (PupilNeedsHelp(Next) ? .22f : 0f))
        {
            var side = Rows[Next].kind;
            bool miss = PupilNeedsHelp(Next);
            if (!miss) PlayWood(taps[(int)side - 1], .9f);
            Resolve(miss ? 0 : 100);
        }
    }

    internal void End()
    {
        hands.Stop();
        pause.Clear();
        music.Stop();
        hint.enabled = false;
        view.End();
    }

    internal void ShowResult(WeavingMinigameController.WeavingResult result, bool order) =>
        view.ShowResult(result, order, Repaired);

    internal void UpdateReceipt() => view.UpdateReceipt();

    float Window => sprint ? .175f * Rows[Next].rhythm.Timing :
        Mathf.Lerp(.175f, .123f, Next / (float)Rows.Length) - (Mathf.Clamp(day, 1, 3) - 1) * .006f;

    static bool ChordTimedOut(float first, float current) => current - first > ChordGrace + .00001f;

    void Evaluate(int buttons, int down)
    {
        ApplyKnotPressure(down);
        // A held shuttle owns its row until the ribbon empties. Do not expire its head
        // as a missed tap or require another press on the tail.
        if (Pulling)
        {
            var held = Rows[Next];
            float remaining = held.beat + held.pullSeconds - Clock;
            bool released = (down & (int)held.kind) == 0;
            if (remaining > 0f && !released) return;
            Resolve(released && remaining > .055f ? 0 : pullPoints);
        }

        bool struck = buttons != 0 && Next < Rows.Length;
        // Let the original timestamp of the other key settle a partial knot.
        // A frame with no presses only closes the outer row window.
        while (Next < Rows.Length && (Clock - Rows[Next].beat > Window ||
            (struck && Partial != 0 && ChordTimedOut(firstKeyTime, Clock))))
        {
            if (liveGuide != null && Highlight(Next)) return;
            Resolve(0, playMiss: !struck);
        }
        if (!struck) return;

        // F、J 各有木声，同帧双按用错开两个敲击的双梭音。过早或过晚只轻响，不给分。
        if (Next == Rows.Length || Mathf.Abs(Clock - Rows[Next].beat) > Window)
        {
            PlayWood(taps[buttons - 1], .58f);
            return;
        }
        Row row = Rows[Next];
        float error = Mathf.Abs(Clock - row.beat);
        bool matches = row.kind == KeySide.Both || buttons == (int)row.kind;
        PlayWood(taps[buttons - 1], matches ? .9f : .58f);
        if (row.kind == KeySide.Both)
        {
            if (Partial == 0 && buttons != 3)
            {
                Partial = buttons;
                firstKeyTime = Clock;
                return;
            }
            if ((Partial | buttons) != 3) return;
            if (Partial != 0) error = Mathf.Max(error, Mathf.Abs(firstKeyTime - row.beat));
        }
        else if (!matches)
        {
            Resolve(0, playMiss: false, reason: "左右反了");
            return;
        }
        int value = error <= .063f ? 100 : error <= .108f ? 85 : 65;
        if (row.pullSeconds > 0f)
        {
            pullPoints = value;
            view.ClearFeedback();
            if ((down & (int)row.kind) == 0) Resolve(0, playMiss: false);
            return;
        }
        if (down == CraftKeyStream.Both && CanSetKnot(Next)) PressedKnot = Next;
        Resolve(value);
    }

    void ApplyKnotPressure(int down)
    {
        if (PressedKnot < 0) return;
        if (KnotPressure < 1f)
        {
            if (down != CraftKeyStream.Both) PressedKnot = -1;
            return;
        }
        Rows[PressedKnot].gilded = true;
        PressedKnot = -1;
        if (looseRow >= 0)
        {
            // Restore the material at ordinary quality. Keep the original miss,
            // so a repair never awards the uninterrupted-work title or S+.
            Rows[looseRow].mended = true;
            Rows[looseRow].resolvedAt = Clock;
            // Keep older gaps available. Two misses followed by two careful
            // knots should be repairable even if the misses were adjacent.
            do { looseRow--; } while (looseRow >= 0 &&
                (Rows[looseRow].points >= 0 || Rows[looseRow].mended));
            Repaired++;
            woven++;
            score += 65;
            UpdateScore();
            view.Accent("补回一线", Clock);
        }
        else view.Accent("压实金结", Clock);
        PlayWood(taps[3], .62f);
    }

    // Pulling the next turn true can tension a slightly skewed strand.
    // A change of hand tightens the preceding pull, a return its own side.
    void TensionPrevious(ref Row row)
    {
        if (lesson || row.points != 100) return;
        int gap = (day == 2 || day == 4) && row.sustain ? 1 : day == 3 && row.returning ? 2 : 0;
        if (gap == 0 || Next < gap || Rows[Next - 1].points <= 0) return;
        ref var previous = ref Rows[Next - gap];
        if (previous.points <= 0) return;
        row.laced = true;
        if (previous.points == 65)
        {
            previous.points = 85;
            score += 20;
        }
        PlayWood(taps[3], .32f);
    }

    void Resolve(int value, bool playMiss = true, string reason = null)
    {
        ref var row = ref Rows[Next];
        bool pulled = Pulling;
        if (value == 0 && Partial != 0) reason = "结没合上";
        row.points = value == 0 ? -1 : value;
        TensionPrevious(ref row);
        if (!lesson && row.points < 0) looseRow = Next;
        row.resolvedAt = Clock;
        Partial = pullPoints = 0;
        Next++;
        if (value > 0) woven++;
        score += value;
        combo = value == 0 ? 0 : combo + 1;
        best = Mathf.Max(combo, best);
        view.Feedback(row, pulled, Clock, reason);
        if (pulled && value > 0)
            PlayWood(taps[3], .84f);
        else if (value == 0 && playMiss && (Clock - row.beat < .4f || row.pullSeconds > 0f))
            clicks.PlayOneShot(taps[4], .25f);
        UpdateScore();
    }

    void UpdateScore() => view.UpdateScore(score, combo, woven, Rows.Length);

    // Monotone cubic interpolation puts every row at the working line on
    // its actual music beat without abrupt camera jumps between uneven beats.
    internal float PositionAt(float time)
    {
        int last = Rows.Length - 1;
        if (time < Rows[0].beat) return (time - Rows[0].beat) / .79f;
        if (time >= Rows[last].beat) return last + (time - Rows[last].beat) / .79f;
        int lo = 0, hi = last;
        while (hi - lo > 1)
        {
            int m = (lo + hi) / 2;
            if (time < Rows[m].beat) hi = m; else lo = m;
        }
        float length = Rows[hi].beat - Rows[lo].beat;
        float t = (time - Rows[lo].beat) / length;
        float a = lo == 0 ? length / .79f : 2f * length / (Rows[hi].beat - Rows[lo-1].beat);
        float b = hi == last ? length / .79f : 2f * length / (Rows[hi+1].beat - Rows[lo].beat);
        return lo + t * t * (3f - 2f * t) + t * (1f - t) * ((1f - t) * a - t * b);
    }

    bool TutorialSeen(string key = TutorialKey)
    {
#if UNITY_EDITOR
        if (WorkshopPracticeMode.Enabled) return UnityEditor.SessionState.GetBool(PreviewFlag(key), false);
#endif
        return TutorialProgress.IsCompleted(key);
    }

    void RememberTutorial(string key = TutorialKey)
    {
#if UNITY_EDITOR
        if (WorkshopPracticeMode.Enabled)
        {
            UnityEditor.SessionState.SetBool(PreviewFlag(key), true);
            return;
        }
#endif
        TutorialProgress.MarkCompleted(key);
    }

    void RefreshTable()
    {
        Scroll = Mathf.Min(PositionAt(Clock), Rows.Length - .35f);
        view.Refresh();
        if (pupilRound)
        {
            hint.enabled = Next < Rows.Length && PupilNeedsHelp(Next) && Rows[Next].beat - Clock <= .7f;
            if (hint.enabled)
            {
                bool leftHand = Rows[Next].kind == KeySide.F;
                hint.text = leftHand ? "帮她接梭  F" : "帮她接梭  J";
                hint.color = new Color32(255, 230, 156, 255);
                hint.fontSize = 38;
                hint.rectTransform.anchoredPosition = WeavingTableGraphic.GuidePoint(Next - Scroll,
                    leftHand ? -1 : 1);
            }
            return;
        }
        hint.enabled = Highlight(Next);
        if (!hint.enabled) return;
        if (liveGuide == null && Next == 0 && !TutorialSeen()) RememberTutorial();
        if (liveGuide == null && Next == firstPull && !holdHintShown)
        {
            holdHintShown = true;
            RememberTutorial(HoldTutorialKey);
        }
        var row = Rows[Next];
        bool left = row.kind == KeySide.F;
        bool chord = row.kind == KeySide.Both;
        bool waitForRing = liveGuide != null && row.beat - Clock > Window;
        hint.text = waitForRing ? (chord ? "等双梭入环" : left ? "等左梭入环" : "等右梭入环") :
            chord ? "同时按 F + J" : Pulling ? (left ? "按住 F 不放" : "按住 J 不放") :
            row.pullSeconds > 0 ? (left ? "长按 F" : "长按 J") : left ? "按 F" : "按 J";
        hint.color = new Color32(255, 232, 132, 255);
        hint.fontSize = 60;
        hint.rectTransform.sizeDelta = new Vector2(500, 100);
        hint.rectTransform.anchoredPosition = WeavingTableGraphic.GuidePoint(Next - Scroll,
            chord ? 0 : left ? -1 : 1);
    }

    void OnDisable()
    {
        hands.Stop();
        pause?.Clear();
        if (music) music.Stop();
        if (clicks) clicks.Stop();
#if UNITY_EDITOR
        if (exitPlayOnClose && UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
        {
            exitPlayOnClose = false;
            UnityEditor.EditorApplication.ExitPlaymode();
        }
#endif
    }

    void OnDestroy()
    {
        hands.Stop();
        if (taps != null) foreach (var clip in taps) if (clip) Destroy(clip);
    }
}
