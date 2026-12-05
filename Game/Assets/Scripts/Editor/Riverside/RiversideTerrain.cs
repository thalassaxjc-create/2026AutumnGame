using System;
using System.Linq;
using UnityEngine;
using static GuiLian.Riverside.RiversideMesh;

namespace GuiLian.Riverside
{
    internal sealed partial class RiversideLayout
    {
        // z, western edge, village-side waterline, stream width (local map metres).
        static readonly Vector4[] Banks={
            new(-44,-16,-4,2), new(-40,-34,5,3.1f), new(-32,-44,16,4.1f),
            new(-22,-48,26,5.2f), new(-12,-55,30,5.6f), new(0,-73,33,5.9f),
            new(12,-88,34,5.8f), new(22,-93,32,6.4f), new(32,-94,28,6.6f),
            new(42,-91,23,6.1f), new(53,-85,16,5.8f), new(63,-77,7,4.6f),
            new(70,-62,-2,3.7f), new(75,-48,-12,2)
        };
        static readonly Vector2 BridgeA=new(24.1f,34.0f), BridgeB=new(34.6f,40.2f);
        const float BridgeWidth=3.55f;
        const float WaterY=-1.40f;
        const int WaterDeep=0x389f98, WaterMiddle=0x58bab0, WaterShallow=0x82d1b8, WaterFoam=0xb3dfc3;
        static float Smooth(float a,float b,float v)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,v));
        // The bamboo clearing, enclosure and south courtyard sit on level ground.
        static float Height(float x,float z)=>2.20f*Smooth(-16,-7,x)*Smooth(4,30,z);
        static Vector3 At(float x,float z,float up=0)=>P(x,Height(x,z)+up,z);
        static Vector3 At(Vector2 p,float up=0)=>At(p.x,p.y,up);
        Collider[] terrainSurfaces;
        float WalkHeight(Vector3 local)
        {
            // Sample only the newly authored terraces. The previous scene is still present during baking.
            terrainSurfaces??=map.GetComponentsInChildren<MeshCollider>().Where(c=>c.name=="地面碰撞").Cast<Collider>().ToArray();
            var ray=new Ray(Origin+P(local.x,14,local.z),Vector3.down);
            foreach(var c in terrainSurfaces)
                if(c.Raycast(ray,out var hit,20) && hit.normal.y>.75f)return hit.point.y;
            return Height(local.x,local.z);
        }
        static Vector4 Bank(float z)
        {
            for(int i=1;i<Banks.Length;i++)
                if(z<=Banks[i].x) return Vector4.Lerp(Banks[i-1],Banks[i],Mathf.InverseLerp(Banks[i-1].x,Banks[i].x,z));
            return Banks[Banks.Length-1];
        }

        void Landscape()
        {
            var island=Group(map,"地形 · 河湾与山脊");
            Block(island,"西麓缓坡","WesternFoothills",Vector3.zero,MakeWesternFoothills);
            var land=Block(island,"村台与溪岸","VillageLand",Vector3.zero, MakeLand);
            WalkSurface(land);
            Block(island,"碧溪水面","BendingStream",Vector3.zero,MakeWater);
            Block(island,"溪外碎石与浅滩","FarBank",Vector3.zero,MakeFarBank);
            var landing=Block(island,"桥东村口台地","GateBank",Vector3.zero,MakeLanding);
            WalkSurface(landing);
            Transform fences=Group(island,"行走边界");
            // Bank colliders follow the actual waterline, with openings at both bridge heads.
            void BankWithBridgeGap(Vector2 a,Vector2 b)
            {
                Vector2 forward=(BridgeB-BridgeA).normalized;
                Vector2 side=new(-forward.y,forward.x);
                float from=Vector2.Dot(a-BridgeA,side), to=Vector2.Dot(b-BridgeA,side);
                float t0=(-BridgeWidth*.5f-from)/(to-from), t1=(BridgeWidth*.5f-from)/(to-from);
                Edge(fences,At(a),At(Vector2.Lerp(a,b,Mathf.Min(t0,t1))));
                Edge(fences,At(Vector2.Lerp(a,b,Mathf.Max(t0,t1))),At(b));
            }
            for(int i=1;i<Banks.Length;i++)
            {
                var a=Banks[i-1]; var b=Banks[i];
                Vector2 from=new(a.z,a.x),to=new(b.z,b.x);
                if(a.x<=BridgeA.y && b.x>=BridgeB.y) BankWithBridgeGap(from,to);
                else Edge(fences,At(from),At(to));
                Edge(fences,At(a.y,a.x),At(b.y,b.x));
            }
            Edge(fences,At(Banks[0].y,-44),At(Banks[0].z,-44));
            Edge(fences,At(Banks[Banks.Length-1].y,75),At(Banks[Banks.Length-1].z,75));
            var outline=LandingLoop();
            for(int i=1;i<outline.Length;i++) Edge(fences,At(outline[i-1]),At(outline[i]));
            // The last (western) side of this polygon opens onto the bridge.
            BankWithBridgeGap(outline[outline.Length-1],outline[0]);
            Peak(island,"西岭主峰",-70,74,27,22,28,13);
            Peak(island,"后岭",-49,76,24,18,22,25);
            Peak(island,"青屏峰",-25,80,29,24,32,37);
            Peak(island,"竹海西峰",-100,56,15.18f,15.2f,19,42);
            Peak(island,"西南山肩",-92,9,11.2f,12,14,53);
            Peak(island,"东岭余脉",-5,63,16,14,12,72);
            Bridge(island);
        }

        static void MakeLand(RiversideMesh m)
        {
            // The top and its stone lip share the same boundary vertices.
            const int divisions=38;
            Vector3 V(int j,float z)
            {
                Vector4 b=Bank(z);
                return At(Mathf.Lerp(b.y,b.z,j/(float)divisions),z);
            }
            for(int z=-44;z<75;z+=2)
            {
                int nz=Mathf.Min(75,z+2);
                for(int j=0;j<divisions;j++)
                {
                    Vector3 a=V(j,z),b=V(j+1,z),c=V(j+1,nz),d=V(j,nz);
                    float field=Mathf.PerlinNoise((a.x+128)*.066f,(z+61)*.073f);
                    int tint=Tone(0xb4bd83,.94f+.088f*field);
                    m.Top(a,b,c,d,tint);
                }
                BankFace(m,V(divisions,z),V(divisions,nz),z);
                BankFace(m,V(0,nz),V(0,z),z+3);
            }
            BankFace(m,V(0,-44),V(divisions,-44),0);
            BankFace(m,V(divisions,75),V(0,75),3);
            // Break up the river edge with river-worn blocks and small moss cushions.
            var rand=new System.Random(127);
            for(int i=0;i<98;i++)
            {
                float z=-38+(float)rand.NextDouble()*105;
                if(z>32 && z<42) continue;
                float x=Bank(z).z+(float)rand.NextDouble()*.9f;
                float s=.30f+(float)rand.NextDouble()*.65f;
                m.Rock(P(x,Mathf.Lerp(WaterY,Height(x,z),.68f),z),P(s*.9f,s*1.2f,s*1.65f),i%4==0?0xa0ad80:0xa7aa98,i);
            }
        }

        static void BankFace(RiversideMesh m,Vector3 a,Vector3 b,int seed)
        {
            Vector3 Low(Vector3 v)=>P(v.x,-1.94f,v.z);
            int col=Tone(0xa9a38b,.92f+.065f*Mathf.Cos(seed*5.1f));
            Vector3 dl=Low(a), dr=Low(b);
            m.Quad(a,b,dr,dl,col); m.Quad(dl,dr,b,a,col);
        }

        static Vector2[] LandingLoop()=>new Vector2[]{
            new(36.7f,32.5f),new(42,33.4f),new(49,39.6f),new(50,45.8f),new(46.7f,49.5f),
            new(42.3f,49),new(36,45.2f),new(30.3f,42.8f)
        };

        static void MakeLanding(RiversideMesh m)
        {
            var p=LandingLoop();
            for(int i=0;i<p.Length;i++)
            {
                Vector3 a=At(p[i]),b=At(p[(i+1)%p.Length]);
                m.Top(a,b,At(40.4f,40.6f),i%3==0?0xb4c18c:0xbcc58e);
                BankFace(m,a,b,i);
            }
        }

        static void MakeWater(RiversideMesh m)
        {
            float[] lanes={0,.085f,.26f,.47f,.62f,.86f,1};
            int[] colors={WaterShallow,0x70cbb1,WaterMiddle,WaterDeep,0x49b3a6,WaterShallow};
            Vector3 V(float z,int lane)
            {
                var b=Bank(z); float t=lanes[lane];
                float bend=(lane==0 || lane==lanes.Length-1)?0:.18f*Mathf.Sin(z*.45f+lane);
                return P(b.z-.14f+(b.w+.34f)*t+bend,WaterY,z);
            }
            for(int z=-44;z<75;z++) for(int j=0;j<colors.Length;j++)
                m.Top(V(z,j),V(z,j+1),V(z+1,j+1),V(z+1,j),colors[j]);
            var r=new System.Random(390);
            for(int i=0;i<177;i++)
            {
                float z=-42+(float)r.NextDouble()*115, t=(float)r.NextDouble();
                float len=.32f+(float)r.NextDouble()*2.1f;
                var a=Bank(z); var b=Bank(z+len);
                Vector3 p=P(a.z+a.w*t,WaterY+.019f,z),q=P(b.z+b.w*t+.09f,WaterY+.019f,z+len);
                m.Top(p,q+Vector3.right*.045f,q+Vector3.forward*.16f,WaterFoam);
            }
        }

        static void MakeWesternFoothills(RiversideMesh m)
        {
            // The scenery extends below the playable forest terrace to meet the outlying peaks.
            Vector3 Terrace(float z,float t)
            {
                float width=Smooth(-28,12,z)*(22+12*Smooth(19,50,z))*(1-.63f*Smooth(62,75,z));
                float x=Bank(z).y+.12f-width*t;
                float y=-.18f-.69f*t*t+.13f*Mathf.Sin(z*.13f)*t;
                return P(x,y,z);
            }
            int[] colors={0xafbd87,0xa4b584,0x93ab82,0x83a07d};
            for(int z=-27;z<75;z+=3)
            {
                float next=Mathf.Min(z+3,75);
                for(int i=0;i<colors.Length;i++)
                {
                    float t=i/(float)colors.Length,n=(i+1)/(float)colors.Length;
                    m.Top(Terrace(z,t),Terrace(z,n),Terrace(next,n),Terrace(next,t),colors[i]);
                }
                BankFace(m,Terrace(next,1),Terrace(z,1),z+2);
            }
        }

        static void MakeFarBank(RiversideMesh m)
        {
            Vector3 Shore(float z,float width)
            {
                var b=Bank(z);
                float landing=Smooth(30,36,z)*(1-Smooth(41,47,z));
                float rim=1.05f+.28f*Mathf.Sin(.82f*z)+landing*3.1f;
                float x=b.z+b.w+width*rim;
                float y=WaterY-.08f+width*(.42f+3.18f*landing);
                return P(x,y,z);
            }
            for(int z=-44;z<75;z++)
            {
                Vector3 a=Shore(z,0),b=Shore(z,1),c=Shore(z+1,1),d=Shore(z+1,0);
                m.Top(a,b,c,d,z%5==0?0x9bab8e:0xaab48e);
                BankFace(m,b,c,z+9);
                if(z%2==0 && (z<34||z>43))
                    m.Rock(Shore(z,.65f),P(.54f,.43f,.76f),0x9dada0,z+47);
            }
        }

        void Peak(Transform parent,string title,float x,float z,float rx,float rz,float height,int seed)
        {
            var peak=Block(parent,title,"Peak"+seed,P(x,-.82f,z),m=>{
                const int n=11;
                var rand=new System.Random(seed);
                var ring=new Vector3[4,n];
                float dx=(float)(rand.NextDouble()-.5)*rx*.74f,dz=(float)(rand.NextDouble()-.5)*rz*.66f;
                for(int i=0;i<n;i++)
                {
                    float a=2*Mathf.PI*i/n+seed*.12f;
                    float rag=.8f+.27f*(float)rand.NextDouble();
                    float ridge=i%2==0?1.05f:.80f;
                    for(int k=0;k<4;k++)
                    {
                        float t=new[]{0f,.24f,.56f,.84f}[k];
                        float rad=(1-t)*rag*(k==0?1:ridge);
                        ring[k,i]=P(dx*t+rx*Mathf.Cos(a)*rad,height*t*(k==0?1:.84f+.22f*(float)rand.NextDouble()),
                            dz*t+rz*Mathf.Sin(a)*rad);
                    }
                }
                int[] sun={0x578e75,0x639e77,0x80ae70,0xb0c66a};
                int[] shade={0x3f796f,0x427e74,0x4b8c78,0x659a75};
                Vector3 tip=P(dx,height,dz);
                for(int i=0;i<n;i++)
                {
                    int j=(i+1)%n;
                    for(int k=0;k<3;k++)
                    {
                        bool lit=(ring[0,i].x<0 && ring[0,i].z<rz*.3f) || i%5==0;
                        m.Top(ring[k,i],ring[k,j],ring[k+1,i],lit?sun[k]:shade[k]);
                        m.Top(ring[k,j],ring[k+1,j],ring[k+1,i],lit?sun[k+1]:shade[k+1]);
                    }
                    m.Top(ring[3,i],ring[3,j],tip,ring[0,i].x<0?sun[3]:shade[3]);
                }
            });
            var footprint=peak.Find("Model").GetComponent<MeshFilter>().sharedMesh.vertices
                .Where(v=>Mathf.Abs(v.y)<.001f).Distinct().OrderBy(v=>Mathf.Atan2(v.z,v.x)).ToArray();
            for(int i=0;i<footprint.Length;i++)
                Edge(peak,footprint[i]+Vector3.up*.82f,footprint[(i+1)%footprint.Length]+Vector3.up*.82f);
        }

        void Bridge(Transform parent)
        {
            Vector2 axis=BridgeB-BridgeA;
            float length=axis.magnitude;
            Vector3 center=At((BridgeA+BridgeB)*.5f);
            var bridge=Lot(parent,"进村木桥",center,Quaternion.LookRotation(P(axis.x,0,axis.y)));
            const float width=BridgeWidth;
            Block(bridge,"桥身","Footbridge",Vector3.zero,m=>{
                for(int s=-1;s<=1;s+=2)
                {
                    m.Box(P(s*1.33f,-.27f,0),P(.32f,.48f,length),RiversideModels.Beam);
                    m.Box(P(0,-.65f,s*(length*.5f-.25f)),P(width+.50f,1.28f,.84f),0xaeaa92);
                }
                int boards=Mathf.CeilToInt(length/.44f);
                for(int i=0;i<boards;i++)
                    m.Box(P(0,.015f,(i+.5f)*length/boards-length*.5f),P(width,.17f,length/boards-.024f),
                        Tone(0xd9ad73,.95f+.085f*Mathf.Sin(i*3.7f)));
                for(int side=-1;side<=1;side+=2)
                {
                    float x=side*(width*.5f-.09f);
                    for(int j=0;j<=6;j++) m.Box(P(x,.56f,length*(j/6f-.5f)),P(.17f,1.22f,.18f),RiversideModels.Wood);
                    m.Box(P(x,.93f,0),P(.12f,.14f,length),RiversideModels.Wood);
                    m.Box(P(x,.51f,0),P(.09f,.09f,length),0xc19867);
                }
            });
            for(int side=-1;side<=1;side+=2)
                Solid(bridge,"木栏",P(side*(width*.5f-.09f),.62f,0),P(.18f,1.25f,length));
            Solid(bridge,"通行桥板",P(0,-.07f,0),P(width,.34f,length+.35f));
        }

        static void Edge(Transform p,Vector3 a,Vector3 b)
        {
            Vector3 line=b-a; line.y=0;
            var t=Group(p,"岸沿");
            t.localPosition=(a+b)*.5f+Vector3.up*.88f;
            t.localRotation=Quaternion.LookRotation(line);
            var box=t.gameObject.AddComponent<BoxCollider>(); box.size=P(.18f,1.80f,line.magnitude+.08f);
        }

        void Paths(Transform parent)
        {
            void Road(string name,float width,params Vector2[] nodes)=>Path(parent,name,width,nodes);
            Road("石板主街",4.0f,new(-10,-38),new(-6,-30),new(0,-23),new(4,-16),new(8,-8),new(11,2),new(12.8f,12),new(14.2f,22),new(17.0f,29),new(23.0f,33.0f),BridgeA);
            Road("北街市集",4.7f,new(-14,32.4f),new(-6,33.4f),new(3,33.9f),new(12.3f,33.0f),new(17.0f,29));
            Road("院门巷",3.25f,new(4,-16),new(-3,-16.4f),new(-9,-16.1f),new(-13,-16.1f));
            Road("篾匠巷",3.0f,new(10,0),new(3,-.1f),new(-5,-.1f),new(-12,-.9f),new(-19,1.2f),new(-21.5f,3.0f));
            Road("竹林小路",2.65f,new(-21.6f,3.0f),new(-28,2.0f),new(-32.5f,6.2f),new(-34,13.5f),new(-43.0f,20.0f));
            Road("李家山径",2.7f,new(13,13),new(5.5f,12.5f),new(-2,13.2f),new(-10.8f,15.8f),new(-17.8f,21.8f),new(-23.4f,25.4f),new(-27.8f,27.9f));
            Road("茶棚横街",2.65f,new(-14,32.4f),new(-17.2f,29.2f),new(-23.4f,25.4f));
            Road("南街",2.8f,new(-27,-29),new(-18,-29.0f),new(-9.5f,-28.2f),new(-4,-27.5f));
            Road("桥东驿道",3.2f,BridgeB,new(40,41.6f),new(44.2f,43.9f),new(47.0f,44.8f));
        }

        void Path(Transform parent,string name,float width,Vector2[] nodes)
        {
            var lengths=new float[nodes.Length];
            for(int i=1;i<nodes.Length;i++) lengths[i]=lengths[i-1]+Vector2.Distance(nodes[i-1],nodes[i]);
            float length=lengths[lengths.Length-1]; Vector2 start=nodes[0]; Vector3 origin=At(start);
            Vector3 Sample(float s,float side,float y)
            {
                int i=0; while(i<lengths.Length-2 && s>lengths[i+1]) i++;
                float t=Mathf.InverseLerp(lengths[i],lengths[i+1],s);
                Vector2 Dir(int k)=> (nodes[k+1]-nodes[k]).normalized;
                var dir0=i==0?Dir(i):(Dir(i-1)+Dir(i)).normalized;
                var dir1=i==nodes.Length-2?Dir(i):(Dir(i)+Dir(i+1)).normalized;
                Vector2 dir=Vector2.Lerp(dir0,dir1,t).normalized;
                var p=Vector2.Lerp(nodes[i],nodes[i+1],t)+new Vector2(-dir.y,dir.x)*side;
                return P(p.x,WalkHeight(P(p.x,0,p.y))+y,p.y)-origin;
            }
            Block(parent,name,name,origin,m=>{
                int sections=Mathf.CeilToInt(length/.8f);
                for(int j=0;j<sections;j++)
                {
                    float a=length*j/sections,b=length*(j+1)/sections;
                    m.Top(Sample(a,-width*.52f,.036f),Sample(a,width*.52f,.036f),Sample(b,width*.52f,.036f),Sample(b,-width*.52f,.036f),0xa29f81);
                }
                int lanes=Mathf.Max(2,Mathf.RoundToInt(width/1.12f));
                int[] colors={0xd6cfb7,0xe0d8bf,0xc5c1ad,0xd2cbb4,0xcac7ad,0xe3d9c1};
                var r=new System.Random(61+nodes.Length+name.Length);
                for(int c=0;c<lanes;c++)
                {
                    float s=0;
                    while(s<length-.15f)
                    {
                        float b=Mathf.Min(length,s+(s==0&&c%2==1?.68f:1.1f)+(float)r.NextDouble()*.60f);
                        float l=(c/(float)lanes-.5f)*width+.052f, right=((c+1)/(float)lanes-.5f)*width-.052f;
                        float lift=.095f+c*.002f;
                        m.Top(Sample(s+.032f,l,lift),Sample(s+.06f,right,lift),Sample(b-.03f,right-.018f,lift),Sample(b-.055f,l,lift),colors[r.Next(colors.Length)]);
                        s=b;
                    }
                }
            });
        }
    }
}
