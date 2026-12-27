using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static GuiLian.Riverside.RiversideMesh;
using static GuiLian.Riverside.RiversideModels;

namespace GuiLian.Riverside
{
    internal sealed partial class RiversideLayout
    {
        // The pavilion walk rejoins the street in front of the workshop. Its east
        // side stays clear of the existing bamboo clumps and the kitchen garden.
        static readonly Vector2 PondFork=new(-45.60f,-39.30f);
        static readonly Vector2 TeaLanding=new(-52.9f,-19.04f);
        static void GardenPaths(System.Action<string,float,Vector2[]> road)
        {
            road("荷塘巷",2.84f,new Vector2[]{
                new(-25.48f,-40.79f),new(-30.5f,-42.02f),new(-36.35f,-43.8f),new(-41.5f,-42.65f),
                PondFork,new(-44.14f,-34.86f),new(-44.3f,-29.12f),new(-45.88f,-22.45f),
                new(-46.74f,-17.73f),WorkshopGround(-2.3f,YardLane)});
            road("水榭环径",2.36f,new Vector2[]{
                PondFork,new(-51.2f,-41.1f),new(-56.3f,-39.2f),new(-60.5f,-34),
                new(-61.1f,-27.26f),new(-58.84f,-21.86f),TeaLanding,new(-46.74f,-17.73f)});
            road("溪南人家",2.32f,new Vector2[]{new(-36.35f,-43.8f),new(-34.32f,-49.18f),
                new(-29.43f,-50.64f),new(-22.15f,-50.05f),new(-18.44f,-46.08f),new(-18.90f,-40.49f)});
        }

        void FitPark(Transform terrain)
        {
            Visual("WesternFoothills",MakeWesternFoothills);
            Visual("FarBank",MakeFarBank);
            var bounds=terrain.Find("行走边界");
            // Only replace the old western drop and the bottom edge. The bridge
            // openings, village stream and the existing interaction anchors stay.
            foreach(var c in bounds.GetComponentsInChildren<BoxCollider>())
            {
                var at=c.transform.localPosition;
                if(c.name=="岸沿" && (at.z < -44 || (at.z < 0 && at.x < -15) ||
                    (Mathf.Abs(at.z+44)<.01f && at.x<0))) UnityEngine.Object.DestroyImmediate(c.gameObject);
            }
            void Boundary(float x,float z,float x2,float z2)
            {
                Edge(bounds,P(x,0,z),P(x2,0,z2));
                var wall=bounds.GetChild(bounds.childCount-1);
                var p=wall.localPosition;
                wall.localPosition=P(p.x,1.8f,p.z);
                var box=wall.GetComponent<BoxCollider>();
                box.size=P(.21f,6.2f,box.size.z);
            }
            for(int i=1;i<Banks.Length && Banks[i].x<=0;i++)
            {
                var a=Banks[i-1]; var b=Banks[i];
                Boundary(a.y,a.x,b.y,b.x);
                if(a.x< -44) Boundary(a.z,a.x,b.z,b.x);
            }
            Boundary(Banks[0].y,SouthBank,Banks[0].z,SouthBank);

            const string title="南溪 · 荷塘与小巷";
            var park=map.Find(title) ?? Group(map,title);
            Block(park,"溪外山野","SouthValley",Vector3.zero,Surroundings);
            Block(park,"野花与茶垄","SouthFarms",Vector3.zero,FieldRows);
            var pond=Block(park,"石岸荷塘","LotusPool",P(-52.66f,0,-30.73f),LotusPool);
            // A continuous upright edge leaves the low stones visible without
            // letting the player climb the lip or snag a foot on the rocks.
            var water=pond.GetComponent<CapsuleCollider>();
            if(!water) water=pond.gameObject.AddComponent<CapsuleCollider>();
            water.radius=5.63f;water.height=18f;water.center=Vector3.zero;
            var pavilion=Block(park,"听荷亭","LotusPavilion",P(TeaLanding.x,0,TeaLanding.y),Pavilion);
            if(!pavilion.Find("西北柱"))
            {
                foreach(int x in new[]{-1,1}) foreach(int z in new[]{-1,1})
                    Solid(pavilion,(x<0?"西":"东")+(z<0?"南柱":"北柱"),P(2.48f*x,1.5f,2.16f*z),P(.41f,3,.41f));
            }

            if(!pavilion.Find("南座"))
                foreach(int s in new[]{-1,1})
                    Solid(pavilion,s<0?"南座":"北座",P(0,.32f,2.03f*s),P(4.74f,.65f,.49f));

            // Reuse the same FBX and material overrides as the neighbouring lanes.
            void Home(string label,int type,float x,float z,float yaw,float scale)
            {
                var lot=park.Find(label) ?? Group(park,label);
                lot.SetLocalPositionAndRotation(P(x,0,z),Quaternion.Euler(0,yaw,0));
                lot.localScale=P(scale,scale*.90f,scale);
                if(lot.Find("Model"))return;
                var sample=Original(type==1?"南门人家":"巷中民居").Find("Replacement_npc_building_"+type);
                var model=UnityEngine.Object.Instantiate(sample.gameObject,lot,false).transform;
                model.name="Model";
                foreach(var c in model.GetComponentsInChildren<Collider>(true)) c.enabled=false;
                if(type==1)model.localScale=Vector3.Scale(model.localScale,P(.88f,.76f,.82f));
                Solid(lot,"建筑碰撞",P(0,2,0),type==1?P(7.83f,4.1f,4.65f):P(8.75f,4.5f,5.14f));
                Block(lot,"门前陶瓮","GardenPotPair",P(-2.72f,0,-2.91f),m=>{
                    Jar(m,Vector3.zero,.47f,0xb26441); Jar(m,P(.78f,0,-.16f),.34f,0x7e9177);
                });
            }
            Home("晒茶人家",2,-34.6f,-35.91f,-14f,.81f);
            Home("荷塘小院",1,-26.18f,-45.21f,6,.78f);
            Home("溪畔民居",2,-39.78f,-49.7f,9,.78f);
            Home("南埠人家",1,-49.88f,-48.56f,169,.86f);
            Home("林中小筑",1,-62.9f,-14.6f,-28,.93f);
            Home("西园老屋",2,-65.55f,-27.02f,-78,.73f);

            int number=0;
            void Plant(float x,float z,float size,bool tree=true,float y=0)
            {
                int i=++number;
                var t=Block(park,(tree?"果树 ":"花篱 ")+i.ToString("D3"),
                    (tree?"OrchardTree":"StoneVerge")+((i*7+3)%4),P(x,y,z),null,i*137.51f);
                t.localScale=Vector3.one*size;
                var trunk=t.Find("树干");
                if(trunk)trunk.gameObject.SetActive(y==0);
                if(tree && y==0 && !trunk)
                    Solid(t,"树干",P(0,.84f,0),P(.48f,1.9f,.47f));
            }
            Vector3[] orchard={
                P(-42.5f,.68f,-18.7f),P(-49.55f,.68f,-23.46f),P(-57.45f,.88f,-25.39f),
                P(-58.7f,.71f,-15.7f),P(-46.73f,.63f,-34.61f),P(-54.37f,.64f,-37.12f),
                P(-41.34f,.66f,-29.61f),P(-39.7f,.68f,-38.37f),P(-29.67f,.56f,-32.7f),
                P(-37.45f,.71f,-45.88f),P(-31.08f,.65f,-46.43f),P(-19.14f,.57f,-43.26f),
                P(-14.71f,.83f,-45.72f),P(-25.98f,.79f,-54.82f),P(-55.13f,1.03f,-43.32f),
                P(-60.55f,.92f,-39.29f),P(-62.35f,.85f,-34.1f),P(-63.34f,.74f,-22.48f),
                P(-66.5f,.92f,-19.63f),P(-58.6f,.64f,-9.3f),P(-13.14f,.72f,-42.21f)};
            foreach(var p in orchard)Plant(p.x,p.z,p.y);
            Vector2[] bushes={new(-51,-15),new(-48,-16),new(-48.5f,-22.86f),new(-55.6f,-23.2f),
                 new(-46.78f,-28.73f),new(-58.56f,-32.63f),new(-53.48f,-37.75f),new(-41.69f,-32.5f),
                 new(-40.55f,-33.8f),new(-34.75f,-39.08f),new(-31.15f,-39.35f),new(-28.64f,-38.8f),
                 new(-42.14f,-45.4f),new(-44.32f,-46.25f),new(-33.27f,-52.68f),new(-23,-52.5f),
                 new(-55,-45),new(-49,-43),new(-57.23f,-35.87f),new(-59.23f,-29.07f),new(-16.4f,-47.4f)};
            foreach(var p in bushes)Plant(p.x,p.y,.57f+.18f*Mathf.Cos(number),false);
            for(int i=0;i<23;i++)
            {
                float z=-57+i*2.68f; float x=Bank(z).y;
                Plant(x+1.13f,z,.83f+.28f*Mathf.Sin(4*i),true);
                Plant(x+.92f,z+1.42f,.80f,false);
            }
            for(int i=0;i<14;i++)
            {
                Plant(-53.1f+i*2.74f,-65.1f+1.55f*Mathf.Sin(i),.62f+.19f*Mathf.Cos(3.8f*i),true,-.31f);
                Plant(-49f+i*2.66f,-59.8f+.41f*Mathf.Sin(2*i),.72f,false);
            }

            // Keep the opposite bank editable one house at a time. Reuse the
            // real tiled roofs, rendered walls and material slots of the inner lanes.
            var distant=park.Find("沿溪远村") ?? Group(park,"沿溪远村");
            void Cottage(string label, string reference, int type, Vector3 pos, float yaw, float scale)
            {
                var lot=distant.Find(label) ?? Group(distant,label);
                lot.SetLocalPositionAndRotation(pos,Quaternion.Euler(0,yaw,0));
                lot.localScale=Vector3.one*scale;
                if (pos.x > 0)
                {
                    var apron=new Terrace("门前石坪",.012f)
                        .To(-4.36f,-2.69f).To(-3.59f,-4.12f).To(-1.80f,-4.62f).To(2.94f,-4.41f)
                        .To(4.21f,-3.36f).To(4.25f,1.87f).To(-4.19f,1.50f);
                    Block(lot,apron.Name,"RiverApron"+type,Vector3.zero,m=>Flagstones(m,apron,86+type,true));
                    Block(lot,"墙边陶瓮","GardenPotPair",P(type==1?2.37f:-2.48f,.04f,-2.94f),null,9);
                }
                var old=lot.Find("Model");
                if(old)
                {
                    var filter=old.GetComponent<MeshFilter>();
                    if(!filter || !filter.sharedMesh || !filter.sharedMesh.name.StartsWith("RiverCottage",StringComparison.Ordinal)) return;
                    UnityEngine.Object.DestroyImmediate(old.gameObject);
                }
                var sample=Original(reference).Find("Replacement_npc_building_"+type);
                var model=UnityEngine.Object.Instantiate(sample.gameObject,lot,false);
                model.name="Model";
                foreach(var c in model.GetComponentsInChildren<Collider>(true)) c.enabled=false;
            }
            float Shore(float at){var b=Bank(at);return b.z+b.w;}
            for(int i=0;i<8;i++)
            {
                float z=-53+i*10.9f;
                float bank=Shore(z);
                float facing=90+Mathf.Atan2(Shore(z+4)-Shore(z-4),8)*Mathf.Rad2Deg;
                float off=bank+10.55f+1.10f*Mathf.Cos(i*1.8f);
                Plant(Shore(z-3.85f)+4.68f,z-3.85f,.82f,true,-.92f);
                Plant(Shore(z+2.82f)+3.54f,z+2.82f,.59f,true,-1.02f);
                var pos=P(off,BankY,z);
                if(i%3==1) Cottage("远村 "+i,"河埠人家",2,pos,facing+6,.94f);
                else Cottage("远村 "+i,"溪边后屋",1,pos,facing-4,.93f+.047f*(i%3));
            }
            // Keep the approach open. Only small, rooted trees beyond the
            // bridgehead and behind the riverside houses are visible up close.
            void Grove(float u, float z, float scale, bool tree)
            {
                float x=Shore(z)+u;
                Plant(x,z,scale,tree,EastHill(x,z,u+.2f)-.14f);
            }
            for(int i=0;i<18;i++)
            {
                float z=-54f+i*4.81f, u=17.6f+1.45f*Mathf.Cos(i*2.08f);
                Grove(u,z,.8f+.16f*Mathf.Sin(i*1.9f),true);
                Grove(u-1.12f,z+.92f,.67f,false);
                if(i%3!=1) Grove(3.14f,z+1.3f,.64f,false);
            }
            for(int i=0;i<11;i++)
            {
                float z=50.75f+2.82f*Mathf.Sin(i*.62f)+i*.87f;
                float u=6.8f+i*3.1f;
                if(i==4 || i==5) continue;
                Grove(u,z,.81f+.24f*Mathf.Cos(i*1.70f),true);
                Grove(u-1.49f,z-.86f,.64f,false);
            }
            for(int i=0;i<4;i++)
                Cottage("山脚人家 "+i,i%2==0?"溪边后屋":"巷中民居",1+i%2,
                    P(-60f+i*12.24f,-.29f,-69.5f+1.5f*Mathf.Sin(i)),161+i*11,.96f);
        }

        static void DrawCurtains(RiversideMesh m)
        {
            // Three woven samples hang from the open bay, in shade under the yellow awning.
            m.Box(P(0,3.14f,.06f),P(7.43f,.15f,.18f),0x764122);
            for(int i=-1;i<=1;i++)
            {
                float x=i*2.28f;
                int border=i<0?0xa94629:i==0?0x4b7871:0x415776;
                int field=i<0?0xd5b26a:i==0?0xb4be88:0xe1bf75;
                int rows=i==0?12:17;
                for(int j=0;j<rows;j++)
                    m.Box(P(x,2.98f-.114f*j,.06f),P(1.91f,.105f,.082f),Tone(field,1+.064f*Mathf.Sin(j*3.44f)));
                foreach(float side in new[]{-.94f,-.64f,.64f,.94f})
                    m.Box(P(x+side,3.046f-.057f*rows,0),P(Mathf.Abs(side)>.9f?.063f:.022f,.114f*rows,.04f),border);
                float end=3.04f-.114f*rows;
                m.Rod(P(x-1,end,0),P(x+1,end,0),.079f,.079f,border,8);
                if(i!=0)continue;
                for(int j=-2;j<=2;j++)
                {
                    var v=P(x+.33f*j,2.33f,-.034f);
                    for(int k=-1;k<=1;k+=2)
                        for(int s=-1;s<=1;s+=2)
                            m.Rod(v+P(.16f*k,0,0),v+P(0,.22f*s,0),.027f,.027f,border,4);
                }
            }
        }

        static void Pavilion(RiversideMesh m)
        {
            m.Box(P(0,.004f,0),P(5.76f,.117f,5.2f),0xb69a75);
            const int red=0x92432b, wood=0x75462c;
            for(int i=-1;i<=1;i+=2)
            {
                for(int j=-1;j<=1;j+=2)
                {
                    var a=P(i*2.48f,0,j*2.16f);
                    m.Box(a+Vector3.up*.18f,P(.58f,.36f,.58f),0xaca188);
                    m.Rod(a+Vector3.up*.3f,a+Vector3.up*3.27f,.193f,.15f,red,9);
                    m.Box(a+Vector3.up*3.02f,P(.52f,.28f,.51f),wood);
                    m.Box(a+Vector3.up*3.22f,P(.97f,.16f,.58f),0xbb6932);
                    m.Rod(a+Vector3.up*2.52f,a+P(-i*.89f,3.24f,0),.092f,.081f,red);
                    if(j<0)Lantern(m,a+P(.38f*i,2.75f,-.4f),.25f);
                }
                m.Box(P(0,3.28f,2.16f*i),P(6.28f,.24f,.31f),wood);
                m.Box(P(2.48f*i,3.29f,0),P(.28f,.23f,5.56f),wood);
                m.Box(P(0,.58f,i*2.03f),P(4.74f,.14f,.49f),0xbe713c);
                for(int j=-2;j<=2;j++)m.Box(P(j,.28f,i*2.03f),P(.14f,.53f,.32f),wood);
            }
            Roof(m,Vector3.zero,6.35f,5.47f,3.43f,1.7f);
        }

        static void LotusPool(RiversideMesh m)
        {
            var rnd=new System.Random(274);
            float R(float a,float b)=>Mathf.Lerp(a,b,(float)rnd.NextDouble());
            Vector3 V(float r,float a,float y)=>P(r*Mathf.Cos(a),y,r*Mathf.Sin(a));
            for(int i=0;i<60;i++)
            {
                float a=i*Mathf.PI/30,b=(i+1)*Mathf.PI/30;
                Vector3 W(float r,float angle)=>V(r*(1+.034f*Mathf.Sin(angle*5)),angle,.081f);
                var v=W(5.7f,a);
                m.Wash(W(0,0),W(4.1f,a),W(4.1f,b),0x288779,0x47ac8f,0x47ac8f);
                m.Wash(W(4.1f,a),v,W(5.7f,b),0x47ac8f,0x93c697,0x93c697);
                m.Wash(W(4.1f,a),W(4.1f,b),W(5.7f,b),0x47ac8f,0x47ac8f,0x93c697);
                m.Rock(v,P(R(.42f,.69f),R(.31f,.77f),R(.46f,.69f)),Tone(0xb1a787,R(.84f,1.09f)),i);
                if(i%4!=1) continue;
                for(int j=0;j<8;j++)
                {
                    var p=v+P(R(-.22f,.22f),.04f,R(-.22f,.22f));
                    m.Tri(p,p+P(.062f,0,.039f),p+P(R(-.4f,.4f),R(.43f,1.05f),R(-.4f,.4f)),j%2==0?0x6c973b:0xa7be57);
                }
            }
            for(int i=0;i<54;i++)
            {
                var at=V(R(2.65f,5.12f),R(0,6.28f),.114f+i*.0009f);
                float r=R(.22f,.49f);
                for(int j=0;j<9;j++)
                    m.Top(at,at+V(r,j*.655f,.019f),at+V(r,j*.655f+.65f,.019f),Tone(i%2==0?0x85b552:0x578f4a,.96f+j*.009f));
                if(i%6==0)
                {
                    for(int j=0;j<7;j++)m.Rock(at+V(.131f,j*.898f,.12f),P(.127f,.25f,.127f),j%2==0?0xf7dcc1:0xe78771,j,5);
                    m.Rock(at+Vector3.up*.225f,P(.084f,.09f,.09f),0xffcd6a,i);
                }
            }
            for(int i=0;i<54;i++)
                m.Rock(V(R(.34f,4.05f),R(0,6.28f),.097f),P(R(.11f,.56f),.018f,.045f),0x9dd8b2,i,5);
        }

        // Out-of-bounds scenery is baked into two draw calls. Extend across the
        // entire view frustum even at 21:9, dipping just below the stone shore.
        const float BankY = -.55f;
        static float Wave(float x,float z)=>Mathf.PerlinNoise(14+x*.029f,28+z*.041f);
        static float EastHill(float x,float z,float u) =>
            Mathf.Lerp(-1.68f,BankY,Smooth(0,4,u))+Smooth(16,46,u)*(2+9.4f*Wave(x,z));

        static void Surroundings(RiversideMesh m)
        {
            for(int side=0;side<2;side++)
            {
                Vector3 Hill(float u,float z)
                {
                    var b=Bank(z);
                    float x=side==0?b.y+.45f-u:b.z+b.w-.2f+u;
                    if(side==1) return P(x,EastHill(x,z,u),z);
                    return P(x,-.29f+Smooth(10,43,u)*(1+9.4f*Wave(x,z))+.2f*Wave(x*.7f,z*.8f),z);
                }
                for(int z=SouthBank;z<75;z+=3)
                    for(int j=0;j<25;j++)
                    {
                        float u=j*4;
                        Vector3 a=Hill(u,z),b=Hill(u+4,z),c=Hill(u+4,z+3),d=Hill(u,z+3);
                        int field=side==0 ? (u<18?0xa8b979:0x749660) :
                            u<12 ? 0xa8b979 : u<20 ? 0xa1b475 : u<28 ? 0x94aa70 : 0x83a167;
                        int grass=Tone(field,.9f+Wave(a.x,a.z)*.175f);
                        m.Top(a,b,c,d,grass);
                    }
            }
            for(int x=-178;x<162;x+=6)
                for(int z=-116;z<159;z+=5)
                {
                    Vector3 Foot(float u,float v)=>P(u,-2.36f+(4+Wave(u,v)*7)*
                        Mathf.Max(Smooth(78,100,v),Smooth(63,90,-v)),v);
                    m.Top(Foot(x,z),Foot(x+6,z),Foot(x+6,z+5),Foot(x,z+5),z<-61?0x849e60:0x77935d);
                }
            // Model both banks past the walk limit. The same water mesh flows
            // into the distance so the bend has no colour or elevation seam.
            for(int side=-1;side<=1;side+=2)
            {
                Vector3 Meadow(float u,float z)
                {
                    var bank=Bank(z);
                    float x=bank.z+(side==1?bank.w:0)+side*u;
                    float y=side==1?-.73f:-.27f;
                    float grass=y+.19f*Wave(x,z)+Smooth(8,24,-z+SouthBank)*(2+3*Wave(x,z));
                    return P(x,Mathf.Lerp(WaterY-.1f,grass,Smooth(-.12f,1.52f,u)),z);
                }
                for(int j=-1;j<31;j++)
                    for(int z=SouthBank;z>SouthBank-42;z-=2)
                    {
                        float a=j<0?-.12f:j*3,b=(j+1)*3;
                        int tint=Tone(side<0?0xa8b979:0x99ad72,.9f+.17f*Wave(a,z));
                        m.Top(Meadow(a,z),Meadow(b,z),Meadow(b,z-2),Meadow(a,z-2),tint);
                    }
            }
            var random=new System.Random(64);
            for(int i=0;i<340;i++)
            {
                float z=(float)random.NextDouble()*122-60;
                var b=Bank(z);
                float x=i%2==0 ? b.y-3-(float)random.NextDouble()*32 : b.z+b.w+13+(float)random.NextDouble()*37;
                float r=1.25f+(float)random.NextDouble()*2.55f;
                // Far foliage used to grow right through the raised gate. Keep
                // the sky behind the arch and the roofs across the stream clear.
                if(i%2!=0 && (z>19 || x-b.z-b.w<27)) continue;
                float seat= i%2==0 ? b.y-x : x-b.z-b.w;
                float h=i%2==0 ? -.29f+Smooth(10,43,seat)*(1+9.4f*Wave(x,z)) : EastHill(x,z,seat+.2f);
                var p=P(x,h,z);
                m.Rod(p-Vector3.up,p+Vector3.up*(r*.82f),.24f,.15f,0x795630,5);
                m.Rock(p+Vector3.up*r,P(r,r*1.49f,r*.87f),i%3==0?0x5d823e:0x4f7c45,i,6);
                m.Rock(p+Vector3.up*(1.42f*r),P(r*.82f,r*1.03f,r*.72f),i%3==0?0x90ae44:0x82a447,i,6);
            }
        }

        static void FieldRows(RiversideMesh m)
        {
            var rand=new System.Random(760);
            void Field(float x,float z,int w,int h)
            {
                for(int i=0;i<w;i++){
                    var a=P(x+i*1.46f,0,z);
                    m.Box(a+Vector3.up*.040f,P(1.23f,.11f,h*1.06f+.30f),0xa78747);
                    for(int j=0;j<h;j++)
                    {
                        var p=a+P(0,.132f,(j-(h-1)*.50f)*1.06f);
                        float size=.62f+(float)rand.NextDouble()*.20f;
                        m.Rock(p,P(size,.52f,.64f),i%3==1?0x7a993b:0x9eac40,2*i+j,6);
                        if((i+j)%4==0)m.Rock(p+P(.2f,.31f,.17f),P(.083f,.13f,.083f),0xffbd3b,i,5);
                    }
                }
            }
            // A low split-rail hedge marks the end of the tea plots. Keep the
            // foreground below knee height so it never masks the character.
            var prev=P(-51f,0,-59.98f);
            for(int i=0;i<=20;i++)
            {
                var stake=P(-51+i*1.88f,0,-59.96f+.12f*Mathf.Sin(i*.78f));
                m.Rod(stake-Vector3.up*.23f,stake+Vector3.up*(.68f+.08f*Mathf.Cos(i)),.069f,.055f,0xab743c,6);
                if(i>0)
                {
                    for(int j=0;j<2;j++)
                    {
                        var up=Vector3.up*(.22f+.29f*j);
                        m.Rod(prev+up,stake+up,.052f,.052f,0xc79c5b,5);
                    }
                }
                prev=stake;
            }
            for(int i=0;i<94;i++)
            {
                float x=-50f+35*(float)rand.NextDouble();
                var p=P(x,.01f,-60.32f+.9f*Mathf.Sin(.9f*x));
                float r=.27f+.35f*(float)rand.NextDouble();
                m.Rock(p,P(r,r*.76f,r),i%3==0?0x7d9841:0x97ac51,i,6);
                if(i%3==0)m.Rock(p+P(.1f,r*.4f,0),P(.1f,.13f,.1f),i%2==0?0xffdc72:0xf6ad53,i,5);
            }
            Field(-64,-7.6f,4,4);
            Field(-53,-54,6,4);
            Field(-21,-54,4,3);
            Field(-41.6f,-54.9f,6,3);
        }
    }
}
