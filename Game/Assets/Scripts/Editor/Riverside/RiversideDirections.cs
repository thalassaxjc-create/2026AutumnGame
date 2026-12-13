using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GuiLian.Riverside
{
    internal sealed partial class RiversideLayout
    {
        // The paved centre lines already describe the safe side of every retaining
        // wall. Add the few unpaved links and solve both routes once at bake time.
        readonly List<Vector2[]> laneGraph=new();

        void BakeDirections()
        {
            var front=Steps("正院门阶");
            var gate=Steps("西后门阶");
            var inside=new Vector2(FrontX,BackZ);
            var conversation=new Vector2(FrontX,HomeZ-2.86f);
            var mainDoor=WorkshopGround(MainDoor,DoorFront);
            var sideDoor=WorkshopGround(-6.55f*ShopWidth,0);

            var points=new List<Vector3>();
            var links=new List<List<int>>();
            int Node(Vector2 p)
            {
                var v=At(p);
                for(int i=0;i<points.Count;i++)
                    if((points[i]-v).sqrMagnitude<.52f*.52f) return i;
                links.Add(new List<int>());
                points.Add(v);
                return points.Count-1;
            }
            void Link(params Vector2[] line)
            {
                int a=Node(line[0]);
                for(int j=1;j<line.Length;j++)
                {
                    int b=Node(line[j]);
                    if(a!=b && !links[a].Contains(b))
                    {
                        links[a].Add(b);
                        links[b].Add(a);
                    }
                    a=b;
                }
            }
            foreach(var lane in laneGraph) Link(lane);
            Link(BridgeA,BridgeB);
            Link(new(10,0),Steps("中街下阶").Foot);
            Link(new(8.45f,33.54f),new(10.45f,33.52f));
            Link(new(-10.4f,-37.49f),new(-9.48f,-36.87f));
            Link(SouthBend,SouthBend+Vector2.right*1.3f);
            Link(new(-30.54f,BackZ),gate.Foot,gate.Head,inside);
            Link(new(-30.54f,BackZ),Steps("后巷石阶").Head);
            Link(front.Foot,front.Head,inside,conversation);

            int home=Node(conversation),door=Node(mainDoor),side=Node(sideDoor);
            int n=points.Count;
            VillageWayfinding.Route Solve(params int[] destinations)
            {
                int[] next=Enumerable.Repeat(-1,n).ToArray();
                float[] distance=Enumerable.Repeat(float.PositiveInfinity,n).ToArray();
                var settled=new bool[n];
                foreach(int i in destinations) distance[i]=0;
                for(int step=0;step<n;step++)
                {
                    int nearest=-1;
                    for(int i=0;i<n;i++)
                        if(!settled[i] && (nearest<0 || distance[i]<distance[nearest])) nearest=i;
                    if(float.IsInfinity(distance[nearest]))
                        throw new InvalidOperationException($"引导路线未接通 {points[nearest]}");
                    settled[nearest]=true;
                    foreach(int i in links[nearest])
                    {
                        float cost=distance[nearest]+Vector3.Distance(points[nearest],points[i]);
                        if(cost>=distance[i]) continue;
                        distance[i]=cost;
                        next[i]=nearest;
                    }
                }
                return new VillageWayfinding.Route {next=next,distance=distance};
            }
            var edges=new List<int>();
            for(int a=0;a<n;a++)
                foreach(int b in links[a])
                    if(b>a){edges.Add(a); edges.Add(b);}
            var guide=map.GetComponent<VillageWayfinding>();
            if(!guide)guide=map.gameObject.AddComponent<VillageWayfinding>();
            guide.Configure(Original("Player"),Original("舅舅家"),Original(WorkshopLotName),
                points.ToArray(),edges.ToArray(),Solve(home),Solve(door,side));
            EditorUtility.SetDirty(guide);
        }
    }
}
