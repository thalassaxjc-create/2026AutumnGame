using UnityEngine;

namespace CurtainVillageArt
{
    static class VillageModels
    {
        public static void Roof(VillageMesh mesh, Vector3 center, float width, float depth,
            float eave, float rise, bool detail = true)
        {
            float halfWidth = width * .5f;
            float halfDepth = depth * .5f;
            int columns = detail ? Mathf.Max(4, Mathf.CeilToInt(width / .52f)) : 6;
            int courses = detail ? Mathf.Max(4, Mathf.CeilToInt(halfDepth / .71f)) : 4;

            Vector3 Point(float x, float t, int side, float lift = 0)
            {
                float curve = rise * Mathf.Pow(1 - t, 1.24f) + .12f * t * t * t;
                float tip = Mathf.Pow(Mathf.Abs(x / halfWidth), 9) * t * .16f;
                return center + new Vector3(x, eave + curve + tip + lift, t * side * halfDepth);
            }

            for (int row = 0; row < courses; row++)
            {
                float near = row / (float)courses;
                float far = (row + 1) / (float)courses;
                for (int col = 0; col < columns; col++)
                {
                    float x = -halfWidth + width * col / columns;
                    float next = -halfWidth + width * (col + 1) / columns;
                    Finish finish = ((col * 11 + row * 7) % 13) switch
                    {
                        0 or 2 => Finish.TileLight,
                        1 or 4 => Finish.TileDark,
                        _ => Finish.Tile
                    };
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 a = Point(x, near, side);
                        Vector3 b = Point(next, near, side);
                        Vector3 c = Point(next, far, side);
                        Vector3 d = Point(x, far, side);
                        float mid = (x + next) * .5f;
                        Vector3 crown0 = Point(mid, near, side, detail ? .042f : 0f);
                        Vector3 crown1 = Point(mid, far, side, detail ? .036f : 0f);
                        if (side < 0)
                        {
                            mesh.Face(finish, a, crown0, crown1, d);
                            mesh.Face(finish, crown0, b, c, crown1);
                        }
                        else
                        {
                            mesh.Face(finish, d, crown1, crown0, a);
                            mesh.Face(finish, crown1, c, b, crown0);
                        }
                    }
                }
            }

            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 a = Point(-halfWidth, 1, side);
                Vector3 b = Point(halfWidth, 1, side);
                mesh.Beam(Finish.TileDark, a - Vector3.up * .09f, b - Vector3.up * .09f, .20f, .19f);
                for (int end = -1; end <= 1; end += 2)
                    for (int row = 0; row < courses; row++)
                        mesh.Beam(Finish.DarkWood, Point(end * halfWidth, row / (float)courses, side) - Vector3.up * .14f,
                            Point(end * halfWidth, (row + 1f) / courses, side) - Vector3.up * .14f, .19f, .16f);
            }

            mesh.Tube(Finish.TileDark, Point(-halfWidth, 0, -1, .09f),
                Point(halfWidth, 0, -1, .09f), .15f, .15f);
            for (int end = -1; end <= 1; end += 2)
                mesh.Tube(Finish.Tile, Point(end * (halfWidth - .46f), 0, -1, .10f),
                    Point(end * (halfWidth + .12f), 0, -1, .31f), .17f, .09f);
        }

        public static void House(VillageMesh mesh, Vector3 center, float width, float depth, float height,
            Finish plaster = Finish.Plaster, bool detailed = true)
        {
            mesh.Box(Finish.Stone, center + Vector3.up * .25f, new Vector3(width + .14f, .50f, depth + .18f));
            mesh.Box(plaster, center + Vector3.up * (height * .5f + .16f), new Vector3(width, height - .32f, depth));
            float rise = Mathf.Min(2.8f, depth * .27f);
            Gables(mesh, center, width, depth, height, rise, plaster);
            Roof(mesh, center, width + 1.22f, depth + 1.2f, height, rise, detailed);

            Vector3 front = center + Vector3.back * (depth * .5f + .042f);
            Frame(mesh, front, 1.55f, Mathf.Min(2.58f, height - .45f), Finish.DarkWood);
            if (!detailed) return;
            mesh.Box(Finish.Wood, front + new Vector3(0, 1.24f, -.09f), new Vector3(1.23f, 2.05f, .11f));
            mesh.Box(Finish.DarkWood, front + new Vector3(0, 1.24f, -.17f), new Vector3(.065f, 2.04f, .045f));
            mesh.Box(Finish.Slate, front + new Vector3(0, .10f, -.38f), new Vector3(1.96f, .20f, .84f));
            for (int side = -1; side <= 1; side += 2)
                Window(mesh, front + new Vector3(side * width * .29f, height * .54f, -.13f), 1.65f, 1.23f);
            Posts(mesh, center, width, depth, height);
        }

        public static void Gables(VillageMesh mesh, Vector3 center, float width, float depth, float eave, float rise, Finish finish)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (width * .5f - .045f);
                Vector3 a = center + new Vector3(x, eave - .10f, -depth * .5f);
                Vector3 b = center + new Vector3(x, eave + rise, 0);
                Vector3 c = center + new Vector3(x, eave - .10f, depth * .5f);
                if (side == 1) mesh.Face(finish, a, b, c);
                else mesh.Face(finish, c, b, a);
            }
        }

        public static void Posts(VillageMesh mesh, Vector3 center, float width, float depth, float height)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * depth * .5f;
                mesh.Box(Finish.DarkWood, center + new Vector3(0, height - .16f, z),
                    new Vector3(width + .15f, .27f, .28f));
                mesh.Box(Finish.Stone, center + new Vector3(0, .32f, z),
                    new Vector3(width + .08f, .60f, .22f));
                for (int end = -1; end <= 1; end += 2)
                    mesh.Box(Finish.DarkWood, center + new Vector3(end * (width * .5f - .16f), height * .5f, z),
                        new Vector3(.26f, height, .29f));
            }
        }

        public static void Window(VillageMesh mesh, Vector3 center, float width, float height)
        {
            mesh.Box(Finish.DarkWood, center, new Vector3(width + .23f, height + .23f, .16f));
            mesh.Box(Finish.Paper, center + new Vector3(0, 0, -.09f), new Vector3(width, height, .08f));
            for (int x = -2; x <= 2; x++)
                mesh.Box(Finish.Wood, center + new Vector3(x * width / 5, 0, -.16f), new Vector3(.054f, height, .08f));
            for (int y = -1; y <= 1; y++)
                mesh.Box(Finish.Wood, center + new Vector3(0, y * height / 3, -.16f), new Vector3(width, .062f, .08f));
            mesh.Box(Finish.LightWood, center + new Vector3(0, -height * .5f, -.19f), new Vector3(width + .32f, .12f, .31f));
        }

        public static void Frame(VillageMesh mesh, Vector3 bottom, float width, float height, Finish finish)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 foot = bottom + new Vector3(side * width * .5f, 0, 0);
                mesh.Box(Finish.Stone, foot + Vector3.up * .14f, new Vector3(.33f, .28f, .38f));
                mesh.Box(finish, foot + Vector3.up * (height * .52f), new Vector3(.20f, height, .25f));
            }
            mesh.Box(finish, bottom + Vector3.up * height, new Vector3(width + .35f, .23f, .31f));
        }

        public static void Awning(VillageMesh mesh, Vector3 basePoint, float width, float depth,
            float height, Finish shade, bool braces = true)
        {
            mesh.Box(Finish.DarkWood, basePoint + new Vector3(0, height - .11f, -depth * .39f),
                new Vector3(width, .19f, .18f));
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (width * .5f - .18f);
                Vector3 lower = basePoint + new Vector3(x, .08f, -depth * .38f);
                mesh.Box(Finish.Stone, lower, new Vector3(.32f, .18f, .32f));
                mesh.Beam(Finish.Wood, lower, lower + Vector3.up * (height - .13f), .18f, .18f);
                if (braces)
                    mesh.Beam(Finish.DarkWood, lower + Vector3.up * (height - .72f),
                        lower + new Vector3(-side * .54f, height - .16f, 0), .10f, .10f);
            }
            const int stripes = 11;
            for (int i = 0; i < stripes; i++)
            {
                float x0 = width * (i / (float)stripes - .5f), x1 = x0 + width / stripes;
                Vector3 a = basePoint + new Vector3(x0, height + .45f, depth * .55f);
                Vector3 b = basePoint + new Vector3(x1, height + .45f, depth * .55f);
                Vector3 c = basePoint + new Vector3(x1, height, -depth * .52f);
                Vector3 d = basePoint + new Vector3(x0, height, -depth * .52f);
                Finish color = shade == Finish.GreenCloth && i % 3 == 2 ? Finish.Canvas : shade;
                mesh.Face(color, a, b, c, d);
                mesh.Face(color, d, c, b, a);
                float drop = .12f + (i % 2) * .045f;
                mesh.Face(color, d, c, c + Vector3.down * drop, d + Vector3.down * drop);
            }
        }

        public static void Table(VillageMesh mesh, Vector3 bottom, float width, float depth, float height)
        {
            mesh.Box(Finish.DarkWood, bottom + Vector3.up * (height - .18f), new Vector3(width - .10f, .24f, depth - .11f));
            for (int i = 0; i < 4; i++)
            {
                mesh.Box(i % 2 == 0 ? Finish.Wood : Finish.LightWood,
                    bottom + new Vector3(0, height - .045f, (i - 1.5f) * depth * .25f),
                    new Vector3(width, .11f, depth * .247f));
                float x = (i % 2 == 0 ? -.5f : .5f) * (width - .29f);
                float z = (i < 2 ? -.5f : .5f) * (depth - .24f);
                mesh.Box(Finish.DarkWood, bottom + new Vector3(x, height * .47f, z), new Vector3(.15f, height * .94f, .15f));
            }
        }

        public static void Basket(VillageMesh mesh, Vector3 basePoint, float radius, float height)
        {
            const int sides = 10;
            for (int i = 0; i < 5; i++)
            {
                float r = radius * (.72f + .28f * (i + 1) / 5);
                Vector3 at = basePoint + Vector3.up * height * (i / 5f);
                mesh.Tube(i % 2 == 0 ? Finish.LightWood : Finish.PaleBamboo, at,
                    at + Vector3.up * (height / 5 * .99f), r - radius * .06f, r, sides, false);
            }
            Vector3 rim = basePoint + Vector3.up * height;
            for (int i = 0; i < sides; i++)
            {
                float a = 2 * Mathf.PI * i / sides, b = 2 * Mathf.PI * (i + 1) / sides;
                Vector3 start = rim + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius;
                Vector3 end = rim + new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)) * radius;
                mesh.Tube(Finish.LightWood, start, end, .045f, .045f, 5);
                mesh.Beam(Finish.Wood, start, basePoint + (start - rim) * .73f, .033f, .025f);
                mesh.Face(Finish.DarkWood, rim - Vector3.up * .06f, start - Vector3.up * .06f, end - Vector3.up * .06f);
            }
        }

        public static void Jar(VillageMesh mesh, Vector3 basePoint, float radius, float height, Finish finish)
        {
            mesh.Blob(finish, basePoint + Vector3.up * height * .45f, new Vector3(radius * 2, height * .94f, radius * 2));
            mesh.Tube(Finish.DarkWood, basePoint + Vector3.up * height * .72f, basePoint + Vector3.up * height,
                radius * .38f, radius * .5f, 10);
            mesh.Tube(finish, basePoint + Vector3.up * height * .91f, basePoint + Vector3.up * height,
                radius * .57f, radius * .57f, 10, false);
        }

        public static void BasketsAndTea(VillageMesh mesh, Vector3 bottom)
        {
            Table(mesh, bottom, 1.18f, .74f, .68f);
            Vector3 tea = bottom + new Vector3(-.22f, .70f, .02f);
            Jar(mesh, tea, .16f, .25f, Finish.Clay);
            mesh.Tube(Finish.Clay, tea + new Vector3(-.12f, .14f, 0), tea + new Vector3(-.28f, .22f, 0), .062f, .022f);
            for (int i = 0; i < 3; i++)
                Jar(mesh, bottom + new Vector3(.21f + i * .16f, .70f, -.08f), .063f, .075f, Finish.Paper);
        }

        public static void Reed(VillageMesh mesh, Vector3 basePoint, float size, int style)
        {
            for (int i = 0; i < 6; i++)
            {
                float angle = i * 2.399f + style;
                Vector3 spin = new(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                Vector3 middle = basePoint + spin * size * .22f + Vector3.up * size * (.47f + .09f * (i % 3));
                Vector3 tip = basePoint + spin * size * (.34f + .045f * i) + Vector3.up * size * (.85f + .07f * (i % 3));
                Vector3 thick = Vector3.Cross(spin, Vector3.up) * size * .077f;
                Finish finish = i % 2 == 0 ? Finish.Leaf : Finish.LightLeaf;
                mesh.Face(finish, basePoint, middle + thick, tip, middle - thick);
                mesh.Face(finish, basePoint, middle - thick, tip, middle + thick);
            }
        }

        public static void Willow(VillageMesh mesh, Vector3 point, float scale, int style)
        {
            Vector3 crown = point + new Vector3(.31f, 4.3f, .13f) * scale;
            Vector3 middle = point + new Vector3(-.15f, 2.4f, 0) * scale;
            mesh.Tube(Finish.DarkWood, point, middle, .32f * scale, .22f * scale, 8);
            mesh.Tube(Finish.Wood, middle, crown, .22f * scale, .13f * scale, 7);
            for (int i = 0; i < 7; i++)
            {
                float angle = i * 2.399f + style;
                float spread = (1.26f + .29f * (i % 3)) * scale;
                Vector3 twig = crown + new Vector3(Mathf.Cos(angle) * spread, .08f + .21f * (i % 3), Mathf.Sin(angle) * spread);
                mesh.Tube(Finish.Wood, middle + Vector3.up * scale * .8f, twig, .105f * scale, .026f * scale, 6);
                mesh.Blob(i % 3 == 0 ? Finish.LightLeaf : Finish.Leaf, twig + Vector3.up * .46f * scale,
                    new Vector3(2.53f, 1.6f, 2.42f) * scale, 8, angle);
                mesh.Blob(i % 2 == 0 ? Finish.Leaf : Finish.DarkLeaf, twig + (twig - crown) * .22f - Vector3.up * .65f * scale,
                    new Vector3(1.15f, 2.8f, 1.28f) * scale, 7, angle);
            }
        }

        public static void Broadleaf(VillageMesh mesh, Vector3 point, float scale, int style, bool distant = false)
        {
            Vector3 split = point + new Vector3(.21f, 2.5f, -.11f) * scale;
            mesh.Tube(Finish.Wood, point, split, .28f * scale, .17f * scale, 7);
            int lobes = distant ? 3 : 7;
            for (int i = 0; i < lobes; i++)
            {
                float angle = style + i * 2.399f;
                float spread = (.65f + .32f * (i % 3)) * scale;
                Vector3 bough = split + new Vector3(Mathf.Cos(angle) * spread,
                    (1.33f + .51f * (i % 3)) * scale, Mathf.Sin(angle) * spread);
                if (!distant) mesh.Tube(Finish.DarkWood, split - Vector3.up * .48f * scale, bough, .10f * scale, .034f * scale);
                Finish color = i % 3 == 0 ? Finish.DarkLeaf : i % 3 == 1 ? Finish.Leaf : Finish.LightLeaf;
                mesh.Blob(color, bough, new Vector3(3.42f, 2.86f, 3.16f) * scale, distant ? 6 : 8, angle);
            }
        }

        public static void Bamboo(VillageMesh mesh, Vector3 point, float height, int style, Finish leaf, Finish stem)
        {
            Vector3 Bend(float t) => point + new Vector3(t * t * Mathf.Sin(style) * .87f, height * t, t * t * Mathf.Cos(style) * .66f);
            float radius = height * .019f;
            for (int i = 0; i < 5; i++)
            {
                float t = i / 5f;
                mesh.Tube(stem, Bend(t), Bend((i + 1) / 5f), radius * (1 - t * .58f),
                    radius * (1 - (t + .2f) * .58f), 6, false);
                if (i > 0) mesh.Tube(stem == Finish.Purple ? Finish.DarkWood : Finish.PaleBamboo, Bend(t) - Vector3.up * .024f,
                    Bend(t) + Vector3.up * .024f, radius * (1.1f - t * .58f), radius * (1.1f - t * .58f), 6, false);
            }
            for (int i = 0; i < 4; i++)
            {
                float angle = style + i * 2.399f;
                Vector3 from = Bend(.59f + .11f * i);
                Vector3 sprig = new(Mathf.Cos(angle), .24f - i * .035f, Mathf.Sin(angle));
                Vector3 to = from + sprig * height * (.21f - .016f * i);
                mesh.Tube(stem, from, to, radius * .43f, radius * .13f, 5, false);
                Vector3 across = Vector3.Cross(Vector3.up, sprig).normalized;
                for (int j = 0; j < 5; j++)
                {
                    Vector3 a = Vector3.Lerp(from, to, .25f + j * .155f);
                    Vector3 tip = a + (sprig.normalized * .35f + across * (j % 2 == 0 ? .52f : -.52f)) * height * .22f;
                    Vector3 mid = Vector3.Lerp(a, tip, .45f);
                    Vector3 w = Vector3.Cross(Vector3.up, (tip - a).normalized) * height * .023f;
                    Finish color = j == 2 && leaf != Finish.Purple ? Finish.LightLeaf : leaf;
                    mesh.Face(color, a, mid + w + Vector3.up * .055f, tip, mid - w);
                    mesh.Face(color, a, mid - w, tip, mid + w + Vector3.up * .055f);
                }
            }
        }
    }
}



