using System;
using UnityEngine;
using static GuiLian.Riverside.RiversideMesh;
using Random=System.Random;

namespace GuiLian.Riverside
{
    internal sealed partial class RiversideLayout
    {
        // Keep a narrow bed of soil around the roots rather than planting trunks
        // straight through the paving. Near a drop, fit the bed to the ledge.
        void PlantPockets(Transform group,bool trees)
        {
            int n=0;
            foreach(Transform t in group)
            {
                if(!trees && !t.name.StartsWith("草石花境 ",StringComparison.Ordinal) &&
                    !t.name.StartsWith("阶畔灌丛 ",StringComparison.Ordinal)) continue;
                var pos=t.position-Origin;
                int variant=(n++*5)%3;
                string key=(trees?"CitrusFoot":"HedgeFoot")+variant;
                float radius=trees?1.46f:1.18f;
                float scale=1;
                for(int i=0;i<16;i++)
                {
                    float angle=i*Mathf.PI/8;
                    while(scale>.31f)
                    {
                        float d=radius*scale*t.localScale.x;
                        if(Mathf.Abs(Height(pos.x+Mathf.Cos(angle)*d,pos.z+Mathf.Sin(angle)*d)-pos.y)<.16f) break;
                        scale-=.08f;
                    }
                }
                var pocket=Block(t,"根边苔草",key,Vector3.zero,m=>RootPocket(m,trees,variant));
                pocket.localScale=P(scale,1/Mathf.Max(.35f,t.lossyScale.y),scale);
            }
        }

        static void RootPocket(RiversideMesh m,bool tree,int seed)
        {
            var r=new Random(707+seed);
            float R(float a,float b)=>Mathf.Lerp(a,b,(float)r.NextDouble());
            float half=tree?1.25f:1.13f;
            Vector3 Axis(float a)=>P(Mathf.Cos(a),0,Mathf.Sin(a));
            var ring=new Vector3[15];
            for(int i=0;i<ring.Length;i++)
            {
                float a=i*Mathf.PI*2/ring.Length;
                ring[i]=Vector3.Scale(Axis(a),P(half,0,tree?1.01f:.74f))*R(.81f,1.07f);
            }
            for(int i=0;i<ring.Length;i++)
            {
                var a=ring[i]; var b=ring[(i+1)%ring.Length];
                var up=Vector3.up*.073f;
                m.Top(up,a*.62f+up,b*.62f+up,i%3==0?0x76603f:0x786341);
                m.Top(a*.62f+up,b*.62f+up,b+up*.72f,a+up*.72f,i%3==0?0x809142:0x91a34f);
                m.Top(a+up*.72f,b+up*.72f,b*1.06f,a*1.06f,0x737942);
                if((i+seed)%4==0)
                    m.Rock(a*.97f+up*.6f,P(.12f,.14f,.155f)*R(.74f,1.29f),i%3==0?0xaa9b7c:0xa6a08a,seed+i,5);
                if((i+seed)%3!=1) continue;
                for(int j=0;j<7;j++)
                {
                    float theta=j*2.4f+i*.7f;
                    Vector3 stem=a*.91f+up*.7f;
                    var ray=Axis(theta)*R(.12f,.30f);
                    Vector3 shoulder=stem+ray*.48f+Vector3.up*R(.085f,.153f);
                    Vector3 edge=Axis(theta+Mathf.PI*.5f)*.065f;
                    Vector3 tip=stem+ray+Vector3.up*R(.12f,.31f);
                    int col=j%3==0?0xb3ca45:j%3==1?0x7eaa38:0x74943b;
                    m.Top(stem,shoulder+edge,tip,shoulder+Vector3.up*.034f,col);
                    m.Top(stem,shoulder-edge,tip,shoulder+Vector3.up*.034f,Tone(col,.79f));
                }
            }
        }
    }
}
