using System;
using UnityEngine;

public sealed partial class WorkshopOrder
{
    public enum Homecoming { Unsaid, Rest, Help }
    internal Homecoming Arrival => festival.Reply;

    internal void AnswerAtBridge(int answer)
    {
        // A skipped dialogue and a pre-existing save carry no invented answer.
        if (Days == 1 && CurrentPhase == Phase.Village && answer is 0 or 1)
            festival.Reply = answer == 0 ? Homecoming.Rest : Homecoming.Help;
    }

    // Only scalar values here: save previews and autosaves must not share live state.
    [Serializable]
    public sealed class FestivalState
    {
        public Homecoming Reply;
        public int WovenToday, CoatedToday, QuestBits, Samples, SampleIndex;
        public int ReviewFirst, ReviewSecond, ReviewLast, RegistrationRound;
        public int Bulletins, Titles, PaperStep;
        public bool ZhouOrder, AilinOrder, Follows, ExtraPattern;
        public bool SmithTipPending, SmithTipSeen;
        public string TrialId;
        internal FestivalState Copy() => (FestivalState)MemberwiseClone();
    }

    FestivalState festival = new();
    public bool ShortWeave => Days <= 3 && festival.WovenToday > 0;
    public bool HasCompletedFirstWeave => Days > 1 || festival.WovenToday > 0;
    public bool ShortCoat => Days <= 3 && festival.CoatedToday > 0;
    public bool ZhouOrder => Days == 4 && festival.ZhouOrder;
    public bool PaperLesson => IsTeachingDay && festival.AilinOrder;
    public bool ReturnToZhou => ZhouOrder && (PendingTrial || NeedsThreadRepair || NeedsWarpRepair ||
        CurrentPhase == Phase.ReadyToSubmit);
    public int PaperStep => festival.PaperStep;
    public int SelectedSample => festival.SampleIndex;
    public bool ExtraPattern => festival.ExtraPattern;
    public int TrialProgress => WarpRepaired ? 3 : ThreadRepaired ? 2 : TrialResolved ? 1 : 0;
    Curtain TrialCurtain => string.IsNullOrEmpty(festival.TrialId) ? null :
        curtainStock.Find(item => item.Id == festival.TrialId);
    bool BatchReady => TrialResolved && ThreadRepaired && WarpRepaired && TrialCurtain?.IsPlain == true &&
        threadRepairCurtain != null && warpRepairCurtain != null && curtainStock.Contains(threadRepairCurtain) &&
        curtainStock.Contains(warpRepairCurtain);
    public bool MeetsSample => BatchReady && TrialCurtain.Grade <= QualityGrade.B &&
        threadRepairCurtain.Grade <= QualityGrade.B && warpRepairCurtain.Grade <= QualityGrade.B;

    // The commission is chosen once at the courtyard conversation. Already accepted
    // legacy orders retain their two-curtain requirements after loading.
    public void AcceptCourtyardOrder(int choice = 0)
    {
        if (CurrentPhase != Phase.Home || DayEnded) return;
        if (Days == 4)
        {
            festival.ZhouOrder = true;
            festival.Follows = UnityEngine.Random.value < .5f;
        }
        if (IsTeachingDay) festival.AilinOrder = true;
        CloseIntroduction(Phase.Home, choice);
    }

    public bool TurnTrial()
    {
        if (!PendingTrial || TrialTurned) return false;
        TrialTurned = true;
        Revision++;
        return true;
    }

    public bool DiagnoseTrial(bool looseEdge)
    {
        if (!PendingTrial || !TrialTurned) return false;
        if (looseEdge != ThinCornerFollowsCurtain)
        {
            learning.Misdiagnosed = true;
            Revision++;
            return false;
        }
        TrialResolved = true;
        if (!learning.Misdiagnosed) GrantTitle(Honor.Diagnosis);
        Learn(Craft.Repair, 34);
        Revision++;
        Journal.AddEvent("转帘试捞", looseEdge ? "薄角跟着帘转。拉平松边，纸厚就匀了。" :
            "薄角留在原位。把夹架调平，帘面不用拆。", false);
        return true;
    }

    internal const int PaperBatchPrice = 350;
    // Already-paid saves keep their exact historic receipts.
    internal int PaperBatchTotal => ZhouOrder && deliveries.Count == 3
        ? deliveries[0].Reward + deliveries[1].Reward + deliveries[2].Reward + BatchBonus
        : PaperBatchPrice + (MeetsSample ? SampleBatchBonus : 0);

    // Keep the existing signature for callers from older editor tools.
    public bool AcceptPaperBatch(bool together = true)
    {
        if (!ZhouOrder || CurrentPhase != Phase.ReadyToSubmit || DayEnded || !BatchReady ||
            deliveries.Count != 0 || running.HasValue) return false;
        SampleBatch = true;
        BatchBonus = MeetsSample ? SampleBatchBonus : 0;
        Deliver(TrialCurtain, PaperBatchPrice - 200);
        Deliver(threadRepairCurtain, 100);
        Deliver(warpRepairCurtain, 100);
        threadRepairCurtain = warpRepairCurtain = null;
        festival.TrialId = null;
        CurrentPhase = Phase.OrderComplete;
        CurtainRevision++;
        int total = PaperBatchTotal;
        ChangeFunds(total);
        Journal.AddEvent("一新两旧 · 老周签收", "三张一起按样验" +
            $"，共 {total} 元。\n老周：再捎包烟？\n舅舅：发票上可没长烟叶。", true);
        return true;

        void Deliver(Curtain item, int price)
        {
            curtainStock.Remove(item);
            ForgetCurtainNotice(item.Id);
            deliveries.Add(new SheetDelivery(item.Style, item.Weaving, item.Lacquer, item.PatternGrade,
                item.Grade, 1m, 1m, item.UsedSpotted, price, item.Id));
        }
    }

    static readonly SheetStyle[] SampleStyles = {
        default, new(CurtainPatternKind.Turtle), new(CurtainPatternKind.SingleThread),
        new(CurtainPatternKind.None, CurtainEdgeStyle.VermilionJade),
        new(CurtainPatternKind.None, CurtainEdgeStyle.DarkBrown)
    };
    public static SheetStyle SampleAt(int index) => SampleStyles[index];
    public bool HasSample(int i) => i >= 0 && i < SampleStyles.Length &&
        (festival.Samples == 0 ? i == 0 : (festival.Samples & (1 << i)) != 0);
    void KeepSample(SheetStyle style)
    {
        for (int i = 0; i < SampleStyles.Length; i++)
            if (style.Matches(SampleStyles[i])) festival.Samples |= 1 << i;
    }
    public bool StartPaperLesson(int sample, bool pattern)
    {
        if (!PaperLesson || !HasSample(sample) || !PrepareAilinLesson()) return false;
        festival.SampleIndex = sample;
        festival.ExtraPattern = pattern;
        return true;
    }
    public bool CompletePaperStep(int from)
    {
        if (!PaperLesson || !CanTeachLesson || !LessonAdviceGiven || !AilinCurtainWoven ||
            from != PaperStep || from < 0 || from >= 3) return false;
        festival.PaperStep++;
        Learn(Craft.Paper, 34);
        Revision++;
        return true;
    }

    public enum StreetJob { Review, Scuffle, Scholarship }
    public bool JobDone(StreetJob job) => (festival.QuestBits & (1 << (int)job)) != 0;
    // The high bits distinguish a closed attempt from a paid commission.
    internal bool JobEnded(StreetJob job) => JobDone(job) || (festival.QuestBits & (1 << (8 + (int)job))) != 0;
    internal void EndWithoutPay(StreetJob job)
    {
        if (JobEnded(job)) return;
        GamePersistence.SaveSafety.StateChanging();
        festival.QuestBits |= 1 << (8 + (int)job);
        Revision++;
    }

    public bool JobOpen(StreetJob job) => CanDoSideQuests && !running.HasValue && !JobEnded(job) &&
        Days >= 2 + (int)job && (uint)job < 3;
    public int ReviewChoice(int i) => i == 0 ? festival.ReviewFirst :
        i == 1 ? festival.ReviewSecond : festival.ReviewLast;
    public int RegistrationRound => festival.RegistrationRound;
    public void DraftReview(int section, int answer)
    {
        if (!JobOpen(StreetJob.Review) || answer < 0 || answer > 3) return;
        if (section == 0) festival.ReviewFirst = answer;
        if (section == 1) festival.ReviewSecond = answer;
        if (section == 2) festival.ReviewLast = answer;
        Revision++;
    }
    public bool AnswerRegistrar(bool correct)
    {
        if (!JobOpen(StreetJob.Scholarship) || RegistrationRound >= 3) return false;
        if (correct) festival.RegistrationRound++;
        else
        {
            GrantTitle(Honor.Outdone);
            EndWithoutPay(StreetJob.Scholarship);
        }
        Revision++;
        return correct;
    }
    public bool PayStreetJob(StreetJob job, string note)
    {
        if (!JobOpen(job) || (job == StreetJob.Scholarship && RegistrationRound != 3) ||
            (job == StreetJob.Review && (ReviewChoice(0) == 0 || ReviewChoice(1) == 0))) return false;
        int pay = job == StreetJob.Review ? 15 : job == StreetJob.Scuffle ? 25 : 20;
        festival.QuestBits |= 1 << (int)job;
        ChangeFunds(pay);
        GrantTitle(job == StreetJob.Review ? Honor.Ghostwriter : job == StreetJob.Scuffle ? Honor.Fighter : Honor.Human);
        Journal.AddEvent(job switch { StreetJob.Review => "七坨的五星好评", StreetJob.Scuffle => "北街风波",
            _ => "请证明你不是狗" }, note + $"\n入账 {pay} 元。", announce: false, passive: true);
        return true;
    }
    public string StreetHint => JobOpen(StreetJob.Scholarship) ? "村口登记员正在发返乡补贴" :
        JobOpen(StreetJob.Scuffle) ? "北街铁匠铺旁有人闹事" :
        JobOpen(StreetJob.Review) ? "茶摊旁有顾客找人代笔" :
        !TeaNoticeCompleted ? "可去茶摊帮王老板写告示" : "可逛集市或备下一批竹丝";
    public string EarnedTitles
    {
        get
        {
            var result = new System.Text.StringBuilder();
            for (int i = 0; i < Honors.Length; i++)
                if (HasHonor(i))
                {
                    if (result.Length != 0) result.Append(" · ");
                    result.Append(Honors[i].name);
                }
            return result.ToString();
        }
    }
}
