using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

internal sealed partial class WorkshopCustomerDialogue
{
    RectTransform sheet, paper, seal;
    Text caption;
    bool pulling, peeling, started;
    float balance, coverage, pullTime, peeled;

    void Zhou(WorkshopOrder order, string feedback)
    {
        if (order.CurrentPhase == WorkshopOrder.Phase.ReadyToSubmit)
        {
            view.SetContent("老周 · 纸坊验收", feedback + "\n一张新帘，两张旧帘。分开算 150 + 120 + 120 元。" +
                "\n一起按样验，底价 350 元。三张都到 B 级再加 120 元。" +
                (order.MeetsSample ? "\n这批三张都达标。" : "\n新帘未达 B 级，这次整批没有加价。"));
            view.SetOption(0, "分开验收 · 390 元", () => Sign(order, false));
            view.SetOption(1, order.MeetsSample ? "一起按样验 · 470 元" : "一起按样验 · 350 元", () => Sign(order, true));
            return;
        }
        if (!order.PendingTrial)
        {
            view.SetContent("老周", order.DeliveredCount == 3 ? "三张都签收了。舅舅那包烟，看来我是真讨不着了。" :
                "先去工坊电脑看订单，今天新编一张素帘，刷完大漆、阴干再拿来。咱们用它试试纸槽。");
            return;
        }
        if (!order.TrialTurned)
        {
            view.SetContent("老周 · 在院里试捞", "老周：水里看不出毛病，捞一张就知道了。试着让帘面保持水平，等纸浆铺匀。");
            view.SetPrimary("下帘试捞", () => BeginPull(order));
            return;
        }
        view.SetContent("看薄角 · 对照两张纸", "帘子转了半圈。跟帘走是边松了，留在原位就得查夹架。\n" + feedback);
        view.ShowTrialProof(true, order.ThinCornerFollowsCurtain);
        view.SetOption(0, "拉平松边", () => Diagnose(true));
        view.SetOption(1, "调夹架", () => Diagnose(false));

        void Diagnose(bool loose)
        {
            if (!order.DiagnoseTrial(loose)) { Zhou(order, "老周：再瞧瞧，哪一角透光？"); return; }
            view.SetContent("薄角消失了", loose ? "你拉平松边，试纸透光均匀了。" : "你扶正夹架，再捞一张，四角都匀了。");
            view.SetPrimary("接回两张旧帘", () => ShowPaperwork(order));
        }
    }

    internal void Sign(WorkshopOrder order, bool batch)
    {
        if (!order.AcceptPaperBatch(batch)) return;
        WorkshopReceipt.Show("货款", batch ? 350 + order.BatchBonus : 390);
        view.SetContent("纸坊签收",
            "老周：帘子齐了。老哥，临走捎我包烟呗？\n舅舅：你拿烟也能捞出纸来，我就给你开这张单。\n老周把验收单折了两折，笑着走了。");
        view.SetPrimary("收好回执", Close);
    }

    void ShowDest(WorkshopOrder order)
    {
        if (order.PaperLesson) Paper(order);
        else ShowCurtainDestinations();
    }

    void ChooseSample(WorkshopOrder order)
    {
        view.SetContent("艾琳 · 借一张样帘", "艾琳：我想带一张你们这里的纸回去。能不能教我亲手捞一张？\n挑一张留下的样帘演示。没有留样时，用舅舅的素帘。");
        int slot = 0;
        for (int i = 0; i < 5; i++)
        {
            if (!order.HasSample(i)) continue;
            int sample = i;
            view.SetOption(slot++, WorkshopOrder.SampleAt(i).Name, () => Preview(sample));
        }

        void Preview(int sample)
        {
            var style = WorkshopOrder.SampleAt(sample);
            string note = sample switch {
                1 => "龟纹交叉紧，别让一个角先出水。", 2 => "沿着单丝路看水线，两头要齐。",
                3 => "盯住朱红的两条边，一起提起。", 4 => "看靛蓝包边，左右都要平。",
                _ => "看竹丝之间的水线，千万别一头高、一头低。"
            };
            view.SetContent("示范 · " + style.Name, "你：" + order.SampleStory(sample) + note + "\n先带艾琳到工坊，教她刮青和编一道帘。想多教一道手艺也可以选扎花。");
            view.SetOption(0, "带她去工坊", () => Begin(false));
            view.SetOption(1, "加教扎花再捞纸", () => Begin(true));
            view.SetClear(() => ChooseSample(order), true, "换张样帘");
            if (!sampleImage)
            {
                var mount = WorkshopStoryUI.Region(view.Root.transform, "留下的样帘", new Rect(.293f,.504f,.414f,.422f));
                sampleImage = mount.gameObject.AddComponent<CurtainPatternGraphic>();
            }
            sampleImage.gameObject.SetActive(true);
            sampleImage.Show(style.Pattern, isSample: true, showGuide: false, finish: style.Edge);
            void Begin(bool pattern)
            {
                if (order.StartPaperLesson(sample, pattern)) Close();
            }
        }
        if (sampleImage) sampleImage.gameObject.SetActive(false);
    }
    CurtainPatternGraphic sampleImage;

    void Paper(WorkshopOrder order)
    {
        PresentPaper(order, order.PaperStep == 3);
        if (order.PaperStep == 0)
        {
            view.SetContent("艾琳 · 第一张纸", "艾琳把 " + WorkshopOrder.SampleAt(order.SelectedSample).Name +
                " 的一侧提得很高，纸浆正往低处跑。\n艾琳：现在怎么做？");
            view.SetOption(0, "赶紧提起来", () => view.SetBody("水顺着一边漏光了。艾琳把帘子重新放进水里。\n这次先让两边一样高。"));
            view.SetOption(1, "先放平，慢慢来", () => BeginPull(order));
        }
        else if (order.PaperStep == 1)
        {
            peeled = 0;
            peeling = true;
            view.SetContent("揭纸", "从纸帘下方向上拖，慢慢把湿纸揭起。\n也可以按住空格。");
        }
        else if (order.PaperStep == 2)
        {
            view.SetContent("一方村印", "艾琳：这下我知道纸为什么薄了。\n在纸张右下角盖上河湾村的印。");
            view.SetPrimary("盖上村印", () => { if (order.CompletePaperStep(2)) Paper(order); });
        }
        else
        {
            view.SetContent("留一张纸", "艾琳把纸举到光下。上面的纤维，像河水流过的样子。\n这张纸要留在哪里？");
            view.SetOption(0, "给艾琳带走", () => FinishLesson(WorkshopOrder.PaperDestination.Visitor));
            view.SetOption(1, "挂在工坊", () => FinishLesson(WorkshopOrder.PaperDestination.Workshop));
            view.SetOption(2, "夹进手册", () => FinishLesson(WorkshopOrder.PaperDestination.Journal));
        }
    }

    void PresentPaper(WorkshopOrder order, bool stamped)
    {
        if (!sheet)
        {
            sheet = WorkshopStoryUI.Panel(view.Root.transform, "捞纸帘", new Rect(.32f,.503f,.36f,.388f), WorkshopStoryUI.Wood).rectTransform;
            WorkshopStoryUI.Panel(sheet, "槽水", new Rect(.025f,.034f,.95f,.932f), new Color32(56,112,109,255));
            for (int i = 0; i < 28; i++)
                WorkshopStoryUI.Panel(sheet, "篾丝", new Rect(.04f,.06f + .032f*i,.92f,.008f), new Color32(236,203,135,115));
            paper = WorkshopStoryUI.Panel(sheet, "湿宣", new Rect(.05f,.06f,.9f,.88f), WorkshopStoryUI.Paper).rectTransform;
            for (int i = 1; i <= 40; i++)
                WorkshopStoryUI.Panel(paper, "纤维", new Rect(.02f + (i*29%91)*.01f,.06f + (i*53%89)*.01f,.04f,.002f),
                    new Color32(146,121,87,75)).transform.localRotation = Quaternion.Euler(0,0,(i*19%72)-36);
            seal = WorkshopStoryUI.Panel(paper, "村印", new Rect(.75f,.09f,.18f,.22f), new Color32(173,53,32,255)).rectTransform;
            WorkshopStoryUI.Label(seal,"印文","河湾\n村印",new Rect(.03f,.03f,.94f,.94f),35,WorkshopStoryUI.Paper, bold:true);
            caption = WorkshopStoryUI.Label(sheet, "帘号", "", new Rect(0,1.04f,1,.12f),30,WorkshopStoryUI.Paper, bold:true);
        }
        sheet.gameObject.SetActive(true);
        sheet.localRotation = Quaternion.identity;
        caption.text = order.ZhouOrder ? "纸坊 · 新帘" : WorkshopOrder.SampleAt(order.SelectedSample).Name + " · 艾琳";
        seal.gameObject.SetActive(stamped);
        paper.anchorMax = new Vector2(.95f, stamped || order.PaperStep >= 2 ? .94f : .07f);
    }

    internal void BeginPull(WorkshopOrder order)
    {
        PresentPaper(order, false);
        pulling = true;
        started = false;
        coverage = pullTime = 0;
        balance = .62f;
        view.SetContent("捞纸 · 稳住水线", "按 A / D 或方向键调平，也可以按住平衡槽拖动。\n让指针保持在绿色区，纸浆会慢慢铺开。");
        view.ShowPull(balance, 0, "向左压一点");
    }

    void UpdatePull()
    {
        if (!peeling && !pulling) return;
        var order = WorkshopOrder.Current;
        float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
        var keys = Keyboard.current;
        var mouse = Mouse.current;
        bool down = mouse?.leftButton.isPressed == true;
        Vector2 pos = down ? mouse.position.ReadValue() : default;
        if (peeling)
        {
            if (keys?.spaceKey.isPressed == true) peeled += dt * .6f;
            if (down && RectTransformUtility.ScreenPointToLocalPointInRectangle(sheet,pos,null,out var local) &&
                sheet.rect.Contains(local))
            {
                float y = Mathf.InverseLerp(sheet.rect.yMin, sheet.rect.yMax, local.y);
                if (y <= peeled + .24f) peeled = Mathf.Max(peeled, y);
            }
            paper.anchorMax = new Vector2(.95f, .07f + .87f*Mathf.Clamp01(peeled));
            if (peeled > .91f && order.CompletePaperStep(1)) { peeling = false; Paper(order); }
            return;
        }
        float input = 0;
        if (keys != null)
        {
            if (keys.aKey.isPressed || keys.leftArrowKey.isPressed) input--;
            if (keys.dKey.isPressed || keys.rightArrowKey.isPressed) input++;
        }
        float? pointer = down ? view.ReadPullPointer(pos) : null;
        started |= input != 0 || pointer.HasValue;
        if (started) pullTime += dt;
        balance = Mathf.Clamp(pointer ?? (balance + (input*1.3f + .36f*Mathf.Sin(pullTime*2.1f))*dt), -1,1);
        bool level = Mathf.Abs(balance) < .22f;
        if (level) coverage = Mathf.Min(1, coverage + dt * .31f);
        else coverage = Mathf.Max(0,coverage - dt * .024f);
        sheet.localRotation = Quaternion.Euler(0,0,-balance*14);
        paper.anchorMax = new Vector2(.95f, .07f + .87f*coverage);
        view.ShowPull(balance,coverage, level ? "放平了，慢慢提" : balance > 0 ? "向左压一点" : "向右压一点");
        if (coverage < 1) return;
        pulling = false;
        if (order.ZhouOrder)
        {
            sheet.gameObject.SetActive(false);
            view.SetContent("第一张试纸", "老周：左上角薄了。把帘转半圈，夹架别动，再比一次。");
            view.ShowTrialProof(false, false);
            view.SetPrimary("转半圈再试", () => { if (order.TurnTrial()) Zhou(order,""); });
        }
        else if (order.CompletePaperStep(0)) Paper(order);
    }
}
