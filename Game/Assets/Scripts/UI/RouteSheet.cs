using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Stop = WorkshopJourney.Stop;
using Job = WorkshopJourney.Errand;

// Relief, place names and routing are separate layers. Feet and elevated
// roads share the same camera transform as the scenery behind them.
[DefaultExecutionOrder(420)]
[RequireComponent(typeof(CanvasRenderer))]
public sealed class RouteSheet : MaskableGraphic
{
    struct Pin
    {
        public Vector3 site;
        public string name;
        public Vector2 label;
    }

    readonly List<Pin> pins = new();
    readonly List<Text> letters = new();
    readonly List<Rect> used = new();
    readonly List<Vector3> path = new(72);
    RawImage paper;
    RectTransform mapArea;
    VillageAtlas atlas;
    VillageWayfinding streets;
    RoomFootpaths room;
    PlayerController actor;
    CharacterController body;
    DoorTransition[] doors;
    WorkshopJourney.Cue cue;
    Job job;
    Vector3 player, lastPosition, heading;
    Rect frame;
    bool house, dragging, following, ready;
    Vector2 focus, grab, lastSize, lastLabelFeet;
    float zoom;

    internal Vector3 Origin => player;
    internal Vector3 Destination => path.Count==0 ? player : path[path.Count-1];
    internal int RouteLength => path.Count;
    internal void StartRoute(Vector3 feet)
    {
        path.Clear();
        player = feet;
        path.Add(feet);
    }

    internal void Landmark(Vector3 position,string title) =>
        pins.Add(new Pin {site=position,name=title});

    internal void Travel(Vector3 step)
    {
        if (path.Count==1 || (path[path.Count-1]-step).sqrMagnitude>.001f) path.Add(step);
    }

    internal void Bind(RawImage view)
    {
        paper=view;
        mapArea=(RectTransform)view.transform.parent;
        atlas=new VillageAtlas(view);
        streets=FindFirstObjectByType<VillageWayfinding>();
        actor=FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
        body=actor ? actor.GetComponent<CharacterController>() : null;
        house=gameObject.scene.name==SceneTransitionState.HomeSceneName;
        if (!streets)
        {
            doors=FindObjectsByType<DoorTransition>(FindObjectsSortMode.None);
            room=new RoomFootpaths();
            room.Survey(actor,house);
        }
    }

    protected override void OnDestroy()
    {
        atlas?.Dispose();
        base.OnDestroy();
    }

    int roomGoal;
    void Room()
    {
        roomGoal=-1;
        void Mark(Transform t,string name,Stop station)
        {
            if (!t) return;
            if (cue.Place==station && job==Job.None) roomGoal=pins.Count;
            var point=t.position;
            point.y=.12f;
            Landmark(point,name);
        }
        if (house)
        {
            Mark(GameObject.Find("LivingFloor")?.transform,"堂屋",Stop.None);
            Mark(GameObject.Find("KitchenFloor")?.transform,"厨房",Stop.None);
            Mark(GameObject.Find("BedroomFloor")?.transform,"卧房",Stop.None);
        }
        else
        {
            Mark(FindFirstObjectByType<WorkshopComputer>()?.transform,"电脑",Stop.Computer);
            Mark(FindFirstObjectByType<BambooWorkbench>()?.transform,"篾竹",Stop.Bench);
            Mark(FindFirstObjectByType<WeavingStationTrigger>()?.transform,"编帘",Stop.Loom);
            Mark(FindFirstObjectByType<LacquerStationTrigger>()?.transform,"刷漆",Stop.Brush);
            Mark(FindFirstObjectByType<VermilionTrimStation>()?.transform,"包边",Stop.Edge);
            Mark(FindFirstObjectByType<DryingStationTrigger>()?.transform,"晾晒架",cue.Place==Stop.Wait ? Stop.Wait : Stop.Rack);
            Mark(FindFirstObjectByType<PatternStationTrigger>()?.transform,"纹样",Stop.Pattern);
            if (cue.Place==Stop.Ailin && WorkshopOrder.Current?.LessonPrepared==true)
                Mark(GameObject.Find("艾琳")?.transform,"艾琳",Stop.Ailin);
        }
        int exit=-1;
        float best=float.MaxValue;
        var preferred=WorkshopJourney.ExitFor(cue.Place,job,WorkshopOrder.Current?.LessonPrepared==true);
        foreach(var door in doors)
        {
            if (!door) continue;
            float d=door.TargetSpawnId==preferred ? -1 : (door.transform.position-player).sqrMagnitude;
            if (d<best) { best=d; exit=pins.Count; }
            var label=house ? door.TargetSpawnId switch
            {
                SceneTransitionState.SpawnHomeCourtyard => "回院子",
                SceneTransitionState.SpawnHomeExteriorEast => "东门",
                _ => "西门"
            } :
                WorkshopJourney.DoorName(door.TargetSpawnId);
            Mark(door.transform,label,Stop.None);
        }
        if (preferred!=null || roomGoal<0 && cue.Place!=Stop.Clock) roomGoal=exit;
        if (roomGoal>=0) room.Aim(pins[roomGoal].site);
    }

    Vector3 Feet => body && body.enabled ? new Vector3(actor.transform.position.x,body.bounds.min.y,actor.transform.position.z) :
        actor ? actor.transform.position : Vector3.zero;

    internal void Show(WorkshopJourney.Cue objective,Job target)
    {
        cue=objective;
        job=target;
        pins.Clear();
        player=Feet;
        atlas.Expose(streets,actor,house);
        if (streets) streets.Landmarks(this);
        else Room();
        ready=true;
        dragging=false;
        following=false;
        zoom=1;
        focus=new Vector2(.5f,.5f);
        FitPaper();
        Redraw(true);
    }

    internal void Recenter()
    {
        following=true;
        dragging=false;
        zoom=streets?2.12f:1.45f;
        Redraw(true);
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        Canvas.preWillRenderCanvases += FitBeforeRender;
    }

    // A target texture or a window resize can change the canvas after LateUpdate.
    // Fit the map and its pins to that same frame, including very tall Game views.
    void FitBeforeRender()
    {
        if (!ready || !actor || !paper || !mapArea) return;
        FitPaper();
        if (lastSize!=rectTransform.rect.size) Redraw(true);
    }

    void FitPaper()
    {
        var size=mapArea.rect.size;
        if (size.x<1 || size.y<1) return;
        var aspect=size.x/size.y;
        var inset=streets ? new Vector2(0f,Mathf.Max(0f,1-aspect)*.5f) : Vector2.zero;
        var surface=paper.rectTransform;
        if (surface.anchorMin==inset && surface.anchorMax==Vector2.one-inset) return;
        surface.anchorMin=inset;
        surface.anchorMax=Vector2.one-inset;
    }

    protected override void OnDisable()
    {
        Canvas.preWillRenderCanvases -= FitBeforeRender;
        ready=false;
        base.OnDisable();
    }

    Vector2 Project(Vector3 p) => (atlas.World(p)-frame.min)/frame.size;
    void LateUpdate()
    {
        if (!ready || !actor) return;
        bool changed=lastSize!=rectTransform.rect.size;
        var mouse=Mouse.current;
        if (mouse!=null && RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,mouse.position.ReadValue(),null,out var local))
        {
            Rect r=rectTransform.rect;
            Vector2 cursor=(local-r.min)/r.size;
            if (!mouse.leftButton.isPressed) dragging=false;
            if (r.Contains(local))
            {
                if (mouse.leftButton.wasPressedThisFrame) { dragging=true; grab=cursor; }
                float scroll=mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll)>.001f)
                {
                    float next=Mathf.Clamp(zoom*(scroll>0 ? 1.235f : 1/1.235f),1,3.4f);
                    focus=frame.center+Vector2.Scale(cursor-Vector2.one*.5f,frame.size)*(1-zoom/next);
                    zoom=next;
                    following=false;
                    changed=true;
                }
            }
            if (dragging && cursor!=grab)
            {
                focus-=Vector2.Scale(cursor-grab,frame.size);
                grab=cursor;
                following=false;
                changed=true;
            }
        }
        if (changed || lastPosition!=actor.transform.position || heading!=actor.transform.forward)
            Redraw(changed);
    }

    void Redraw(bool force)
    {
        if (!ready || !actor) return;
        var size=rectTransform.rect.size;
        if (size.x<1 || size.y<1) return;
        var feet=Feet;
        if (streets) streets.ProjectRoute(WorkshopOrder.Current,cue,job,this);
        else
        {
            StartRoute(feet);
            if (roomGoal>=0)
            {
                room.Trace(this,feet);
                Travel(pins[roomGoal].site);
            }
        }
        lastPosition=actor.transform.position;
        heading=actor.transform.forward;
        lastSize=size;
        Vector2 span=atlas.Frame(size.x/size.y)/zoom;
        if (following) focus=atlas.World(player);
        Vector2 half=span*.5f;
        focus.x=span.x>=1 ? .5f : Mathf.Clamp(focus.x,half.x,1-half.x);
        focus.y=span.y>=1 ? .5f : Mathf.Clamp(focus.y,half.y,1-half.y);
        Rect next=new(focus-half,span);
        bool relabel=force || next!=frame || (lastLabelFeet-new Vector2(player.x,player.z)).sqrMagnitude>1.2f;
        if(next!=frame)
        {
            frame=next;
            paper.uvRect=frame;
        }
        if (relabel)
        {
            lastLabelFeet=new Vector2(player.x,player.z);
            MakeLabels();
        }
        SetVerticesDirty();
    }

    static readonly Color32 Ink=new(29,42,37,255), Sun=new(255,222,133,255),
        Red=new(207,63,35,255), Jade=new(16,145,145,255), Paper=new(255,248,221,255);

    static readonly Vector2[] Directions =
    {
        Vector2.up, Vector2.down, Vector2.right, Vector2.left,
        new(1,1),new(-1,1),new(1,-1),new(-1,-1),new(0,2),new(0,-2)
    };
    void MakeLabels()
    {
        used.Clear();
        var size=rectTransform.rect.size;
        void Reserve(Vector3 p)
        {
            Vector2 pos=Vector2.Scale(Project(p),size);
            used.Add(new Rect(pos.x-20,pos.y-20,40,40));
        }
        Reserve(player);
        if(path.Count>1) Reserve(Destination);
        foreach (var site in pins) Reserve(site.site);
        for(int i=0;i<pins.Count;i++)
        {
            var pin=pins[i];
            if (i>=letters.Count)
            {
                var title=WorkshopStoryUI.Label(transform,"地名","",new Rect(),24,Paper,bold:true);
                var outline=title.gameObject.AddComponent<Outline>();
                outline.effectColor=new Color32(25,28,24,250);
                outline.effectDistance=new Vector2(1.65f,-1.65f);
                letters.Add(title);
            }
            var label=letters[i];
            var uv=Project(pin.site);
            bool visible=uv.x>0&&uv.y>0&&uv.x<1&&uv.y<1;
            label.gameObject.SetActive(visible);
            if (!visible) continue;
            if (label.text!=pin.name) label.text=pin.name;
            Vector2 box=new(26*pin.name.Length+16,40);
            float best=float.PositiveInfinity;
            Vector2 origin=Vector2.Scale(uv,size);
            foreach (var dir in Directions)
            {
                Vector2 center=origin+Vector2.Scale(dir,new Vector2(box.x*.5f+17,43));
                var area=new Rect(center-box*.5f,box);
                if (area.xMin<6||area.yMin<6||area.xMax>size.x-6||area.yMax>size.y-6) continue;
                float score=dir.sqrMagnitude;
                foreach(var prior in used) if (prior.Overlaps(area)) score+=10;
                if (score>=best) continue;
                best=score;
                pin.label=center/size;
            }
            if (best>=10)
            {
                label.gameObject.SetActive(false);
                continue;
            }
            pins[i]=pin;
            var rt=label.rectTransform;
            rt.anchorMin=rt.anchorMax=pin.label;
            rt.anchoredPosition=Vector2.zero;
            rt.sizeDelta=box;
            used.Add(new Rect(Vector2.Scale(pin.label,size)-box*.5f,box));
        }
        for(int i=pins.Count;i<letters.Count;i++) letters[i].gameObject.SetActive(false);
    }

    protected override void OnPopulateMesh(VertexHelper v)
    {
        v.Clear();
        var rect=rectTransform.rect;
        float w=rect.width,h=rect.height;
        if(w<1 || h<1 || !ready || frame.width<.001f) return;
        float scale = Mathf.Clamp(Mathf.Min(w/1080f,h/865f),.75f,1.23f);
        Vector2 P(Vector2 p) => rect.min + Vector2.Scale(rect.size,p);
        Vector2 At(Vector3 pt) => P(Project(pt));
        void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color32 tint)
        {
            int n=v.currentVertCount;
            v.AddVert(a,tint,Vector2.zero); v.AddVert(b,tint,Vector2.zero);
            v.AddVert(c,tint,Vector2.zero); v.AddVert(d,tint,Vector2.zero);
            v.AddTriangle(n,n+1,n+2); v.AddTriangle(n,n+2,n+3);
        }
        void Stroke(Vector2 a,Vector2 b,float width,Color32 tint)
        {
            Vector2 side=Vector2.Perpendicular(b-a).normalized * (width*.5f*scale);
            Quad(a-side,a+side,b+side,b-side,tint);
        }
        void Disc(Vector2 center,float radius,Color32 tint,float aspect=1)
        {
            float r=radius*scale;
            Vector2 a = center+Vector2.right*r;
            for (int i=1; i<=24; i++)
            {
                float t=i*Mathf.PI/12;
                Vector2 b = center + new Vector2(Mathf.Cos(t),Mathf.Sin(t)*aspect)*r;
                Quad(center,b,a,center,tint);
                a=b;
            }
        }
        void Lozenge(Vector2 c,float size,Color32 tone)
        {
            float d=size*scale;
            Quad(c+Vector2.up*d,c+Vector2.right*d,c-Vector2.up*d,c-Vector2.right*d,tone);
        }
        for(int i=0;i<pins.Count;i++)
        {
            var pin=pins[i];
            Vector2 site=At(pin.site);
            if (!rect.Contains(site)) continue;
            if (letters[i].gameObject.activeSelf)
            {
                var offset=P(pin.label)-site;
                Stroke(site,site+offset*.55f,1.5f,new Color32(28,35,30,165));
            }
            Disc(site,6.5f,Ink);
            Disc(site,4.5f,Paper);
        }
        // A dark keyline keeps the route legible on stone as well as bamboo.
        if (path.Count>1)
        {
            for(int pass=0;pass<2;pass++)
            {
                float width=pass==0?8:4.3f;
                Color32 color=pass==0?new Color32(52,37,22,211):Sun;
                for(int i=1;i<path.Count;i++)
                {
                    Vector2 a=At(path[i-1]),b=At(path[i]);
                    Stroke(a,b,width,color);
                    if (i>1) Disc(a,width*.51f,color);
                }
            }
            var end=At(Destination);
            Lozenge(end,23,Ink);
            Lozenge(end,20,Paper);
            Lozenge(end,17,Red);
            Lozenge(end,6,Paper);
        }
        var here=At(player);
        var dir=(At(player+heading)-here).normalized;
        var wing=Vector2.Perpendicular(dir)*11*scale;
        var nose=here+dir*31*scale;
        var root=here+dir*10*scale;
        Disc(here,24,new Color32(30,89,76,113));
        Quad(root-wing,nose,nose,root+wing,Ink);
        Quad(root-.8f*wing,nose-dir*4*scale,nose-dir*4*scale,root+.8f*wing,Paper);
        Disc(here,17,Ink);
        Disc(here,14,Paper);
        Disc(here,11,Jade);
        Disc(here,4,Paper);
    }
}
