using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using static GuiLian.Riverside.RiversideMesh;

namespace GuiLian.Riverside
{
    internal sealed partial class RiversideLayout
    {
        static void ReplaceVillageFloor(Transform land)
        {
            var floor = new RiversideMesh();
            MakeVillageFloor(floor);
            var surface = land.Find("地面碰撞").GetComponent<MeshCollider>();
            surface.sharedMesh = null;
            surface.sharedMesh = SaveMesh("VillageWalk",floor);
            EditorUtility.SetDirty(surface);
        }

        static void Seat(Transform item)
        {
            var p = item.position-Origin;
            item.position = Origin+At(p.x,p.z);
        }

        void FitExistingVillage()
        {
            var terrain = map.Find("地形 · 河湾与山脊");
            var ground = terrain.Find("村台与溪岸");
            var landing = terrain.Find("桥东村口台地");
            Visual("VillageLand",MakeLand);
            Visual("GateBank",MakeLanding);
            Visual("BendingStream",MakeWater);
            Ridges(terrain);
            ReplaceVillageFloor(ground);
            var landingFloor = landing.Find("地面碰撞").GetComponent<MeshCollider>();
            landingFloor.sharedMesh = null;
            landingFloor.sharedMesh = landing.Find("Model").GetComponent<MeshFilter>().sharedMesh;
            foreach (Transform group in new[]{map.Find("南街 · 舅舅宅院与工坊"), map.Find("中街 · 街坊与府邸"),
                         map.Find("北街 · 市集")})
                foreach (Transform lot in group) Seat(lot);

            // Previous stall children were individually offset to sit on a continuous
            // hillside. Re-seat their original transforms on the level shop fronts.
            foreach (string name in new[]{"StreetHouse_CEntranceMarker","李婶家","王老板","铁匠","杂货商",
                         "李婶","集市东头富商","府上管事"})
                Seat(Original(name));
            foreach (string name in new[]{"茶摊招牌","铁匠铺招牌","杂货摊招牌","李婶家招牌"})
            {
                Transform sign = Original(name);
                Vector3 pos = sign.localPosition;
                sign.localPosition = P(pos.x,2.25f,pos.z);
            }
            var directions = map.Find(GuidancePolishSetup.GuidanceRootName);
            Original("集市岔路牌").position = Origin + At(12.15f,27.8f);
            foreach (Transform marker in directions.Find(GuidancePolishSetup.SignpostRootName)) Seat(marker);
            foreach (Transform t in directions.Find(GuidancePolishSetup.BoundaryRootName)) Seat(t);

            var trees = map.Find("果树 · 巷口与溪岸");
            for (int i=0; i<OrchardTrees.Length; i++)
            {
                Vector3 site = OrchardTrees[i];
                var root = trees.Find("果树 "+(i+1).ToString("00"));
                root.localPosition = At(site.x,site.z);
                root.localScale = Vector3.one*site.y;
            }
            var verge = map.Find("竹丛 · 篱落与石埠");
            for (int i=0; i<GardenVerges.Length; i++)
                verge.Find("草石花境 "+(i+1).ToString("00")).localPosition = At(GardenVerges[i]);
            for (int i=0; i<KitchenGardens.Length; i++)
                verge.Find("菜圃竹篱 "+(i+1)).localPosition = At(KitchenGardens[i]);
            for (int i=1; i<=7; i++)
            {
                var old = verge.Find("中街石级 "+i);
                if (old!=null && old.Find("Model")?.GetComponent<MeshFilter>()?.sharedMesh?.name=="MarketStep")
                    Object.DestroyImmediate(old.gameObject);
            }

            MarketPaving(Original("市集广场"));
            Paths(map.Find("街巷 · 石板路"));
            FinishTerraces();
        }

        void FinishTerraces()
        {
            Transform terrain = map.Find("地形 · 河湾与山脊");
            var root = terrain.Find("石砌台地") ?? Group(terrain,"石砌台地");
            var stairs = terrain.Find("石阶") ?? Group(terrain,"石阶");
            int index = 0;
            foreach (var tier in Levels)
            {
                int seed = 78 + index++*17;
                Block(root,tier.Name,tier.Name,Vector3.zero,m => {
                    Flagstones(m,tier,seed);
                    Masonry(m,tier,seed+5);
                });
            }
            foreach (var f in Flights)
                Block(stairs,f.Name,f.Name,Point(f.Foot,f.Low),m=>StoneFlight(m,f),f.Yaw);

            var workshopYard = new Terrace("工坊 · 晒篾场",.006f)
                .To(-56,-10.3f).To(-52.4f,-15).To(-44.7f,-15.8f).To(-36.2f,-13.86f)
                .To(-32.7f,-10.88f).To(-32.84f,-3.91f).To(-36.4f,-1.43f)
                .To(-47,-3.4f).To(-56.7f,-7.11f);
            var promenade = new Terrace("南巷 · 溪滩",.006f)
                .To(-31.1f,-38.88f).To(-16.4f,-42.53f).To(-5.8f,-42.8f)
                .To(5,-38.9f).To(11.5f,-34.8f).To(15.61f,-30f).To(17.24f,-25.56f)
                .To(-8,-24.1f).To(-29.66f,-25.99f).To(-34.5f,-31.3f);
            Block(root,workshopYard.Name,"WorkshopApron",Vector3.zero,m=>Flagstones(m,workshopYard,274));
            Block(root,promenade.Name,"LowerQuay",Vector3.zero,m=>Flagstones(m,promenade,345));

            foreach (Transform t in terrain.Find("行走边界"))
            {
                var wall = t.GetComponent<BoxCollider>();
                Vector3 p = t.localPosition;
                t.localPosition = P(p.x,1.8f,p.z);
                wall.size = P(wall.size.x,6.2f,wall.size.z);
            }
            var plants = map.Find("阶边 · 果木与矮灌") ?? Group(map,"阶边 · 果木与矮灌");
            PlantBanks(plants);
            PlantPockets(map.Find("果树 · 巷口与溪岸"),true);
            PlantPockets(map.Find("竹丛 · 篱落与石埠"),false);
            PlantPockets(plants,false);
            BakeStoneLight();
        }

        void PlantBanks(Transform plants)
        {
            // A planted corner frames each landing. Leave a clear view down the stair
            // axes, especially between the market and the bridge.
            Vector3[] sites = {
                P(-30.9f,.88f,-32.1f),P(-27.5f,.59f,-38.9f),P(-19.1f,.63f,-38.5f),
                P(-13.6f,.84f,-39.65f),P(-6.45f,.79f,-40.04f),P(-1.4f,1.12f,-36.2f),
                P(7.9f,.75f,-33.95f),P(10.9f,.88f,-30.68f),P(13.2f,.79f,-28.45f),
                P(-13.48f,.7f,-27.59f),P(-8.07f,.79f,-27.7f),P(-0.25f,.77f,-27.78f),
                P(4.3f,1.03f,-25.52f),P(20.51f,.73f,-20.68f),P(18.06f,.58f,-14.59f),
                P(12.02f,.84f,-12.4f),P(16.04f,.75f,-9.15f),P(22.73f,.71f,-9.4f),
                P(26.11f,.79f,-4.74f),P(27.81f,.93f,-2.38f),P(16.3f,.79f,.64f),
                P(-32.85f,.67f,-18.91f),P(-32.96f,.82f,-13.86f),P(-34.02f,.87f,-13.35f),
                P(-39.7f,.71f,-14.31f),P(-52.75f,.92f,-14.39f),P(-56.32f,.85f,-11.21f),
                P(-29.68f,.69f,-0.5f),P(-23.51f,.61f,5.55f),P(-20.78f,.83f,-.64f),
                P(-18.22f,.75f,-0.45f),P(-11.47f,.89f,3.86f),P(-7.16f,.64f,5.59f),
                P(-2.95f,.72f,2.23f),P(6.95f,.82f,4.44f),P(8.24f,.57f,2.74f),
                P(15.51f,.85f,4.04f),P(20.25f,.9f,2.41f),P(27.4f,.74f,2.39f),
                P(8.6f,.73f,10.17f),P(19.3f,.78f,9.49f),P(27.66f,.73f,15.68f),
                P(27.06f,.91f,19.4f),P(18.31f,.77f,21.09f),P(18.75f,.87f,22.99f),
                P(11.25f,.69f,19.68f),P(11.44f,.62f,24.81f),P(5.87f,.61f,19.94f),
                P(3.19f,.76f,26.28f),P(-1.7f,.76f,26.35f),P(-15.49f,.61f,14.52f),
                P(-7.47f,.62f,18.75f),P(-7.62f,.84f,11.03f),P(-12.93f,.64f,26.68f),
                P(-13.7f,.66f,36.29f),P(-5.75f,.73f,37.98f),P(6.78f,.69f,42.38f),
                P(12.56f,.78f,47.3f),P(15.33f,.9f,41.75f),P(18.71f,.91f,36.14f),
                P(16.77f,.79f,34.14f),P(24.88f,.86f,29.18f),P(27.78f,.79f,24.65f),
                P(38.16f,.83f,35.88f),P(39.64f,.74f,36.63f),P(46.9f,.66f,41.28f)
            };
            for (int i=0; i<sites.Length; i++)
            {
                var site = sites[i];
                int variant = (i*3+1)%4;
                var shrub = Block(plants,"阶畔灌丛 "+(i+1).ToString("00"),"StoneVerge"+variant,
                    At(site.x,site.z),null,i*131f%360);
                shrub.localScale = Vector3.one * site.y;
            }
        }

        // Entry point for an existing Riverside scene. Work only on the authored
        // village groups. The forest, bamboo clusters and quest object IDs stay intact.
        public static void BakeTerraces()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请先退出播放模式。");
            Scene scene = World();
            var root = scene.GetRootGameObjects().Single(go => go.name==RootName).transform;
            var project = new RiversideLayout(scene,root);
            project.FitExistingVillage();
            AssetDatabase.SaveAssets();
            Physics.SyncTransforms();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("河湾村场景保存失败。");
            Debug.Log($"河湾村已保存，台地 {Levels.Length}，石阶 {Flights.Length}。");
            Verify();
            Overview();
        }
    }
}
