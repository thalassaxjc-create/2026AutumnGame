using System;
using UnityEngine;
using static CurtainVillageArt.VillageModels;

namespace CurtainVillageArt
{
    static class VillageOutdoorArt
    {
        static Vector3 At(float x, float z, float y = 0) => new(x, y, z);

        public static void Build(VillageSceneArt art)
        {
            art.Light(true);
            art.RefinishTree(art.Find("Terrain"), Finish.Grass);
            Roads(art);
            art.RefinishTree(art.Find("Mountains"), Finish.Moss);
            Transform river = art.Find("River");
            foreach (Transform part in river)
                art.Refinish(part, part.name == "RiverSurface" ? Finish.Water :
                    part.name.StartsWith("RiverWall_", StringComparison.Ordinal) ? Finish.Stone : Finish.Moss);
            Entrance(art);
            Bank(art);
            Market(art);
            Courtyard(art);
            WorkshopExterior(art);
            Forest(art);
            BeyondVillage(art);
        }

        static void Entrance(VillageSceneArt art)
        {
            Vector3 gate = art.Position("GateLintel", At(72, 72, 3.35f));
            gate.y = 0;
            art.Hide(art.Find("GateLintel"));
            art.Hide(art.Find("GatePostEast"));
            art.Hide(art.Find("GatePostWest"));
            art.Model("村口瓦顶牌楼", mesh =>
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 post = gate + new Vector3(side * 3, 0, 0);
                    mesh.Box(Finish.Stone, post + Vector3.up * .28f, new Vector3(1.02f, .56f, 1.02f));
                    mesh.Box(Finish.Wood, post + Vector3.up * 1.95f, new Vector3(.67f, 3.65f, .68f));
                    mesh.Box(Finish.DarkWood, post + Vector3.up * 2.71f, new Vector3(.83f, .16f, .83f));
                    mesh.Beam(Finish.DarkWood, post + Vector3.up * 2.42f,
                        post + new Vector3(-side * .82f, 3.41f, 0), .25f, .24f);
                }
                mesh.Box(Finish.DarkWood, gate + Vector3.up * 3.44f, new Vector3(7.2f, .43f, .84f));
                mesh.Box(Finish.Wood, gate + Vector3.up * 3.71f, new Vector3(7.85f, .18f, 1.22f));
                Roof(mesh, gate, 8.6f, 3.32f, 3.79f, 1.26f);
                mesh.Box(Finish.DarkWood, gate + new Vector3(0, 3.26f, -.47f), new Vector3(2.87f, .60f, .15f));
                mesh.Box(Finish.Red, gate + new Vector3(0, 3.26f, -.57f), new Vector3(2.61f, .43f, .08f));
                mesh.Box(Finish.PaleBamboo, gate + new Vector3(0, 3.39f, -.62f), new Vector3(1.18f, .06f, .035f));
                for (int i = -5; i <= 5; i++)
                    mesh.Box(Finish.PaleBamboo, gate + new Vector3(i * .10f, 3.25f, -.62f),
                        new Vector3(.037f, .20f + (5 - Mathf.Abs(i)) * .011f, .029f));
                Pavers(mesh, gate + new Vector3(0, .135f, -1.4f), 4.2f, 5.1f, 5, 6);
                Jar(mesh, gate + new Vector3(-4.3f, 0, .62f), .35f, .65f, Finish.Clay);
                Reed(mesh, gate + new Vector3(-4.3f, .5f, .62f), .78f, 1);
            });

            Vector3 deck = art.Position("BridgeDeck", At(60, 48, .175f));
            art.Refinish(art.Find("BridgeDeck"), Finish.Stone);
            art.Refinish(art.Find("BridgeApproachWest"), Finish.Stone);
            art.Refinish(art.Find("BridgeApproachEast"), Finish.Stone);
            art.Hide(art.Find("BridgeFlankNorth"));
            art.Hide(art.Find("BridgeFlankSouth"));
            art.Hide(art.Find("BridgeRailNorth"));
            art.Hide(art.Find("BridgeRailSouth"));
            art.Model("河桥石面与木栏", mesh =>
            {
                Pavers(mesh, deck + Vector3.up * .195f, 17.8f, 4.94f, 18, 5);
                for (int side = -1; side <= 1; side += 2)
                {
                    float z = 2.63f * side;
                    mesh.Box(Finish.Stone, deck + new Vector3(0, .265f, z), new Vector3(18, .17f, .27f));
                    mesh.Box(Finish.Wood, deck + new Vector3(0, .85f, z), new Vector3(18.05f, .16f, .19f));
                    mesh.Box(Finish.DarkWood, deck + new Vector3(0, .56f, z), new Vector3(17.7f, .09f, .11f));
                    for (int i = 0; i <= 10; i++)
                    {
                        float x = -8.8f + i * 1.76f;
                        mesh.Box(Finish.DarkWood, deck + new Vector3(x, .58f, z), new Vector3(.19f, .86f, .21f));
                        if (i is 0 or 10)
                            mesh.Box(Finish.Slate, deck + new Vector3(x, .19f, z), new Vector3(.47f, .33f, .43f));
                    }
                    for (int tier = 0; tier < 3; tier++)
                    {
                        float depth = 3.16f - tier * .24f;
                        mesh.Box(Finish.Stone, deck + new Vector3(0, .04f + tier * .415f, side * 4.44f),
                            new Vector3(9.2f - tier * .24f, .41f, depth));
                        for (int block = 0; block < 10; block++)
                        {
                            float x = -4.12f + block * .905f + .09f * (tier % 2);
                            mesh.Box((block * 7 + tier * 3) % 5 == 0 ? Finish.Slate : Finish.Stone,
                                deck + new Vector3(x, .06f + tier * .415f, side * (4.47f + depth * .5f)),
                                new Vector3(.87f, .36f, .19f), Mathf.Sin(block) * 1.7f);
                        }
                    }
                }
            });

            Transform trader = art.Find("黑衣小贩");
            if (trader != null)
            {
                Vector3 stall = trader.position + new Vector3(1.28f, 0, 1.05f);
                art.Model("牌楼旁的小贩棚", mesh =>
                {
                    Awning(mesh, stall, 3.17f, 2.1f, 2.45f, Finish.Canvas);
                    Table(mesh, stall + new Vector3(1.12f, 0, -.17f), 1.26f, .68f, .74f);
                    Basket(mesh, stall + new Vector3(.98f, .75f, -.18f), .24f, .29f);
                    Jar(mesh, stall + new Vector3(1.49f, .75f, -.04f), .12f, .3f, Finish.Clay);
                });
                art.Lantern("黑衣小贩开市灯", stall + new Vector3(-1.01f, 2.12f, -.91f),
                    trader.GetComponent<VillageMarketDialogue>());
            }
        }

        static void Bank(VillageSceneArt art)
        {
            Vector3[] river =
            {
                At(54.5f, 88), At(57, 72), At(58.5f, 60), At(60, 48),
                At(65, 35), At(72, 21), At(80, 7), At(88, -6), At(92, -19), At(89, -38), At(91, -56)
            };
            for (int part = 0; part < river.Length - 1; part++)
            {
                int segment = part;
                art.Model($"河岸{part + 1:D2}", mesh =>
                {
                    Vector3 from = river[segment], to = river[segment + 1];
                    Vector3 along = (to - from).normalized;
                    Vector3 across = new(-along.z, 0, along.x);
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 p = Vector3.Lerp(from, to, (i + .5f) / 8);
                        if (Mathf.Abs(p.z - 48) < 6) continue;
                        for (int side = -1; side <= 1; side += 2)
                        {
                            Vector3 margin = p + across * (4.8f * side);
                            mesh.Blob(i % 3 == 0 ? Finish.Slate : Finish.Stone, margin + Vector3.up * .18f,
                                new Vector3(.82f + .14f * (i % 4), .78f + .15f * (i % 3), 1.29f), 6, i);
                            if (i % 3 != 1)
                                Reed(mesh, margin + across * side * .75f, .47f + .29f * ((i + segment) % 3), i + segment);
                        }
                        Vector3 tip = p + across * (Mathf.Sin(i * 2.37f + segment) * 2.3f);
                        tip.y = .061f;
                        for (int j = 0; j < 3; j++)
                        {
                            Vector3 start = tip + along * (j * .41f) + across * (Mathf.Sin(j + i) * .13f);
                            Vector3 end = tip + along * ((j + 1) * .41f) + across * (Mathf.Sin(j + i + 1) * .13f);
                            float width = j == 1 ? .049f : .021f;
                            mesh.Face(Finish.Ripple, start + across * width, end + across * width,
                                end - across * width, start - across * width);
                        }
                    }
                }, false);
            }
            art.Model("柳岸石阶与竹筏", mesh =>
            {
                Willow(mesh, At(64.3f, 80.4f), 1.17f, 1);
                Willow(mesh, At(50.1f, 57.6f), 1.03f, 4);
                Willow(mesh, At(70.7f, 29.2f), .96f, 7);
                Willow(mesh, At(81.5f, 13.5f), 1.07f, 8);
                Willow(mesh, At(98.0f, -27.0f), .92f, 11);
                for (int i = 0; i < 4; i++)
                    mesh.Box(i % 2 == 0 ? Finish.Stone : Finish.Slate, At(63.1f + .43f * i, 61.2f, .13f + i * .13f),
                        new Vector3(.46f, .29f + i * .24f, 2.17f));
                for (int i = 0; i < 8; i++)
                    mesh.Tube(i % 2 == 0 ? Finish.PaleBamboo : Finish.LightWood, At(59.3f + i * .18f, 59.2f, .22f),
                        At(58.8f + i * .18f, 63.3f, .21f), .081f, .074f, 6);
                for (int i = -1; i <= 1; i++)
                    mesh.Box(Finish.DarkWood, At(59.61f, 61.25f + i * 1.42f, .31f), new Vector3(1.45f, .055f, .12f));
                mesh.Tube(Finish.Wood, At(62.3f, 61.2f), At(62.36f, 61.2f, .92f), .075f, .075f);
                mesh.Tube(Finish.Canvas, At(60.05f, 62.95f, .30f), At(62.33f, 61.22f, .77f), .035f, .035f, 5);
                Roof(mesh, At(65.3f, 67.7f), 4.45f, 3.75f, 2.50f, .96f);
                for (int x = -1; x <= 1; x += 2)
                    for (int z = -1; z <= 1; z += 2)
                        mesh.Box(Finish.Wood, At(65.3f + x * 1.68f, 67.7f + z * 1.29f, 1.24f),
                            new Vector3(.24f, 2.48f, .23f));
                Basket(mesh, At(65.0f, 68.3f), .42f, .58f);
                Table(mesh, At(65.7f, 68.85f), 2.2f, .58f, .71f);
            });
        }

        static void Market(VillageSceneArt art)
        {
            ExistingHouse(art, "StreetHouse_A", "茶摊后街屋", At(0, 64), 16, 14, 5.6f, true);
            ExistingHouse(art, "StreetHouse_B", "铁匠铺街屋", At(26, 48), 11, 12, 5.2f, true);
            ExistingHouse(art, "StreetHouse_C", "李婶家瓦顶", At(64, 4), 12, 14, 5.4f, false);
            ExistingHouse(art, "染坊民居", "染坊瓦顶", At(36.8f, 58.4f), 9.2f, 8.6f, 3.85f, true);
            ExistingHouse(art, "晒谷人家", "晒谷人家瓦顶", At(13.6f, 65), 8.4f, 9.8f, 3.85f, true);
            ExistingHouse(art, "西街民居", "西街民居瓦顶", At(-14, 57.2f), 8.2f, 7.8f, 3.85f, true);

            NewHouse(art, "西街后排民居", At(-12.4f, 71.7f), 8.2f, 7.2f, 3.85f, Finish.WarmPlaster);
            NewHouse(art, "集市后排民居", At(22.7f, 68.8f), 8f, 8.9f, 5.2f, Finish.Plaster);
            NewHouse(art, "染坊后排民居", At(38.2f, 73.0f), 10f, 8.4f, 4.5f, Finish.WarmPlaster);
            NewHouse(art, "李婶家旁民居", At(64.8f, -12.5f), 9.2f, 7.6f, 4.13f, Finish.Plaster);

            MoveStall(art.Find("茶摊"), At(-.65f, 55.5f), -19);
            MoveStall(art.Find("集市杂货摊"), At(14.1f, 52.3f), 6);
            Transform tea = art.Find("茶摊"), goods = art.Find("集市杂货摊"), smith = art.Find("铁匠铺");
            art.Hide(art.Find("赶集空地"));
            art.Hide(art.Find("青石支路"));
            art.Model("石板赶集广场", mesh =>
            {
                mesh.Patch(Finish.Gravel, At(11.9f, 47.7f, .132f), 7.1f, 5.2f, 14);
                Pavers(mesh, At(12, 47, .151f), 10.9f, 8.3f, 10, 8);
                for (int i = 0; i < 8; i++)
                    mesh.Box(i % 3 == 0 ? Finish.Stone : Finish.Gravel, At(4.1f + i * 1.26f, 50.9f, .159f),
                        new Vector3(.85f, .05f, .91f), Mathf.Sin(i) * 9);
            }, false);
            Stall(art, tea, "茶摊青布棚", Finish.GreenCloth, (mesh, at) =>
            {
                BasketsAndTea(mesh, at + new Vector3(-.91f, 0, -.73f));
                Table(mesh, at + new Vector3(-2.65f, 0, -.64f), 1.15f, .42f, .42f);
                mesh.Box(Finish.DarkWood, at + new Vector3(-2.31f, 1.18f, .61f), new Vector3(1.23f, 1.23f, .15f));
                mesh.Box(Finish.Paper, at + new Vector3(-2.31f, 1.3f, .51f), new Vector3(.99f, .80f, .028f));
                for (int line = 0; line < 4; line++)
                    mesh.Box(Finish.Wood, at + new Vector3(-2.6f + line * .18f, 1.33f, .49f),
                        new Vector3(.03f, .46f - line * .03f, .017f));
            });
            Stall(art, goods, "杂货摊货架", Finish.Canvas, (mesh, at) =>
            {
                for (int i = 0; i < 3; i++)
                    Basket(mesh, at + new Vector3(-1.3f - i * .24f, 0, -.66f + i * .52f), .28f + .05f * i, .44f);
                for (int k = 0; k < 3; k++)
                {
                    mesh.Box(Finish.Wood, at + new Vector3(.59f, .52f + k * .50f, .58f), new Vector3(2.08f, .095f, .57f));
                    Jar(mesh, at + new Vector3(.10f + .65f * (k % 2), .58f + k * .5f, .53f), .17f, .31f, Finish.Clay);
                    Jar(mesh, at + new Vector3(.95f, .58f + k * .5f, .62f), .20f, .28f, k == 1 ? Finish.Indigo : Finish.Paper);
                }
                for (int side = -1; side <= 1; side += 2)
                    mesh.Box(Finish.DarkWood, at + new Vector3(.60f + side, .89f, .60f), new Vector3(.12f, 1.78f, .56f));
            });
            Stall(art, smith, "铁匠铺深檐与炉火", Finish.Red, (mesh, at) =>
            {
                Vector3 fire = at + new Vector3(-1.1f, .55f, -.46f);
                mesh.Box(Finish.Slate, fire, new Vector3(1.25f, 1.10f, 1.14f));
                mesh.Box(Finish.DarkWood, fire + new Vector3(0, .13f, -.585f), new Vector3(.83f, .51f, .052f));
                mesh.Box(Finish.Ember, fire + new Vector3(0, .065f, -.617f), new Vector3(.53f, .21f, .035f));
                for (int i = 0; i < 5; i++)
                    mesh.Blob(Finish.Ember, fire + new Vector3(-.24f + i * .112f, .23f + (i % 3) * .046f, -.638f),
                        new Vector3(.13f, .23f, .08f), 5);
                mesh.Box(Finish.Clay, fire + new Vector3(0, .94f, .28f), new Vector3(.59f, 1.24f, .65f));
                Vector3 anvil = at + new Vector3(1.32f, 0, -.37f);
                mesh.Tube(Finish.Wood, anvil, anvil + Vector3.up * .62f, .36f, .31f, 7);
                mesh.Box(Finish.Steel, anvil + Vector3.up * .77f, new Vector3(.56f, .26f, .31f));
                mesh.Tube(Finish.Steel, anvil + new Vector3(.22f, .80f, 0), anvil + new Vector3(.58f, .82f, 0), .15f, .035f);
                mesh.Box(Finish.Steel, anvil + Vector3.up * .91f, new Vector3(.63f, .11f, .38f));
            });
            art.Model("街坊染布与看货处", mesh =>
            {
                Broadleaf(mesh, At(-7.2f, 64.9f), .78f, 2);
                Broadleaf(mesh, At(9.9f, 57.6f), .72f, 8);
                Broadleaf(mesh, At(47.6f, 55.3f), 1.06f, 9);
                Table(mesh, At(43.3f, 46.2f), 2.42f, .85f, .85f);
                Roll(mesh, At(43.8f, 46.26f, .93f), Finish.Paper, .91f);
                Roll(mesh, At(42.9f, 45.96f, .93f), Finish.PaleBamboo, .69f);
                ClothLine(mesh, At(29.7f, 59.4f), 3.4f);
                ClothLine(mesh, At(66.3f, -8.12f), 3f);
                GroveBed(mesh, At(19.9f, 30.3f), 4.5f, 3.0f, 3);
                GroveBed(mesh, At(1.8f, 39.8f), 5.1f, 2.35f, 4);
                GroveBed(mesh, At(46.4f, 31.98f), 3.22f, 1.7f, 5);
                for (int n = 0; n < 3; n++)
                {
                    Vector3 tray = At(12.2f + n * .72f, 58.04f, .15f);
                    mesh.Box(Finish.Wood, tray, new Vector3(.61f, .16f, 1.07f));
                    mesh.Patch(Finish.PaleBamboo, tray + Vector3.up * .092f, .27f, .48f, 8, n);
                }
                for (int i = 0; i < 7; i++)
                    mesh.Tube(Finish.Purple, At(55.38f + i * .055f, 1.8f),
                        At(55.43f + i * .076f, 1.74f, 1.04f + .08f * (i % 3)), .04f, .029f, 6);
                Fence(mesh, At(58.9f, -8f), At(58.9f, -14.6f), 1.1f);
            });
        }

        static void ExistingHouse(VillageSceneArt art, string name, string model, Vector3 center,
            float width, float depth, float height, bool frontWindows)
        {
            if (art.Find(name) is not { } root) return;
            foreach (Transform part in root)
            {
                if (part.name.Contains("Roof") || part.name == "灰瓦屋面" || part.name == "木窗")
                    art.Hide(part);
                else if (part.name.Contains("Foundation") || part.name == "青石基座")
                    art.Refinish(part, Finish.Stone);
                else if (part.name.StartsWith("Wall", StringComparison.Ordinal) || part.name.Contains("Lintel") || part.name == "粉墙")
                    art.Refinish(part, Finish.Plaster);
            }
            art.Model(model, mesh =>
            {
                float rise = Mathf.Min(2.8f, depth * .24f);
                Roof(mesh, center, width + 1.15f, depth + 1.16f, height, rise);
                Gables(mesh, center, width, depth, height, rise, Finish.Plaster);
                Posts(mesh, center, width, depth, height);
                if (frontWindows)
                    for (int side = -1; side <= 1; side += 2)
                        Window(mesh, center + new Vector3(width * .28f * side, height * .55f, -depth * .5f - .067f), 1.42f, 1.17f);
            });
        }

        static void NewHouse(VillageSceneArt art, string name, Vector3 center, float width, float depth, float height, Finish finish)
        {
            Transform house = art.Model(name, mesh =>
            {
                House(mesh, center, width, depth, height, finish);
                Jar(mesh, center + new Vector3(width * .31f, 0, -depth * .5f - .29f), .24f, .48f, Finish.Clay);
                Basket(mesh, center + new Vector3(-width * .32f, 0, -depth * .5f - .37f), .37f, .41f);
            });
            art.Block(house, center + Vector3.up * height * .5f, new Vector3(width, height, depth));
        }

        static void MoveStall(Transform stall, Vector3 position, float yaw)
        {
            if (stall != null) stall.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        }

        static void Stall(VillageSceneArt art, Transform stall, string label, Finish shade, Action<VillageMesh, Vector3> props)
        {
            if (stall == null) return;
            foreach (Transform child in stall)
                if (child.TryGetComponent<MeshRenderer>(out _)) art.Hide(child);
            Transform decor = art.Model(label, mesh =>
            {
                Awning(mesh, Vector3.zero, 4.65f, 2.97f, 2.82f, shade);
                props(mesh, Vector3.zero);
            });
            decor.SetPositionAndRotation(stall.position, stall.rotation);
        }

        public static void Courtyard(VillageSceneArt art)
        {
            art.Refinish(art.Find("CourtyardPad"), Finish.Gravel);
            art.Hide(art.Find("CourtyardRoof"));
            Transform fill = art.Find("CourtyardInteriorFill");
            art.Hide(fill);
            if (fill != null && fill.TryGetComponent(out BoxCollider placeholder)) placeholder.enabled = false;
            CourtyardHouseSetup.WorldStructure(art);
            Transform yard = art.Find("Courtyard");
            foreach (Transform wall in yard)
            {
                if (!wall.name.StartsWith("CourtyardWall", StringComparison.Ordinal)) continue;
                art.Refinish(wall, Finish.Plaster);
                Vector3 p = wall.position;
                Vector3 size = wall.lossyScale;
                art.Model(wall.name + "青瓦压顶", mesh =>
                {
                    mesh.Box(Finish.TileDark, p + Vector3.up * (size.y * .5f + .075f),
                        new Vector3(size.x + .22f, .17f, size.z + .24f));
                    mesh.Box(Finish.Slate, new Vector3(p.x, .33f, p.z),
                        new Vector3(size.x + .05f, .65f, size.z + .085f));
                });
            }
            ExistingHouse(art, "BedroomBuilding", "院南卧房", At(3, -47), 10, 12, 3.8f, false);
            Transform wing = art.Model("舅舅院西厢", mesh => House(mesh, At(3.7f, -24.9f), 7.0f, 5.55f, 3.27f));
            art.Block(wing, At(3.7f, -24.9f, 1.65f), new Vector3(7.0f, 3.3f, 5.55f));
            art.Model("舅舅家院落和连廊", mesh =>
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = 12 + side * 13.8f;
                    mesh.Box(Finish.TileDark, At(x, -30, 3.73f), new Vector3(1.86f, .22f, 5.12f));
                    mesh.Box(Finish.Tile, At(x, -30, 3.92f), new Vector3(1.26f, .22f, 4.62f));
                }
                Pavers(mesh, At(12, -30, .105f), 26.9f, 2.49f, 22, 3);
                Pavers(mesh, At(17.12f, -25.03f, .11f), 2.66f, 7.54f, 3, 9);
                Roof(mesh, At(13.5f, -39.1f), 14.4f, 2.85f, 2.48f, .66f);
                for (int i = 0; i < 5; i++)
                {
                    float x = 6.9f + 3.3f * i;
                    mesh.Box(Finish.Wood, At(x, -38.05f, 1.24f), new Vector3(.22f, 2.48f, .21f));
                    mesh.Box(Finish.Stone, At(x, -38.05f, .18f), new Vector3(.38f, .34f, .39f));
                }
                Broadleaf(mesh, At(22.0f, -24.3f, .08f), 1.13f, 3);
                GroveBed(mesh, At(36.8f, -30.2f), 4.7f, 1.8f, 4);
                GroveBed(mesh, At(50.2f, -12.7f), 6.3f, 4.0f, 6);
                GroveBed(mesh, At(.70f, -16.18f), 2.20f, 1.62f, 9);
                GroveBed(mesh, At(-3.2f, -36.5f), 1.65f, 4.25f, 10);
                mesh.Patch(Finish.Moss, At(22.0f, -24.3f, .107f), 2.9f, 2.4f, 11);
                BasketsAndTea(mesh, At(27.35f, -36.45f));
                mesh.Box(Finish.DarkWood, At(28.72f, -35.22f, .43f), new Vector3(1.03f, .125f, 1.82f), 7);
                mesh.Box(Finish.Canvas, At(28.72f, -35.21f, .52f), new Vector3(.80f, .09f, 1.52f), 7);
                for (int n = -1; n <= 1; n += 2)
                    mesh.Beam(Finish.Wood, At(28.74f + n * .43f, -35.23f, .10f),
                        At(28.74f + n * .43f, -36.04f, .91f), .11f, .11f);
                mesh.Tube(Finish.Clay, At(26.76f, -32.75f, .06f), At(26.76f, -32.75f, .15f), .18f, .24f, 10);
                mesh.Tube(Finish.DarkWood, At(26.76f, -32.75f, .15f), At(26.76f, -32.75f, .179f), .20f, .19f, 10);
                for (int i = 0; i < 5; i++)
                    mesh.Tube(Finish.PaleBamboo, At(26.4f + i * .068f, -34.68f, .05f),
                        At(26.22f + i * .098f, -34.26f, .05f), .018f, .015f, 5);
            });
        }

        static void WorkshopExterior(VillageSceneArt art)
        {
            Vector3 center = At(-48, 10);
            ExistingHouse(art, "WorkshopBuilding", "工坊青瓦大屋", center, 34, 22, 5.5f, false);
            NewHouse(art, "工坊后排民居", At(-24.7f, 18.9f), 8.8f, 8f, 4.38f, Finish.WarmPlaster);
            art.Model("工坊挂帘门廊和竹料棚", mesh =>
            {
                Vector3 door = art.Position("WorkshopSouthMarker", At(-36, -1));
                door.y = 0;
                Frame(mesh, door + Vector3.back * .13f, 3.16f, 3.22f, Finish.DarkWood);
                Roof(mesh, door + Vector3.back * .47f, 7.0f, 3.48f, 3.22f, .91f);
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = door.x + side * 2.72f;
                    mesh.Box(Finish.Wood, At(x, -2.61f, 1.61f), new Vector3(.25f, 3.22f, .27f));
                    mesh.Box(Finish.Stone, At(x, -2.61f, .15f), new Vector3(.42f, .31f, .45f));
                    mesh.Box(Finish.PaleBamboo, At(x - side * .46f, -1.55f, 2.45f), new Vector3(1.6f, .93f, .067f));
                    for (int line = 0; line < 13; line++)
                        mesh.Box(Finish.LightWood, At(x - side * .46f - .74f + line * .12f, -1.59f, 2.45f),
                            new Vector3(.025f, .91f, .02f));
                }
                for (int i = 0; i < 4; i++)
                    Window(mesh, At(-60.5f + i * 5.7f, -1.13f, 2.9f), 2.26f, 1.64f);
                Awning(mesh, At(-53.6f, -1.52f), 10.9f, 3.31f, 2.78f, Finish.Canvas);
                for (int i = 0; i < 10; i++)
                    mesh.Tube(i % 2 == 0 ? Finish.Bamboo : Finish.PaleBamboo,
                        At(-57.4f + i * .31f, -2.36f, .19f + i % 3 * .16f),
                        At(-52.5f + i * .31f, -2.21f, .27f + i % 3 * .15f), .087f, .066f, 7);
                Basket(mesh, At(-47.9f, -2.3f), .43f, .63f);
                Vector3 west = art.Position("WorkshopNorthMarker", At(-65, 16.5f));
                west.y = 0;
                for (int side = -1; side <= 1; side += 2)
                    mesh.Box(Finish.DarkWood, west + new Vector3(-.16f, 1.65f, side * 1.67f), new Vector3(.25f, 3.25f, .24f));
                mesh.Box(Finish.DarkWood, west + new Vector3(-.18f, 3.24f, 0), new Vector3(.57f, .24f, 3.74f));
                Roof(mesh, west + new Vector3(-.95f, 0, 0), 3.18f, 5.1f, 3.33f, 1.04f);
                Pavers(mesh, At(-36, -5.4f, .139f), 4.27f, 4.75f, 4, 6);
            });
        }

        static void Forest(VillageSceneArt art)
        {
            for (int patch = 0; patch < 8; patch++)
            {
                int n = patch;
                Vector3 pos = patch < 4 ? At(-109 - patch % 2 * 2.8f, 29 + patch / 2 * 24) :
                    At(-102 + (patch - 4) * 8.1f, 58.7f + (patch % 2) * 4f);
                art.Model($"竹林边缘{n + 1:D2}", mesh =>
                {
                    mesh.Patch(n % 2 == 0 ? Finish.Moss : Finish.Earth, pos + Vector3.up * .025f, 7.4f, 4.7f, 11, n);
                    for (int i = 0; i < 12; i++)
                    {
                        float a = i * 2.399f + n;
                        Vector3 stem = pos + new Vector3(Mathf.Cos(a) * (i % 4 + 1) * .84f, 0, Mathf.Sin(a) * (i % 4 + 1) * .81f);
                        Bamboo(mesh, stem, 2.75f + .59f * ((i * 3 + n) % 7), i + n,
                            i % 3 == 0 ? Finish.DarkLeaf : Finish.Leaf, Finish.Bamboo);
                        Reed(mesh, stem + new Vector3(.35f, .04f, -.28f), .32f + .12f * (i % 3), i);
                        mesh.Patch(Finish.PaleBamboo, stem + new Vector3(.71f, .04f, .55f), .16f, .06f, 5, i);
                    }
                });
            }
            Vector3 spotted = art.Position("LiSpottedBambooGrove", At(-69.5f, 46.5f));
            art.Model("斑竹界篱", mesh =>
            {
                Vector3 nw = spotted + At(-6.4f, 6.2f);
                Vector3 ne = spotted + At(5.2f, 6.2f);
                Vector3 se = spotted + At(5.2f, -5.4f);
                Vector3 sw = spotted + At(-6.4f, -8.8f);
                Vector3 gateWest = spotted + At(3.6f, -8.8f);
                Fence(mesh, nw, ne, .94f);
                Fence(mesh, ne, se, .94f);
                Fence(mesh, nw, sw, .94f);
                Fence(mesh, sw, gateWest, .94f);
                for (int i = 0; i < 11; i++)
                    Bamboo(mesh, spotted + At(-5.35f + i * .97f, 6.3f + Mathf.Sin(i) * .65f), 2.5f + (i % 4) * .49f,
                        i + 11, Finish.Purple, Finish.Purple);
            });
        }

        static void BeyondVillage(VillageSceneArt art)
        {
            Vector3[] clusters =
            {
                At(37, 95), At(78, 112), At(124, 86), At(128, 23), At(120, -60), At(70, -81),
                At(11, -79), At(-52, -50), At(-105, -24), At(-123, 71), At(-77, 89), At(-15, 93)
            };
            for (int i = 0; i < clusters.Length; i++)
            {
                Vector3 center = clusters[i];
                int style = i;
                art.Model($"村外地形{style + 1:D2}", mesh =>
                {
                    mesh.Blob(Finish.Moss, center - Vector3.up * 2.5f, new Vector3(36, 10.3f + (style % 4) * 3.1f, 27), 10, style);
                    mesh.Blob(Finish.Grass, center + new Vector3(2.4f, -2.3f, -7.8f), new Vector3(24, 6.4f, 18), 9, style);
                    for (int j = 0; j < 7; j++)
                    {
                        float angle = j * 2.399f + style;
                        Broadleaf(mesh, center + new Vector3(Mathf.Sin(angle) * 9.7f, 1.6f + j % 3 * .6f, Mathf.Cos(angle) * 7.8f),
                            1.04f + .21f * (j % 3), j, true);
                    }
                    if (style % 2 == 0)
                        for (int tier = 0; tier < 4; tier++)
                        {
                            Vector3 terrace = center + new Vector3(0, .32f + tier * .40f, -12.6f + tier * 2.1f);
                            mesh.Box(tier % 2 == 0 ? Finish.Grass : Finish.Earth, terrace, new Vector3(16 - tier * 1.4f, .45f, 2.4f));
                        }
                }, false);
            }
            art.Model("沿路草木与土埂", mesh =>
            {
                Vector3[] edges =
                {
                    At(80, 77), At(83, 66), At(53, 44), At(39, 27), At(34.5f, 12), At(40.7f, -6),
                    At(37.6f, -24), At(23.2f, -45), At(-13.2f, -32), At(-25.5f, -21), At(-38, -9.7f),
                    At(-46.8f, 28.1f), At(-64.3f, 27.9f), At(-5.0f, 46), At(18, 55.5f)
                };
                for (int i = 0; i < edges.Length; i++)
                {
                    Vector3 point = edges[i];
                    mesh.Patch(i % 2 == 0 ? Finish.Earth : Finish.Moss, point + Vector3.up * .017f, 2.6f, 1.55f, 9, i);
                    mesh.Blob(Finish.Stone, point + Vector3.up * .19f, new Vector3(.95f, .66f, .77f), 7, i);
                    for (int clump = 0; clump < 4; clump++)
                        Reed(mesh, point + At((clump - 1) * .55f, Mathf.Sin(i + clump) * .5f), .39f + .14f * (clump % 3), i + clump);
                    if (i is 0 or 4 or 7 or 10 or 14) Broadleaf(mesh, point + At(1.55f, 1.36f), .70f + .11f * (i % 3), i);
                }
            });
        }

        static void Roads(VillageSceneArt art)
        {
            foreach (Transform road in art.Find("Roads"))
            {
                if (road.childCount < 2) continue;
                var centers = new Vector3[road.childCount + 2];
                for (int i = 0; i < road.childCount; i++)
                {
                    Transform block = road.GetChild(i);
                    centers[i + 1] = block.position;
                    art.Hide(block);
                }
                Transform first = road.GetChild(0);
                Transform last = road.GetChild(road.childCount - 1);
                centers[0] = first.position - first.forward * (first.lossyScale.z * .5f - .125f);
                centers[^1] = last.position + last.forward * (last.lossyScale.z * .5f - .125f);
                art.Model(road.name + "路面与边缘", mesh =>
                {
                    var normals = new Vector3[centers.Length];
                    for (int i = 0; i < centers.Length; i++)
                    {
                        Vector3 tangent = centers[Mathf.Min(centers.Length - 1, i + 1)] - centers[Mathf.Max(0, i - 1)];
                        tangent.y = 0;
                        normals[i] = Vector3.Cross(Vector3.up, tangent.normalized);
                        centers[i].y = .127f;
                    }
                    for (int i = 0; i < centers.Length - 1; i++)
                    {
                        Vector3 a = centers[i], b = centers[i + 1], l = normals[i], r = normals[i + 1];
                        float widthA = 2.04f + .08f * Mathf.Sin(i * 2.1f);
                        float widthB = 2.04f + .08f * Mathf.Sin((i + 1) * 2.1f);
                        mesh.Face(Finish.Road, a - l * widthA, b - r * widthB, b + r * widthB, a + l * widthA);
                        Vector3 skirtA = Vector3.down * .054f;
                        Vector3 skirtB = Vector3.down * .054f;
                        mesh.Face(Finish.Earth, a - l * (widthA + .30f) + skirtA, b - r * (widthB + .30f) + skirtB,
                            b - r * widthB, a - l * widthA);
                        mesh.Face(Finish.Earth, a + l * widthA, b + r * widthB,
                            b + r * (widthB + .30f) + skirtB, a + l * (widthA + .30f) + skirtA);
                    }
                }, false);
            }
        }

        static void GroveBed(VillageMesh mesh, Vector3 center, float width, float length, int seed)
        {
            mesh.Patch(Finish.Moss, center + Vector3.up * .024f, width, length, 13, seed);
            for (int i = 0; i < 19; i++)
            {
                float angle = i * 2.4f + seed;
                float r = .22f + .66f * Mathf.Sqrt(i / 19f);
                Vector3 p = center + new Vector3(Mathf.Cos(angle) * width * r, .036f, Mathf.Sin(angle) * length * r);
                Reed(mesh, p, .36f + .14f * (i % 4), i + seed);
                if (i % 4 == 0)
                    mesh.Blob(i % 8 == 0 ? Finish.Leaf : Finish.LightLeaf, p + Vector3.up * .21f,
                        new Vector3(.81f + i * .021f, .57f, .73f), 7, angle);
            }
            if (width >= 4)
                Broadleaf(mesh, center + new Vector3(Mathf.Sin(seed) * width * .37f, 0, .44f * length), .64f + .068f * (seed % 4), seed);
        }
        static void Pavers(VillageMesh mesh, Vector3 center, float width, float length, int columns, int rows)
        {
            float w = width / columns, d = length / rows;
            for (int z = 0; z < rows; z++)
                for (int x = 0; x < columns; x++)
                {
                    float jitter = Mathf.Sin(x * 1.7f + z * 2.4f);
                    Vector3 p = center + new Vector3((x + .5f - columns * .5f) * w + jitter * .035f,
                        jitter * .008f, (z + .5f - rows * .5f) * d);
                    mesh.Box((x * 5 + z * 3) % 8 < 3 ? Finish.Gravel : Finish.Stone,
                        p, new Vector3(w - .051f, .046f, d - .047f), jitter * 2.5f);
                }
        }

        static void Fence(VillageMesh mesh, Vector3 start, Vector3 end, float height)
        {
            int posts = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(start, end) / .78f));
            for (int i = 0; i <= posts; i++)
            {
                Vector3 basePoint = Vector3.Lerp(start, end, i / (float)posts);
                mesh.Tube(Finish.LightWood, basePoint, basePoint + Vector3.up * (height + Mathf.Sin(i * 4) * .14f), .05f, .037f, 6);
            }
            mesh.Beam(Finish.Wood, start + Vector3.up * height * .3f, end + Vector3.up * height * .3f, .064f, .10f);
            mesh.Beam(Finish.Wood, start + Vector3.up * height * .73f, end + Vector3.up * height * .73f, .064f, .10f);
        }

        static void ClothLine(VillageMesh mesh, Vector3 at, float width)
        {
            for (int side = -1; side <= 1; side += 2)
                mesh.Box(Finish.Wood, at + new Vector3(side * width * .5f, 1.06f, 0), new Vector3(.12f, 2.13f, .12f));
            mesh.Tube(Finish.Canvas, at + new Vector3(-width * .5f, 2.08f, 0), at + new Vector3(width * .5f, 2.08f, 0), .019f, .019f);
            for (int i = 0; i < 3; i++)
                mesh.Box(i == 0 ? Finish.Indigo : i == 1 ? Finish.Paper : Finish.GreenCloth,
                    at + new Vector3((i - 1) * width * .26f, 1.65f, -.02f), new Vector3(width * .21f, .85f + (i % 2) * .16f, .043f));
        }

        static void Roll(VillageMesh mesh, Vector3 center, Finish finish, float length) =>
            mesh.Tube(finish, center - Vector3.right * length * .5f, center + Vector3.right * length * .5f, .14f, .14f, 10);
    }
}



