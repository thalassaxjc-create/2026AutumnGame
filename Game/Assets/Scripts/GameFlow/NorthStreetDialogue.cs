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
        Spawn(Job.Review, "茶客徐姐", "王老板", new Vector3(4.55f,0,-.86f), new Color32(59,131,128,255));
        Spawn(Job.Scuffle, "北街阿旺", "铁匠", new Vector3(-4.28f,0,-1.15f), new Color32(151,68,46,255));
        Spawn(Job.Scholarship, "补贴登记员", "村口大爷", new Vector3(-3.45f,-1f,-2.6f), new Color32(68,91,126,255));

        void Spawn(Job kind, string title, string anchorName, Vector3 offset, Color robe)
        {
            if (!current.JobOpen(kind)) return;
            var anchor = GameObject.Find(anchorName);
            if (!anchor || GameObject.Find(title)) return;
            var npc = new GameObject(title);
            npc.transform.position = anchor.transform.position + offset;
            void Part(PrimitiveType type, string label, Vector3 pos, Vector3 scale, Color color)
                => WorkshopOrderGuide.CreatePrimitivePart(npc.transform,type,label,pos,scale,color);
            var skin = new Color32(235,183,129,255);
            var hair = new Color32(60,40,33,255);
            Part(PrimitiveType.Capsule,"短褂",new Vector3(0,.72f,0),new Vector3(.65f,.68f,.62f),robe);
            Part(PrimitiveType.Sphere,"脸",new Vector3(0,1.50f,0),Vector3.one*.54f,skin);
            Part(PrimitiveType.Sphere,"发髻",new Vector3(0,1.68f,.04f),new Vector3(.59f,.32f,.58f),hair);
            for (int i=-1;i<=1;i+=2)
            {
                Part(PrimitiveType.Sphere,"眼",new Vector3(i*.10f,1.5f,-.255f),new Vector3(.043f,.071f,.04f),hair);
                Part(PrimitiveType.Capsule,"衣袖",new Vector3(i*.30f,.95f,-.08f),new Vector3(.21f,.24f,.22f),robe);
                Part(PrimitiveType.Sphere,"手",new Vector3(i*.29f,.73f,-.16f),Vector3.one*.184f,skin);
            }
            if (kind == Job.Scuffle)
                Part(PrimitiveType.Cylinder,"头巾",new Vector3(0,1.62f,0),new Vector3(.59f,.056f,.59f),robe);
            else
                Part(PrimitiveType.Cube,"文书",new Vector3(.08f,.84f,-.33f),new Vector3(.50f,.35f,.052f),Paper);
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
            dog = (RectTransform)WorkshopHudV2.Art(illustration,"七坨头像",new Rect(.05f,.13f,.247f,.74f)).transform.parent;
        }
        illustration.gameObject.SetActive(true);
        dog.anchoredPosition = Vector2.zero;
        if (job == Job.Review) Review(FirstBlank());
        else if (job == Job.Scholarship) Register();
        else Challenge();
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
        exhibit.text = "小白  ·  五星好评";
        copy.text = Draft();
        if (row < 3)
        {
            view.SetContent($"代写好评 · {row+1} / 3", row switch {
                0 => "徐姐：帮小白写条好评，稿费 <color=#FFD589>15 元</color>。先夸夸态度。\n小白？就是七坨，接单用的艺名。",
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
        WorkshopReceipt.Show("稿费", 15);
        view.SetContent("五星好评", remove ?
            "徐姐：总觉得还缺句落款，我帮你补上了。\n「大学生代写，以上属实。」" :
            "徐姐：五星给小白，十五块给你。\n你：我负责写好评，它负责好评。");
        view.SetPrimary("收好",Close);
    }

    void Register()
    {
        int round=order.RegistrationRound;
        if (round >= 3) { Graduate(); return; }
        exhibit.text = "返乡大学生补贴";
        copy.text = "姓名　小白（七坨）\n学历　本科？\n登记状态　人犬信息待核验";
        string cue = round == 0 ? "你和七坨的档案装反了。三项都对就能领 20 元补贴。" : "";
        view.SetContent($"请证明你不是狗 · {round+1} / 3",
            $"<color=#FFD589>{Exam[round][0]}</color>" + (cue.Length > 0 ? "\n" + cue : ""));
        for (int i=0;i<3;i++)
        {
            int choice=i;
            view.SetOption(i,Exam[round][i+1],() => {
                if (order.AnswerRegistrar(choice==round)) Register();
                else
                {
                    view.SetContent("核验没通过", Corrections[round]);
                    view.SetPrimary("收好档案", Close);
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
        copy.text="获奖者　七坨\n就业证明　" + (order.JobDone(Job.Review) ? "徐姐的五星好评（你代写的）" : "村里第一单送货回执");
        WorkshopReceipt.Show("返乡补贴", 20);
        view.SetContent("核验通过","你刚收好补贴，七坨就叼着“优秀返乡人才”的牌子路过。\n你：凭什么它还有奖？\n登记员：它提供了就业证明。");
        view.SetPrimary("收好补贴",Close);
    }

    void Challenge()
    {
        exhibit.text="北街 · 失物招领";
        copy.text="被冒用的名字　小白\n失物　客户的送货回执";
        view.SetContent("北街风波 · 抢回回执",(order.JobDone(Job.Review) ?
            "阿旺把你写的五星好评抄在自己的摊上，还抢走了送货回执。" : "阿旺冒用七坨的名字揽客，还抢走了送货回执。") +
            "\n你伸手讨回，他却一把推开你，街边立刻围了一圈人。\n王老板：把回执拿回来，我出 25 元跑腿费。");
        view.SetPrimary("上前理论",StartMatch);
        view.SetClear(Close,true,"改天再说");
    }
    internal void StartMatch()
    {
        illustration.gameObject.SetActive(false);
        view.SetContent("北街过招","");
        match ??= new StreetScuffle(view.Root.transform);
        match.Start();
    }
    void FinishMatch()
    {
        match.Hide();
        illustration.gameObject.SetActive(true);
        bool won = match.Won;
        if (won && !order.PayStreetJob(job,"阿旺认错归还回执，冒名的五星好评也被撕了。")) return;
        if (won) WorkshopReceipt.Show("跑腿费", 25);
        else order.EndWithoutPay(job);
        exhibit.text = won ? "原件归还" : "七坨救场";
        copy.text = won ? "当事狗　七坨\n见证人　北街全体摊主" : "七坨叼回了回执的一角。";
        view.SetContent(won ? "北街第一高手" : "没站稳，坐进了竹筐",won ?
            "阿旺：还给你！我以后再也不冒名了。\n王老板：好身手！你俩明天还来吗？茶卖完了。" :
            "七坨趁乱叼回一角，阿旺还攥着写了名字的半张。");
        view.SetPrimary(won ? "收好回执" : "拍拍灰，走吧", Close);
    }

    void Update()
    {
        if (closed == null) return;
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) { Close(); return; }
        if (match?.Playing == true && match.Tick(Mathf.Min(.05f,Time.unscaledDeltaTime))) FinishMatch();
        if (parade <= 0) return;
        parade -= Time.unscaledDeltaTime;
        float travel = Mathf.Clamp01((parade - 1.5f) / 3f);
        dog.anchoredPosition = new Vector2(-travel * illustration.rect.width * .20f,
            Mathf.Abs(Mathf.Sin(parade * 7)) * 13f);
    }
    void OnDisable() => Close();
    void Close()
    {
        if (closed==null) return;
        if (match?.Playing == true) order.EndWithoutPay(job);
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
