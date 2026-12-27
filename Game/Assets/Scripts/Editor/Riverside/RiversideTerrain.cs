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
            new(-60,-51,-13,4.4f), new(-56,-55,-11,4.8f), new(-50,-59,-10,4f),
            new(-44,-62,-4,3.5f), new(-40,-65,5,3.1f), new(-32,-69,16,4.1f),
            new(-22,-71,26,5.2f), new(-12,-72,30,5.6f), new(0,-73,33,5.9f),
            new(12,-88,34,5.8f), new(22,-93,32,6.4f), new(32,-94,28,6.6f),
            new(42,-91,23,6.1f), new(53,-85,16,5.8f), new(63,-77,7,4.6f),
            new(70,-62,-2,3.7f), new(75,-48,-12,2)
        };
        static readonly Vector2 BridgeA=new(24.1f,34.0f), BridgeB=new(34.6f,40.2f);
        const float BridgeWidth=3.55f;
        const float WaterY=-1.40f;
        const int SouthBank=-60;
        const int WaterFoam=0xb3efce;
        static float Smooth(float a,float b,float v)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,v));
        static Vector3 BambooBase(Vector2 p) =>
            Point(p,2.20f*Smooth(-16,-7,p.x)*Smooth(4,30,p.y));

        static float Height(float x,float z) =>
            z >= 31 && z <= 50 && x >= Bank(z).z-.001f ? MiddleLevel : VillageHeight(new Vector2(x,z));
        static Vector3 At(float x,float z,float up=0)=>P(x,Height(x,z)+up,z);
        static Vector3 At(Vector2 p,float up=0)=>At(p.x,p.y,up);
        static Vector4 Bank(float z)
        {
            if(z<SouthBank) return new Vector4(z,Banks[0].y,
                Banks[0].z+4.5f*Mathf.Sin((z-SouthBank)*.114f),Banks[0].w);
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
            ReplaceVillageFloor(land);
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
            Edge(fences,At(Banks[0].y,SouthBank),At(Banks[0].z,SouthBank));
            Edge(fences,At(Banks[Banks.Length-1].y,75),At(Banks[Banks.Length-1].z,75));
            var outline=LandingLoop();
            for(int i=1;i<outline.Length;i++) Edge(fences,At(outline[i-1]),At(outline[i]));
            // The last (western) side of this polygon opens onto the bridge.
            BankWithBridgeGap(outline[outline.Length-1],outline[0]);
            Ridges(island);
            Bridge(island);
        }

        void Ridges(Transform island)
        {
            Peak(island,"西岭主峰",-70,74,27,22,28,13);
            Peak(island,"后岭",-49,76,24,18,22,25);
            Peak(island,"青屏峰",-25,80,29,24,32,37);
            Peak(island,"竹海西峰",-100,56,15.18f,15.2f,19,42);
            Peak(island,"西南山肩",-92,9,11.2f,12,14,53);
            Peak(island,"东岭余脉",-5,63,16,14,12,72);
        }

        static void MakeLand(RiversideMesh m)
        {
            // The top and its stone lip share the same boundary vertices.
            const int divisions=38;
            Vector3 V(int j,float z)
            {
                Vector4 b=Bank(z);
                return P(Mathf.Lerp(b.y,b.z,j/(float)divisions),0,z);
            }
            for(int z=SouthBank;z<75;z+=2)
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
                RiverBed(m,V(divisions,z),V(divisions,nz),z+53);
                BankFace(m,V(0,nz),V(0,z),z+3);
            }
            BankFace(m,V(0,SouthBank),V(divisions,SouthBank),0);

            BankFace(m,V(divisions,75),V(0,75),3);
            // Break up the river edge with river-worn blocks and small moss cushions.
            var rand=new System.Random(127);
            for(int i=0;i<98;i++)
            {
                float z=-38+(float)rand.NextDouble()*105;
                if(z>32 && z<42) continue;
                float x=Bank(z).z+.32f+(float)rand.NextDouble()*.89f;
                float s=.30f+(float)rand.NextDouble()*.65f;
                m.Rock(P(x,WaterY+s*.19f,z),P(s*.9f,s*1.2f,s*1.65f),i%4==0?0xa0ad80:0xa7aa98,i);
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
            var apron = new Terrace("驿道坪",MiddleLevel+.006f);
            apron.Rim.AddRange(p);
            m.BeginRetainingWall();
            Masonry(m,apron,56);

            // Use the same continuous metre-mapped surface as the village plazas.
            // Keep the bed and wall slots intact and put the paving below the road.
            m.BeginPaving();
            Vector3 Deck(Vector2 v) => Point(v, MiddleLevel + .0425f);
            var center = Deck(new Vector2(40.4f,40.6f));
            for (int i = 0; i < p.Length; i++)
                m.Top(Deck(p[i]), Deck(p[(i+1) % p.Length]), center, 0xffffff);
        }

        // The dry blocks darken below the waterline. Offset joints keep the edge
        // irregular even where the playable bank is quite straight.
        static void RiverBed(RiversideMesh m,Vector3 a,Vector3 b,int seed)
        {
            float length=(b-a).magnitude;
            Vector3 along=(b-a).normalized, inward=Vector3.Cross(along,Vector3.up);
            var random=new System.Random(seed);
            float R(float low,float high)=>Mathf.Lerp(low,high,(float)random.NextDouble());
            for(int row=0;row<2;row++)
            {
                float s=0;
                while(s<length-.03f)
                {
                    float width=R(.68f,1.35f);
                    if(length-s-width<.45f) width=length-s;
                    var front=a+along*s-inward*R(.20f,.39f)+Vector3.up*(.018f-row*.68f);
                    int col=Tone(row==0 ? 0x9e9a74 : 0x677e66,R(.88f,1.18f));
                    CutBlock(m,front,along,inward,width-.015f,.48f,.85f,col,.048f,.118f);
                    s+=width;
                }
            }
        }

        static void MakeWater(RiversideMesh m)
        {
            // Short slivers of reflected light follow the bend. The middle of the
            // channel stays deep teal, with broken jade shoals on both sides.
            float[] lanes={0,.10f,.21f,.345f,.52f,.68f,.83f,.927f,1};
            int[] colors={0x85deb2,0x3ed7a6,0x15c4a4,0x0aa18e,0x058879,0x0d9a89,0x16bd9e,0x50dbae,0x92e7bd};
            Vector3 V(float z,float t,float lift=0)
            {
                var b=Bank(z);
                float bend=Mathf.Sin(t*Mathf.PI)*(.43f*Mathf.Sin(z*.35f)+.16f*Mathf.Cos(z*.83f+t*6));
                return P(b.z-.19f+(b.w+.38f)*t+bend,WaterY+lift,z);
            }
            int Tint(int lane,int z) => Tone(colors[lane],.94f+.12f*Mathf.PerlinNoise(31+lane*1.96f,17+z*.43f));
            for(int z=SouthBank-42;z<75;z++)
                for(int j=0;j<lanes.Length-1;j++)
                {
                    var a=V(z,lanes[j]);var b=V(z,lanes[j+1]);
                    var c=V(z+1,lanes[j+1]);var d=V(z+1,lanes[j]);
                    m.Wash(a,b,c,Tint(j,z),Tint(j+1,z),Tint(j+1,z+1));
                    m.Wash(a,c,d,Tint(j,z),Tint(j+1,z+1),Tint(j,z+1));
                }
            var r=new System.Random(390);
            float R(float a,float b)=>Mathf.Lerp(a,b,(float)r.NextDouble());
            for(int i=0;i<465;i++)
            {
                float z=R(-43,72),t=R(.04f,.97f);
                float end=z+R(.18f,1.82f);
                float width=R(.007f,.032f);
                int col=i%6==0 ? WaterFoam : t>.37f && t<.72f
                    ? (i%2==0 ? 0x1db49d : 0x159c8c) : (i%3==0 ? 0x77dcb2 : 0x44cfac);
                var p=V(z,t,.015f);
                var a=V(Mathf.Lerp(z,end,.44f),t-width,.015f);
                var b=V(Mathf.Lerp(z,end,.66f),t+width*.34f,.015f);
                var q=V(end,t+width*.4f,.015f);
                m.Top(p,a,q,b,col);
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
            for(int z=SouthBank;z<75;z++)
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
            bool placed=parent.Find(title)!=null;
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
                        float t=new[]{0f,.265f,.57f,.827f}[k];
                        float rad=(1-t)*rag*(k==0?1:ridge);
                        if(k>0) rad*=1.04f+.113f*Mathf.Sin(k*2.966f+i*13.1f+seed);
                        ring[k,i]=P(dx*t+rx*Mathf.Cos(a)*rad,height*t*(k==0?1:.84f+.22f*(float)rand.NextDouble()),
                            dz*t+rz*Mathf.Sin(a)*rad);
                    }
                }
                int[] sun={0x397f61,0x528f5b,0x78a847,0xbfcd42,0xd8da45};
                int[] shade={0x266350,0x2b7965,0x388666,0x52925b,0x779f47};
                Vector3 tip=P(dx,height,dz);
                for(int i=0;i<n;i++)
                {
                    int j=(i+1)%n;
                    var colors=(ring[0,i].x<0 && ring[0,i].z<rz*.3f) || i%5==0 ? sun : shade;
                    float tone=.96f+.088f*Mathf.Sin(seed+i*5.33f);
                    for(int k=0;k<3;k++)
                    {
                        var a=ring[k,i];var b=ring[k,j];var c=ring[k+1,i];var d=ring[k+1,j];
                        Vector3 fold=(a+b+c+d)*.25f;
                        fold.y-=height*.047f*Mathf.Sin(4.2f*i+seed+k);
                        fold.x+=rx*.035f*Mathf.Cos(i*2.1f+k);
                        int low=Tone(colors[k],tone), high=Tone(colors[k+1],tone);
                        int half=Tone(k>0 && i%3==0 ? colors[k+1] : colors[k],tone*1.03f);
                        m.Wash(a,b,fold,low,low,half);
                        m.Wash(b,d,fold,low,high,Tone(half,.93f));
                        m.Wash(d,c,fold,high,high,Tone(half,1.08f));
                        m.Wash(c,a,fold,high,low,half);
                    }
                    m.Wash(ring[3,i],ring[3,j],tip,colors[3],Tone(colors[3],tone),colors[4]);
                }
            });
            if(placed)return;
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

    }
}
