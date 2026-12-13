using UnityEditor;
using UnityEngine;
using static GuiLian.Riverside.RiversideMesh;
using static GuiLian.Riverside.RiversideModels;

namespace GuiLian.Riverside
{
    internal sealed partial class RiversideLayout
    {
        const string WorkshopLotName="宣纸帘工坊 · 南门与竹林侧门";
        const float WorkshopWidth=20.8f, WorkshopDepth=9.1f, WorkshopEaves=6.15f;
        const float ShopWidth=1.39f, ShopDepth=1.16f, ShopHeight=1.14f;
        const float MainDoor=2.95f*ShopWidth, DoorFront=-4.39f*ShopDepth;
        const float YardLane=-8.14f, SideLane=-11.88f;
        const float WorkshopYaw=-17f, Front=-WorkshopDepth/2, West=-WorkshopWidth/2;
        static readonly Vector2 WorkshopSite=new(-44.45f,-1.50f);

        static Vector2 WorkshopGround(float x,float z)
        {
            Vector3 offset=Quaternion.Euler(0,WorkshopYaw,0)*P(x,0,z);
            return WorkshopSite+new Vector2(offset.x,offset.z);
        }

        static Vector2 WorkLanding => WorkshopGround(MainDoor,YardLane);
        static Vector2 WestLanding => WorkshopGround(SideLane,0);

        void WorkshopPaths(Transform streets)
        {
            var fork=Steps("篾匠巷石阶");
            var lower=Steps("后巷石阶");
            var gate=Steps("西后门阶");
            // Start at the front door and keep both arms of the apron on the
            // valley floor. No section crosses the retaining wall diagonally.
            Path(streets,"篾匠巷",3.44f,new Vector2[]{
                new(10,0),new(3,-.1f),new(-5,-.1f),new(-12,.6f),new(-19.2f,2.34f),
                fork.Head,fork.Foot,new(-28.9f,2.34f),new(-32.1f,1.4f),new(-33.6f,-1.7f),
                new(-34.55f,-5.96f),WorkLanding,WorkshopGround(-2.3f,YardLane),
                WorkshopGround(-8.64f,YardLane),WorkshopGround(SideLane,-5.41f),WestLanding});
            Path(streets,"工坊门径",2.65f,new Vector2[]{WorkLanding,WorkshopGround(MainDoor,DoorFront)});
            Path(streets,"回竹巷",3.14f,new Vector2[]{
                WorkLanding,new(-37.1f,-11.8f),new(-36.88f,BackZ),new(-34.15f,-19.84f),
                new(-32.55f,-22.85f),new(-29.65f,-26.95f),new(-26.1f,-29.6f),new(-23.65f,-30.46f),SouthBend+Vector2.right*1.3f});
            Path(streets,"后门横巷",3.0f,new Vector2[]{
                gate.Foot,lower.Head,lower.Foot,new(-36.88f,BackZ)});
            Path(streets,"竹林小路",2.55f,new Vector2[]{WorkshopGround(-6.55f*ShopWidth,0),WestLanding,
                new(-57.52f,-3.95f),new(-58.34f,-1.72f),new(-58.15f,2.3f),
                new(-57.6f,6.3f),new(-55.9f,8.8f)});
            Path(streets,"林口横巷",2.64f,new Vector2[]{new(-28.9f,2.34f),new(-31.15f,5.18f),
                new(-32.1f,7.9f),new(-34,13.5f),new(-43,20)});
        }

        void ConnectWorkshopDoors(Transform doors)
        {
            bool fitted=doors.parent.Find("Model_workshop")!=null;
            float doorX=fitted?MainDoor:0, doorZ=fitted?DoorFront:Front-.58f;
            float side=fitted?-6.72f*ShopWidth:West-.55f;
            DoorAt("WorkshopSouthEntranceTrigger",doors,P(doorX,1.1f,doorZ),0,3.0f);
            Attach("WorkshopSouthMarker",doors,P(doorX,.08f,doorZ-.16f),180);
            Attach("WorkshopSouthSpawn",doors,P(doorX,1f,fitted?YardLane:Front-3.1f),180);
            DoorAt("WorkshopNorthEntranceTrigger",doors,P(side,1.1f,0),90,2.25f);
            Attach("WorkshopNorthMarker",doors,P(side-.18f,.08f,0),270);
            Attach("WorkshopNorthSpawn",doors,P(fitted?SideLane:West-2.9f,1,0),270);
        }

        // The imported shell has a plain gable on the bamboo side. Give
        // the retained west trigger a visible timber entrance of its own.
        static void DrawWorkshopSideDoor(RiversideMesh m)
        {
            m.Box(P(0,1.41f,.43f),P(2.42f,2.79f,.95f),0x503322);
            for(int i=0;i<8;i++)
            {
                float x=(i-3.5f)*.27f;
                m.Box(P(x,1.39f,-.073f),P(.26f,2.54f,.091f),
                    Tone(0xc28a48,.94f+.03f*(i*5%4)));
            }
            foreach(int s in new[]{-1,1})
            {
                float x=s*1.19f;
                m.Box(P(x,1.52f,-.08f),P(.22f,2.91f,.30f),0x875126);
                m.Box(P(x,.20f,-.09f),P(.32f,.35f,.37f),0xb2a280);
                foreach(float h in new[]{.73f,2.04f})
                {
                    m.Box(P(s*.941f,h,-.132f),P(.28f,.082f,.036f),0x563622);
                    m.Rod(P(s*.84f,h,-.166f),P(s*.84f,h,-.148f),.025f,.024f,0xd89d4d);
                }
                m.Rod(P(s*.24f,1.37f,-.14f),P(s*.24f,1.37f,-.19f),.094f,.07f,0x5d4127,8);
                for(int k=0;k<10;k++)
                {
                    Vector3 Ring(float theta)=>P(s*.24f+.103f*Mathf.Sin(theta),
                        1.27f+.103f*Mathf.Cos(theta),-.215f);
                    m.Rod(Ring(k*Mathf.PI/5),Ring((k+1)*Mathf.PI/5),.022f,.022f,0xdfb358,5);
                }
            }
            m.Box(P(0,2.82f,-.09f),P(2.81f,.22f,.48f),0x774724);
            m.Box(P(0,2.98f,-.12f),P(3.06f,.11f,.68f),0x9c652d);
            for(int i=-5;i<=5;i++)
            {
                float x=i*.276f;
                float lift=.16f*Mathf.Pow(Mathf.Abs(i)/5f,4);
                var front=P(x,3.04f+lift,-.78f);
                var back=P(x,3.45f,.14f);
                m.Rod(front,back,.158f,.15f,i%2==0?0x514e49:0x615c57,9);
                m.Rod(front-P(0,0,.035f),front,.166f,.169f,0x484944,9);
            }
            CutBlock(m,P(-1.4f,.142f,-.46f),Vector3.right,Vector3.forward,2.8f,.72f,.15f,0xb6a27f,.043f,.076f);
        }

        void PlaceWorkshop(Transform south)
        {
            work=HouseAt(south,WorkshopLotName,At(WorkshopSite),WorkshopYaw,WorkshopWidth,WorkshopDepth,WorkshopEaves,HouseUse.Workshop,3);
            Block(work,"竹料架","BambooRack",P(7.65f,0,Front-1.05f),m=>{
                for(int j=0;j<10;j++) m.Rod(P(-1.14f,.20f+j%3*.105f,(j/3)*.145f),P(1.3f,.23f+j%3*.105f,(j/3)*.145f),.065f,.058f,0x92a05d);
                for(int s=-1;s<=1;s+=2)m.Box(P(s*.89f,.13f,.20f),P(.20f,.25f,1.07f),Beam);
            });

            var porch=Block(work,"晒帘门廊","WorkshopPorch",P(0,0,Front),DrawWorkshopPorch);
            HangWorkshopSign(porch);
            var fixtures=Group(porch,"廊柱与样帘碰撞");
            foreach(int side in new[]{-1,1})
            {
                foreach(float x in new[]{2.42f,9.45f})
                    Solid(fixtures,"木柱",P(side*x,1.93f,-1.85f),P(.28f,3.86f,.28f));
                Solid(fixtures,"挂帘",P(side*4.45f,2.19f,-1.72f),P(2.55f,2.08f,.16f));
            }
        }

        static void DrawWorkshopPorch(RiversideMesh m)
        {
            // Separate roofs leave an open central bay above the door and its hanging sign.
            foreach(int side in new[]{-1,1})
            {
                float bay=side*5.98f;
                for(int j=0;j<9;j++)
                {
                    float left=bay-3.65f+j*.81f, right=left+.81f;
                    int gold=Tone(0xc49955,.94f+.035f*(j%3));
                    m.Top(P(left,4.82f,-.09f),P(right,4.82f,-.09f),P(right,3.96f,-2.10f),P(left,3.96f,-2.10f),gold);
                    m.Rod(P(left,4.83f,-.09f),P(left,3.97f,-2.10f),.035f,.034f,0xe0bb74,5);
                }
                m.Box(P(bay,3.90f,-2.07f),P(7.45f,.17f,.18f),Beam);
                foreach(float x in new[]{side*2.42f,side*9.45f})
                {
                    m.Box(P(x,.18f,-1.85f),P(.48f,.36f,.47f),Stone);
                    m.Box(P(x,2.05f,-1.85f),P(.22f,3.80f,.21f),Wood);
                    m.Rod(P(x,3.24f,-1.84f),P(x,4.22f,-.90f),.065f,.065f,Beam,5);
                }
                // Two full frames hung on the drying rail: pale bamboo edged in vermilion and indigo.
                float cx=side*4.45f;
                int binding=side<0?0xa44535:0x49676b;
                m.Box(P(cx,2.19f,-1.71f),P(2.55f,2.08f,.10f),binding);
                m.Box(P(cx,2.19f,-1.78f),P(2.38f,1.89f,.05f),side<0?0xcecc9e:0xe1bf7d);
                for(int i=0;i<12;i++)
                    m.Box(P(cx,1.34f+i*.152f,-1.818f),P(2.37f,.026f,.025f),0x9f895f);
                foreach(int edge in new[]{-1,1})
                {
                    float x=cx+edge*.89f;
                    m.Rod(P(x,3.18f,-1.70f),P(x,3.92f,-1.85f),.027f,.027f,Beam,5);
                    m.Box(P(x,2.19f,-1.839f),P(.027f,1.90f,.026f),binding);
                }
            }
            m.Box(P(0,4.23f,-1.85f),P(5.25f,.23f,.31f),Beam);
            m.Box(P(0,3.75f,-1.95f),P(4.84f,1.0f,.20f),Wood);
            for(int row=0;row<3;row++)
                for(int col=0;col<8;col++)
                    m.Box(P((col-3.5f)*.80f,.032f,-.65f-row*.91f),P(.78f,.059f,.88f),
                        (row+col)%3==0?0xb7b19b:0xc8c1a9);
        }

        static void HangWorkshopSign(Transform porch)
        {
            const string plaquePath=ArtPath+"/WorkshopPlaque";
            var material=AssetDatabase.LoadAssetAtPath<Material>(plaquePath+".mat");
            if(material==null)
            {
                var artwork=AssetDatabase.LoadAssetAtPath<Texture2D>(plaquePath+".png");
                if(artwork==null) throw new System.IO.FileNotFoundException(plaquePath+".png");
                var shader=Shader.Find("Universal Render Pipeline/Unlit");
                material=new Material(shader){name="工坊漆木匾"};
                material.SetTexture("_BaseMap",artwork);
                AssetDatabase.CreateAsset(material,plaquePath+".mat");
            }
            var sign=Group(porch,"工坊匾额");
            sign.localPosition=P(0,3.75f,-2.058f);
            sign.localScale=P(4.68f,.90f,1);
            sign.gameObject.AddComponent<MeshFilter>().sharedMesh=Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var renderer=sign.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

    }
}
