using System;
using System.Collections.Generic;
using System.Text;

public sealed partial class WorkshopOrder
{
    // The first nine bits are the original save format. Append new honours at the end.
    internal enum Honor
    {
        NoMiss, LacquerMaster, Entrepreneur, BambooSuspect, Fighter, Ghostwriter, Human, Outdone, Teacher,
        Apprentice, Artisan, Master, PerfectSilk, Centered, Diagnosis, Repair, Equipped, Penniless
    }

    internal static readonly (string name, string condition, string secret)[] Honors =
    {
        ("一梭不漏", "编好一张帘，一梭也不漏。", null),
        ("漆艺大师", "刷出一张上等漆面，评为 S 或更高。", null),
        ("返乡创业青年", "手里攒够五百元。", null),
        ("竹林可疑人员", "悄悄去取李婶的斑竹。", "李婶听见竹林里有动静。"),
        ("北街第一高手", "在北街那场风波中胜出。", null),
        ("高学历代笔员", "替徐姐写完七坨的五星好评。", null),
        ("人类认证", "通过登记，领到返乡补贴。", null),
        ("竞争不过狗", "在返乡登记时，答得比七坨还像狗。", "登记员看了看你，又看了看七坨。"),
        ("非遗小师傅", "教艾琳捞出第一张纸。", null),
        ("工坊学徒", "从晾架上收起第一张自己做的帘。", null),
        ("工坊熟手", "篾竹、编帘和刷大漆都已熟练。", null),
        ("巧手篾匠", "篾竹、编帘和刷大漆都已拿手。", null),
        ("胸有成竹", "同一批抽出的竹丝全部合格。", null),
        ("游刃有余", "过剑门时，一整批篾片都走得平直。", null),
        ("火眼金睛", "试捞时一次就找准薄角的缘由。", null),
        ("妙手回春", "给老周的两张旧帘补断线、压翘边。", null),
        ("工具比人贵", "买齐铁匠铺的三件工具。", null),
        ("月光族", "把身上的钱花到一分不剩。", "口袋里连一枚铜钱的响动也没有。")
    };

    internal enum Craft { Bamboo, Weave, Coat, Pattern, Trim, Repair, Paper }
    internal static readonly string[] CraftNames = { "篾竹", "编帘", "刷大漆", "织纹", "包边", "修帘", "抄纸" };
    internal static readonly string[] SkillNames = { "未习", "上手", "熟练", "拿手" };
    [Flags] internal enum BookMark { Skills = 1, Works = 2, Honors = 4 }

    [Serializable]
    public sealed class Work
    {
        public CurtainPatternKind Pattern;
        public CurtainEdgeStyle Edge;
        public int Day;
        public QualityGrade? Grade;
        internal SheetStyle Style => new(Pattern, Edge);
        internal Work Copy() => (Work)MemberwiseClone();
    }

    [Serializable]
    public sealed class LearningRecord
    {
        public int[] Skill = new int[CraftNames.Length];
        public int Signed = -1, Collected, Unread, Today;
        public bool Misdiagnosed;
        public List<Work> Works = new();
        // Optional on earlier saves. Stable IDs survive sorting, pagination and changing a signature.
        public NoticeRecord Notices;

        internal LearningRecord Copy()
        {
            var copy = (LearningRecord)MemberwiseClone();
            copy.Skill = (int[])Skill.Clone();
            copy.Works = Works.ConvertAll(item => item.Copy());
            copy.Notices = Notices?.Copy();
            return copy;
        }
    }

    LearningRecord learning = new() { Notices = new NoticeRecord() };
    internal IReadOnlyList<Work> Works => learning.Works;
    internal int SkillValue(Craft skill) => learning.Skill[(int)skill];
    internal static int SkillLevel(int value) => value >= 100 ? 3 : value >= 40 ? 2 : value > 0 ? 1 : 0;
    internal int SignedIndex => learning.Signed;
    internal string Signature => SignedIndex < 0 ? "" : Honors[SignedIndex].name;
    internal bool HasBookNews => learning.Unread != 0 || Journal.Unread.Count!=0;
    internal bool NewIn(BookMark mark) => (learning.Unread & (int)mark) != 0;
    internal int NewSkills => learning.Notices.Skills;

    internal void ReadPage(BookMark mark)
    {
        mark &= ~BookMark.Honors; // A tab visit cannot acknowledge individual seals.
        if (!NewIn(mark)) return;
        GamePersistence.SaveSafety.StateChanging();
        learning.Unread &= ~(int)mark;
        if ((mark & BookMark.Skills) != 0) learning.Notices.Skills = 0;
        Revision++;
    }

    internal bool NewHonor(int id) => learning.Notices.Honors.Contains(id);

    internal int LatestUnreadHonor(int except = -1, int start = 0, int length = int.MaxValue)
    {
        var pending = learning.Notices.Honors;
        for (int i = pending.Count - 1; i >= 0; --i)
        {
            int id = pending[i];
            if (id != except && id >= start && id - start < length) return id;
        }
        return -1;
    }

    internal void ReadHonor(int id)
    {
        if (!NewHonor(id)) return;
        GamePersistence.SaveSafety.StateChanging();
        learning.Notices.Honors.Remove(id);
        if (learning.Notices.Honors.Count == 0) learning.Unread &= ~(int)BookMark.Honors;
        Revision++;
    }

    internal bool HasHonor(int i) => (uint)i < Honors.Length && (festival.Titles & (1 << i)) != 0;
    internal bool SignWith(int i)
    {
        if (!HasHonor(i)) return false;
        GamePersistence.SaveSafety.StateChanging();
        learning.Signed = SignedIndex == i ? -1 : i;
        Revision++;
        return true;
    }

    void GrantTitle(Honor honor)
    {
        int index = (int)honor;
        if (HasHonor(index) || WorkshopPracticeMode.IsSandbox) return;
        festival.Titles |= 1 << index;
        learning.Notices.Honors.Add(index);
        learning.Unread |= (int)BookMark.Honors;
        Revision++;
    }

    void Learn(Craft skill, int points)
    {
        if (WorkshopPracticeMode.IsSandbox) return;
        int old = SkillValue(skill);
        int next = Math.Min(100, old + points);
        if (old == next) return;
        learning.Skill[(int)skill] = next;
        Revision++;
        if (SkillLevel(old) == SkillLevel(next)) return;
        learning.Today |= 1 << (int)skill;
        learning.Notices.Skills |= 1 << (int)skill;
        learning.Unread |= (int)BookMark.Skills;
        if (skill is Craft.Bamboo or Craft.Weave or Craft.Coat)
        {
            int least = Math.Min(SkillValue(Craft.Bamboo), Math.Min(SkillValue(Craft.Weave), SkillValue(Craft.Coat)));
            if (least >= 40) GrantTitle(Honor.Artisan);
            if (least >= 100) GrantTitle(Honor.Master);
        }
    }

    // A finished piece always teaches something. No dependence on the day, tempo or length.
    static int PracticeGain(QualityGrade grade) => grade switch
    {
        QualityGrade.SPlus or QualityGrade.S => 25, QualityGrade.A => 23,
        QualityGrade.B => 20, QualityGrade.C => 18, _ => 16
    };

    void LearnBamboo(BambooCraftProgress craft)
    {
        if (craft.Stage == BambooCraftProgress.Step.GateResult && craft.CenterHits == craft.GatePassCount)
            GrantTitle(Honor.Centered);
        if (!craft.HasNewBatch) return;
        Learn(Craft.Bamboo, 16 + UnityEngine.Mathf.RoundToInt(9 * UnityEngine.Mathf.Clamp01(craft.FinishingAccuracy)));
        if (craft.PerfectBatch) GrantTitle(Honor.PerfectSilk);
    }

    // A work in progress is a view of the actual curtain, never a second copy in
    // the saved album. This also makes partly finished curtains in old saves visible.
    string lastBenchPiece;

    void NoticeBenchPiece(Curtain piece)
    {
        if (WorkshopPracticeMode.IsSandbox) return;
        lastBenchPiece = piece.Id;
        learning.Unread |= (int)BookMark.Works;
    }

    internal int WorksOnBench
    {
        get
        {
            int count = 0;
            foreach (var piece in curtainStock)
                if (piece.State != CurtainState.Dried) count++;
            return count;
        }
    }

    internal int LatestBenchPiece()
    {
        if (lastBenchPiece == null) return -1;
        int index = 0;
        foreach (var piece in curtainStock)
        {
            if (piece.State == CurtainState.Dried) continue;
            if (piece.Id == lastBenchPiece) return index;
            index++;
        }
        return -1;
    }

    internal (Surface finish, QualityGrade grade, string title, string note) BenchWork(int index)
    {
        foreach (var piece in curtainStock)
        {
            if (piece.State == CurtainState.Dried || index-- != 0) continue;
            return piece.State switch
            {
                CurtainState.Woven => (Surface.Woven, piece.Weaving, "宣纸帘 · 新编", "丝线已经收齐，下一步刷大漆。"),
                CurtainState.Lacquered => (Surface.Wet, piece.Grade, "宣纸帘 · 新漆", "漆面还湿，挂上阴干架。"),
                CurtainState.Drying => (Surface.Wet, piece.Grade, "宣纸帘 · 阴干中", "等漆面干透，再从架上取下。"),
                _ => (Surface.Dry, piece.Grade, "宣纸帘 · 已阴干", "可以从阴干架上收帘了。")
            };
        }
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    // One finished example per style, keeping the best actual piece.
    Work Example(SheetStyle style)
    {
        foreach (var item in Works)
            if (item.Style.Matches(style)) return item;
        return null;
    }

    void KeepWork(Curtain curtain, Craft? finishing = null)
    {
        if (WorkshopPracticeMode.IsSandbox) return;
        lastBenchPiece = null;
        var work = Example(curtain.Style);
        if (finishing.HasValue) Learn(finishing.Value, work == null ? 34 : 20);
        else
        {
            learning.Collected++;
            GrantTitle(Honor.Apprentice);
        }
        if (work == null)
        {
            work = new Work { Pattern = curtain.Pattern, Edge = curtain.Edge };
            learning.Works.Add(work);
        }
        else if (work.Grade.HasValue && work.Grade.Value <= curtain.Grade) return;
        else
        {
            // The album opens on its last sheet. An improved sample belongs there too.
            learning.Works.Remove(work);
            learning.Works.Add(work);
        }
        work.Day = Days;
        work.Grade = curtain.Grade;
        learning.Unread |= (int)BookMark.Works;
    }

    internal string SampleStory(int index)
    {
        if (festival.Samples == 0) return "这是舅舅留下的素帘。";
        var item = Example(SampleAt(index));
        if (item == null || item.Day == 0) return "这是工坊先前留下的样帘。";
        return "这张" + (index == 0 ? "素帘" : item.Style.Name) + "是我第" + "一二三四五"[item.Day-1] +
            "天做的。" + (item.Grade <= QualityGrade.S ? "我最得意的就是这张了。" : "");
    }

    internal string LearningToday()
    {
        if (learning.Today == 0) return "";
        var line = new StringBuilder();
        for (int i = 0; i < CraftNames.Length; i++)
        {
            if ((learning.Today & (1 << i)) == 0) continue;
            if (line.Length > 0) line.Append("　");
            line.Append(CraftNames[i]).Append(" · ").Append(SkillNames[SkillLevel(learning.Skill[i])]);
        }
        return line.ToString();
    }

    internal string LearningSummary()
    {
        var summary = new StringBuilder("五日学艺录");
        if (SignedIndex >= 0) summary.Append("　·　").Append(Signature);
        summary.AppendLine();
        for (int i = 0; i < 3; i++)
        {
            if (i > 0) summary.Append("　");
            summary.Append(CraftNames[i]).Append(" · ").Append(SkillNames[SkillLevel(learning.Skill[i])]);
        }
        if (learning.Collected > 0) summary.Append("\n收起新帘 ").Append(learning.Collected).Append(" 张");
        if (ThreadRepaired || WarpRepaired)
            summary.Append("　修好旧帘 ").Append((ThreadRepaired ? 1 : 0) + (WarpRepaired ? 1 : 0)).Append(" 张");
        if (TaughtLesson.HasValue && PaperLesson) summary.Append("\n教艾琳捞出了第一张纸。");
        return summary.ToString();
    }

    void RestoreLearning(LearningRecord data)
    {
        if (data == null)
        {
            // Prior saves only kept the five approved styles, with no date or quality.
            for (int i = 0; i < SampleStyles.Length; i++)
                if ((festival.Samples & (1 << i)) != 0)
                {
                    var style = SampleAt(i);
                    learning.Works.Add(new Work { Pattern = style.Pattern, Edge = style.Edge });
                }
            int made = 0;
            foreach (var day in settlements)
                if (day.Day <= 3) made += day.DeliveredCount;
            if (Days <= 3 && !DayEnded) made += DeliveredCount;
            learning.Collected = Math.Max(made, Works.Count);
            if (learning.Collected > 0) festival.Titles |= 1 << (int)Honor.Apprentice;
            if (ThreadRepaired && WarpRepaired) festival.Titles |= 1 << (int)Honor.Repair;
            if (HasUpgradedKnife && HasAutomaticShuttle && HasDrawingComb) festival.Titles |= 1 << (int)Honor.Equipped;
            learning.Skill[(int)Craft.Weave] = Math.Min(100, 16 * Math.Max(learning.Collected, festival.WovenToday));
            learning.Skill[(int)Craft.Coat] = Math.Min(100, 16 * Math.Max(learning.Collected, festival.CoatedToday));
            foreach (var work in Works)
            {
                if (work.Pattern != CurtainPatternKind.None) learning.Skill[(int)Craft.Pattern] += 34;
                if (work.Edge != CurtainEdgeStyle.None) learning.Skill[(int)Craft.Trim] += 34;
            }
            learning.Skill[(int)Craft.Repair] = WarpRepaired ? 100 : ThreadRepaired ? 67 : TrialResolved ? 34 : 0;
            learning.Skill[(int)Craft.Paper] = Math.Min(100, festival.PaperStep * 34);
            // A previous failed guess was never recorded by the old format.
            learning.Misdiagnosed = TrialTurned && !TrialResolved;
            return;
        }

        SnapshotGuard.Length(data.Skill, CraftNames.Length, "craft skills");
        foreach (int value in data.Skill) SnapshotGuard.Range(value, 0, 100, "craft progress");
        SnapshotGuard.Range(data.Collected, 0, int.MaxValue, "collected sheets");
        SnapshotGuard.Range(data.Unread, 0, 7, "handbook tabs");
        SnapshotGuard.Range(data.Today, 0, (1 << CraftNames.Length) - 1, "today's crafts");
        SnapshotGuard.Require(data.Signed == -1 || HasHonor(data.Signed), "signature");
        SnapshotGuard.Require(data.Works != null && data.Works.Count <= 10, "work album");
        var seen = new HashSet<SheetStyle>();
        foreach (var item in data.Works)
        {
            SnapshotGuard.Require(item != null && seen.Add(item.Style), "duplicate example");
            SnapshotGuard.EnumValue(item.Pattern);
            SnapshotGuard.EnumValue(item.Edge);
            if (item.Grade.HasValue) SnapshotGuard.EnumValue(item.Grade.Value);
            SnapshotGuard.Require(item.Pattern == CurtainPatternKind.None || item.Edge == CurtainEdgeStyle.None, "work type");
            SnapshotGuard.Range(item.Day, 0, Days, "work day");
        }
        data.Notices?.Validate(this);
        learning = data.Copy();
        learning.Notices ??= new NoticeRecord();
        if (data.Notices == null && NewIn(BookMark.Skills)) learning.Notices.Skills = learning.Today;
        if (NewSkills != 0) learning.Unread |= (int)BookMark.Skills;
        // Old files only tell us that at least one seal is new. Keep every earned
        // seal discoverable in catalogue order instead of dropping the notification.
        if (NewIn(BookMark.Honors) && learning.Notices.Honors.Count == 0)
            for (int i = 0; i < Honors.Length; ++i)
                if (HasHonor(i)) learning.Notices.Honors.Add(i);
        if (learning.Notices.Honors.Count == 0) learning.Unread &= ~(int)BookMark.Honors;
        else learning.Unread |= (int)BookMark.Honors;
    }
}
