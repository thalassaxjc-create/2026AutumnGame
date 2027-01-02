using UnityEngine;

// A small, scene-bound reverse flood fill. Stations are solid, so approach
// the closest open spot and reserve the last few centimetres for the pin.
internal sealed class RoomFootpaths
{
    const float Pitch=.42f;
    const int Side=89, Cells=Side*Side;
    readonly Collider[] overlap=new Collider[12];
    readonly bool[] open = new bool[Cells];
    readonly int[] next = new int[Cells], queue=new int[Cells];
    static readonly int[] Neighbours={1,-1,Side,-Side,Side+1,Side-1,1-Side,-1-Side};
    Vector3 target;

    static Vector3 Point(int i) => new((i%Side-Side/2)*Pitch,.045f,(i/Side-Side/2)*Pitch);
    static int Cell(Vector3 p) => (Mathf.RoundToInt(p.z/Pitch)+Side/2)*Side + Mathf.RoundToInt(p.x/Pitch)+Side/2;
    internal void Survey(PlayerController actor,bool house)
    {
        var controller=actor ? actor.GetComponent<CharacterController>() : null;
        float radius=controller ? Mathf.Clamp(controller.radius,.25f,.54f) : .34f;
        for(int i=0;i<Cells;i++)
        {
            open[i]=false;
            Vector3 p=Point(i);
            bool floor=house ? Mathf.Abs(p.x)<9 && Mathf.Abs(p.z)<7 ||
                Mathf.Abs(p.x)<6 && p.z>=7 && p.z<15 ||
                Mathf.Abs(p.x+2)<5 && p.z<=-7 && p.z>-18 :
                Mathf.Abs(p.x)<15 && Mathf.Abs(p.z)<10;
            if(!floor) continue;
            int hits=Physics.OverlapCapsuleNonAlloc(p+Vector3.up*(radius+.1f),p+Vector3.up*1.25f,
                radius,overlap,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            bool blocked=false;
            for (int j=0;j<hits;j++)
                if (overlap[j]!=controller && (!actor || !overlap[j].transform.IsChildOf(actor.transform)))
                {
                    blocked=true;
                    break;
                }
            open[i]=!blocked;
        }
    }

    internal void Aim(Vector3 pin)
    {
        pin.y=.045f;
        target=pin;
        float best=9f;
        for (int i=0;i<Cells;i++)
        {
            next[i]=-1;
            if(open[i]) best=Mathf.Min(best,(Point(i)-pin).sqrMagnitude);
        }
        if(best>=9f) return;
        // A long station can be used from either side. Seed every reachable
        // approach, otherwise a rounding difference can send us around it.
        float reach=Mathf.Max(1.25f,Mathf.Sqrt(best)+.45f);
        int tail=0;
        for (int i=0;i<Cells;i++)
        {
            if(!open[i] || (Point(i)-pin).sqrMagnitude>reach*reach) continue;
            next[i]=i;
            queue[tail++]=i;
        }
        for (int head=0;head<tail;head++)
        {
            int from=queue[head];
            foreach (int delta in Neighbours)
            {
                int j=from+delta;
                if(j<0 || j>=Cells || !open[j] || next[j]!=-1) continue;
                if (Mathf.Abs(delta)>1 && Mathf.Abs(delta)!=Side &&
                    (!open[from+Mathf.Clamp(delta,-1,1)*Side] || !open[from+(j%Side-from%Side)])) continue;
                next[j]=from;
                queue[tail++]=j;
            }
        }
    }

    internal void Trace(RouteSheet page,Vector3 feet)
    {
        if ((new Vector3(feet.x,.045f,feet.z)-target).sqrMagnitude<1.8f*1.8f) return;
        int start=Cell(feet);
        if(start<0 || start>=Cells) return;
        if(next[start]<0)
        {
            foreach(int delta in Neighbours)
            {
                int sample=start+delta;
                if(sample<0 || sample>=Cells || next[sample]<0) continue;
                start=sample;
                break;
            }
        }
        if(next[start]<0) return;
        int stride=0;
        int i=start;
        for (; i!=next[i]; i=next[i])
        {
            if (next[i]-i!=stride) page.Travel(Point(i));
            stride=next[i]-i;
        }
        page.Travel(Point(i));
    }
}
