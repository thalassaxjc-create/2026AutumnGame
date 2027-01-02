using UnityEngine;

/// <summary>一副固定剑门。进度只随送篾距离增加，分段记料不打断手势。</summary>
public sealed partial class BambooCraftProgress
{
    public enum GateHit { None, Center, Clean, Graze, Miss }
    public const int StandardGates = 6, WideGates = 5;
    public const int GrazeCost = 3;
    public const float StrokeWidth = .358f;
    public bool WideBlade => GatePassCount == WideGates || GatePassCount == 1;
    public float FeedProgress { get; private set; }
    public bool Feeding { get; private set; }
    public float GuideClearance => WideBlade ? .215f : .155f;
    public bool Slipping => Mathf.Abs(PieceY - .5f) > GuideClearance;
    public int CenterHits { get; private set; }
    public int Grazes { get; private set; }
    public int GateStreak { get; private set; }
    public GateHit LastHit { get; private set; }
    public int LastDamagedRods { get; private set; }
    public float ImpactY { get; private set; }
    public float HitAge { get; private set; }
    public float GateAccuracy => GatesCompleted == 0 ? 1 :
        (PerfectGates + Grazes * .8f + (GatesCompleted - PerfectGates - Grazes) * .35f) / GatesCompleted;

    const string FeedHint = "按住左键，沿刀口向右平推竹条";

    void BeginFeed()
    {
        GatePassCount = UpgradedKnife ? WideGates : StandardGates;
        GatesCompleted = PerfectGates = CenterHits = Grazes = GateStreak = LastDamagedRods = 0;
        PieceX = LegacyTipX;
        PieceY = GateHeight = .5f;
        FeedProgress = PieceTilt = ImpactY = 0;
        HitAge = 1;
        Feeding = GateDamaged = false;
        LastHit = GateHit.None;
        Stage = Step.GatePassing;
        Say(FeedHint);
    }

    internal void PauseFeed()
    {
        if (Stage != Step.GatePassing || !Feeding && PieceY == .5f) return;
        PieceY = .5f;
        Feeding = false;
        Revision++;
    }

    // A new grip starts level. Only rightward travel cuts stock. Even a
    // fast stroke can cross several accounting boundaries in one frame.
    public void FeedStrip(float distance, float offset)
    {
        if (Stage != Step.GatePassing || !float.IsFinite(distance) || !float.IsFinite(offset)) return;
        Feeding = true;
        PieceY = .5f + Mathf.Clamp(offset,-.38f,.38f);
        FeedProgress = Mathf.Clamp01(FeedProgress + Mathf.Max(0,distance));
        if (FeedProgress > .99999f) FeedProgress = 1;
        while (GatesCompleted < GatePassCount && FeedProgress >= (GatesCompleted+1)/(float)GatePassCount)
            CutSection();
        if (GatesCompleted == GatePassCount)
        {
            Feeding = false;
            Stage = Step.GateResult;
            Say(BatchGoodRods == ThreadsPerBatch ? "竹条已压平 · 厚薄均匀" : "竹条已压平 · 局部有损");
        }
        Revision++;
    }

    void CutSection()
    {
        int i = GatesCompleted;
        HitAge = 0;
        ImpactY = PieceY;
        float offset = Mathf.Abs(PieceY-.5f);
        LastHit = offset <= .09f ? GateHit.Center : offset <= GuideClearance ? GateHit.Clean :
            offset <= GuideClearance + .13f ? GateHit.Graze : GateHit.Miss;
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
