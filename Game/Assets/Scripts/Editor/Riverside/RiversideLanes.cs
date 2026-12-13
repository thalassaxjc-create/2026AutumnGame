using System;
using System.Collections.Generic;
using UnityEngine;
using static GuiLian.Riverside.RiversideMesh;

namespace GuiLian.Riverside
{
    internal sealed partial class RiversideLayout
    {
        static readonly Vector2 SouthBend=new(-22.80f,-30.46f);
        readonly List<Vector2[]> paved = new();

        void Paths(Transform parent)
        {
            paved.Clear();
            laneGraph.Clear();
            void Road(string name, float width, params Vector2[] nodes) => Path(parent,name,width,nodes);
            Flight south = Steps("南街石阶"), southYard = Steps("南院短阶"), middle = Steps("中街下阶");
            Flight marketStair = Steps("望市长阶"), bridge = Steps("木桥迎客阶");
            Flight lowerLi = Steps("李家下岭阶"), upperLi = Steps("李家上岭阶");
            Flight tea = Steps("茶棚长阶"), grove = Steps("茶岭下阶");
            // Remove the former west spur when updating an existing village.
            var spur = parent.Find("药草巷");
            if (spur && spur.Find("Model")?.GetComponent<MeshFilter>()?.sharedMesh?.name == "药草巷")
                UnityEngine.Object.DestroyImmediate(spur.gameObject);

            // Both side streets meet the same centreline below the landing.
            var lower = marketStair.Foot - marketStair.Forward * 2.22f;
            var upper = marketStair.Head + marketStair.Forward * 2.40f;
            var junction = lower - marketStair.Forward * 3.45f;
            Road("望市阶坪",marketStair.Width,lower,marketStair.Foot,marketStair.Head,upper);
            Road("石板主街",4.0f,new(-11.65f,-38.34f),new(-9.48f,-36.87f),new(-5.97f,-31.6f),south.Foot,south.Head,new(0,-23),new(4,-16),new(8,-8),
                middle.Foot,middle.Head,junction,lower);
            // A single centred approach meets the shopfront. The bridge turns off
            // the wide landing itself, without a second diagonal across the square.
            const float approachWidth = 5.2f;
            var marketCorner = new Vector2(upper.x,33.54f);
            Road("北街市集",4.45f,new(-13.2f,34.8f),new(-7,34.17f),new(.6f,34.35f),
                new(6.55f,marketCorner.y),marketCorner,marketCorner + marketStair.Right * (approachWidth * .5f));
            Road("药铺街",approachWidth,upper,marketCorner);
            var bridgeTurn = upper + marketStair.Right * (approachWidth * .5f) - marketStair.Forward * .6f;
            Road("市桥街",3.85f,bridgeTurn,bridge.Head,bridge.Foot,BridgeA);
            laneGraph.Add(new[]{upper,bridgeTurn});
            Road("南门石埠",1.93f,new(-10.40f,-37.49f),new(-14.74f,-38.88f),new(-18.9f,-40.49f),
                new(-22.15f,-40.85f),new(-25.83f,-40.79f));
            var front=Steps("正院门阶");
            var yardJunction=new Vector2(FrontX,-23.80f);
            Road("南街",3.36f,SouthBend,new(FrontX,-30.46f),new(-10,-30.61f),new(-5.97f,-31.6f));
            Road("南院小巷",3.40f,new(FrontX,-30.46f),southYard.Foot,southYard.Head,yardJunction,front.Foot);
            Road("院门巷",3.34f,new(4,-16),new(-2.5f,-16.16f),new(-4.78f,-17.35f),
                new(-8.05f,-21.67f),new(-11.42f,-23.48f),yardJunction);
            WorkshopPaths(parent);
            Road("檐下巷",2.74f,yardJunction,new(-20.4f,-23.43f),new(-25.2f,-21.90f),
                new(-29.40f,-19.6f),new(-30.54f,BackZ));
            Road("李家山径",2.7f,junction,new(5.5f,junction.y),new(-1.5f,13.65f),
                upperLi.Head,upperLi.Foot,new(-12.95f,15.62f),lowerLi.Head,lowerLi.Foot,
                new(-23.4f,25.4f),new(-27.8f,27.9f));
            Road("茶棚横街",2.65f,new(.65f,34.32f),new(.29f,31.15f),new(-1.54f,29.55f),
                tea.Head,tea.Foot,grove.Head,grove.Foot,
                new(-20.65f,27.14f),new(-23.4f,25.4f));
            Road("府前巷",2.7f,junction,new(17.3f,junction.y),new(20.28f,15.08f),new(25.4f,13.59f));
            Road("桥东驿道",3.2f,BridgeB,new(40,41.6f),new(44.2f,43.9f),new(47.0f,44.8f));
            GardenPaths(parent);
        }

        // Corridor quads double as a cutting jig. Later lanes butt into the edges
        // of earlier ones, instead of overlaying a second set of stones at a fork.
        void Path(Transform parent, string name, float width, Vector2[] nodes)
        {
            laneGraph.Add(nodes);
            Vector3 origin=At(nodes[0]);
            var strip=new List<Vector2[]>();
            Vector2 Direction(int i)=>(nodes[i+1]-nodes[i]).normalized;
            Vector2 Across(int i)
            {
                Vector2 dir=Direction(Mathf.Min(i,nodes.Length-2));
                foreach (var f in Flights)
                    if(nodes[i]==f.Head || nodes[i]==f.Foot)
                        return Vector2.Dot(dir,f.Forward)>0 ? f.Right : -f.Right;
                if(i>0 && i<nodes.Length-1)
                {
                    var tangent=(Direction(i-1)+dir).normalized;
                    dir=tangent/Mathf.Max(.78f,Vector2.Dot(tangent,dir));
                }
                return new Vector2(dir.y,-dir.x);
            }

            Block(parent,name,name,origin,m=>{
                var rng=new System.Random(61+nodes.Length+name.Length);
                float Range(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
                int lanes=Mathf.Max(3,Mathf.RoundToInt(width/.88f));
                for(int i=0;i<nodes.Length-1;i++)
                {
                    Vector2 a=nodes[i], b=nodes[i+1];
                    if(Array.Exists(Flights,f=>(a==f.Head && b==f.Foot) || (a==f.Foot && b==f.Head))) continue;
                    float level=Height(a.x,a.y);
                    float length=Vector2.Distance(a,b);
                    for(int j=1;j<=Mathf.CeilToInt(length*4);j++)
                    {
                        Vector2 p=Vector2.Lerp(a,b,Mathf.Min(1,j*.25f/length));
                        if(Mathf.Abs(Height(p.x,p.y)-level)>.10f)
                            throw new InvalidOperationException($"{name} 未接上石阶 {p}");
                    }

                    Vector2 start=Across(i), end=Across(i+1);
                    Vector2 V(float t,float u)=>Vector2.Lerp(a,b,t)+Vector2.Lerp(start,end,t)*(u-.5f)*width;
                    var bed=new[]{V(0,0),V(0,1),V(1,1),V(1,0)};
                    strip.Add(bed);
                    var crossings=paved.FindAll(q=>Overlaps(q,bed));
                    // Recessed bedding is visible only in the joints. Each stone
                    // stands proud of it, with an uneven exposed edge at the verge.
                    Vector3 Mortar(float t,float u)=>Point(V(t,u),level+.048f)-origin;
                    m.Top(Mortar(0,.022f),Mortar(0,.978f),Mortar(1,.978f),Mortar(1,.022f),0x766649);
                    float Boundary(int index,int slot)
                    {
                        if(slot==0 || slot==lanes) return slot/(float)lanes;
                        return (slot+.085f*Mathf.Sin(index*1.72f+slot*7.53f))/lanes;
                    }
                    // Vary stone lengths and stagger the courses. Each side of a
                    // joint samples the very same section through the bend.
                    for(int lane=0;lane<lanes;lane++)
                    {
                        Vector2 Edge(float t,int slot,float indent=0) =>
                            V(t,Mathf.Lerp(Boundary(i,slot),Boundary(i+1,slot),t)+indent/width);
                        float run=Vector2.Distance(Edge(0,lane),Edge(1,lane));
                        float t=0;
                        while(t<1f)
                        {
                            float span=t==0 && (lane+i)%2==1?Range(.58f,.83f):Range(.93f,1.41f);
                            float next=t+span/Mathf.Max(.05f,run);
                            if((1-next)*run<.51f) next=1;
                            float left=lane==0?Range(-.082f,.041f):0;
                            float right=lane==lanes-1?Range(-.041f,.082f):0;
                            var pieces=new List<List<Vector2>>{new(){Edge(t,lane,left),Edge(t,lane+1,right),
                                Edge(next,lane+1,right),Edge(next,lane,left)}};
                            foreach(var other in crossings) TrimJoint(pieces,other);
                            foreach(var piece in pieces)
                                Paver(m,piece,level,origin,rng);
                            t=next;
                        }
                    }
                }
            });
            paved.AddRange(strip);
        }

        static float SideOf(Vector2 a,Vector2 b,Vector2 v)=>(b.x-a.x)*(v.y-a.y)-(b.y-a.y)*(v.x-a.x);

        static bool Overlaps(Vector2[] a, Vector2[] b)
        {
            for(int i=0;i<a.Length;i++)
                if(Array.TrueForAll(b,p=>SideOf(a[i],a[(i+1)%a.Length],p)<=.0001f)) return false;
            return true;
        }

        static void TrimJoint(List<List<Vector2>> stones, Vector2[] cutter)
        {
            for(int index=stones.Count-1;index>=0;index--)
            {
                var cell=stones[index];
                if(!Overlaps(cutter,cell.ToArray())) continue;
                stones.RemoveAt(index);
                for(int i=0;i<4 && cell.Count>=3;i++)
                {
                    var inside=new List<Vector2>();
                    var outside=new List<Vector2>();
                    float Side(Vector2 p)=>SideOf(cutter[i],cutter[(i+1)%4],p);
                    var a=cell[cell.Count-1];
                    float sa=Side(a);
                    foreach(var b in cell)
                    {
                        float sb=Side(b);
                        if((sa<0)!=(sb<0))
                        {
                            Vector2 cut=Vector2.Lerp(a,b,sa/(sa-sb));
                            inside.Add(cut); outside.Add(cut);
                        }
                        (sb<0?outside:inside).Add(b);
                        a=b; sa=sb;
                    }
                    if(outside.Count>=3) stones.Add(outside);
                    cell=inside;
                }
            }
        }

        // Baked freestanding blocks with split corners, slightly pitched caps,
        // worn shoulders and dark side faces. Keep physics on the continuous bed.
        static readonly int[] PavingStone={0xceb891,0xc4b492,0xada987,0xb7b293,
            0xd2c29c,0xcab692,0xc1b492,0xd6c6a2,0xbcb294,0xb5ae8c};

        static void Paver(RiversideMesh m,List<Vector2> outline,float level,Vector3 origin,System.Random rng)
        {
            float Range(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)rng.NextDouble());
            Vector2 center=Vector2.zero;
            foreach(var v in outline) center+=v;
            center/=outline.Count;
            var rim=new List<Vector2>(10);
            float area=0;
            for(int i=0;i<outline.Count;i++)
            {
                var v=outline[i]; var a=outline[(i+outline.Count-1)%outline.Count]; var b=outline[(i+1)%outline.Count];
                area+=SideOf(center,v,b);
                if(Vector2.Distance(v,b)<.008f) continue;
                Vector2 inset=Vector2.MoveTowards(v,center,Range(.010f,.023f));
                Vector2 Chip(Vector2 to)=>Vector2.MoveTowards(inset,to,
                    Mathf.Min(Vector2.Distance(to,v)*.24f,Range(.046f,.176f)));
                rim.Add(Chip(a));
                rim.Add(Chip(b));
            }
            if(area<.041f || rim.Count<6) return;
            int col=Tone(PavingStone[rng.Next(PavingStone.Length)],Range(.96f,1.049f));
            float height=level+Range(.112f,.142f);
            float bevel=Range(.049f,.073f);
            var tilt=new Vector2(Range(-.021f,.021f),Range(-.021f,.021f));
            Vector3 Summit(Vector2 v)=>Point(v,height+Vector2.Dot(v-center,tilt))-origin;
            Vector3 Lid(Vector2 v)=>Summit(Vector2.MoveTowards(v,center,Mathf.Min(bevel,(center-v).magnitude*.21f)));
            Vector3 Shoulder(Vector2 v)=>Summit(v)-Vector3.up*bevel;
            for(int k=0;k<rim.Count;k++)
            {
                Vector2 u=rim[k],v=rim[(k+1)%rim.Count];
                Vector3 l=Lid(u), r=Lid(v), a=Shoulder(u), b=Shoulder(v);
                m.Top(Summit(center),l,r,col);
                m.Top(l,r,b,a,Tone(col,Range(.79f,1.032f)));
                m.Quad(Point(u,level-.055f)-origin,a,b,Point(v,level-.055f)-origin,Tone(col,.63f));
            }
        }
    }
}
