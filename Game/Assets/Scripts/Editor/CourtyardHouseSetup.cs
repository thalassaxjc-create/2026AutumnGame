using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static CurtainVillageArt.VillageModels;

namespace CurtainVillageArt
{
    static class CourtyardHouseSetup
    {
        const string Evidence = "Logs/EnvironmentArt/Courtyard";
        public const string HallMarkerName = "HomeHallEntranceMarker";
        public const string HallDoorName = "HomeHallDoor";
        const string CourtyardSpawnName = "HomeHallCourtyardSpawn";
        const float HallWidth = 18f;
        const float HallDepth = 14f;
        const float HallHeight = 4.05f;
        const float DoorWidth = 2.85f;
        const float DoorHeight = 2.85f;
        const float IndoorDoorX = 5.12f;

        static readonly Vector3 Hall = new(12f, .08f, -13.4f);
        static readonly Vector3 FrontDoor = Hall + new Vector3(IndoorDoorX, 0, -HallDepth * .5f);
        static readonly Vector3 InsideDoor = new(IndoorDoorX, .045f, -7f);

        [MenuItem("宣纸帘/历史白盒（已停用）/应用院子正屋")]
        public static void Apply()
        {
            LegacySceneToolSafety.RejectProductionSceneRewrite();
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请在编辑模式应用院子正屋。");
            string[] paths = { SceneTransitionState.WorldScenePath, SceneTransitionState.HomeScenePath };
            foreach (string path in paths)
            {
                Scene open = SceneManager.GetSceneByPath(path);
                if (open.IsValid() && open.isDirty)
                    throw new InvalidOperationException($"{open.name} 有未保存的改动。");
            }

            Directory.CreateDirectory(Evidence + "/Original");
            var palette = new VillagePalette();
            Scene previous = SceneManager.GetActiveScene();
            try
            {
                foreach (string path in paths)
                {
                    Scene scene = SceneManager.GetSceneByPath(path);
                    bool alreadyOpen = scene.IsValid() && scene.isLoaded;
                    if (!alreadyOpen) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    SceneManager.SetActiveScene(scene);
                    try
                    {
                        string backup = $"{Evidence}/Original/{scene.name}.unity";
                        if (!File.Exists(backup)) File.Copy(path, backup);
                        var art = new VillageSceneArt(scene, palette);
                        art.ReuseRoot();
                        if (path == SceneTransitionState.WorldScenePath)
                            VillageOutdoorArt.Courtyard(art);
                        else
                            VillageIndoorArt.HomeStructure(art);
                        EditorSceneManager.MarkSceneDirty(scene);
                        if (!EditorSceneManager.SaveScene(scene))
                            throw new IOException($"无法保存 {path}。");
                    }
                    finally
                    {
                        if (!alreadyOpen) EditorSceneManager.CloseScene(scene, true);
                    }
                }
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                AssetDatabase.SaveAssets();
            }
            Debug.Log("院门已通行，正屋门的内外落点已保存。");
        }

        public static void WorldStructure(VillageSceneArt art)
        {
            Transform building = art.Find("KitchenBuilding");
            float front = FrontDoor.z + .18f;
            const float wall = .36f;
            float left = Hall.x - HallWidth * .5f;
            float right = Hall.x + HallWidth * .5f;
            float leftJamb = FrontDoor.x - DoorWidth * .5f;
            float rightJamb = FrontDoor.x + DoorWidth * .5f;
            float wallY = Hall.y + HallHeight * .5f;

            Resize(building.Find("Foundation"), Hall + Vector3.up * .07f, new Vector3(HallWidth + .28f, .14f, HallDepth + .26f));
            Resize(building.Find("WallBack"), new Vector3(Hall.x, wallY, Hall.z + HallDepth * .5f - .18f),
                new Vector3(HallWidth, HallHeight, wall));
            Resize(building.Find("WallLeft"), new Vector3(right - .18f, wallY, Hall.z), new Vector3(wall, HallHeight, HallDepth));
            Resize(building.Find("WallRight"), new Vector3(left + .18f, wallY, Hall.z), new Vector3(wall, HallHeight, HallDepth));
            Resize(building.Find("WallFrontRight"), new Vector3((left + leftJamb) * .5f, wallY, front),
                new Vector3(leftJamb - left, HallHeight, wall));
            Resize(building.Find("WallFrontLeft"), new Vector3((rightJamb + right) * .5f, wallY, front),
                new Vector3(right - rightJamb, HallHeight, wall));
            Resize(building.Find("DoorLintel"), new Vector3(FrontDoor.x, Hall.y + (DoorHeight + HallHeight) * .5f, front),
                new Vector3(DoorWidth, HallHeight - DoorHeight, wall));

            Transform roof = building.Find("Roof");
            Resize(roof, Hall + Vector3.up * (HallHeight + .17f), new Vector3(HallWidth + .75f, .34f, HallDepth + .8f));
            art.Hide(roof);
            foreach (Transform piece in building)
            {
                if (piece.name.StartsWith("Wall", StringComparison.Ordinal) || piece.name == "DoorLintel")
                    art.Refinish(piece, Finish.Plaster);
                if (piece.name == "Foundation") art.Refinish(piece, Finish.Stone);
            }

            Transform northWest = art.Find("CourtyardWallNorthWest");
            Transform northEast = art.Find("CourtyardWallNorthEast");
            Resize(northWest, new Vector3((left - 2f) * .5f, 2.1f, -19.2f), new Vector3(left + 2f, 4.2f, .4f));
            Resize(northEast, new Vector3((right + 26f) * .5f, 2.1f, -19.2f), new Vector3(26f - right, 4.2f, .4f));

            Transform marker = building.Find(HallMarkerName) ?? building.Find("KitchenEntranceMarker");
            marker.name = HallMarkerName;
            marker.SetPositionAndRotation(FrontDoor, Quaternion.LookRotation(Vector3.back));
            ConnectWorld(art.Find("SceneTransition"), marker);

            art.Model("院后灶房", mesh =>
            {
                Roof(mesh, Hall, HallWidth + 1.2f, HallDepth + 1.37f, HallHeight, 2.72f);
                Gables(mesh, Hall, HallWidth, HallDepth, HallHeight, 2.72f, Finish.Plaster);
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = Hall.x + side * (HallWidth * .5f - .20f);
                    mesh.Box(Finish.DarkWood, new Vector3(x, wallY, FrontDoor.z - .015f),
                        new Vector3(.28f, HallHeight, .28f));
                }
                mesh.Box(Finish.DarkWood, Hall + new Vector3(0, HallHeight - .13f, -HallDepth * .5f),
                    new Vector3(HallWidth + .075f, .25f, .38f));
                Window(mesh, new Vector3(7.2f, 2.17f, FrontDoor.z - .12f), 2.21f, 1.40f);
                Window(mesh, new Vector3(11.53f, 2.17f, FrontDoor.z - .12f), 2.21f, 1.40f);
                Window(mesh, new Vector3(19.79f, 2.17f, FrontDoor.z - .12f), 1.40f, 1.34f);
                DoorFrame(mesh, FrontDoor);
                mesh.Box(Finish.Slate, FrontDoor + new Vector3(0, .064f, -.33f), new Vector3(3.48f, .13f, .78f));
                mesh.Box(Finish.Stone, FrontDoor + new Vector3(0, .026f, -.86f), new Vector3(3.67f, .05f, .37f));
                mesh.Box(Finish.DarkWood, FrontDoor + new Vector3(0, 3.30f, -.24f), new Vector3(2.05f, .31f, .14f));
                for (int i = -3; i <= 3; i++)
                    mesh.Box(Finish.PaleBamboo, FrontDoor + new Vector3(i * .115f, 3.30f, -.32f), new Vector3(.026f, .16f, .035f));
            });
        }

        public static Transform IndoorStructure(VillageSceneArt art)
        {
            Transform walls = art.Find("Walls");
            Transform west = walls.Find("LivingWestLeft");
            Transform east = walls.Find("LivingEastLeft");
            Resize(west, new Vector3(-8.85f, 1.75f, 0), new Vector3(.3f, 3.5f, 14));
            Resize(east, new Vector3(8.85f, 1.75f, 0), new Vector3(.3f, 3.5f, 14));
            foreach (string oldWall in new[] { "LivingWestRight", "LivingWestLintel", "LivingEastRight", "LivingEastLintel" })
                walls.Find(oldWall).gameObject.SetActive(false);

            float leftJamb = IndoorDoorX - DoorWidth * .5f;
            float rightJamb = IndoorDoorX + DoorWidth * .5f;
            const float left = -.6f;
            const float right = 9f;
            const float front = -6.85f;
            Resize(walls.Find("LivingSouthRight"), new Vector3((left + leftJamb) * .5f, 1.75f, front),
                new Vector3(leftJamb - left, 3.5f, .3f));
            Transform wing = walls.Find("LivingSouthHallWing");
            if (wing == null)
            {
                var fill = GameObject.CreatePrimitive(PrimitiveType.Cube);
                fill.name = "LivingSouthHallWing";
                SceneManager.MoveGameObjectToScene(fill, walls.gameObject.scene);
                wing = fill.transform;
                wing.SetParent(walls, false);
            }
            Resize(wing, new Vector3((rightJamb + right) * .5f, 1.75f, front), new Vector3(right - rightJamb, 3.5f, .3f));
            art.Refinish(wing, Finish.Plaster);

            Transform door = art.Find(HallDoorName) ?? art.Find("HomeDoor");
            door.name = HallDoorName;
            door.SetPositionAndRotation(InsideDoor, Quaternion.identity);
            Resize(door.Find("HomeDoorSill"), InsideDoor + new Vector3(0, -.016f, -.06f), new Vector3(DoorWidth, .06f, .66f));
            art.Find("HomeDoorEast").gameObject.SetActive(false);
            ConnectHome(art.Find("SceneTransition"), door);
            return door;
        }

        public static void ConnectWorld(Transform root, Transform marker)
        {
            SetDoor(root.Find("HomeEntranceTrigger"), marker.position + new Vector3(0, 1.10f, .10f),
                SceneTransitionState.HomeSceneName, SceneTransitionState.SpawnHomeEntrance);
            root.Find("HomeEastEntranceTrigger").gameObject.SetActive(false);
            Transform spawn = root.Find(CourtyardSpawnName);
            if (spawn == null)
            {
                spawn = new GameObject(CourtyardSpawnName).transform;
                SceneManager.MoveGameObjectToScene(spawn.gameObject, root.gameObject.scene);
                spawn.SetParent(root, false);
                spawn.gameObject.AddComponent<SceneSpawnPoint>().SetSpawnId(SceneTransitionState.SpawnHomeCourtyard);
            }
            spawn.SetPositionAndRotation(marker.position + new Vector3(0, 1f, -2.92f), Quaternion.LookRotation(Vector3.back));
        }

        public static void ConnectHome(Transform root, Transform marker)
        {
            SetDoor(root.Find("HomeExitTrigger"), marker.position + new Vector3(0, 1.10f, .11f),
                SceneTransitionState.WorldSceneName, SceneTransitionState.SpawnHomeCourtyard);
            root.Find("HomeEastExitTrigger").gameObject.SetActive(false);
            Vector3 spawn = marker.position + new Vector3(0, .955f, 2.67f);
            root.Find("HomeEntranceSpawn").SetPositionAndRotation(spawn, Quaternion.identity);
            root.Find("HomeEastEntranceSpawn").SetPositionAndRotation(spawn, Quaternion.identity);
        }

        static void SetDoor(Transform trigger, Vector3 center, string scene, string spawn)
        {
            trigger.gameObject.SetActive(true);
            trigger.SetPositionAndRotation(center, Quaternion.identity);
            BoxCollider box = trigger.GetComponent<BoxCollider>();
            box.enabled = true;
            box.isTrigger = true;
            box.center = Vector3.zero;
            box.size = new Vector3(DoorWidth - .12f, 2.2f, .70f);
            trigger.GetComponent<DoorTransition>().Configure(scene, spawn, string.Empty);
        }

        static void Resize(Transform item, Vector3 center, Vector3 size)
        {
            item.SetPositionAndRotation(center, Quaternion.identity);
            item.localScale = size;
        }

        public static void DoorFrame(VillageMesh mesh, Vector3 door)
        {
            Frame(mesh, door, DoorWidth, DoorHeight, Finish.DarkWood);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 hinge = door + new Vector3(side * (DoorWidth * .5f - .06f), 0, .08f);
                Vector3 outer = hinge + new Vector3(-side * .35f, 0, 1.12f);
                mesh.Beam(Finish.Wood, hinge + Vector3.up * 1.35f, outer + Vector3.up * 1.35f, .125f, 2.49f);
                for (int n = 0; n < 3; n++)
                    mesh.Beam(Finish.DarkWood, hinge + Vector3.up * (.29f + n * .92f),
                        outer + Vector3.up * (.29f + n * .92f), .142f, .105f);
                mesh.Blob(Finish.Steel, outer + new Vector3(-side * .024f, 1.12f, -.11f),
                    new Vector3(.14f, .17f, .12f), 6);
            }
        }
    }
}


