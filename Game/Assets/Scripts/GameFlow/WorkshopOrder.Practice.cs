#if UNITY_EDITOR
using System;
using UnityEngine;
using static SegmentPractice;

// State fixtures live in the editor build only. Use production transitions for every
// prerequisite that has one, including the paper trial, lesson and settlement.
public sealed partial class BambooCraftProgress
{
    internal static BambooCraftProgress PracticeThreads(int good, int defective = 0) =>
        new() { ThreadCount = good, DefectiveThreadCount = defective };
}

public sealed partial class WorkshopOrder
{
    internal void PreparePracticeDay(Entry entry)
    {
        if (entry.Phase == Start.Opening) return;
        CompleteOpening();
        if (entry.Phase == Start.Village) return;
        CloseIntroduction(Phase.Village);
        while (Days < entry.Day)
        {
            AcceptCourtyardOrder();
            PracticeReadOrder();
            if (ZhouOrder)
            {
                PrepareZhou(ZhouPoint.Accept);
                Check(AcceptPaperBatch(true), "昨日纸坊交单");
            }
            else
            {
                for (int i = 0; i < RequiredSheets; i++)
                {
                    PracticeCurtain(RequestedSheet(i));
                    Check(Submit(), "昨日交单");
                }
            }
            Check(CloseDay() && TryStartNextDay(), "切换日期");
        }
        if (entry.Phase == Start.Morning) return;
        TakeMorningNotice();
        if (entry.Phase == Start.Home) return;
        AcceptCourtyardOrder();
        if (entry.Phase == Start.Order) return;
        PracticeReadOrder();
    }

    void PracticeReadOrder()
    {
        if (IsTeachingDay) return;
        OpenComputer();
        ReadOrder();
        CloseComputer();
    }

    void PracticeCurtain(SheetStyle style = default, CurtainState state = CurtainState.Dried,
        QualityGrade grade = QualityGrade.A)
    {
        var item = new Curtain(grade, false, false) {
            State = state, Lacquer = grade, Pattern = style.Pattern, Edge = style.Edge,
            PatternGrade = style.Pattern == CurtainPatternKind.None ? null : grade
        };
        curtainStock.Add(item);
        if (ZhouOrder) festival.TrialId = item.Id;
        CurtainRevision++;
        UpdateOrderPhase();
    }

    void PracticeRack(bool collect)
    {
        PracticeCurtain(state: collect ? CurtainState.OnRack : CurtainState.Lacquered);
    }

    enum ZhouPoint { Trial, Diagnose, Thread, Warp, Accept }
    void PrepareZhou(ZhouPoint point, bool follows = true, QualityGrade grade = QualityGrade.A)
    {
        PracticeCurtain(grade: grade);
        festival.Follows = follows;
        Check(PendingTrial, "老周试捞");
        if (point == ZhouPoint.Trial) return;
        Check(TurnTrial(), "转帘");
        if (point == ZhouPoint.Diagnose) return;
        Check(DiagnoseTrial(follows), "薄角判断");
        if (point == ZhouPoint.Thread) return;
        Check(TryFinishThreadRepair(), "补断线");
        if (point == ZhouPoint.Warp) return;
        Check(TryFinishWarpRepair() && CurrentPhase == Phase.ReadyToSubmit, "压翘边");
    }

    void PracticeLesson(LessonBeat until, int paperStep = 0, bool extra = false, string fault = null)
    {
        Check(StartPaperLesson(1, extra), "艾琳选样");
        if (until == LessonBeat.Scrape) return;
        Check(CompleteLessonPass(LessonBeat.Scrape), "教刮青");
        if (until == LessonBeat.Weave) return;
        Check(CompleteLessonPass(LessonBeat.Weave), "教编帘");
        if (until == LessonBeat.Pattern) return;
        if (extra)
        {
            RecordAilinWeave(QualityGrade.B, null);
            PatternFault = fault ?? "就这样";
        }
        for (int step = 0; step < paperStep; step++)
            Check(CompletePaperStep(step), "捞纸");
    }

    void PracticePaper(PaperDestination destination = PaperDestination.Visitor)
    {
        PracticeLesson(LessonBeat.Advice, 3);
        Check(TryFinishLesson(destination), "纸张去向");
    }

    void PracticeReport(int rank = 1, PaperDestination destination = PaperDestination.Visitor)
    {
        if (IsTeachingDay)
        {
            PracticePaper(destination);
            var (pi, dog) = RivalIncome();
            int top = Math.Max(XiaoPiFunds + pi, XiaoBaiFunds + dog);
            ChangeFunds(top - Funds + (rank == 1 ? 20 : rank == 0 ? 0 : -20));
        }
        else if (ZhouOrder)
        {
            PrepareZhou(ZhouPoint.Accept);
            Check(AcceptPaperBatch(false), "老周验收");
        }
        else
        {
            for (int i = 0; i < RequiredSheets; i++)
            {
                PracticeCurtain(RequestedSheet(i));
                Check(Submit(), "当日交单");
            }
        }
        Check(CloseDay(), "收工");
    }

    void PracticeNight(bool official = false)
    {
        if (official) Check(TryBuyOfficialTip(), "打听府上消息");
        AdvanceTime((official ? OfficialOpeningHour : NightMarketOpeningHour) * 60 - minuteOfDay);
    }

    void PracticeReview()
    {
        for (int j = 0; j < 3; j++) DraftReview(j, 1);
        Check(PayStreetJob(StreetJob.Review, "已代写好评"), "代写");
    }

    void PracticeInspection(int count)
    {
        PracticeNight(true);
        var round = OpenOfficialInspection();
        Check(round != null, "打开验纸");
        for (int i = 0; i < count; i++)
            Check(TryClassifyOfficialPaper(round.Current.Defect), "前一张验纸");
    }

    void PracticeCollector(QualityGrade grade)
    {
        TeaNoticeAccepted = TeaNoticeCompleted = true;
        collectorVisitDay = Days;
        PracticeCurtain(new SheetStyle(CurtainPatternKind.Ribbed), grade: grade);
    }
}
#endif
