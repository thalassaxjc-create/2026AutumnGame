using System;
using UnityEngine;
using static CurtainVillageArt.VillageModels;

namespace CurtainVillageArt
{
    static class VillageIndoorArt
    {
        static Vector3 At(float x, float z, float y = 0) => new(x, y, z);

        public static void Workshop(VillageSceneArt art)
        {
            art.Light(false);
            art.Refinish(art.Find("WorkshopFloor"), Finish.WarmPlaster);
            foreach (string mat in new[] { "BambooAreaMat", "WeavingAreaMat", "LacquerAreaMat", "ComputerAreaMat" })
                art.Hide(art.Find(mat));
            art.RefinishTree(art.Find("Tools"), Finish.Wood);
            art.Refinish(art.Find("SplittingKnife"), Finish.Steel);
            art.Refinish(art.Find("SplittingWedge"), Finish.Steel);
            DressWalls(art);
            art.Model("工坊高窗木梁与地面", mesh =>
            {
                Blocks(mesh, At(0, 0, .021f), 29.8f, 19.8f, 26, 16, Finish.Gravel, Finish.WarmPlaster);
                WorkMat(mesh, At(.85f, 6.75f), 5.54f, 3.1f, Finish.Canvas);
                WorkMat(mesh, At(-10.12f, -3.22f), 3.60f, 5.68f, Finish.GreenCloth);
                WorkMat(mesh, At(2.23f, -4.73f), 6.65f, 3.85f, Finish.WarmPlaster);
                WorkMat(mesh, At(12.07f, 6.67f), 2.95f, 2.16f, Finish.Canvas);
                mesh.Box(Finish.Moss, At(0, -.9f, -.92f), new Vector3(43, .55f, 31.8f));
                mesh.Box(Finish.Stone, At(0, 0, -.53f), new Vector3(30.35f, .95f, 20.34f));
                for (int i = 0; i < 6; i++)
                {
                    float x = -12.6f + i * 5.06f;
                    Window(mesh, At(x, 9.68f, 2.26f), 2.22f, 1.35f);
                    mesh.Box(Finish.DarkWood, At(x - 2.27f, 9.55f, 1.72f), new Vector3(.26f, 3.43f, .29f));
                }
                mesh.Box(Finish.DarkWood, At(0, 9.64f, 3.22f), new Vector3(29.92f, .29f, .32f));
                for (int i = 0; i < 4; i++)
                {
                    float z = -6.75f + i * 4.83f;
                    mesh.Box(Finish.DarkWood, At(14.57f, z, 1.68f), new Vector3(.39f, 3.36f, .23f));
                    mesh.Box(Finish.LightWood, At(14.57f, z, .29f), new Vector3(.46f, .24f, .33f));
                }
                Blocks(mesh, At(11, -11.83f, -.012f), 2.90f, 3.65f, 3, 5, Finish.Stone, Finish.Slate);
                for (int i = 0; i < 4; i++)
                    mesh.Box(Finish.Stone, At(-16.24f - i * .61f, 6.5f, -.035f), new Vector3(.56f, .14f, 2.77f));
                for (int side = -1; side <= 1; side += 2)
                {
                    mesh.Box(Finish.DarkWood, At(-14.91f, 6.5f + side * 1.56f, 1.42f), new Vector3(.28f, 2.84f, .25f));
                    mesh.Box(Finish.Wood, At(11 + side * 1.56f, -9.95f, .52f), new Vector3(.29f, 1.03f, .31f));
                }
                mesh.Box(Finish.DarkWood, At(-14.95f, 6.5f, 2.80f), new Vector3(.29f, .26f, 3.5f));
            });

            Replace(art, "BambooTable", "篾竹长案", mesh =>
            {
                Table(mesh, At(.4f, 6.60f), 3.40f, 1.35f, .91f);
                for (int i = 0; i < 5; i++)
                {
                    mesh.Tube(Finish.Bamboo, At(-.98f, 6.33f + .13f * i, .98f),
                        At(.49f, 6.33f + .13f * i, .98f), .061f, .049f, 7);
                    mesh.Tube(Finish.PaleBamboo, At(.34f + .13f * i, 6.24f, 1.01f),
                        At(1.6f - .025f * i, 6.71f + i * .062f, 1.01f), .021f, .018f, 6);
                }
                Basket(mesh, At(2.53f, 7.5f), .30f, .42f);
                for (int i = 0; i < 7; i++)
                    mesh.Box(Finish.Bamboo, At(2.48f + .037f * i, 7.29f, .48f),
                        new Vector3(.05f, .035f, .39f + .035f * i), 11 * i);
            });

            Replace(art, "LoomFrame", "带垂线与木梭的编帘架", mesh =>
            {
                Vector3 loom = At(-10.4f, -3.2f);
                for (int side = -1; side <= 1; side += 2)
                {
                    float z = side * 2.15f;
                    mesh.Box(Finish.Wood, loom + new Vector3(0, .09f, z), new Vector3(1.38f, .18f, .38f));
                    mesh.Box(Finish.DarkWood, loom + new Vector3(0, 1.08f, z), new Vector3(.21f, 2.15f, .22f));
                    mesh.Beam(Finish.Wood, loom + new Vector3(-.58f, .15f, z), loom + new Vector3(0, .88f, z), .126f, .12f);
                    mesh.Beam(Finish.Wood, loom + new Vector3(.58f, .15f, z), loom + new Vector3(0, .88f, z), .126f, .12f);
                }
                mesh.Box(Finish.DarkWood, loom + Vector3.up * 2.07f, new Vector3(.26f, .22f, 4.67f));
                mesh.Box(Finish.Wood, loom + new Vector3(0, 1.16f, 0), new Vector3(1.64f, .14f, 4.34f));
                mesh.Box(Finish.PaleBamboo, loom + new Vector3(0, 1.255f, .25f), new Vector3(1.24f, .035f, 3.51f));
                for (int i = 0; i < 35; i++)
                {
                    float z = -.0f - 1.44f + i * .103f;
                    mesh.Box(i % 5 == 0 ? Finish.LightWood : Finish.PaleBamboo,
                        loom + new Vector3(0, 1.28f, z), new Vector3(1.24f, .023f, .065f));
                }
                for (int i = 0; i < 14; i++)
                {
                    float z = -1.86f + i * .28f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 tie = loom + new Vector3(side * .035f, 1.95f, z);
                        Vector3 drop = loom + new Vector3(side * .50f, .70f + (i % 4) * .044f, z);
                        mesh.Tube(Finish.Paper, tie, drop, .015f, .015f, 4, false);
                        mesh.Blob(Finish.LightWood, drop, new Vector3(.14f, .29f, .17f), 4, .78f);
                    }
                }
                mesh.Tube(Finish.DarkWood, loom + new Vector3(-.61f, 1.33f, -1.74f),
                    loom + new Vector3(.58f, 1.33f, -1.74f), .049f, .049f);
                mesh.Tube(Finish.LightWood, loom + new Vector3(.30f, 1.35f, .43f),
                    loom + new Vector3(.82f, 1.35f, .03f), .048f, .013f);
            });
            art.Hide(art.Find("BambooStrips"), true);
            art.Hide(art.Find("Threads"), true);
            art.Hide(art.Find("WoodChipPlaceholders"), true);

            Replace(art, "LacquerTable", "大漆案、漆盘和刷具", mesh =>
            {
                Table(mesh, At(.2f, -3.6f), 2.50f, 1.20f, .91f);
                Vector3 tray = At(-.43f, -3.52f, .934f);
                mesh.Box(Finish.DarkWood, tray, new Vector3(.91f, .11f, .62f));
                mesh.Box(Finish.Red, tray + Vector3.up * .063f, new Vector3(.76f, .029f, .49f));
                Jar(mesh, At(.82f, -3.86f, .91f), .16f, .29f, Finish.Clay);
                Jar(mesh, At(1.13f, -3.84f, .91f), .12f, .22f, Finish.Slate);
                for (int i = 0; i < 3; i++)
                {
                    Vector3 tip = At(.29f + i * .23f, -3.49f, .95f);
                    mesh.Tube(Finish.Wood, tip, tip + new Vector3(.31f, .022f, .29f), .028f, .020f, 6);
                    mesh.Box(i == 1 ? Finish.Red : Finish.Steel, tip - new Vector3(.09f, -.009f, .072f), new Vector3(.19f, .062f, .095f), -37);
                }
            });
            foreach (string name in new[] { "LacquerTray", "BrushHandle", "BrushHead" }) art.Hide(art.Find(name));

            art.Model("遮檐阴干帘架", mesh =>
            {
                Vector3 rack = At(4.4f, -5.6f);
                for (int side = -1; side <= 1; side += 2)
                {
                    mesh.Box(Finish.DarkWood, rack + new Vector3(side * .87f, 1.11f, 0), new Vector3(.14f, 2.22f, .17f));
                    mesh.Box(Finish.Stone, rack + new Vector3(side * .87f, .095f, 0), new Vector3(.29f, .19f, .52f));
                }
                for (int shelf = 0; shelf < 3; shelf++)
                {
                    float y = .65f + shelf * .53f;
                    mesh.Box(Finish.Wood, rack + Vector3.up * y, new Vector3(1.81f, .073f, .43f));
                    HangingPanel(mesh, rack + new Vector3(.10f * (shelf - 1), y + .43f, -.055f - shelf * .065f),
                        1.42f - shelf * .14f, .40f, shelf == 0 ? Finish.PaleBamboo : Finish.Paper,
                        shelf == 2 ? Finish.Red : Finish.Wood);
                }
                Roof(mesh, rack, 2.29f, .90f, 2.20f, .34f);
            });
            foreach (string name in new[] { "DryingPostL", "DryingPostR", "DryingShelf1", "DryingShelf2", "DryingShelf3", "CurtainSheet_A", "CurtainSheet_B" })
                art.Hide(art.Find(name));

            art.Model("纹样样稿与包边样片", mesh =>
            {
                Vector3 card = At(12.4f, 2.01f, 1.63f);
                mesh.Box(Finish.DarkWood, card, new Vector3(2.39f, 1.17f, .13f));
                mesh.Box(Finish.Paper, card + new Vector3(0, 0, -.077f), new Vector3(2.20f, .99f, .031f));
                for (int row = 0; row < 2; row++)
                    for (int col = 0; col < 3; col++)
                        Shell(mesh, card + new Vector3(-.91f + col * .266f + row * .13f, -.18f + row * .31f, -.106f), .151f);
                for (int row = 0; row < 5; row++)
                    for (int j = 0; j < 6; j++)
                        mesh.Beam(Finish.GreenCloth, card + new Vector3(.17f + j * .115f, -.30f + row * .138f, -.106f),
                            card + new Vector3(.28f + j * .115f, -.25f + row * .138f + (j % 2) * .045f, -.106f), .024f, .024f);
                mesh.Box(Finish.Wood, card + new Vector3(.93f, -.71f, 0), new Vector3(.13f, 1.44f, .14f));
                mesh.Box(Finish.Wood, card + new Vector3(-.98f, -.71f, 0), new Vector3(.13f, 1.44f, .14f));
                for (int i = 0; i < 4; i++)
                {
                    Finish edge = i == 0 ? Finish.Red : i == 1 ? Finish.LightWood : i == 2 ? Finish.DarkWood : Finish.Indigo;
                    Finish surface = i == 0 ? Finish.GreenCloth : i == 2 ? Finish.Clay : Finish.PaleBamboo;
                    HangingPanel(mesh, At(2.12f + i * .49f, -4.51f, 1.61f), .43f, .37f, surface, edge);
                }
                mesh.Box(Finish.DarkWood, At(2.85f, -4.49f, 1.66f), new Vector3(2.19f, .14f, .12f));
                for (int side = -1; side <= 1; side += 2)
                    mesh.Box(Finish.Wood, At(2.85f + side * 1.02f, -4.49f, .83f), new Vector3(.11f, 1.66f, .12f));
            });
            art.Refinish(art.Find("木台面"), Finish.Wood);
            art.Model("电脑旁订单和工具架", mesh =>
            {
                Vector3 order = At(12.31f, 6.82f, .84f);
                mesh.Box(Finish.LightWood, order, new Vector3(.29f, .037f, .37f), 12);
                mesh.Box(Finish.Paper, order + Vector3.up * .025f, new Vector3(.24f, .017f, .32f), 12);
                mesh.Box(Finish.Steel, order + new Vector3(0, .046f, .148f), new Vector3(.16f, .036f, .055f), 12);
                Basket(mesh, At(13.22f, 7.14f), .30f, .49f);
                mesh.Tube(Finish.PaleBamboo, At(13.08f, 7.10f, .49f), At(13.39f, 7.18f, .89f), .11f, .095f);
                mesh.Tube(Finish.Paper, At(13.29f, 7.22f, .49f), At(13.29f, 7.10f, .95f), .08f, .073f);
                for (int i = 0; i < 3; i++)
                {
                    Basket(mesh, At(4.2f - .29f + .25f * i, 9.15f, .49f + .5f * i), .19f, .22f);
                    Jar(mesh, At(4.45f - .14f * i, 9.19f, .49f + .50f * i), .137f, .25f, Finish.Clay);
                }
            });
            art.RefinishTree(art.Find("ComputerDesk"), Finish.Wood);
            art.RefinishTree(art.Find("ToolStorage"), Finish.DarkWood);
            WarmLight(art, "工坊高窗补光", At(-6.7f, 8.1f, 4.15f), 10.4f, 1.75f);
        }

        public static void Home(VillageSceneArt art)
        {
            art.Light(false);
            art.Refinish(art.Find("LivingFloor"), Finish.Wood);
            art.Refinish(art.Find("KitchenFloor"), Finish.Slate);
            art.Refinish(art.Find("BedroomFloor"), Finish.Wood);
            art.Refinish(art.Find("LivingMat"), Finish.WarmPlaster);
            art.Refinish(art.Find("KitchenMat"), Finish.WarmPlaster);
            art.Refinish(art.Find("BedroomMat"), Finish.LightWood);
            HomeStructure(art);

            Replace(art, "DiningTable", "堂屋茶桌与竹帘窗", mesh =>
            {
                Table(mesh, Vector3.zero, 2.36f, 1.37f, .84f);
                Vector3 at = At(-.31f, .02f, .86f);
                mesh.Box(Finish.DarkWood, at, new Vector3(.81f, .055f, .46f));
                Jar(mesh, at + new Vector3(-.22f, .048f, -.02f), .141f, .256f, Finish.Clay);
                mesh.Tube(Finish.Clay, at + new Vector3(-.33f, .17f, -.02f), at + new Vector3(-.48f, .251f, -.02f), .049f, .024f);
                for (int i = 0; i < 3; i++)
                    Jar(mesh, at + new Vector3(.23f, .053f, -.155f + i * .153f), .061f, .085f, Finish.Paper);
                mesh.Box(Finish.Indigo, At(.67f, .13f, .87f), new Vector3(.37f, .059f, .48f), -15);
                mesh.Box(Finish.Paper, At(.655f, .13f, .903f), new Vector3(.15f, .013f, .248f), -15);
                Basket(mesh, At(6.18f, 5.16f, 1.13f), .23f, .25f);
                Jar(mesh, At(6.73f, 5.19f, 1.12f), .20f, .44f, Finish.Clay);
                foreach (Vector3 seat in new[] { At(0, 1.85f), At(0, -1.85f), At(1.85f, 0), At(-1.85f, 0) })
                    Table(mesh, seat, .55f, .51f, .46f);
            });
            foreach (string name in new[] { "StoolNorthSeat", "StoolNorthLeg", "StoolSouthSeat", "StoolSouthLeg",
                         "StoolEastSeat", "StoolEastLeg", "StoolWestSeat", "StoolWestLeg" })
                art.Hide(art.Find(name));
            art.Refinish(art.Find("SideCabinet"), Finish.DarkWood);

            art.Model("灶台陶罐和柴架", mesh =>
            {
                mesh.Box(Finish.WarmPlaster, At(-2.2f, 13.49f, .54f), new Vector3(1.54f, 1.08f, .86f));
                mesh.Box(Finish.Slate, At(-2.20f, 13.50f, 1.08f), new Vector3(1.63f, .13f, .94f));
                mesh.Box(Finish.DarkWood, At(-2.21f, 13.045f, .52f), new Vector3(.71f, .37f, .075f));
                mesh.Box(Finish.Clay, At(-2.22f, 13.00f, .34f), new Vector3(.97f, .14f, .13f));
                mesh.Tube(Finish.Steel, At(-2.21f, 13.46f, 1.15f), At(-2.21f, 13.46f, 1.30f), .31f, .38f, 12);
                mesh.Tube(Finish.Slate, At(-2.21f, 13.46f, 1.31f), At(-2.21f, 13.46f, 1.38f), .38f, .27f, 12);
                mesh.Blob(Finish.Wood, At(-2.21f, 13.46f, 1.425f), new Vector3(.14f, .14f, .14f), 6);
                for (int i = 0; i < 3; i++)
                    Jar(mesh, At(-.51f + .49f * i, 13.54f, .913f), .15f + .021f * i, .29f + .10f * i,
                        i == 0 ? Finish.Clay : i == 1 ? Finish.Paper : Finish.GreenCloth);
                for (int i = 0; i < 7; i++)
                    mesh.Tube(i % 3 == 0 ? Finish.DarkWood : Finish.Wood,
                        At(-4.64f + i % 3 * .17f, 12.94f, .13f + i / 3 * .18f),
                        At(-4.64f + i % 3 * .18f, 13.79f, .12f + i / 3 * .18f), .081f, .071f);
                Basket(mesh, At(3.60f, 13.47f, .95f), .25f, .24f);
            });
            art.Hide(art.Find("Stove"));
            art.Refinish(art.Find("CounterBack"), Finish.DarkWood);
            art.Refinish(art.Find("KitchenShelf"), Finish.Wood);

            art.Model("卧房床铺被褥与行李箱", mesh =>
            {
                mesh.Box(Finish.DarkWood, At(-2, -14.9f, .33f), new Vector3(2.26f, .32f, 3.47f));
                mesh.Box(Finish.Wood, At(-2, -16.57f, .70f), new Vector3(2.35f, 1.35f, .18f));
                mesh.Box(Finish.LightWood, At(-2, -16.44f, 1.19f), new Vector3(2.40f, .13f, .27f));
                mesh.Box(Finish.Paper, At(-2, -14.86f, .55f), new Vector3(2.01f, .17f, 3.13f));
                mesh.Blob(Finish.Paper, At(-2.04f, -16.00f, .69f), new Vector3(1.18f, .29f, .58f), 9, .15f);
                mesh.Box(Finish.GreenCloth, At(-2, -14.42f, .676f), new Vector3(2.04f, .10f, 2.17f));
                mesh.Box(Finish.GreenCloth, At(-2, -13.314f, .49f), new Vector3(2.04f, .435f, .067f));
                for (int i = 0; i < 6; i++)
                    mesh.Box(i % 2 == 0 ? Finish.Canvas : Finish.PaleBamboo,
                        At(-2, -14.79f + i * .286f, .735f), new Vector3(2.005f, .013f, .031f));
                for (int side = -1; side <= 1; side += 2)
                    for (int end = -1; end <= 1; end += 2)
                        mesh.Box(Finish.DarkWood, At(-2f + side * .95f, -14.9f + end * 1.47f, .151f),
                            new Vector3(.20f, .32f, .19f));
                Vector3 suitcase = At(.32f, -13.84f);
                mesh.Box(Finish.DarkWood, suitcase + Vector3.up * .31f, new Vector3(.78f, .63f, .32f), 11);
                mesh.Box(Finish.Clay, suitcase + new Vector3(0, .347f, -.152f), new Vector3(.73f, .55f, .085f), 11);
                for (int side = -1; side <= 1; side += 2)
                    mesh.Box(Finish.Canvas, suitcase + new Vector3(side * .24f, .336f, -.205f),
                        new Vector3(.058f, .55f, .035f), 11);
                mesh.Beam(Finish.Steel, suitcase + new Vector3(-.14f, .69f, 0),
                    suitcase + new Vector3(.16f, .69f, 0), .061f, .054f);
                Jar(mesh, At(-3.6f, -16f, .704f), .11f, .24f, Finish.Clay);
            });
            foreach (string name in new[] { "BedBase", "Mattress", "Pillow" }) art.Hide(art.Find(name));
            art.Refinish(art.Find("Wardrobe"), Finish.DarkWood);
            art.Refinish(art.Find("Nightstand"), Finish.LightWood);
            WarmLight(art, "堂屋暖窗补光", At(-3.5f, 5.6f, 3.71f), 10.5f, 1.57f);
        }

        public static void HomeStructure(VillageSceneArt art)
        {
            Vector3 frontDoor = CourtyardHouseSetup.IndoorStructure(art).position;
            DressWalls(art);
            art.Model("宅院室内地板与窗格", mesh =>
            {
                Blocks(mesh, At(0, 0, .051f), 17.48f, 13.49f, 8, 20, Finish.LightWood, Finish.Wood);
                Blocks(mesh, At(0, 11, .051f), 11.46f, 7.45f, 11, 8, Finish.Gravel, Finish.Stone);
                Blocks(mesh, At(-2, -12.5f, .051f), 9.46f, 10.45f, 5, 15, Finish.LightWood, Finish.Wood);
                mesh.Box(Finish.Moss, At(0, 0, -.83f), new Vector3(37.8f, .52f, 47.9f));
                mesh.Box(Finish.Stone, At(0, 0, -.59f), new Vector3(18.37f, .94f, 14.29f));
                mesh.Box(Finish.Stone, At(-2, -12.5f, -.61f), new Vector3(10.28f, .94f, 11.27f));
                mesh.Box(Finish.Stone, At(0, 11, -.60f), new Vector3(12.27f, .94f, 8.28f));
                Window(mesh, At(-5.17f, 6.72f, 2.32f), 2.42f, 1.33f);
                Window(mesh, At(5.10f, 6.72f, 2.32f), 2.42f, 1.33f);
                Window(mesh, At(0, 14.68f, 2.38f), 2.44f, 1.2f);
                Window(mesh, At(-4.21f, -7.38f, 2.31f), 1.72f, 1.13f);
                for (int i = 0; i < 20; i++)
                {
                    float y = 1.76f + i * .043f;
                    mesh.Box(i % 4 == 0 ? Finish.LightWood : Finish.PaleBamboo,
                        At(5.1f, 6.43f, y), new Vector3(2.22f, .028f, .055f));
                }
                mesh.Box(Finish.DarkWood, At(5.1f, 6.41f, 2.68f), new Vector3(2.38f, .12f, .15f));
                CourtyardHouseSetup.DoorFrame(mesh, frontDoor);
                Blocks(mesh, frontDoor + new Vector3(0, -.025f, -.41f), 2.9f, .76f, 3, 1, Finish.Slate, Finish.Stone);
            });
        }

        static void DressWalls(VillageSceneArt art)
        {
            Transform walls = art.Find("Walls");
            art.RefinishTree(walls, Finish.Plaster);
            art.Model("墙裙石脚和木压条", mesh =>
            {
                foreach (MeshRenderer section in walls.GetComponentsInChildren<MeshRenderer>())
                {
                    Bounds b = section.bounds;
                    Vector3 size = b.size;
                    Vector3 at = b.center;
                    if (size.y < .38f || Mathf.Min(size.x, size.z) > .7f) continue;
                    mesh.Box(Finish.Slate, new Vector3(at.x, b.min.y + .14f, at.z), new Vector3(size.x + .016f, .28f, size.z + .039f));
                    mesh.Box(Finish.DarkWood, new Vector3(at.x, b.max.y - .037f, at.z),
                        new Vector3(size.x + .04f, .094f, size.z + .064f));
                }
            });
        }

        static void Replace(VillageSceneArt art, string original, string label, Action<VillageMesh> draw)
        {
            art.Hide(art.Find(original), true);
            art.Model(label, draw);
        }

        static void WarmLight(VillageSceneArt art, string name, Vector3 position, float range, float intensity)
        {
            Transform stand = art.Group(name);
            stand.position = position;
            var light = stand.gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = range;
            light.color = new Color(1, .79f, .53f);
            light.intensity = intensity;
            light.shadows = LightShadows.None;
        }

        static void WorkMat(VillageMesh mesh, Vector3 at, float width, float depth, Finish tone)
        {
            mesh.Box(Finish.DarkWood, at + Vector3.up * .040f, new Vector3(width + .09f, .026f, depth + .09f));
            mesh.Box(tone, at + Vector3.up * .057f, new Vector3(width, .023f, depth));
            for (int side = -1; side <= 1; side += 2)
            {
                mesh.Box(Finish.PaleBamboo, at + new Vector3(0, .072f, side * (depth * .5f - .095f)), new Vector3(width - .12f, .01f, .053f));
                mesh.Box(Finish.PaleBamboo, at + new Vector3(side * (width * .5f - .095f), .072f, 0), new Vector3(.053f, .01f, depth - .12f));
            }
        }
        static void Blocks(VillageMesh mesh, Vector3 center, float width, float depth, int columns, int rows,
            Finish first, Finish second)
        {
            float dx = width / columns;
            float dz = depth / rows;
            for (int x = 0; x < columns; x++)
                for (int z = 0; z < rows; z++)
                {
                    float offset = z % 2 == 0 ? 0 : .032f;
                    Vector3 p = center + new Vector3((x + .5f - columns * .5f) * dx + offset, 0,
                        (z + .5f - rows * .5f) * dz);
                    mesh.Box((x * 7 + z * 5) % 11 < 3 ? second : first, p,
                        new Vector3(dx - .021f, .015f, dz - .019f));
                }
        }

        static void HangingPanel(VillageMesh mesh, Vector3 top, float width, float height, Finish fill, Finish edge)
        {
            mesh.Box(fill, top - Vector3.up * height * .5f, new Vector3(width, height, .035f));
            for (int i = 0; i < 11; i++)
                mesh.Box(i % 4 == 0 ? Finish.Paper : fill, top + new Vector3(width * (i / 11f - .46f),
                    -height * .5f, -.024f), new Vector3(.018f, height * .95f, .012f));
            for (int side = -1; side <= 1; side += 2)
            {
                mesh.Box(edge, top - Vector3.up * (height * (side + 1) * .5f), new Vector3(width + .07f, .055f, .060f));
                mesh.Box(edge, top + new Vector3(side * width * .5f, -height * .5f, -.012f), new Vector3(.050f, height, .058f));
            }
        }

        static void Shell(VillageMesh mesh, Vector3 center, float radius)
        {
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3;
                float b = a + Mathf.PI / 3;
                mesh.Tube(Finish.Wood, center + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * radius,
                    center + new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0) * radius, .013f, .013f, 5, false);
            }
        }
    }
}




