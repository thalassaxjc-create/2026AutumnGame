using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

internal sealed partial class WorkshopCustomerDialogue
{
    RectTransform sheet, paper, seal;
    PaperVatGraphic vat;
    WetSheetGraphic surface;
    Button sealPad, holdToLight;
    LaidPaperLight laidLines;
    float sealAge;
    bool Reduced => HandbookInk.ReduceMotion;
    Text caption;
    bool pulling, peeling, gripping;
    readonly PaperBalance trough = new();
    Text leftHandle, rightHandle;
    int fillPercent;
    float peeled, gripSide, gripY, gripX, liftGoal;
    string lastCue;

    void Zhou(WorkshopOrder order, string feedback)
    {
        if (order.CurrentPhase == WorkshopOrder.Phase.ReadyToSubmit)
        {
            string reward = order.MeetsSample ?
                $"三张都够 B 级，照约定再添 {WorkshopOrder.SampleBatchBonus} 元。" :
                "新帘还差一点才到 B 级，这批按底价收。";
            view.SetContent("老周 · 纸坊验收", feedback + $"一新两旧，三张合验底价 {WorkshopOrder.PaperBatchPrice} 元。\n" + reward);
            view.SetPrimary($"交帘领款 · {order.PaperBatchTotal} 元", () => Sign(order));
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
            view.SetContent("老周 · 试捞", "夹架托着竹帘，水从帘缝漏下去，纸浆留在帘上。\n哪儿留的浆少，纸就薄，举起来看就更亮。");
            view.SetPrimary("下帘试捞", () => BeginPull(order));
            return;
        }
        view.SetContent("帘松了，还是夹架歪了？",
            "红布只是给帘角做个记号。两次捞纸，夹架都没动。<color=#FFD589>看新捞的纸，亮角换地方了吗？</color>\n" +
            "亮角也到了右下，毛病在帘边。两张都亮在左上，毛病在夹架。");
        view.ShowTrialProof(true, order.ThinCornerFollowsCurtain);
        view.SetHeaderAction("再看一遍", () => view.ShowTrialProof(true, order.ThinCornerFollowsCurtain));
        view.SetOption(0, "拉平松边", () => Diagnose(true));
        view.SetOption(1, "调夹架", () => Diagnose(false));

        void Diagnose(bool loose)
        {
            if (!order.DiagnoseTrial(loose))
            {
                view.SetBody(order.ThinCornerFollowsCurtain
                    ? "老周：你看，第一张亮在左上，第二张亮在右下。\n只有竹帘换了方向，薄处也跟着换了边，得拉平帘边。"
                    : "老周：红布去了右下，两张纸却都亮在左上。\n换了方向还在同一个地方出毛病，得把没动过的夹架调平。");
                return;
            }
            view.SetContent("薄角消失了", loose ? "帘边一松就留不住浆。拉平后，新纸四角一样厚了。" : "架子歪了，纸浆就流向一边。调平后，新纸四角一样厚了。");
            view.ShowLessonProof(true, "复验 · 四角透光均匀");
            view.SetPrimary("接回两张旧帘", () => ShowPaperwork(order));
        }
    }

    internal void Sign(WorkshopOrder order)
    {
        if (!order.AcceptPaperBatch()) return;
        view.ShowReceipt("纸坊签收",
            "老周：帘子齐了。老哥，临走捎我包烟呗？\n舅舅：你拿烟也能捞出纸来，我就给你开这张单。\n老周把验收单折了两折，笑着走了。",
            $"货款  +{order.PaperBatchTotal} 元", WorkshopOrder.Honor.Repair, "收好回执", Close);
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
                sampleImage.AlbumView = true;
                sampleImage.raycastTarget = false;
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
    CurtainPatternGraphic sampleImage, workingSample;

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
            peeled = liftGoal = 0;
            gripX = .5f;
            lastCue = null;
            gripping = false;
            peeling = true;
            view.SetContent("揭纸", "湿纸还贴着竹丝。从下沿翻起的白边按住鼠标，慢慢向上揭。\n松手就停，再捏住卷边就能接着揭。");
        }
        else if (order.PaperStep == 2)
        {
            view.SetContent("一方村印", "艾琳：这下我知道纸为什么薄了。\n点击纸面右下角的朱红印框，盖上河湾村的印。");
            sealPad.gameObject.SetActive(true);
            sealPad.onClick.RemoveAllListeners();
            sealPad.onClick.AddListener(Stamp);
            void Stamp()
            {
                if (order.PaperStep != 2 || !order.CompletePaperStep(2)) return;
                Paper(order);
                sealAge = Reduced ? 1f : 0f;
                ShowSeal();
            }
        }
        else
        {
            view.SetContent("留一张纸", "艾琳捧起自己捞的纸。\n艾琳：「" + WorkshopOrder.SampleAt(order.SelectedSample).Name + "」，这回我记住了。\n这张纸要留在哪里？");
            view.SetOption(0, "给艾琳带走", () => FinishLesson(WorkshopOrder.PaperDestination.Visitor));
            view.SetOption(1, "挂在工坊", () => FinishLesson(WorkshopOrder.PaperDestination.Workshop));
            view.SetOption(2, "夹进手册", () => FinishLesson(WorkshopOrder.PaperDestination.Journal));
        }
    }

    void PresentPaper(WorkshopOrder order, bool stamped)
    {
        if (!vat)
        {
            var tray = WorkshopStoryUI.Region(view.Root.transform,"捞纸案",new Rect(.15f,.472f,.70f,.49f));
            vat = tray.gameObject.AddComponent<PaperVatGraphic>();
            vat.raycastTarget = false;
            leftHandle = WorkshopStoryUI.Label(tray, "左把手按键", "A  抬左", new Rect(.003f,.811f,.171f,.084f),
                24,DialogueInk.Ivory,bold:true);
            rightHandle = WorkshopStoryUI.Label(tray, "右把手按键", "D  抬右", new Rect(.826f,.811f,.171f,.084f),
                24,DialogueInk.Ivory,bold:true);
            sheet = WorkshopStoryUI.Region(tray,"捞纸帘",new Rect(.154f,.16f,.692f,.68f));
            workingSample = sheet.gameObject.AddComponent<CurtainPatternGraphic>();
            workingSample.AlbumView = true;
            workingSample.raycastTarget = false;
            surface = WorkshopStoryUI.Region(sheet,"水光与湿纸",new Rect(0,0,1,1)).gameObject.AddComponent<WetSheetGraphic>();
            surface.raycastTarget = false;
            paper = WorkshopStoryUI.Region(sheet,"湿宣",new Rect(.05f,.073f,.9f,.854f));
            laidLines = WorkshopStoryUI.Region(paper,"透出的帘纹",new Rect(0,0,1,1)).gameObject.AddComponent<LaidPaperLight>();
            holdToLight = WorkshopStoryUI.Button(tray,"向光端详","举到光下",new Rect(.863f,.401f,.125f,.133f),
                WorkshopStoryUI.Green,24,InspectSheet);
            DialogueInk.Style(holdToLight);
            // Keep the stamp square even when the game view changes aspect ratio.
            var sealArea=WorkshopStoryUI.Region(paper,"印面",new Rect(.742f,.061f,.221f,.308f));
            var fit=sealArea.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode=AspectRatioFitter.AspectMode.HeightControlsWidth;
            fit.aspectRatio=1;
            sealPad = WorkshopStoryUI.Button(sealArea,"落印处","",new Rect(0,0,1,1),
                new Color32(164,53,35,36),1,()=>{ });
            foreach (float x in new[]{.02f,.75f})
            foreach (float y in new[]{.02f,.75f})
            {
                Color32 ink = new(168,70,46,220);
                WorkshopStoryUI.Panel(sealPad.transform,"定位横",new Rect(x,y < .5f ? y : .94f,.23f,.04f),ink);
                WorkshopStoryUI.Panel(sealPad.transform,"定位竖",new Rect(x < .5f ? x : .94f,y,.04f,.23f),ink);
            }
            seal = WorkshopStoryUI.Panel(sealArea, "村印", new Rect(0,0,1,1), new Color32(173,53,32,255)).rectTransform;
            WorkshopStoryUI.Panel(seal,"印边",new Rect(.026f,.026f,.948f,.948f), WorkshopStoryUI.Paper);
            WorkshopStoryUI.Panel(seal,"印心",new Rect(.05f,.05f,.90f,.90f),new Color32(174,52,36,255));
            WorkshopStoryUI.Label(seal,"印文","河湾\n村印",new Rect(.032f,.03f,.936f,.94f),36,WorkshopStoryUI.Paper,bold:true);
            caption=WorkshopStoryUI.Label(tray,"帘号","",new Rect(.16f,.902f,.68f,.079f),24,DialogueInk.Ivory,bold:true);
        }
        vat.gameObject.SetActive(true);
        sheet.gameObject.SetActive(true);
        sheet.localRotation = Quaternion.identity;
        laidAge = !Reduced && !order.ZhouOrder && order.PaperStep == 2 ? 0 : 1;
        sheet.localScale = Vector3.one * Mathf.Lerp(.92f,1,laidAge);
        var sample = WorkshopOrder.SampleAt(order.ZhouOrder ? 0 : order.SelectedSample);
        workingSample.Show(sample.Pattern, isSample:true, showGuide:false, finish:sample.Edge);
        caption.text = order.ZhouOrder ? "纸坊 · 新帘" : sample.Name + " · 艾琳";
        laidLines.gameObject.SetActive(stamped);
        holdToLight.gameObject.SetActive(stamped);
        if (stamped)
        {
            laidLines.Prepare(sample.Pattern,order.HasPawPrint);
            holdToLight.GetComponentInChildren<Text>().text = "举到光下";
        }
        seal.gameObject.SetActive(stamped);
        sealAge = 1f;
        if (stamped) ShowSeal();
        sealPad.gameObject.SetActive(false);
        bool water = order.ZhouOrder || (!stamped && order.PaperStep == 0);
        vat.Fill(water);
        leftHandle.gameObject.SetActive(water);
        rightHandle.gameObject.SetActive(water);
        if (water) TiltScreen(.62f,0,0);
        else if (!stamped && order.PaperStep == 1) surface.Lift(0,.5f);
        else surface.Lay();
    }

    void TiltScreen(float offset, float filled, float time)
    {
        // End displacement is measured on the sheet so the whole frame stays inside the vat.
        Rect r=sheet.rect;
        float slope = PaperBalance.Slope*offset;
        float angle = Mathf.Atan(slope*r.height/Mathf.Max(1,r.width))*Mathf.Rad2Deg;
        sheet.localRotation=Quaternion.Euler(0,0,-angle);
        surface.Scoop(slope,filled,Reduced ? 0 : time);
    }

    void ShowSeal()
    {
        seal.localScale = Vector3.one * (1 + .55f * (1 - Mathf.SmoothStep(0,1,sealAge)));
        seal.localRotation = Quaternion.Euler(0,0,-3);
    }

    internal void BeginPull(WorkshopOrder order)
    {
        PresentPaper(order, false);
        pulling = true;
        peeling = gripping = false;
        trough.Reset();
        fillPercent = -1;
        lastCue = null;
        view.SetContent("捞纸 · 稳住水线", "按 D 抬右边，按 A 抬左边。让两枚铜钉对齐白线，等纸浆铺满。");
    }

    void InspectSheet()
    {
        if (!laidLines || !laidLines.gameObject.activeInHierarchy) return;
        laidLines.Toggle();
        holdToLight.GetComponentInChildren<Text>().text = laidLines.Lit ? "放回帘上" : "举到光下";
        var order = WorkshopOrder.Current;
        if (order == null) return;
        caption.text = !laidLines.Lit ? WorkshopOrder.SampleAt(order.SelectedSample).Name + " · 艾琳"
            : laidLines.PawPrint ? "“咦，七坨也盖了个印！”"
            : order.SelectedSample switch
            {
                1 => "“看，龟背上的小格子！”",
                2 => "“这条线，绕到那头去了。”",
                3 => "“红边没印上，竹丝倒看得清。”",
                4 => "“蓝边只留在帘上。”",
                _ => "“连一根根竹丝都能数了。”"
            };
    }

    void Feedback(string text)
    {
        if (lastCue==text) return;
        lastCue=text;
        view.SetBody(text);
    }

    float laidAge;
    void UpdatePull()
    {
        if (sheet && laidAge < 1)
        {
            laidAge = Mathf.Min(1, laidAge + Time.unscaledDeltaTime * 4.5f);
            sheet.localScale = Vector3.one * Mathf.SmoothStep(.92f, 1, laidAge);
        }
        if (seal && seal.gameObject.activeInHierarchy && sealAge < 1)
        {
            sealAge = Mathf.Min(1, sealAge + Time.unscaledDeltaTime * 5.8f);
            ShowSeal();
        }
        if (!peeling && !pulling) return;
        var order = WorkshopOrder.Current;
        float dt = Mathf.Min(Time.unscaledDeltaTime,.05f);
        var mouse = Mouse.current;
        bool down = mouse?.leftButton.isPressed == true;
        if (!down) gripping = false;
        var area = peeling ? paper : vat.rectTransform;
        if (down && RectTransformUtility.ScreenPointToLocalPointInRectangle(area,mouse.position.ReadValue(),null,out var p))
        {
            Rect r = area.rect;
            float x=(p.x-r.xMin)/Mathf.Max(1,r.width), y=(p.y-r.yMin)/Mathf.Max(1,r.height);
            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (peeling)
                {
                    gripping=x>-.045f && x<1.045f && Mathf.Abs(y-peeled)<.158f;
                    if (!gripping) Feedback("纸还粘在竹丝上。按住白色卷边，顺着它慢慢向上揭。");
                    else Feedback("沿着卷边往上揭。手放慢一点，湿纸就不会粘在帘上。");
                }
                else
                {
                    gripping=x>.04f && x<.96f && Mathf.Abs(x-.5f)>.215f && y>.225f && y<.775f;
                    if (!gripping) Feedback("A 抬左，D 抬右。也可以拖动两侧把手。");
                    gripSide=x<.5f ? -1 : 1;
                }
                gripY=y;
            }
            if (gripping)
            {
                float travel=y-gripY;
                if (peeling)
                {
                    gripX=Mathf.Clamp01(x);
                    liftGoal=Mathf.Clamp01(Mathf.Max(peeled,liftGoal+travel));
                }
                else
                {
                    trough.Lift(-travel * gripSide / .15f);
                }
                gripY=y;
            }
        }
        if (peeling)
        {
            if (!gripping) liftGoal=peeled;
            float next=Mathf.MoveTowards(peeled,liftGoal,dt*.91f);
            if (next!=peeled)
            {
                peeled=next;
                surface.Lift(peeled,gripX);
            }
            if (peeled>.927f && order.CompletePaperStep(1))
            {
                gripping=peeling=false;
                Paper(order);
            }
            return;
        }

        // The held end counters a gentle drift. A steady hand stops further rotation.
        var keys = Keyboard.current;
        bool liftLeft = keys != null && (keys.aKey.isPressed || keys.leftArrowKey.isPressed);
        bool liftRight = keys != null && (keys.dKey.isPressed || keys.rightArrowKey.isPressed);
        trough.Advance(Time.unscaledDeltaTime, (liftLeft ? 1 : 0) - (liftRight ? 1 : 0), order.ZhouOrder);
        bool lowRight = trough.Lean > 0;
        leftHandle.color = !trough.Level && !lowRight ? DialogueInk.Gold : DialogueInk.Ivory;
        rightHandle.color = !trough.Level && lowRight ? DialogueInk.Gold : DialogueInk.Ivory;
        int filled = Mathf.FloorToInt(trough.Filled * 100);
        if (filled != fillPercent)
        {
            fillPercent = filled;
            caption.text = $"纸浆铺匀    {filled}%";
        }
        if (trough.Started)
            Feedback(trough.Level ? "齐了。松手，哪边沉就轻点哪边。"
                : lowRight ? "右边沉了，轻点 D 抬右边。" : "左边沉了，轻点 A 抬左边。");
        TiltScreen(trough.Lean,trough.Filled,trough.TimeInWater);
        if (trough.Filled < 1) return;
        pulling=gripping=false;
        if (order.ZhouOrder)
        {
            vat.gameObject.SetActive(false);
            view.SetContent("第一张试纸 · 对光看",
                "左上角纸薄。帘子和架子叠在一起，光看这一张，分不清哪儿出了问题。\n" +
                "在帘子左上角系条红布，<color=#FFD589>架子不动，只转竹帘</color>。转半圈，这一角就换到右下了。");
            view.ShowTrialProof(false,false);
            view.SetPrimary("竹帘转半圈，再捞一张",()=>{ if (order.TurnTrial()) Zhou(order,""); });
        }
        else if (order.CompletePaperStep(0)) Paper(order);
    }
}
