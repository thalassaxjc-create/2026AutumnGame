using UnityEngine;
using static GuiLian.Riverside.RiversideMesh;

namespace GuiLian.Riverside
{
    internal static class RiversideModels
    {
        internal const int Lime=0xf5eed5, Wood=0xa27449, Beam=0x6c5544, Stone=0xb2afa0, Tile=0x46565b;
        const int TilePale=0x697675, TileInk=0x344349, Eave=0xb3a98e, Shade=0x4a4840;
        internal const int Gold=0xefb85e, Red=0xc76048, Linen=0xf2dfad;
        internal enum HouseUse { Cottage, Manor, Workshop, Market, Smith, Dye }

        internal static void Roof(RiversideMesh m, Vector3 origin, float w, float d, float eave, float rise)
        {
            int bays=Mathf.Max(8,Mathf.RoundToInt(w/.59f));
            float half=w*.5f;
            Vector3 R(float x,float t,int side)
            {
                float end=Mathf.Pow(Mathf.Abs(x)/half,5);
                float y=eave+rise*Mathf.Pow(1-t,1.46f)+(.34f+.36f*t)*end+.15f*t*t*t;
                return origin+P(x,y,side*(d*.5f*t+.23f*t*end));
            }
            for(int side=-1;side<=1;side+=2)
            {
                for(int i=0;i<bays;i++)
                {
                    float x0=-half+w*i/bays, x1=-half+w*(i+1)/bays;
                    int tint=Tone(Tile,.97f+.075f*Mathf.Sin(i*13.7f));
                    for(int j=0;j<5;j++)
                    {
                        float t=j/5f, next=(j+1)/5f;
                        m.Top(R(x0,t,side),R(x1,t,side),R(x1,next,side),R(x0,next,side),tint);
                        m.Rod(R(x0,t,side)+Vector3.up*.035f,R(x0,next,side)+Vector3.up*.035f,.072f,.072f,TilePale,5);
                        if(i==bays-1 || i==0)
                        {
                            float x=i==0?x0:x1;
                            m.Rod(R(x,t,side)+Vector3.up*.08f,R(x,next,side)+Vector3.up*.08f,.13f,.13f,Eave,6);
                        }
                    }
                    Vector3 a=R(x0,1,side),b=R(x1,1,side);
                    m.Rod(a-Vector3.up*.07f,b-Vector3.up*.07f,.125f,.125f,TileInk,6);
                    Vector3 mid=(a+b)*.5f;
                    m.Rod(mid-P(0,.18f,side*.4f),mid-P(0,.18f,0),.07f,.09f,Wood,6);
                    m.Rod(R(x0,0,side)+Vector3.up*.14f,R(x1,0,side)+Vector3.up*.14f,.19f,.19f,Eave);
                }
            }
            for(int s=-1;s<=1;s+=2)
            {
                Vector3 tip=R(s*half,0,1)+Vector3.up*.15f;
                m.Rod(tip,tip+P(s*.24f,.23f,0),.20f,.15f,Eave);
                m.Rod(tip+P(s*.24f,.23f,0),tip+P(s*.32f,.47f,0),.15f,.09f,TileInk);
            }
        }

        static void Window(RiversideMesh m,Vector3 at,float w,float h)
        {
            m.Box(at,P(w+.2f,h+.2f,.16f),Beam);
            m.Box(at+Vector3.back*.1f,P(w,h,.08f),0xd1b98c);
            for(int i=-1;i<=1;i++)
                m.Box(at+P(i*w*.28f,0,-.18f),P(.065f,h,.06f),Wood);
            m.Box(at+P(0,h*.06f,-.18f),P(w,.074f,.06f),Wood);
            m.Box(at+P(0,-h*.5f-.08f,-.10f),P(w+.36f,.15f,.32f),Stone);
        }

        static void Door(RiversideMesh m,Vector3 at,float w,float h)
        {
            m.Box(at+Vector3.up*h*.5f,P(w,h,.12f),Shade);
            for(int s=-1;s<=1;s+=2)
                m.Box(at+P(s*(w*.5f+.09f),h*.5f,-.06f),P(.18f,h,.23f),Beam);
            m.Box(at+P(0,h+.09f,-.07f),P(w+.4f,.19f,.25f),Beam);
            for(int n=0;n<4;n++)
                m.Box(at+P((n-1.5f)*w*.24f,h*.47f,-.07f),P(w*.228f,h*.94f,.08f),Tone(Wood,.81f+n*.025f));
            m.Box(at+P(0,.09f,-.25f),P(w+.5f,.18f,.52f),Stone);
        }

        // The stepped parapets and lifted eaves give even the small homes a recognisable silhouette.
        internal static void House(RiversideMesh m,float w,float d,float h,HouseUse use,int seed)
        {
            float rise=Mathf.Min(2.65f,d*.31f), front=-d*.5f;
            m.Box(P(0,-.48f,0),P(w+.11f,1.0f,d+.12f),Stone);
            m.Box(P(0,.24f,0),P(w+.22f,.48f,d+.22f),Stone);
            m.Box(P(0,h*.5f+.15f,0),P(w,h-.30f,d),seed%3==0?0xf0e7ca:Lime);
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*(w*.5f+.012f);
                Vector3 a=P(x,h,front),b=P(x,h,-front),c=P(x,h+rise,0);
                if(side<0) m.Tri(a,b,c,Lime); else m.Tri(c,b,a,Lime);
                for(int j=-1;j<=1;j++)
                {
                    float z=j*d*.32f;
                    float top=h+rise*(j==0?.78f:.36f)+.25f;
                    m.Box(P(x,(h+top)*.5f-.07f,z),P(.24f,top-h+.16f,d*.325f),Lime);
                    m.Box(P(x,top,z),P(.41f,.13f,d*.33f),Tile);
                }
                m.Box(P(side*(w*.5f-.25f),h*.50f,front-.02f),P(.18f,h-.20f,.16f),Beam);
            }
            Roof(m,Vector3.zero,w+.98f,d+1.12f,h,rise);
            float doorX=use==HouseUse.Manor?1.7f:0;
            Door(m,P(doorX,.04f,front-.08f),use==HouseUse.Workshop?2.7f:1.72f,Mathf.Min(h-.45f,2.55f));
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*w*.32f;
                if(Mathf.Abs(x-doorX)>1.8f)
                    Window(m,P(x,h*.54f,front-.12f),Mathf.Min(1.65f,w*.22f),1.06f);
            }
            if(use==HouseUse.Workshop)
            {
                // A second door faces the bamboo path, as in the playable workshop interior.
                m.Box(P(-w*.5f-.035f,1.30f,0),P(.12f,2.6f,2.34f),Shade);
                m.Box(P(-w*.5f-.10f,2.64f,0),P(.28f,.22f,2.65f),Beam);
                for(int s=-1;s<=1;s+=2) m.Box(P(-w*.5f-.08f,1.3f,s*1.23f),P(.21f,2.6f,.16f),Wood);
                for(int s=-1;s<=1;s+=2)
                {
                    float x=s*w*.32f;
                    m.Box(P(x,2.3f,front-.42f),P(2.50f,1.40f,.13f),0xd9b570);
                    for(int i=0;i<8;i++) m.Box(P(x,1.69f+i*.16f,front-.51f),P(2.5f,.026f,.035f),0x937a4f);
                }
            }
            if(use==HouseUse.Dye)
                for(int i=0;i<5;i++) m.Box(P((i-2)*.86f,2.17f,front-.36f),P(.60f,1.30f+(i%2)*.18f,.07f),i%2==0?Red:Gold);
            if(use==HouseUse.Market)
            {
                m.Box(P(0,3.5f,front-.58f),P(w-.65f,.26f,1.5f),Beam);
                m.Box(P(0,4.32f,front-1.22f),P(w-.65f,.12f,.13f),Wood);
                for(int i=0;i<10;i++) m.Box(P((i/9f-.5f)*(w-.80f),3.92f,front-1.21f),P(.11f,.78f,.12f),Wood);
                Canopy(m,P(0,3.65f,front-.80f),w*.66f,2.3f,2.08f,Red,true);
            }
        }

        internal static void Canopy(RiversideMesh m,Vector3 o,float w,float d,float h,int col,bool stripes)
        {
            for(int s=-1;s<=1;s+=2)
                for(int k=-1;k<=1;k+=2)
                    m.Rod(o+P(s*w*.46f,.04f,k*d*.44f),o+P(s*w*.46f,h+(k>0?.56f:0),k*d*.44f),.085f,.075f,Beam);
            int n=stripes?6:7;
            for(int i=0;i<n;i++)
            {
                float x0=(i/(float)n-.5f)*w, x1=((i+1)/(float)n-.5f)*w;
                int panel=stripes && i%2==1?0xf9e6bf:Tone(col,.96f+.035f*(i%3));
                Vector3 a=o+P(x0,h+.72f,d*.58f),b=o+P(x1,h+.72f,d*.58f);
                Vector3 c=o+P(x1,h,-d*.59f),e=o+P(x0,h,-d*.59f);
                m.Top(a,b,c,e,panel); m.Quad(a,e,c,b,panel);
                Vector3 low=o+P((x0+x1)*.5f,h-.28f,-d*.60f);
                m.Tri(e,c,low,panel); m.Tri(low,c,e,panel);
            }
        }

        internal static void Jar(RiversideMesh m,Vector3 o,float r,int col)
        {
            m.Rod(o,o+Vector3.up*r*.42f,r*.56f,r*.86f,col,9);
            m.Rod(o+Vector3.up*r*.42f,o+Vector3.up*r*1.25f,r*.86f,r,col,9);
            m.Rod(o+Vector3.up*r*1.25f,o+Vector3.up*r*1.60f,r,r*.70f,col,9);
            m.Rod(o+Vector3.up*r*1.60f,o+Vector3.up*r*1.68f,r*.76f,r*.77f,Beam,9);
        }

        internal static void Stall(RiversideMesh m,int type)
        {
            Canopy(m,Vector3.zero,4.4f,2.4f,2.30f,type==2?0x986856:Gold,false);
            m.Box(P(0,.85f,0),P(3.2f,.18f,1.04f),Wood);
            for(int s=-1;s<=1;s+=2) m.Box(P(s*1.30f,.38f,0),P(.20f,.77f,.65f),Beam);
            if(type==2)
            {
                m.Box(P(.6f,1.2f,0),P(.79f,.43f,.49f),TileInk);
                m.Rod(P(.22f,1.3f,0),P(-.26f,1.35f,0),.23f,.07f,TilePale);
                m.Box(P(-1.2f,.44f,.69f),P(.83f,.85f,.70f),0x945f43);
                m.Rock(P(-1.20f,.90f,.69f),P(.30f,.34f,.24f),0xffa649,3);
            }
            else
                for(int i=0;i<4;i++) Jar(m,P((i-1.5f)*.64f,.95f,(i%2)*.15f-.07f),type==1?.34f:.21f+(i%2)*.07f,type==1?0xb08b59:0x74816b);
        }

        internal static void Lantern(RiversideMesh m,Vector3 o,float r)
        {
            m.Rod(o+Vector3.up*r,o+Vector3.down*r,.022f,.022f,Beam);
            m.Rock(o,P(r,r*1.7f,r),Red,9,10);
            foreach(int s in new[]{-1,1}) m.Rod(o+Vector3.up*s*r*.79f,o+Vector3.up*s*r*.95f,r*.54f,r*.51f,Gold,8);
            m.Rod(o-Vector3.up*r,o-Vector3.up*r*1.58f,.045f,.03f,Red);
        }

        internal static void Gate(RiversideMesh m,float span)
        {
            for(int s=-1;s<=1;s+=2)
            {
                m.Box(P(s*span*.5f,.28f,0),P(.98f,.56f,1.04f),Stone);
                m.Box(P(s*span*.5f,2.28f,0),P(.48f,3.65f,.48f),Wood);
                Lantern(m,P(s*(span*.5f-.65f),2.95f,-.32f),.30f);
            }
            m.Box(P(0,3.82f,0),P(span+.8f,.38f,.56f),Beam);
            m.Box(P(0,3.48f,-.05f),P(1.50f,.40f,.37f),Wood);
            Roof(m,Vector3.zero,span+2.05f,2.94f,4.07f,.94f);
        }

        internal static void Tree(RiversideMesh m,int seed)
        {
            var r=new System.Random(seed);
            float R(float a,float b)=>Mathf.Lerp(a,b,(float)r.NextDouble());
            m.Rod(Vector3.zero,P(.13f,2.45f,.08f),.33f,.22f,0x806349,9);
            for(int j=0;j<8;j++)
            {
                float a=j*2.40f+seed, len=j==7?.25f:R(1.15f,2.18f);
                Vector3 end=P(Mathf.Cos(a)*len,j==7?5.1f:R(2.9f,4.45f),Mathf.Sin(a)*len);
                m.Rod(P(.13f,R(1.35f,2.25f),.08f),end,.16f,.075f,0x826647);
                int leaf=j%3==1?0x89aa5e:0x679757;
                m.Rock(end,P(R(1.18f,1.72f),R(1.3f,2.2f),R(1.05f,1.60f)),leaf,seed+j);
                m.Rock(end+P(-.20f,.66f,.18f),P(.96f,1.10f,.92f),0xa6bc62,j+10);
                if(seed%3!=0 && j%2==0)
                    for(int i=0;i<4;i++) m.Rock(end+P(R(-.8f,.8f),R(-.30f,.58f),-R(.65f,1.20f)),Vector3.one*.19f, i%2==0?0xe38a50:0xe5b252,j+i,6);
            }
        }
    }
}
