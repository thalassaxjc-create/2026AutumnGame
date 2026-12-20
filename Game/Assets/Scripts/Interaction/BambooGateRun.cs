using UnityEngine;

/// <summary>剑门使用工作面归一化坐标。竹尖是判定点，刀口经过竹尖时只结算一次。</summary>
public sealed partial class BambooCraftProgress
{
    public enum GateHit { None, Center, Clean, Graze, Miss }
    public const int StandardGates = 6, WideGates = 5;
    public const float TipX = .29f, TipRadius = .02f;
    public const int GrazeCost = 3;
    // 初始两道柱座完整落在木窗内，过刀时刻仍由 GateTravel 决定。
    const float GateSpacing = .302f;
    const float Lift = .90f, Gravity = 2.95f, SettleSpeed = .68f;
    const float Floor = .045f, Ceiling = 1f - Floor;
    readonly float[] openings = new float[StandardGates];
    float flightTime, velocity;
    public bool InFlight { get; private set; }
    public bool WideBlade => GatePassCount == WideGates || GatePassCount == 1;
    public int CenterHits { get; private set; }
    public int Grazes { get; private set; }
    public int GateStreak { get; private set; }
    public GateHit LastHit { get; private set; }
    public int LastDamagedRods { get; private set; }
    public float ImpactY { get; private set; }
    public float HitAge => LastHit == GateHit.None ? 10f : Mathf.Max(0, flightTime - CrossingTime(GatesCompleted));
    public float FlightTime => flightTime;
    public float VerticalSpeed => velocity;
    internal bool NeedsGuideLift => Stage == Step.GatePassing && GatesCompleted == 0 &&
        InFlight && velocity < 0 && PieceY <= GateHeight - .045f;
    public float GateAccuracy => GatesCompleted == 0 ? 1 :
        (PerfectGates + Grazes * .8f + (GatesCompleted - PerfectGates - Grazes) * .35f) / GatesCompleted;

    // Continuous acceleration. Gate i reaches the tip at travel = i + 1.
    // Use the same curve for rendering and exact hit times, even on slow frames.
    public float GateTravel => flightTime * (.57f + .015f * flightTime);
    static float CrossingTime(int number) => 2f * number / (.57f + Mathf.Sqrt(.57f * .57f + .06f * number));
    public float OpeningX(int i) => TipX + (i + 1 - GateTravel) * GateSpacing;
    public float OpeningHeight(int i) => openings[i];
    public float OpeningRadius(int i) =>
        Mathf.Lerp(.205f, .135f, i / (float)Mathf.Max(1, GatePassCount - 1)) + (WideBlade ? .025f : 0f);

    void BeginFlight()
    {
        GatePassCount = UpgradedKnife ? WideGates : StandardGates;
        GatesCompleted = PerfectGates = CenterHits = Grazes = GateStreak = LastDamagedRods = 0;
        PieceX = TipX;
        PieceY = .5f;
        flightTime = velocity = PieceTilt = ImpactY = 0;
        InFlight = GateDamaged = false;
        LastHit = GateHit.None;
        // Adjacent openings are separated but reachable, even for repeating random samples.
        openings[StandardGates - 1] = 0;
        openings[0] = Mathf.Lerp(.46f, .54f, random());
        for (int i = 1; i < GatePassCount; i++)
        {
            float prev = openings[i - 1];
            float delta = Mathf.Lerp(.125f, .185f + i * .012f, random());
            bool up = random() > .5f;
            if (prev + delta > .73f) up = false;
            else if (prev - delta < .27f) up = true;
            openings[i] = Mathf.Clamp(prev + (up ? delta : -delta), .27f, .73f);
        }
        GateHeight = openings[0];
        Stage = Step.GatePassing;
        Say("轻点空格托起篾尖，让篾片从两刃之间穿过");
    }

    internal void PauseFlight()
    {
        if (Stage != Step.GatePassing || !InFlight) return;
        InFlight = false;
        Revision++;
    }

    void LiftTip()
    {
        InFlight = true;
        velocity = Lift;
    }

    void AdvanceTip(float dt)
    {
        // 手仍托着篾片。保留点按的抬升幅度，回落时限制下沉速度。
        float next = Mathf.Max(-SettleSpeed, velocity - Gravity * dt);
        PieceY += (velocity + next) * .5f * dt;
        velocity = next;
        if (PieceY <= Floor || PieceY >= Ceiling)
        {
            PieceY = Mathf.Clamp(PieceY, Floor, Ceiling);
            velocity = 0;
        }
        PieceTilt = Mathf.MoveTowards(PieceTilt, Mathf.Clamp(velocity * 10f, -7f, 8f), 95f * dt);
    }

    void TickGate(float dt)
    {
        if (!InFlight) return;
        float crossing = CrossingTime(GatesCompleted + 1);
        float end = flightTime + dt;
        if (end < crossing)
        {
            AdvanceTip(dt);
            flightTime = end;
            return;
        }
        AdvanceTip(Mathf.Max(0, crossing - flightTime));
        flightTime = end;
        ResolveOpening();
        if (GatesCompleted < GatePassCount)
        {
            GateHeight = openings[GatesCompleted];
            AdvanceTip(end - crossing);
            return;
        }
        InFlight = false;
        Stage = Step.GateResult;
        Say($"过剑门完成，合格 {RodCount} 根，残次 {DefectiveRodCount} 根");
    }

    void ResolveOpening()
    {
        int i = GatesCompleted;
        ImpactY = PieceY;
        float offset = Mathf.Abs(PieceY - openings[i]);
        float clearance = OpeningRadius(i) - TipRadius;
        LastHit = offset <= .052f ? GateHit.Center : offset <= clearance ? GateHit.Clean :
            offset <= clearance + .065f ? GateHit.Graze : GateHit.Miss;
        GateDamaged = LastHit == GateHit.Graze || LastHit == GateHit.Miss;
        if (LastHit == GateHit.Center) CenterHits++;
        if (LastHit == GateHit.Graze) Grazes++;
        if (GateDamaged)
        {
            GateStreak = 0;
            FinishingFeedbackSerial++;
        }
        else
        {
            PerfectGates++;
            GateStreak++;
        }

        // Partition all 100 rods by endpoints, not rounded yields. A wide blade's
        // third slice spans both 50-rod draws. Inherited rejects cannot be damaged twice.
        int start = i * ThreadsPerBatch / GatePassCount;
        int end = (i + 1) * ThreadsPerBatch / GatePassCount;
        int goodLimit = ThreadsPerBatch - InheritedDefectivePieces * RodsPerPiece;
        int good = Mathf.Clamp(goodLimit - start, 0, end - start);
        LastDamagedRods = LastHit == GateHit.Miss ? good : LastHit == GateHit.Graze ? Mathf.Min(GrazeCost, good) : 0;
        good -= LastDamagedRods;
        for (int g = 0; g < FinishingGroups; g++)
        {
            int first = Mathf.Max(start, g * RodsPerGroup);
            int last = Mathf.Min(start + good, (g + 1) * RodsPerGroup);
            goodRodOutputs[g] += Mathf.Max(0, last - first);
        }
        RodCount += good;
        DefectiveRodCount += end - start - good;
        GatesCompleted++;
    }
}
