using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static WorkshopStoryUI;

// A miniature stage above the actual market, owned by the NPC dialogue. No world objects move.
internal sealed class StreetScuffle
{
    readonly RectTransform root, lane, hero, rival, dust, warning;
    readonly NorthStreetActorGraphic student, vendor;
    GameObject leaveSheet;
    internal bool ConsideringExit => leaveSheet && leaveSheet.activeSelf;
    readonly Text clock, crowd, prompt, meter, health, otherHealth, flash;
    readonly Color red = new Color32(155,57,37,255);
    readonly Color gold = new Color32(246,198,96,255);
    readonly RectTransform strikeBar;
    readonly GameObject instructions;
    int firstFrame;
    internal bool Reading => instructions.activeSelf;
    static readonly string[] OpeningTimes = OpeningCaptions();

    static string[] OpeningCaptions()
    {
        var labels = new string[18];
        for (int i=0;i<labels.Length;i++) labels[i] = $"J  还手   ·   还剩 {i/10f:0.0} 秒";
        return labels;
    }
    float telegraph, buffered;
    bool lastMoment;
    float remaining, windup, recovery, punch, sidestep, dodgeCooldown, onHit, shout, delay;
    int hp, patience, stars, seconds, swings;
    Vector2 me, him, aim;
    bool charged, walking;
    internal bool Playing => root.gameObject.activeSelf;
    internal bool Won => patience <= 0;

    internal StreetScuffle(Transform parent)
    {
        root = Panel(parent,"北街过招",new Rect(0,0,1,1),new Color32(46,36,29,255),true).rectTransform;
        var stage = Panel(root,"北街茶市",new Rect(.055f,.10f,.89f,.82f),Paper).rectTransform;
        Label(stage,"标题","北 街 过 招",new Rect(.36f,.86f,.28f,.12f),55,Ink,bold:true);
        health = Label(stage,"我","",new Rect(.05f,.88f,.30f,.07f),32,Green,bold:true);
        otherHealth = Label(stage,"阿旺","",new Rect(.65f,.88f,.30f,.07f),32,red,bold:true);
        var street = Panel(stage,"北街",new Rect(.02f,.20f,.96f,.64f),new Color32(195,162,118,255)).rectTransform;
        var scene = Region(street,"茶市街景",new Rect(0,0,1,1)).gameObject.AddComponent<RawImage>();
        scene.texture = Resources.Load<Texture2D>("StreetVisitors/NorthStreet");
        scene.raycastTarget = false;
        var watchers = Region(street,"茶客",new Rect(.247f,.807f,.506f,.142f));
        DialogueInk.Back(watchers,"茶客留声");
        crowd=Label(watchers, "起哄","",new Rect(.04f,.06f,.92f,.88f),31,Paper,bold:true);
        foreach (var guest in new[] { ("七坨头像",.182f), ("小皮头像",.745f) })
            HudArtwork.Art(street,guest.Item1,new Rect(guest.Item2,.783f,.073f,.193f));
        lane=Region(street,"街面",new Rect(.10f,.15f,.80f,.42f));
        warning=Panel(lane,"落点",new Rect(0,0,.27f,.818f),new Color(1,.26f,.12f,.22f)).rectTransform;
        strikeBar=Panel(warning,"逼近",new Rect(0,0,1,.062f),red).rectTransform;
        Panel(warning,"侧身时机",new Rect(.755f,0,.245f,.063f),new Color32(255,211,100,201));
        Label(warning,"预警","当心！",new Rect(0,0,1,1),28,red,bold:true);
        hero=Figure("大学生", out student);
        rival=Figure("阿旺", out vendor);
        dust=Region(lane,"扬尘",new Rect(0,0,.16f,.42f));
        for(int i=0;i<8;i++)
        {
            var ray=Panel(dust,"星芒",new Rect(.46f,.12f,.07f,.76f),i%2==0?gold:Paper);
            ray.transform.localRotation=Quaternion.Euler(0,0,i*22.5f);
        }
        flash=Label(dust,"拟声","啪",new Rect(0,.12f,1,.88f),52,red,bold:true);
        meter=Label(stage,"气势","",new Rect(.025f,.11f,.36f,.085f),28,red,bold:true);
        clock=Label(stage,"时间","",new Rect(.42f,.11f,.16f,.085f),36,Ink,bold:true);
        prompt=Label(stage,"提示","",new Rect(.60f,.11f,.38f,.085f),28,Green,bold:true);
        Label(stage,"操作","WASD 走位    J 还手    K 闪身    满星按空格叫七坨    Esc 暂停",
            new Rect(.025f,.01f,.95f,.09f),28,Ink);
        instructions = BuildBriefing();
    }

    GameObject BuildBriefing()
    {
        var shade = Panel(root,"过招前 · 王老板支招",new Rect(0,0,1,1),new Color32(13,24,20,179),true);
        var click = shade.gameObject.AddComponent<PointerButton>();
        click.navigation = new Navigation { mode=Navigation.Mode.None };
        click.transition = Selectable.Transition.None;
        click.targetGraphic = shade;
        click.onClick.AddListener(Begin);
        var bubble = Region(shade.transform,"茶摊前",new Rect(.16f,.142f,.68f,.716f));
        DialogueInk.Back(bubble,"街坊笺");
        HudArtwork.Art(bubble,"七坨头像",new Rect(.095f,.702f,.126f,.204f));
        Label(bubble,"标题","北街过招   ·   夺回回执",new Rect(.247f,.787f,.67f,.117f),45,DialogueInk.Gold,TextAnchor.MiddleLeft,true);
        Label(bubble,"胜负","40 秒内打掉阿旺的五颗红点，守住自己的绿点。",new Rect(.247f,.686f,.67f,.088f),28,DialogueInk.Ivory,TextAnchor.MiddleLeft);
        Panel(bubble,"金线",new Rect(.09f,.645f,.82f,.002f),new Color32(241,204,132,114));
        Row(.513f,"W A S D","走位，别离阿旺太远。");
        Row(.398f,"K   闪身","脚下红条满时他会出拳。提前闪开，踩准金段多得一星。");
        Row(.283f,"J   还手","他扑空后，趁倒计时还没结束，靠近出拳。每轮还手一次。");
        Row(.168f,"空格","闪开或还手都能攒星。攒满三颗，叫七坨来帮忙。");
        Label(bubble,"开始","点击开始",new Rect(.25f,.042f,.5f,.098f),31,DialogueInk.Gold,bold:true);
        return shade.gameObject;

        void Row(float y,string key,string text)
        {
            Label(bubble,"招式",key,new Rect(.067f,y,.18f,.105f),29,DialogueInk.Gold,bold:true);
            Label(bubble,"说明",text,new Rect(.25f,y,.675f,.105f),27,DialogueInk.Ivory,TextAnchor.MiddleLeft);
        }
    }

    void Begin()
    {
        if (!Reading || ConsideringExit) return;
        firstFrame = Time.frameCount;
        instructions.SetActive(false);
    }

    RectTransform Figure(string role, out NorthStreetActorGraphic drawing)
    {
        var actor = Region(lane, role, new Rect(0, 0, .192f, .94f));
        drawing = actor.gameObject.AddComponent<NorthStreetActorGraphic>();
        return actor;
    }

    static void Place(RectTransform item, Vector2 center)
    {
        Vector2 half=(item.anchorMax-item.anchorMin)*.5f;
        item.anchorMin=center-half;
        item.anchorMax=center+half;
        item.anchoredPosition=Vector2.zero;
    }

    internal void Start(bool knowsReview)
    {
        root.gameObject.SetActive(true);
        instructions.SetActive(true);
        me=new Vector2(.27f,.5f);
        him=new Vector2(.72f,.5f);
        hp=5; patience=10; swings=seconds=0;
        stars=knowsReview ? 1 : 0;
        walking = charged = lastMoment = false;
        buffered = 0;
        remaining=40;
        windup=recovery=punch=sidestep=dodgeCooldown=onHit=shout=0;
        delay=1.7f;
        warning.gameObject.SetActive(false);
        dust.gameObject.SetActive(false);
        crowd.text=knowsReview ? "七坨认出了你写的好评，先来助阵！气势 +1" :
                "王老板：看准红框闪开，等他扑空再还手！";
        Paint();
    }

    internal void Hide()
    {
        if (leaveSheet) leaveSheet.SetActive(false);
        root.gameObject.SetActive(false);
    }

    internal void ToggleExit(UnityEngine.Events.UnityAction leave)
    {
        if (leaveSheet)
        {
            leaveSheet.SetActive(!ConsideringExit);
            return;
        }
        leaveSheet=Panel(root,"暂离北街",new Rect(0,0,1,1), new Color32(11,17,16,154),true).gameObject;
        var box=Region(leaveSheet.transform,"歇口气",new Rect(.264f,.35f,.472f,.3f));
        DialogueInk.Back(box,"街影");
        Label(box,"标题","先退开一步？",new Rect(.075f,.659f,.85f,.186f),40,DialogueInk.Gold,bold:true);
        Label(box,"离开后果","现在走，阿旺就跑了。回执和跑腿费都拿不到。",new Rect(.05f,.427f,.9f,.186f),26,DialogueInk.Ivory);
        var stay=Button(box,"继续过招","继续   Esc",new Rect(.115f,.145f,.34f,.188f),Green,25,
            ()=>leaveSheet.SetActive(false));
        var quit=Button(box,"放弃过招","就此离开",new Rect(.545f,.145f,.34f,.188f),Wood,25,leave);
        DialogueInk.Style(stay,true);
        DialogueInk.Style(quit,false);
    }

    static float Range(Vector2 delta) => new Vector2(delta.x,delta.y*.33f).magnitude;
    void Burst(Vector2 here,string text)
    {
        Place(dust,here+Vector2.up*.27f);
        dust.gameObject.SetActive(true);
        flash.text=text;
        shout=.34f;
    }

    internal bool Tick(float dt)
    {
        if (Reading || ConsideringExit || firstFrame == Time.frameCount) return false;
        var k=Keyboard.current;
        if(k==null) return false;
        remaining-=dt;
        buffered -= dt;
        if (k.jKey.wasPressedThisFrame) buffered = .115f;
        punch-=dt; sidestep-=dt; dodgeCooldown-=dt; recovery-=dt; onHit-=dt; shout-=dt; delay-=dt;
        Vector2 input=new((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),
            (k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
        if(k.kKey.wasPressedThisFrame && dodgeCooldown<=0)
        {
            lastMoment = windup > 0 && windup <= telegraph * .245f && Range(me-aim)<.135f;
            sidestep=.43f;
            dodgeCooldown=1.05f;
            // One tap clears the telegraphed area, even if the invulnerable frames end first.
            me.y += (input.y != 0 ? input.y : me.y > .5f ? -1 : 1) * .435f;
        }
        walking = input.sqrMagnitude > 0;
        me+=Vector2.Scale(input.normalized,new Vector2(.40f,1.35f))*dt;
        me.x=Mathf.Clamp(me.x,0,1); me.y=Mathf.Clamp01(me.y);
        float facing=him.x>=me.x?1:-1;
        if(windup>0)
        {
            windup-=dt;
            strikeBar.anchorMax = new Vector2(1-Mathf.Clamp01(windup/telegraph),.062f);
            if(windup<=0)
            {
                warning.gameObject.SetActive(false);
                recovery=lastMoment ? 1.67f : 1.38f;
                delay=1.65f;
                if(sidestep<=0 && Range(me-aim)<.135f)
                {
                    hp--;
                    onHit=.32f;
                    Burst(me,"哎哟");
                    crowd.text="小皮：按 K 躲啊！现在靠近按 J 还手！";
                }
                else
                {
                    stars=Mathf.Min(3,stars+(lastMoment?2:1));
                    Burst(aim,lastMoment?"巧闪":"扑空");
                    crowd.text=lastMoment?"王老板：好险！趁他没站稳！":"七坨：汪！    王老板：趁现在！";
                }
                charged=false;
            }
        }
        else if(recovery<=0)
        {
            him=Vector2.MoveTowards(him,me+Vector2.right*(facing*.106f),dt*.49f);
            if(delay<0 && Range(me-him)<.165f)
            {
                aim=me;
                telegraph = swings < 2 ? .96f : swings % 3 == 0 ? .83f : .69f;
                swings++;
                windup=telegraph;
                lastMoment=false;
                strikeBar.anchorMax=new Vector2(0,.062f);
                warning.gameObject.SetActive(true);
                Place(warning,aim);
                crowd.text="阿旺：回执在我这儿，来拿呀！";
            }
        }
        if(buffered>0 && punch<=0 && sidestep<=0 && (windup<=0 || windup>.115f))
        {
            buffered=0;
            punch=.34f;
            if(Range(him-me)>.20f) crowd.text="王老板：再走近一点！";
            else if(recovery<=0) { Burst(him,"挡"); crowd.text="小皮：等他扑空，才能拿回回执！"; }
            else if(!charged)
            {
                charged=true;
                patience-=2;
                stars=Mathf.Min(3,stars+1);
                Burst(him,"啪");
                crowd.text=stars==3?"七坨：汪汪汪！按空格！":"围观村民：好！再来！";
            }
        }
        if(k.spaceKey.wasPressedThisFrame && stars==3)
        {
            stars=0; patience-=2;
            Burst(him,"汪！");
            crowd.text="七坨叼住了回执，阿旺慌了！";
        }
        Paint();
        return Won || hp<=0 || remaining<=0;
    }

    void Paint()
    {
        float face=him.x>=me.x?1:-1;
        hero.localScale = new Vector3(face,1,1);
        rival.localScale = new Vector3(-face,1,1);
        Place(hero,me+Vector2.up*(.28f+(sidestep>0?.20f:0)));
        Place(rival,him+Vector2.up*.28f);
        bool still = HandbookInk.ReduceMotion;
        hero.localRotation=still ? Quaternion.identity : Quaternion.Euler(0,0,(onHit>0?24:punch>.15f?-14:0)*face);
        rival.localRotation=still ? Quaternion.identity : Quaternion.Euler(0,0,(windup>0?-16:recovery>1f?17:0)*face);
        float stride = Mathf.Sin(remaining * 13f);
        student.Pose(true, Mathf.Sin(Mathf.Max(0, punch) * Mathf.PI / .34f),
            sidestep > 0 ? 1 : walking ? stride : stride * .12f, onHit > 0);
        vendor.Pose(false, Mathf.Clamp01((recovery - 1.06f) * 5f),
            windup <= 0 && recovery <= 0 && Range(me-him) > .12f ? stride : .14f * stride,
            charged && recovery > .35f);
        if(shout<=0) dust.gameObject.SetActive(false);
        else dust.localScale=Vector3.one*(still?1:1+shout);
        int now=Mathf.CeilToInt(remaining);
        if(seconds!=now) { seconds=now; clock.text=now+" 秒"; }
        health.text=hp switch {5=>"我   ● ● ● ● ●",4=>"我   ● ● ● ●",3=>"我   ● ● ●",2=>"我   ● ●",1=>"我   ●",_=>"我   0"};
        otherHealth.text=patience switch {10=>"阿旺   ● ● ● ● ●",8=>"阿旺   ● ● ● ●",6=>"阿旺   ● ● ●",4=>"阿旺   ● ●",2=>"阿旺   ●",_=>"阿旺   0"};
        meter.text=stars switch {3=>"七坨助阵  ★★★  空格",2=>"气势  ★★☆",1=>"气势  ★☆☆",_=>"气势  ☆☆☆"};
        bool ready = recovery>0 && !charged;
        prompt.text=windup>0?(dodgeCooldown>0?"离开红框":windup<=telegraph*.245f?"现在巧闪  K":"红条满前按 K 闪身"):
            ready?(Range(him-me)>.20f?"再靠近一点":OpeningTimes[Mathf.Clamp(Mathf.CeilToInt(recovery*10),1,17)]):
            stars==3?"空格  ·  叫七坨":charged && recovery>0?"已还手，准备下一招":"等他出手，红条入金时闪身";
    }
}
