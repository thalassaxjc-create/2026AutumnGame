using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static WorkshopStoryUI;
using Desk = CraftDeskGraphic;
using Fault = PaperInspectionRound.Condition;

[DisallowMultipleComponent]
public sealed class PaperInspectionView : MonoBehaviour
{
    static readonly string[] Bins = { "纸纹匀净", "细线一明一暗", "一团柔光", "一点透光，纤维散开" };
    WorkshopOrder order;
    PaperInspectionRound inspection;
    PaperInspectionGraphic board;
    GameObject table;
    RectTransform receipt;
    CanvasGroup receiptInk;
    Text progress, feedback, reportText, payment, action;
    float landed;
    const string Inspect = "鼠标移过纸面，让斜光扫过每一处，再点右边的纸样。";

    internal static PaperInspectionView Create(Transform parent, Action close)
    {
        var root = new GameObject("府上验纸界面", typeof(RectTransform));
        root.transform.SetParent(parent, false);
        var view = root.AddComponent<PaperInspectionView>();
        view.Build(close);
        return view;
    }

    internal void Open(WorkshopOrder activeOrder, PaperInspectionRound activeInspection)
    {
        order = activeOrder;
        inspection = activeInspection;
        gameObject.SetActive(true);
        Refresh();
    }

    internal void Hide() => gameObject.SetActive(false);

    void Update()
    {
        if (inspection == null) return;
        if (inspection.Complete)
        {
            if (receiptInk.alpha < 1f) Settle();
            return;
        }
        if (Mouse.current == null) return;
        bool done = board.ScannedAcross;
        board.MoveLamp(Mouse.current.position.ReadValue());
        if (done != board.ScannedAcross)
            action.text = "已经扫过整张纸了。点右边最像的一张归档。";
    }

    void Settle()
    {
        float t = HandbookInk.ReduceMotion ? 1f : Mathf.Clamp01((Time.unscaledTime-landed)/.32f);
        float ease = 1f-(1f-t)*(1f-t)*(1f-t);
        receipt.anchoredPosition = Vector2.up * (28f*(1f-ease));
        receiptInk.alpha = ease;
        receiptInk.interactable = t >= .75f;
    }

    void Classify(Fault condition)
    {
        if (inspection == null || inspection.Complete) return;
        // Do not let a double-click file the next fresh sheet as well.
        if (board.Lamp < 0 && Mouse.current?.clickCount.ReadValue() > 1)
        {
            action.text = Inspect;
            return;
        }
        if (order.TryClassifyOfficialPaper(condition)) Refresh();
    }

    void Refresh()
    {
        table.SetActive(!inspection.Complete);
        receipt.gameObject.SetActive(inspection.Complete);
        if (inspection.Complete)
        {
            payment.text = $"+ {order.OfficialJobPay} 元";
            reportText.text = $"分对 {inspection.Correct} / {PaperInspectionRound.SheetCount} 张　·　每张 {WorkshopOrder.OfficialPaperPay} 元";
            landed = Time.unscaledTime;
            Settle();
            return;
        }

        progress.text = $"第 {inspection.Inspected + 1} / {PaperInspectionRound.SheetCount} 张";
        feedback.text = inspection.Inspected == 0 ? $"每分对一张，可得 {WorkshopOrder.OfficialPaperPay} 元。"
            : $"上一张是{PaperInspectionRound.Label(inspection.LastCondition)}。" +
              (inspection.LastCorrect ? $"分对了，记 {WorkshopOrder.OfficialPaperPay} 元。" : inspection.LastCondition switch {
                Fault.ThinSpot => "薄处透亮，边缘像一层淡雾。",
                Fault.Crease => "一道折痕，迎光的一侧亮，背光的一侧暗。",
                Fault.Pinholes => "纤维断开的地方会漏出一小点光。",
                _ => "平行的细纹是竹帘留下的。"
            });
        feedback.color = inspection.Inspected == 0 || !inspection.LastCorrect ? Desk.Ink : Desk.Jade;
        action.text = Inspect;
        board.LayPaper(inspection.Current);
    }

    void Build(Action close)
    {
        ConfigureOverlay(gameObject,140);
        EnsureEventSystem(transform);
        Transform plate = Desk.Table(transform,"验纸界面");
        var page = Region(plate,"验纸工作台",new Rect(0,0,1,1));
        table = page.gameObject;
        Label(page,"验纸标题","斜光验纸",new Rect(.045f,.84f,.36f,.102f),
            58,Desk.Ink,TextAnchor.MiddleLeft,true);
        progress = Label(page,"验纸进度","",new Rect(.69f,.85f,.265f,.079f),32,Desk.Ink,TextAnchor.MiddleRight);
        action = Label(page,"验纸手势",Inspect,new Rect(.045f,.744f,.91f,.065f),29,Desk.Ink,TextAnchor.MiddleLeft);
        board = Region(page,"斜光纸样",new Rect(.045f,.188f,.635f,.541f)).gameObject.AddComponent<PaperInspectionGraphic>();
        for(int i=0;i<Bins.Length;i++)
        {
            var condition = (Fault)i;
            string name = PaperInspectionRound.Label(condition);
            var bin = Desk.Action(page,"归档_"+name,"",new Rect(.704f,.609f-i*.14f,.251f,.12f),
                () => Classify(condition), sample:true,shelf:false);
            var strip = Region(bin.transform,"小样",new Rect(.046f,.192f,.23f,.616f)).gameObject.AddComponent<PaperInspectionGraphic>();
            strip.ShowSpecimen(condition);
            Label(bin.transform,"品类",name,new Rect(.33f,.45f,.62f,.43f),32,Desk.Ink,TextAnchor.MiddleLeft,true);
            Label(bin.transform,"特征",Bins[i],new Rect(.33f,.09f,.64f,.31f),23,Wood,TextAnchor.MiddleLeft);
        }
        feedback = Label(page,"验纸反馈","",new Rect(.045f,.039f,.7f,.073f),28,Desk.Ink,TextAnchor.MiddleLeft);
        Desk.Action(page,"离开验纸","回村里",new Rect(.794f,.039f,.161f,.073f),() => close());

        // Everything belonging to the previous sheet lives under page, including
        // the counter and its feedback. Only the stamped receipt remains.
        receipt = Desk.Note(plate,"府上验纸结算",new Rect(.236f,.177f,.528f,.626f));
        receiptInk = receipt.gameObject.AddComponent<CanvasGroup>();
        Label(receipt,"已结工钱","验纸工钱",new Rect(.13f,.721f,.74f,.13f),48,Desk.Ink,bold:true);
        payment = Label(receipt,"入账","",new Rect(.09f,.466f,.82f,.214f),88,Desk.Cinnabar,bold:true);
        reportText = Label(receipt,"验纸明细","",new Rect(.1f,.344f,.8f,.083f),30,Desk.Ink);
        Desk.Action(receipt,"收下回执","回村里",new Rect(.337f,.132f,.326f,.122f),() => close(),true);
        Desk.Seal(receipt,"结清",new Rect(.768f,.141f,.09f,.15f));
    }
}
