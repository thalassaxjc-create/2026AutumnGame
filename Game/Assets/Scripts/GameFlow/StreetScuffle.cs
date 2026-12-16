using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static WorkshopStoryUI;

// A miniature stage above the actual market, owned by the NPC dialogue. No world objects move.
internal sealed class StreetScuffle
{
    readonly RectTransform root, lane, hero, rival, dust, warning;
    readonly NorthStreetActorGraphic student, vendor;
    readonly Text clock, crowd, prompt, meter, health, otherHealth, flash;
    readonly Color red = new Color32(155,57,37,255);
    readonly Color gold = new Color32(246,198,96,255);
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
        for (int i=0;i<24;i++)
            Panel(street,"茶棚",new Rect(i/24f,.78f,.042f,.22f),i%2==0 ? red : new Color32(253,217,148,255));
        for (int i=0;i<48;i++)
            Panel(street,"青石街",new Rect(i%12/12f,i/12*.194f,.0829f,.193f),
                Color.Lerp(new Color32(195,172,138,255),Paper,.13f+.082f*(i*7%5)));
        foreach (var guest in new[] { ("七坨头像",.02f), ("小皮头像",.82f) })
            WorkshopHudV2.Art(street,guest.Item1,new Rect(guest.Item2,.63f,.16f,.34f));
        crowd=Label(Panel(street,"茶客",new Rect(.185f,.788f,.63f,.185f),Ink).transform,
            "起哄","",new Rect(.01f,.05f,.98f,.9f),34,Paper,bold:true);
        lane=Region(street,"街面",new Rect(.10f,.15f,.80f,.42f));
        warning=Panel(lane,"落点",new Rect(0,0,.20f,.40f),new Color(1,.26f,.12f,.32f)).rectTransform;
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
        Label(stage,"操作","WASD 走位    J 出拳    K 闪避    满星按空格叫七坨    Esc 离场",
            new Rect(.025f,.01f,.95f,.09f),30,Ink);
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

    internal void Start()
    {
        root.gameObject.SetActive(true);
        me=new Vector2(.27f,.5f);
        him=new Vector2(.72f,.5f);
        hp=5; patience=10; stars=swings=seconds=0;
        walking = charged = false;
        remaining=40;
        windup=recovery=punch=sidestep=dodgeCooldown=onHit=shout=0;
        delay=1.7f;
        warning.gameObject.SetActive(false);
        dust.gameObject.SetActive(false);
        crowd.text="王老板：看准红框闪开，等他扑空再还手！";
        Paint();
    }

    internal void Hide()=>root.gameObject.SetActive(false);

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
        var k=Keyboard.current;
        if(k==null) return false;
        remaining-=dt;
        punch-=dt; sidestep-=dt; dodgeCooldown-=dt; recovery-=dt; onHit-=dt; shout-=dt; delay-=dt;
        Vector2 input=new((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),
            (k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
        if(k.kKey.wasPressedThisFrame && dodgeCooldown<=0)
        {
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
            if(windup<=0)
            {
                warning.gameObject.SetActive(false);
                recovery=1.38f;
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
                    stars=Mathf.Min(3,stars+1);
                    Burst(aim,"扑空");
                    crowd.text="七坨：汪！    王老板：趁现在！";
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
                windup=swings++<2?.96f:.69f;
                warning.gameObject.SetActive(true);
                Place(warning,aim);
                crowd.text="阿旺：回执在我这儿，来拿呀！";
            }
        }
        if(k.jKey.wasPressedThisFrame && punch<=0 && sidestep<=0)
        {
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
        hero.localRotation=Quaternion.Euler(0,0,(onHit>0?24:punch>.15f?-14:0)*face);
        rival.localRotation=Quaternion.Euler(0,0,(windup>0?-16:recovery>1f?17:0)*face);
        float stride = Mathf.Sin(remaining * 13f);
        student.Pose(true, Mathf.Sin(Mathf.Max(0, punch) * Mathf.PI / .34f),
            sidestep > 0 ? 1 : walking ? stride : stride * .12f, onHit > 0);
        vendor.Pose(false, Mathf.Clamp01((recovery - 1.06f) * 5f),
            windup <= 0 && recovery <= 0 && Range(me-him) > .12f ? stride : .14f * stride,
            charged && recovery > .35f);
        if(shout<=0) dust.gameObject.SetActive(false);
        else dust.localScale=Vector3.one*(1+shout);
        int now=Mathf.CeilToInt(remaining);
        if(seconds!=now) { seconds=now; clock.text=now+" 秒"; }
        health.text=hp switch {5=>"我   ● ● ● ● ●",4=>"我   ● ● ● ●",3=>"我   ● ● ●",2=>"我   ● ●",1=>"我   ●",_=>"我   0"};
        otherHealth.text=patience switch {10=>"阿旺   ● ● ● ● ●",8=>"阿旺   ● ● ● ●",6=>"阿旺   ● ● ●",4=>"阿旺   ● ●",2=>"阿旺   ●",_=>"阿旺   0"};
        meter.text=stars switch {3=>"七坨助阵  ★★★  空格",2=>"气势  ★★☆",1=>"气势  ★☆☆",_=>"气势  ☆☆☆"};
        prompt.text=windup>0?"快闪开  K":recovery>0&&!charged?"靠近还手  J":"留意脚下红框";
    }
}
