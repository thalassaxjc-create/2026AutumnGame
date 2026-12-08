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
        const float WorkshopYaw=-12f, Front=-WorkshopDepth/2, West=-WorkshopWidth/2;
        static readonly Vector2 WorkshopSite=new(-45.5f,-4.55f);

        static Vector2 WorkshopGround(float x,float z)
        {
            Vector3 offset=Quaternion.Euler(0,WorkshopYaw,0)*P(x,0,z);
            return WorkshopSite+new Vector2(offset.x,offset.z);
        }

        void WorkshopPaths(Transform streets)
        {
            var fork=new Vector2(-26.5f,2.6f);
            Path(streets,"篾匠巷",3.0f,new Vector2[]{new(10,0),new(3,-.1f),new(-5,-.1f),new(-12,.6f),
                new(-20,2.1f),Steps("篾匠巷石阶").Head,Steps("篾匠巷石阶").Foot,fork,new(-31.1f,1.4f),WorkshopGround(13.05f,.8f),
                WorkshopGround(12.80f,-3.7f),WorkshopGround(12.0f,Front-2.1f),
                WorkshopGround(9.6f,Front-3.1f),WorkshopGround(4.7f,Front-3.1f),WorkshopGround(0,Front-3.1f)});
            if(streets.Find("竹林小路")==null)
                Path(streets,"竹林小路",2.5f,new Vector2[]{WorkshopGround(West-.20f,0),WorkshopGround(West-2.9f,0),
                new(-59.2f,-4.1f),new(-58.9f,-.1f),new(-58.7f,3.1f),new(-57.6f,6.3f),new(-55.9f,8.8f)});
            if(streets.Find("林口横巷")==null)
                Path(streets,"林口横巷",2.45f,new Vector2[]{fork,new(-30.4f,4.4f),new(-32.1f,7.9f),
                new(-34,13.5f),new(-43,20)});
        }

        void ConnectWorkshopDoors(Transform doors)
        {
            DoorAt("WorkshopSouthEntranceTrigger",doors,P(0,1.1f,Front-.58f),0,2.60f);
            Attach("WorkshopSouthMarker",doors,P(0,.08f,Front-.21f),180);
            Attach("WorkshopSouthSpawn",doors,P(0,1,Front-3.1f),180);
            DoorAt("WorkshopNorthEntranceTrigger",doors,P(West-.55f,1.1f,0),90,2.25f);
            Attach("WorkshopNorthMarker",doors,P(West-.18f,.08f,0),270);
            Attach("WorkshopNorthSpawn",doors,P(West-2.90f,1,0),270);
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
