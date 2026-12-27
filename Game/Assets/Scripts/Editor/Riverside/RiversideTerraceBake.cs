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
            FitPark(terrain);
            var landingFloor = landing.Find("地面碰撞").GetComponent<MeshCollider>();
            landingFloor.sharedMesh = null;
            landingFloor.sharedMesh = landing.Find("Model").GetComponent<MeshFilter>().sharedMesh;
            foreach (Transform group in new[]{map.Find("南街 · 舅舅宅院与工坊"), map.Find("中街 · 街坊与府邸"),
                         map.Find("北街 · 市集")})
                foreach (Transform lot in group)
                    if (lot.name!="舅舅家") Seat(lot);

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
            InstallGuidance(map.gameObject.scene);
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

            FitSouth();
            MarketPaving(Original("市集广场"));
            Paths(map.Find("街巷 · 石板路"));
            BakeDirections();
            FinishTerraces();
        }

        void BuildStonework(bool lanesOnly)
        {
            Transform terrain = map.Find("地形 · 河湾与山脊");
            var root = terrain.Find("石砌台地") ?? Group(terrain,"石砌台地");
            var stairs = terrain.Find("石阶") ?? Group(terrain,"石阶");
            var oldFlight = stairs.Find("药草巷石阶");
            if (oldFlight) Object.DestroyImmediate(oldFlight.gameObject);
            var stone = AssetDatabase.LoadAssetAtPath<Material>(ArtPath + "/MossyBlockWall/MossyBlockWall.mat");
            var treads = AssetDatabase.LoadAssetAtPath<Material>(ArtPath + "/LimestoneSteps/LimestoneSteps.mat");
            if (!stone || !treads) throw new IOException("缺少挡墙或踏步材质");
            BuildPavedTerraces(root, lanesOnly, stone);
            foreach (var f in Flights)
                if(!lanesOnly || f.Name is "南院短阶" or "后巷石阶" or "正院门阶" or "西后门阶" or "望市长阶")
                {
                    var stair = Block(stairs,f.Name,f.Name,Point(f.Foot,f.Low),m=>StoneFlight(m,f),f.Yaw);
                    var renderer = stair.Find("Model").GetComponent<MeshRenderer>();
                    var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                    if (RiversideWallUV.Apply(mesh, stairSides: true)) EditorUtility.SetDirty(mesh);
                    SetStoneMaterials(renderer, new[] { stone, treads });
                }
        }

        static void SetStoneMaterials(MeshRenderer renderer, Material[] slots)
        {
            if (renderer.sharedMaterials.SequenceEqual(slots)) return;
            renderer.sharedMaterials = slots;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }

        void BuildPavedTerraces(Transform root, bool lanesOnly, Material stone)
        {
            const string path = ArtPath + "/IvoryFlagstone/IvoryFlagstone.mat";
            var paving = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!paving) throw new IOException("缺少石坪材质");

            void Pave(Terrace tier, string key, int? wallSeed = null)
            {
                var lot = Block(root, tier.Name, key, Vector3.zero, m => {
                    if (wallSeed.HasValue) Masonry(m, tier, wallSeed.Value);
                    // Follow the original bed outline, just below the road and wall caps.
                    // The normal map supplies the joints, so omit the old individual stones.
                    m.BeginPaving();
                    Vector3 V(Vector2 p) => Point(p, tier.Level + .0425f);
                    Strips(new[] { tier.Rim }, (a,b,c,d) => {
                        if (!tier.Contains((a+b+c+d)*.25f)) return;
                        if ((b-a).sqrMagnitude > .0000001f) m.Top(V(a),V(b),V(c),0xffffff);
                        if ((c-d).sqrMagnitude > .0000001f) m.Top(V(a),V(c),V(d),0xffffff);
                    });
                });
                var renderer = lot.Find("Model").GetComponent<MeshRenderer>();
                if (wallSeed.HasValue)
                {
                    var wall = renderer.GetComponent<MeshFilter>().sharedMesh;
                    if (RiversideWallUV.Apply(wall)) EditorUtility.SetDirty(wall);
                }
                SetStoneMaterials(renderer, wallSeed.HasValue ? new[] { stone, paving } : new[] { paving });
            }

            int index = 0;
            foreach (var tier in Levels)
            {
                int seed = 78 + index++*17;
                // The courtyard's visible floor and walls are part of Model_home.
                if(tier.Level==HomeDeck || (lanesOnly && tier.Level!=SouthLevel && tier.Level!=MarketLevel)) continue;
                Pave(tier, tier.Name, seed+5);
            }

            var workshopYard = new Terrace("工坊 · 晒篾场",.006f)
                .To(-55.8f,-10.4f).To(-50.4f,-13.4f).To(-44.3f,-14.10f)
                .To(-40.6f,-15.22f).To(-38.75f,-18.07f).To(-34.1f,-19.06f)
                .To(-31.18f,-18.54f).To(-30.8f,-9.04f).To(-29.75f,-3.0f)
                .To(-26.32f,-.96f).To(-24.55f,2.32f).To(-29.5f,4.55f)
                .To(-35.6f,3.94f).To(-42.65f,2.14f).To(-52.4f,-1.37f).To(-56.5f,-4.36f);
            var promenade = new Terrace("南巷 · 溪滩",.006f)
                .To(-31.1f,-38.88f).To(-26.15f,-41.67f).To(-22.65f,-42.1f).To(-16.4f,-42.53f).To(-5.8f,-42.8f)
                .To(5,-38.9f).To(11.5f,-34.8f).To(15.61f,-30f).To(17.24f,-25.56f)
                .To(-8,-24.1f).To(-24.2f,-24.26f).To(-28.32f,-21.62f)
                .To(-31.18f,-18.54f).To(-34.1f,-19.06f).To(-36.15f,-26.54f).To(-34.5f,-31.3f);
            Pave(workshopYard, "WorkshopApron");
            Pave(promenade, "LowerQuay");
        }

        void FinishTerraces()
        {
            BuildStonework(false);
            var terrain=map.Find("地形 · 河湾与山脊");
            foreach (Transform t in terrain.Find("行走边界"))
            {
                var wall = t.GetComponent<BoxCollider>();
                Vector3 p = t.localPosition;
                t.localPosition = P(p.x,1.8f,p.z);
                wall.size = P(wall.size.x,6.2f,wall.size.z);
            }
            var plants = map.Find("阶边 · 果木与矮灌") ?? Group(map,"阶边 · 果木与矮灌");
            PlantBanks(plants);
            RestoreGarden(map);
            BakeStoneLight();
        }

        void PlantBanks(Transform plants,bool lanesOnly=false)
        {
            // A planted corner frames each landing. Leave a clear view down the stair
            // axes, especially between the market and the bridge.
            Vector3[] sites = {
                P(-32.33f,.88f,-32.82f),P(-31.94f,.59f,-37.32f),P(-17.78f,.63f,-36.4f),
                P(-13.6f,.84f,-41.6f),P(-6.45f,.79f,-40.04f),P(-1.4f,1.12f,-36.2f),
                P(7.9f,.75f,-33.95f),P(10.9f,.88f,-30.68f),P(13.2f,.79f,-28.45f),
                P(-11.73f,.62f,-26.6f),P(-8.07f,.79f,-27.7f),P(-0.25f,.77f,-27.78f),
                P(4.3f,1.03f,-25.52f),P(20.51f,.73f,-20.68f),P(18.06f,.58f,-14.59f),
                P(12.02f,.84f,-12.4f),P(16.04f,.75f,-9.15f),P(22.73f,.71f,-9.4f),
                P(26.11f,.79f,-4.74f),P(27.81f,.93f,-2.38f),P(16.3f,.79f,.64f),
                P(-31.95f,.67f,-19.02f),P(-32.65f,.82f,-13.12f),P(-33.24f,.87f,-12.14f),
                P(-39.7f,.71f,-14.31f),P(-49.50f,.87f,-15.29f),P(-57.89f,.80f,-12.60f),
                P(-27.65f,.69f,-.29f),P(-23.51f,.61f,5.55f),P(-20.78f,.83f,-.64f),
                P(-18.22f,.75f,-1.45f),P(-11.47f,.89f,3.86f),P(-7.16f,.64f,5.59f),
                P(-2.95f,.72f,2.23f),P(6.95f,.82f,4.44f),P(8.24f,.57f,2.74f),
                P(15.51f,.85f,4.04f),P(20.25f,.9f,2.41f),P(27.4f,.74f,2.39f),
                P(8.6f,.73f,10.17f),P(19.3f,.78f,9.49f),P(27.66f,.73f,15.68f),
                P(27.06f,.91f,19.4f),P(18.31f,.77f,21.09f),P(18.75f,.87f,22.99f),
                P(17.98f,.62f,18.83f),P(5.44f,.64f,23.71f),P(5.74f,.55f,20.52f),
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
                if(lanesOnly && (site.x>0 || site.z>0) && (i<45 || i>47)) continue;
                int variant = (i*3+1)%4;
                var shrub = Block(plants,"阶畔灌丛 "+(i+1).ToString("00"),"StoneVerge"+variant,
                    At(site.x,site.z),null,i*131f%360);
                shrub.localScale = Vector3.one * site.y;
            }
        }

        // Local rebake for the playable FBX village. Leave shops, the forest,
        // camera, quests and the other terraces at their authored transforms.
        void FitVillageLanes()
        {
            InstallGuidance(map.gameObject.scene);
            FitSouth();
            var terrain=map.Find("地形 · 河湾与山脊");
            Visual("VillageLand",MakeLand);
            Visual("BendingStream",MakeWater);
            FitPark(terrain);
            ReplaceVillageFloor(terrain.Find("村台与溪岸"));
            BuildStonework(true);
            Paths(map.Find("街巷 · 石板路"));
            BakeDirections();
            var trees=map.Find("果树 · 巷口与溪岸");
            foreach(int i in new[]{1,4,5})
            {
                var site=OrchardTrees[i-1];
                var t=trees.Find("果树 "+i.ToString("00"));
                t.localPosition=At(site.x,site.z);
                t.localScale=Vector3.one*site.y;
            }
            var verge=map.Find("竹丛 · 篱落与石埠");
            foreach(int i in new[]{1,2,3,17,28})
                verge.Find("草石花境 "+i.ToString("00")).localPosition=At(GardenVerges[i-1]);
            foreach(int i in new[]{1,2})
                verge.Find("菜圃竹篱 "+i).localPosition=At(KitchenGardens[i-1]);
            PlantBanks(map.Find("阶边 · 果木与矮灌"),true);
            BakeStoneLight();
        }

        public static void BakeVillageLanes() => BakeTerraces(true);

        // Entry point for an existing Riverside scene. Work only on the authored
        // village groups. The forest, bamboo clusters and quest object IDs stay intact.
        public static void BakeTerraces() => BakeTerraces(false);

        static void BakeTerraces(bool lanesOnly)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请先退出播放模式。");
            Scene scene = World();
            var root = scene.GetRootGameObjects().Single(go => go.name==RootName).transform;
            var project = new RiversideLayout(scene,root);
            if(lanesOnly) project.FitVillageLanes();
            else project.FitExistingVillage();
            AssetDatabase.SaveAssets();
            Physics.SyncTransforms();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("河湾村场景保存失败。");
            Debug.Log($"河湾村已保存，台地 {Levels.Length}，石阶 {Flights.Length}。");
            Verify();
            if(!lanesOnly) Overview();
        }
    }
}
