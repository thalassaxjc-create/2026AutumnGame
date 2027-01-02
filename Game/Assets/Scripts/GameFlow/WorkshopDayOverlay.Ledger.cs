using UnityEngine;
using UnityEngine.UI;
using static WorkshopStoryUI;

/// <summary>The left leaf stays open while the player chooses what to leave behind.</summary>
public sealed partial class WorkshopDayOverlay
{
    RectTransform ledger, leaf;
    Button mainAction;
    float pageTurn;
    CanvasGroup paperInk;

    void PrepareLedger(WorkshopOrder.DaySettlement record)
    {
        ledger = Panel(report.transform,"日账",new Rect(.126f,.104f,.748f,.792f),Paper).rectTransform;
        var shade = Panel(ledger,"书影",new Rect(.006f,-.012f,1,1),new Color32(25,15,10,127));
        shade.transform.SetAsFirstSibling();
        var paperFace = Region(ledger,"宣纸内页",new Rect(0,0,1,1)).gameObject.AddComponent<BambooPaperGraphic>();
        paperFace.Kind = BambooPaperGraphic.Material.Paper;
        paperFace.raycastTarget = false;
        paperInk = ledger.gameObject.AddComponent<CanvasGroup>();
        Panel(ledger,"内页折影",new Rect(.35f,0,.009f,1),new Color32(74,46,22,24));
        Panel(ledger,"透光",new Rect(.359f,0,.004f,1),new Color32(255,248,209,119));
        Region(ledger,"河湾小景",new Rect(.35f,0,.65f,.27f)).gameObject.AddComponent<RiverImpression>().raycastTarget=false;
        CraftDeskGraphic.Seal(ledger,"归篾",new Rect(.884f,.836f,.052f,.087f));
        leaf = Region(ledger,"封里",new Rect(0,0,.35f,1));
        Panel(leaf,"封皮",new Rect(0,0,1,1),new Color32(31,65,54,255));
        DialogueInk.Back(leaf,"松烟").transform.SetAsLastSibling();
        Panel(leaf,"绫面",new Rect(.018f,.015f,.964f,.97f),new Color32(17,45,39,135));
        var gold = new Color32(221,178,105,180);
        Panel(leaf,"金线",new Rect(.968f,.026f,.003f,.948f),gold);
        Panel(leaf,"左线",new Rect(.028f,.026f,.003f,.948f),gold);
        Label(leaf,"册名","河 湾    ·    工 坊 账",new Rect(.10f,.855f,.80f,.067f),27,DialogueInk.Gold,bold:true);
        bool paper = record.Day == WorkshopOrder.LastStoryDay && order.PaperLesson && order.TaughtLesson.HasValue;
        bool goods = order.Deliveries.Count > 0;
        if (goods || paper)
        {
            var sample = paper ? WorkshopOrder.SampleAt(order.SelectedSample) :
                order.Deliveries[order.Deliveries.Count-1].Style;
            var mount = CraftDeskGraphic.Note(leaf,"样笺",new Rect(.108f,.505f,.784f,.32f));
            mount.localRotation = Quaternion.Euler(0,0,-2);
            var swatch = CraftDeskGraphic.Cloth(mount, "留样", new Rect(.062f,.095f,.876f,.81f));
            swatch.raycastTarget=false;
            swatch.Show(sample.Pattern,isSample:true,showGuide:false,finish:sample.Edge);
            Label(leaf,"样名",(paper ? "捞纸示范  ·  " : "") + sample.Name,new Rect(.09f,.435f,.82f,.064f),26,DialogueInk.Ivory);
        }
        else
        {
            HudArtwork.Art(leaf,"七坨头像",new Rect(.28f,.535f,.44f,.255f));
            Label(leaf,"歇工","先把手里的活放一放",new Rect(.07f,.435f,.86f,.064f),25,DialogueInk.Ivory);
        }
        Panel(leaf,"断行",new Rect(.239f,.396f,.522f,.002f),gold);
        Label(leaf,"净收","今日净收入",new Rect(.09f,.274f,.82f,.075f),29,DialogueInk.Ivory);
        Label(leaf,"金额",$"{record.PlayerIncome:+0;-0;0} 元",new Rect(.09f,.134f,.82f,.132f),57,DialogueInk.Gold,bold:true);
        Panel(ledger,"账眉",new Rect(.414f,.802f,.524f,.002f),gold);
        Panel(ledger,"账眉引",new Rect(.414f,.802f,.076f,.005f),HandbookInk.Red);
        reportTitle=Label(ledger,"标题","",new Rect(.414f,.826f,.451f,.114f),47,Ink,TextAnchor.MiddleLeft,true);
        reportRows=Label(ledger,"明细","",new Rect(.414f,.235f,.525f,.541f),30,Ink,TextAnchor.MiddleLeft);
        reportRows.lineSpacing=1.26f;
        mainAction=Button(ledger,"收工","确认收工",new Rect(.495f,.099f,.365f,.096f),Green,29,LeaveReport);
        DialogueInk.Style(mainAction);
        reportAction=mainAction.GetComponentInChildren<Text>();
        alternateAction=Button(ledger,"另一个选择","",new Rect(.681f,.099f,.294f,.096f),Wood,26,()=>ChooseEnding(false));
        DialogueInk.Style(alternateAction);
        alternateAction.gameObject.SetActive(false);
        BeginPage(false);
    }

    void BeginPage(bool choosing)
    {
        pageTurn = Time.unscaledTime;
        alternateAction.gameObject.SetActive(choosing);
        var slot = (RectTransform)mainAction.transform;
        slot.anchorMin = new Vector2(choosing ? .379f : .495f, .099f);
        slot.anchorMax = new Vector2(choosing ? .665f : .860f, .195f);
        AnimateLedger();
    }

    void AnimateLedger()
    {
        if (!paperInk || paperInk.alpha >= 1f && Time.unscaledTime-pageTurn > .25f) return;
        float t = HandbookInk.ReduceMotion ? 1 : Mathf.SmoothStep(0,1,(Time.unscaledTime-pageTurn)*5f);
        ledger.anchoredPosition = Vector2.down * (12*(1-t));
        paperInk.alpha = .72f + .28f*t;
        paperInk.interactable = t > .82f;
    }

    void OpenLastLeaf(bool stay)
    {
        Texture photo = stay ? Resources.Load<Texture2D>("IntroCG/Stay") : null;
        if (!stay)
        {
            var opening=Resources.Load<IntroCGSettings>("IntroCG/Opening");
            if (opening != null && opening.lines?.Length>0)
                photo=opening.lines[opening.lines.Length-1]?.picture;
        }
        BeginPage(false);
        reportRows.lineSpacing=1.37f;
        reportRows.fontSize=reportRows.resizeTextMaxSize=32;
        if (!photo) return;
        ledger.Find("河湾小景").gameObject.SetActive(false);
        ledger.anchorMin=new Vector2(.042f,.065f);
        ledger.anchorMax=new Vector2(.958f,.935f);
        leaf.gameObject.SetActive(false);
        var art=Region(ledger,"五日回望",new Rect(0,0,.495f,1));
        var picture=art.gameObject.AddComponent<RawImage>();
        picture.raycastTarget=false;
        picture.texture=photo;
        // The train drawing has empty space on the right for opening captions.
        // Fit the illustrated section without squashing the character or obscuring her face.
        Canvas.ForceUpdateCanvases();
        float sourceWidth=stay ? 1f : .625f;
        float ratio=art.rect.width / Mathf.Max(art.rect.height,1f) * photo.height / photo.width;
        float w=Mathf.Min(ratio,sourceWidth), h=w/Mathf.Max(.001f,ratio);
        picture.uvRect=new Rect((sourceWidth-w)*(stay ? .38f : .33f),(1-h)*.43f,w,h);
        Panel(ledger,"纸脊",new Rect(.495f,0,.006f,1),HandbookInk.Moss);
        foreach (var name in new[]{"账眉","账眉引"})
        {
            var line=(RectTransform)ledger.Find(name);
            line.anchorMin=new Vector2(.551f,.802f);
            if (name=="账眉引") line.anchorMax=new Vector2(.628f,.807f);
        }
        reportTitle.rectTransform.anchorMin=new Vector2(.551f,.826f);
        reportRows.rectTransform.anchorMin=new Vector2(.551f,.245f);
        var button=(RectTransform)mainAction.transform;
        button.anchorMin = new Vector2(.6f,.099f);
        button.anchorMax = new Vector2(.9f,.195f);
    }
}
