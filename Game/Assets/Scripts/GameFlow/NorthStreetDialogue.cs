using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Job = WorkshopOrder.StreetJob;
using static WorkshopStoryUI;

/// <summary>All three errands use the village's conversation lock, clock and return-to-player path.</summary>
internal sealed class NorthStreetDialogue : MonoBehaviour, IDialogueEntryPoint, IDialogueAvailability
{
    static readonly string[][] Quotes = {
        new[] { "服务态度很好", "全程面带微笑", "虽然不会说话但很懂礼貌" },
        new[] { "交货速度很快", "接到订单立刻出发", "加班没有一句抱怨" },
        new[] { "比旁边的大学生靠谱", "建议大学生向它学习", "是我见过就业最成功的返乡青年" }
    };
    static readonly string[][] Exam = {
        new[] { "你的特长？", "写论文", "接飞盘", "听见开饭立即出现" },
        new[] { "毕业后准备做什么？", "看家", "暂时还没想好", "追电动车" },
        new[] { "请提交毕业证明。", "客户的五星好评", "一根啃过的竹子", "毕业设计_最终版_真的最终版_修改8.pdf" }
    };
    static readonly string[] Corrections = {
        "登记员：这两项七坨昨天都表演了，有没有熬夜才能干的？",
        "登记员：这岗位已经满了。你对未来就没有一点迷茫？",
        "登记员：这两件证物档案袋里都有了。有没有改过八遍的？"
    };
    WorkshopOrder order;
    Job job;
    VillageActivityView view;
    Action closed;
    CursorLockMode cursorLock;
    bool visible;
    RectTransform illustration, dog;
    Text exhibit, copy;
    StreetScuffle match;
    float parade;

    internal static void Populate(WorkshopOrder current)
    {
        // Use the stall keepers' ground and the gate elder's feet as anchors, not the player's height.
        Spawn(Job.Review, "茶客徐姐", "王老板", new Vector3(4.55f,0,-.86f));
        Spawn(Job.Scuffle, "北街阿旺", "铁匠", new Vector3(-4.28f,0,-1.15f));
        Spawn(Job.Scholarship, "补贴登记员", "村口大爷", new Vector3(-3.45f,-1f,-2.6f));

        void Spawn(Job kind, string title, string anchorName, Vector3 offset)
        {
            if (!current.JobOpen(kind)) return;
            var anchor = GameObject.Find(anchorName);
            if (!anchor || GameObject.Find(title)) return;
            var npc = new GameObject(title);
            npc.transform.position = anchor.transform.position + offset;
            // Keep the original torso footprint; the animated costume belongs to NpcCharacter.
            var body = npc.AddComponent<CapsuleCollider>();
            body.center = new Vector3(0, .72f, 0);
            body.radius = .325f;
            body.height = 1.36f;
            npc.AddComponent<NpcCharacter>().Configure(title);
            var dialogue = npc.AddComponent<NorthStreetDialogue>();
            dialogue.job = kind;
            dialogue.order = current;
            npc.AddComponent<NpcDialogueInteraction>().Configure(dialogue, "按 E 交谈", 1.95f);
        }
    }

    public bool IsDialogueAvailable => order != null && order.JobOpen(job);
    public bool TryBeginDialogue(NpcDialogueInteraction source, Action onDialogueClosed)
    {
        if (!IsDialogueAvailable || closed != null) return false;
        view ??= new VillageActivityView(transform, Close);
        closed = onDialogueClosed;
        visible = Cursor.visible;
        cursorLock = Cursor.lockState;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        view.Root.SetActive(true);
        if (!illustration)
        {
            illustration = Region(view.Root.transform, "北街记事", new Rect(.27f,.533f,.46f,.362f));
            DialogueInk.Back(illustration, "墨色手笺");
            exhibit = Label(illustration,"题签","",new Rect(.29f,.70f,.66f,.19f),32,DialogueInk.Gold,bold:true);
            copy = Label(illustration,"正文","",new Rect(.30f,.14f,.64f,.51f),26,DialogueInk.Ivory);
            dog = (RectTransform)HudArtwork.Art(illustration,"七坨头像",new Rect(.05f,.13f,.247f,.74f)).transform.parent;
        }
        illustration.gameObject.SetActive(true);
        dog.anchoredPosition = Vector2.zero;
        if (job == Job.Review) Review(FirstBlank());
        else if (job == Job.Scholarship) Register();
        else Challenge();
        SceneBgmController.NotifyVillageStoryBeat("street." + job, order);
        return true;
    }

    int FirstBlank()
    {
        for (int i = 0; i < 3; i++) if (order.ReviewChoice(i) == 0) return i;
        return 3;
    }
    string Draft(bool signed = false)
    {
        string Get(int row) => order.ReviewChoice(row) == 0 ? "______" : Quotes[row][order.ReviewChoice(row)-1];
        return Get(0) + "，" + Get(1) + (signed && order.ReviewChoice(2) == 0 ?
            "。大学生代写，以上属实。" : "，" + Get(2) + "。");
    }
    void Review(int row)
    {
        exhibit.text = "七坨  ·  五星好评";
        copy.text = Draft();
        if (row < 3)
        {
            view.SetContent($"代写好评 · {row+1} / 3", row switch {
                0 => "徐姐：帮七坨写条好评，稿费 <color=#FFD589>15 元</color>。先夸夸态度。",
                1 => "徐姐：再写一句交货速度。\n你：上回它把我拖着跑了一路，我确实有发言权。",
                _ => "徐姐：结尾来句横向比较，有说服力。\n你：这个“旁边的大学生”是我吗？"
            });
            for (int i=0; i<3; i++)
            {
                int n=i;
                view.SetOption(i,Quotes[row][i],() => { order.DraftReview(row,n+1); Review(row+1); });
            }
            if (row > 0) view.SetClear(() => Review(row-1),true,"改上一句");
            return;
        }
        view.SetContent("发出去吗？","你：能匿名吗？\n徐姐：放心，全村就你一个大学生。稿费照给。");
        view.SetOption(0,"忍了，照发",() => SignReview(false));
        view.SetOption(1,"坚持改最后一句",() => Review(2));
        view.SetOption(2,"删掉最后一句再发",() => SignReview(true));
    }
    internal void SignReview(bool remove)
    {
        if (remove) order.DraftReview(2,0);
        string text = Draft(true);
        if (!order.PayStreetJob(job,text)) return;
        copy.text = text;
        view.ShowReceipt("五星好评", remove ?
            "徐姐：总觉得还缺句落款，我帮你补上了。\n「大学生代写，以上属实。」" :
            "徐姐：五星给七坨，十五块给你。\n你：我负责写好评，它负责好评。",
            "稿费  +15 元", WorkshopOrder.Honor.Ghostwriter, "收好", Close, below:true);
    }

    void Register()
    {
        int round=order.RegistrationRound;
        if (round >= 3) { Graduate(); return; }
        exhibit.text = "返乡大学生补贴";
        copy.text = "姓名　七坨\n学历　本科？\n登记状态　人犬信息待核验";
        string cue = round == 0 ? "你和七坨的档案装反了。只核验一次，答对三项领 20 元。" : "";
        view.SetContent($"请证明你不是狗 · {round+1} / 3",
            $"<color=#FFD589>{Exam[round][0]}</color>" + (cue.Length > 0 ? "\n" + cue : ""));
        for (int i=0;i<3;i++)
        {
            int choice=i;
            view.SetOption(i,Exam[round][i+1],() => {
                if (order.AnswerRegistrar(choice==round)) Register();
                else
                {
                    view.ShowReceipt("核验没通过", Corrections[round], "未领到补贴",
                        WorkshopOrder.Honor.Outdone, "收好档案", Close, below:true);
                }
            });
        }
    }

    void Graduate()
    {
        if (!order.PayStreetJob(job,"你领到了大学生补贴。七坨叼走了「优秀返乡人才」。它提供了就业证明。")) return;
        parade=4.5f;
        exhibit.text="下一位领奖人";
        var board = Panel(dog, "人才奖牌", new Rect(.02f, .01f, .96f, .22f), Wood).rectTransform;
        Panel(board, "金边", new Rect(.02f,.08f,.96f,.84f), new Color32(255,216,130,255));
        Label(board, "荣誉称号", "优秀返乡人才", new Rect(.03f,.07f,.94f,.86f), 28, Ink, bold:true);
        copy.text="获奖者　七坨\n就业证明　" + (order.JobDone(Job.Review) ? "徐姐的五星好评（你代写的）" : order.JobDone(Job.Scuffle) ? "你从阿旺手里抢回的送货回执" : "村里第一单送货回执");
        view.ShowReceipt("核验通过","你刚收好补贴，七坨就叼着“优秀返乡人才”的牌子路过。\n你：凭什么它还有奖？\n登记员：它提供了就业证明。",
            "返乡补贴  +20 元", WorkshopOrder.Honor.Human, "收好补贴", Close, below:true);
    }

    void Challenge()
    {
        exhibit.text="北街 · 失物招领";
        copy.text=order.JobDone(Job.Review) ? "阿旺摊上的招牌\n「" + Draft(true) + "」" :
            "被冒用的名字　七坨\n失物　客户的送货回执";
        view.SetContent("北街风波 · 抢回回执",(order.JobDone(Job.Review) ?
            (order.ReviewChoice(2) == 0 ? "你：连「大学生代写」都照抄？阿旺抢了回执就跑。" :
                "你：这句挖苦我的话，怎么挂到了阿旺摊上？他还抢了回执。") : "阿旺冒用七坨的名字揽客，还抢走了送货回执。") +
            "\n你伸手讨回，他却一把推开你，街边立刻围了一圈人。\n王老板：把回执拿回来，我出 25 元跑腿费。");
        view.SetPrimary("上前理论",StartMatch);
        view.SetClear(Close,true,"改天再说");
    }
    internal void StartMatch()
    {
        illustration.gameObject.SetActive(false);
        view.SetContent("北街过招","");
        match ??= new StreetScuffle(view.Root.transform);
        match.Start(order.JobDone(Job.Review));
    }
    void FinishMatch()
    {
        match.Hide();
        illustration.gameObject.SetActive(true);
        bool won = match.Won;
        if (won && !order.PayStreetJob(job,"阿旺认错归还回执，冒名的五星好评也被撕了。")) return;
        if (!won) order.EndWithoutPay(job);
        exhibit.text = won ? "原件归还" : "七坨救场";
        copy.text = won ? "当事狗　七坨\n见证人　北街全体摊主" : "七坨叼回了回执的一角。";
        view.ShowReceipt(won ? "北街第一高手" : "没站稳，坐进了竹筐",won ?
            "阿旺：还给你！我以后再也不冒名了。\n王老板：好身手！你俩明天还来吗？茶卖完了。" :
            "七坨趁乱叼回一角，阿旺还攥着写了名字的半张。",
            won ? "跑腿费  +25 元" : "回执没能取全", won ? WorkshopOrder.Honor.Fighter : WorkshopOrder.Honor.Outdone,
            won ? "收好回执" : "拍拍灰，走吧", Close, below:true);
    }

    void Update()
    {
        if (closed == null) return;
        if (match?.Playing == true && !match.Reading && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
        {
            match.ToggleExit(Close);
            return;
        }
        if (match?.ConsideringExit == true) return;
        if (match?.Playing == true && match.Tick(Mathf.Min(.05f,Time.unscaledDeltaTime))) FinishMatch();
        if (parade <= 0) return;
        parade -= Time.unscaledDeltaTime;
        float travel = Mathf.Clamp01((parade - 1.5f) / 3f);
        dog.anchoredPosition = new Vector2(-travel * illustration.rect.width * .20f,
            Mathf.Abs(Mathf.Sin(parade * 7)) * 13f);
    }
    void OnApplicationFocus(bool focused)
    {
        if (!focused && !Application.isBatchMode && match?.Playing == true && !match.ConsideringExit && !match.Reading)
            match.ToggleExit(Close);
    }

    void OnDisable() => Close();
    void Close()
    {
        if (closed==null) return;
        if (match?.Playing == true && !match.Reading) order.EndWithoutPay(job);
        match?.Hide();
        view.Root.SetActive(false);
        Cursor.visible=visible;
        Cursor.lockState=cursorLock;
        Action onClose=closed;
        closed=null;
        onClose();
        if (order.JobEnded(job)) gameObject.SetActive(false);
    }
}
