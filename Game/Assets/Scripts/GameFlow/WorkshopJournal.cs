using System.Collections.Generic;

public sealed partial class WorkshopJournal
{
    internal sealed class Entry
    {
        public string Id { get; }
        public string Title { get; }
        public string Notes { get; }
        public byte[] Photo { get; set; }

        public Entry(string title, string notes, string id = null)
        {
            Id = id ?? System.Guid.NewGuid().ToString("N");
            Title = title;
            Notes = notes;
        }
    }

    internal readonly List<Entry> Events = new();
    internal readonly List<Entry> People = new();
    internal readonly Queue<Entry> Unphotographed = new();
    internal readonly Queue<Entry> Unread = new();
    // Pending photos must not be taken in a different scene. Passive journal entries
    // use the same unread-only behaviour as restored entries, without forcing a book open.
    internal readonly HashSet<Entry> RestoredPhotos = new();
    internal readonly HashSet<Entry> RestoredUnread = new();
    readonly HashSet<string> knownPeople = new();

    internal void AddEvent(string title, string notes, bool announce, bool passive = false)
    {
        var entry = new Entry(title, notes);
        Events.Add(entry);
        Unphotographed.Enqueue(entry);
        if (announce || passive) Unread.Enqueue(entry);
        if (passive) RestoredUnread.Add(entry);
    }

    internal void Meet(string name, string day, string scene)
    {
        if (string.IsNullOrWhiteSpace(name) || !knownPeople.Add(name))
            return;
        string description = name switch
        {
            "舅舅" => "一回来，舅舅就给我出了道题。五天，看看谁能靠做帘子养活自己。",
            "小皮" => "编一趟，对一趟样稿。和他比手艺，我可不能只顾着快。",
            WorkshopHudV2.DogName => "七坨也来比手艺。它叼一把竹丝，倒比我拿得还稳。",
            "村口大爷" => "村口就数大爷认路。回舅舅家，先问他准没错。",
            "李婶" => "她家竹子生了斑，抽出的丝也值钱。竹园里还守着条黄狗。",
            "铁匠" => "铁砧一响，沿街就找得到他。篾刀、木梭、丝梳都能在这儿换。",
            "杂货商" => "少竹子就去集市找她。摊上的斑竹贵，做成整张帘才划算。",
            "王老板" => "一壶茶还没喝完，半条街的消息已经到了他耳朵里。",
            "黑衣小贩" => "傍晚六点，牌楼边。连工坊挑剩的残丝他也收。",
            "集市东头富商" => "他就认罗纹帘，品相得有 A 才肯收。",
            "府上管事" => "东边府上的事都归他过目，连一张纸也要细看。",
            "老周" => "在纸坊捞纸。把帘子斜过来对着光，再拿指肚摸一遍才放心。",
            "艾琳" => "她从外乡来，想带走一张自己亲手捞起来的纸。",
            "茶客徐姐" => "她请我给七坨写好评，一开口就要五星。",
            "北街阿旺" => "在铁匠铺旁拿七坨的好评招揽生意，北街为这事吵了起来。",
            "补贴登记员" => "登记返乡大学生，偏偏把我的材料和七坨的弄混了。",
            _ => ""
        };
        string location = scene == SceneTransitionState.WorkshopSceneName ? "工坊" :
            scene == SceneTransitionState.WorldSceneName ? "村镇" : "家里";
        People.Add(new Entry(name, $"初见　{day} · {location}\n{description}".TrimEnd()));
    }

    // One recent shared memory, derived from the active save. Keep the original
    // meeting untouched and do not give away jobs until their conversation occurs.
    internal static string PersonNotes(Entry entry, WorkshopOrder order)
    {
        if (entry == null || order == null) return entry?.Notes;
        string after = entry.Title switch
        {
            "王老板" when order.HasOfficialTip => "他指了条门路，傍晚去东边府上验纸。",
            "王老板" when order.TeaNoticeCompleted => "写完告示，他给了我三十元茶水费。",
            "铁匠" when order.HasDrawingComb => "换上他打的双排丝梳，能并两排抽了。",
            "铁匠" when order.HasUpgradedKnife => "新篾刀刃宽，一次能剐四片。",
            "集市东头富商" when order.CollectorSaleAmount > 0 => $"那张罗纹帘，他出了 {order.CollectorSaleAmount} 元。",
            "府上管事" when order.OfficialJobCompleted => "验过的纸，管事已经结了账。",
            "小皮" when order.SharedBlanks > 0 => $"他编坯，我上漆。咱俩搭过 {order.SharedBlanks} 次手。工钱可是一点没少算。",
            "老周" when order.WarpRepaired => "两张旧帘，一张补了线，一张压平了边。",
            "老周" when order.TrialResolved => "老周教了我一招，转过帘子再捞一次。",
            "艾琳" when order.FirstPaperDestination.HasValue => order.PaperDestinationText,
            WorkshopHudV2.DogName when order.JobDone(WorkshopOrder.StreetJob.Scholarship) => "它叼着优秀返乡人才的牌子走过去了。",
            WorkshopHudV2.DogName when order.JobDone(WorkshopOrder.StreetJob.Review) => "七坨得了五星好评，代笔的人是我。",
            _ => null
        };
        return string.IsNullOrWhiteSpace(after) ? entry.Notes : entry.Notes + "\n" + after;
    }
}
