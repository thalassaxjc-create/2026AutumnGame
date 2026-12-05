using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
using static GuiLian.Riverside.RiversideMesh;

namespace GuiLian.Riverside
{
    internal sealed partial class RiversideLayout
    {
        Transform Original(string name)
        {
            if(!inherited.TryGetValue(name,out var t) || t==null) throw new InvalidOperationException("原场景缺少 "+name);
            return t;
        }

        // Keep the original objects, including their serialized quest, dialogue and transition references.
        Transform Attach(string name,Transform owner,Vector3 local,float yaw=0,bool conform=true)
        {
            Transform t=Original(name);
            t.SetParent(owner,true); t.SetLocalPositionAndRotation(local,Quaternion.Euler(0,yaw,0));
            if(conform)
            {
                Vector3 p=t.position-Origin;
                t.position=Origin+At(p.x,p.z,local.y);
            }
            return t;
        }

        void DoorAt(string name,Transform owner,Vector3 position,float yaw,float width)
        {
            var door=Attach(name,owner,position,yaw);
            var collider=door.GetComponent<BoxCollider>();
            collider.size=P(width,2.2f,.84f); collider.center=Vector3.zero;
        }

        void Connect()
        {
            var arrival=Group(entrance,"人物与到达点");
            Attach("村口大爷",arrival,P(1.55f,1f,-1.45f),-70);
            Transform player=Original("Player");
            player.SetPositionAndRotation(Origin+At(45.2f,43.9f,1f),Quaternion.Euler(0,-115,0));
            Original("Main Camera").GetComponent<CameraFollow>().SnapToTarget();
            var night=Attach("黑衣小贩",nightLot,P(.42f,0,-1.48f)).GetComponent<VillageMarketDialogue>();
            Transform lamp=Block(nightLot,"开市灯","NightLantern",P(-.48f,2.14f,0),m=>RiversideModels.Lantern(m,Vector3.zero,.29f));
            var light=Group(lamp,"灯光").gameObject.AddComponent<Light>();
            light.type=LightType.Point;light.color=new Color(1,.62f,.25f);light.range=4.0f;light.intensity=1.25f;
            nightLot.gameObject.AddComponent<VillageNightLantern>().Configure(night,lamp.gameObject);

            Attach("舅舅",estate,P(-2.5f,1,-3.35f));
            var hallEntry=Group(hall,"正屋进出");
            DoorAt("HomeEntranceTrigger",hallEntry,P(1.70f,1.12f,-3.58f),0,2.22f);
            Attach("HomeHallEntranceMarker",hallEntry,P(1.70f,.07f,-3.24f),180);
            Attach("HomeHallCourtyardSpawn",hallEntry,P(1.7f,1f,-5.72f),180);
            Attach("HomeEastExteriorSpawn",estate,P(10.6f,1,-3.1f),-90);
            Attach("HomeExteriorSpawn",estate,P(-.4f,1,-9.65f),0);
            Attach("HomeEastEntranceMarker",estate,P(8.7f,.08f,-3.1f),90);
            Attach("HomeEntranceMarker",estate,P(-.4f,.08f,-7.7f),180);
            // The historical alternate home trigger is disabled; its spawn ID stays valid for old flows.
            Attach("HomeEastEntranceTrigger",estate,P(8.7f,1.1f,-3.05f),90);
            var workshopDoors=Group(work,"工坊进出");
            DoorAt("WorkshopSouthEntranceTrigger",workshopDoors,P(0,1.10f,-4.48f),0,2.35f);
            Attach("WorkshopSouthMarker",workshopDoors,P(0,.08f,-4.13f),180);
            Attach("WorkshopSouthSpawn",workshopDoors,P(0,1,-6.5f),180);
            DoorAt("WorkshopNorthEntranceTrigger",workshopDoors,P(-8.02f,1.1f,0),90,2.25f);
            Attach("WorkshopNorthMarker",workshopDoors,P(-7.70f,.08f,0),270);
            Attach("WorkshopNorthSpawn",workshopDoors,P(-10.35f,1,0),270);

            Attach("王老板",Tea,P(.70f,0,-1.57f));
            Attach("铁匠",Smith,P(.64f,0,-1.56f));
            Attach("杂货商",Goods,P(.65f,0,-1.55f));
            Attach("集市东头富商",market,P(14.4f,0,-1.5f));
            var liDoor=Attach("StreetHouse_CEntranceMarker",li,P(0,0,-3.16f));
            var liFront=Attach("李婶家",liDoor,Vector3.zero);
            Attach("李婶",liFront,P(-.63f,0,-1.04f));
            Attach("府上管事",official,P(-.76f,0,-4.35f));
            Attach("茶摊招牌",Tea,P(2.60f,2.25f,-.66f));
            Attach("铁匠铺招牌",Smith,P(2.60f,2.25f,-.60f));
            Attach("杂货摊招牌",Goods,P(2.57f,2.25f,-.60f));
            Attach("李婶家招牌",liFront,P(2.65f,2.25f,0));
        }

        void RemoveOldScenery()
        {
            // Move all functional village actors first. The four authored forest groups keep their
            // original world coordinates, harvest IDs, patrol, lock, soil and occlusion behaviour.
            foreach(string name in new[]{"Terrain","Mountains","River","Bridge","Roads","Courtyard","Kitchen","Bedroom",
                "WorkshopExterior","VillageBuildings","VillageEntrance","村镇美术","Ground"})
                Object.DestroyImmediate(Original(name).gameObject);
            Transform forest=Group(map,"西麓 · 青竹林与李家斑竹地");
            foreach(string name in new[]{"BambooForest","NatureExpandedForest","NatureForestSoil","LiSpottedBambooGrove"})
                Original(name).SetParent(forest,true);
        }

        void Lighting()
        {
            Camera camera=Original("Main Camera").GetComponent<Camera>();
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=new Color32(236,239,227,255);
            RenderSettings.fog=true; RenderSettings.fogMode=FogMode.Linear;
            RenderSettings.fogStartDistance=85; RenderSettings.fogEndDistance=215;
            RenderSettings.fogColor=new Color32(216,230,213,255);
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color32(193,209,208,255);
            RenderSettings.ambientEquatorColor=new Color32(163,167,148,255);
            RenderSettings.ambientGroundColor=new Color32(132,127,109,255);
            var l=Original("Directional Light").GetComponent<Light>();
            l.transform.rotation=Quaternion.Euler(49,-32,0);
            l.color=new Color32(255,242,213,255);l.intensity=1.12f;l.shadows=LightShadows.Soft;l.shadowStrength=.68f;
        }
    }
}
