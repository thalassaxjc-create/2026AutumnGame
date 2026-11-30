using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CurtainVillageArt
{
    enum Finish
    {
        Plaster, WarmPlaster, Stone, Slate, Tile, TileLight, TileDark,
        Wood, DarkWood, LightWood, Clay, Bamboo, PaleBamboo, Purple,
        Grass, Moss, Leaf, LightLeaf, DarkLeaf, Earth, Road, Gravel,
        Water, Ripple, Paper, GreenCloth, Canvas, Red, Indigo, Steel, Ember
    }

    sealed class VillagePalette
    {
        public const string AssetFolder = "Assets/Art/Environment";
        const string MaterialFolder = AssetFolder + "/Materials";
        const string TextureFolder = AssetFolder + "/Textures";

        readonly Dictionary<Finish, Material> materials = new();

        public VillagePalette()
        {
            Folder("Assets/Art", "Environment");
            Folder(AssetFolder, "Materials");
            Folder(AssetFolder, "Textures");
            Folder(AssetFolder, "Geometry");

            Texture2D lime = Texture("Whitewash", (x, y) =>
                .89f + .08f * Noise(x, y, 4) + .018f * Noise(x, y, 36) + .013f * Noise(x, y, 57));
            Texture2D wood = Texture("Timber", (x, y) =>
                .87f + .058f * Noise(x, y, 4, 20) + .047f * Noise(x, y, 2, 47)
                + .025f * Mathf.Sin(y * Mathf.PI * 28 + 2.8f * Noise(x, y, 3)));
            Texture2D stone = Texture("StoneAndClay", (x, y) =>
                .83f + .11f * Noise(x, y, 7) + .044f * Noise(x, y, 20) + .016f * Noise(x, y, 47));
            Texture2D tile = Texture("RoofTile", (x, y) =>
                .85f + .075f * Noise(x, y, 5) + .04f * Noise(x, y, 8, 42) + .018f * Noise(x, y, 47));
            Texture2D fabric = Texture("PaperAndLinen", (x, y) =>
                .88f + .054f * Noise(x, y, 4) + .018f * Mathf.Cos(y * Mathf.PI * 100)
                + .019f * Mathf.Cos(x * Mathf.PI * 106));
            Texture2D ground = Texture("FieldsAndRoads", (x, y) =>
                .83f + .12f * Noise(x, y, 5) + .045f * Noise(x, y, 22) + .016f * Noise(x, y, 57));

            Add(Finish.Plaster, "#F6E6CB", lime);
            Add(Finish.WarmPlaster, "#DDC4A1", lime);
            Add(Finish.Stone, "#B4AA96", stone);
            Add(Finish.Slate, "#666F70", stone);
            Add(Finish.Tile, "#52646A", tile, .23f);
            Add(Finish.TileLight, "#5D6D74", tile, .25f);
            Add(Finish.TileDark, "#43565D", tile, .18f);
            Add(Finish.Wood, "#9B6848", wood);
            Add(Finish.DarkWood, "#573E34", wood);
            Add(Finish.LightWood, "#BC8D59", wood);
            Add(Finish.Clay, "#AF664B", stone);
            Add(Finish.Bamboo, "#79915A", wood);
            Add(Finish.PaleBamboo, "#DDC183", wood);
            Add(Finish.Purple, "#866074", wood);
            Add(Finish.Grass, "#94AE7E", ground);
            Add(Finish.Moss, "#748E65", ground);
            Add(Finish.Leaf, "#6B8F5D", ground);
            Add(Finish.LightLeaf, "#9AB677", ground);
            Add(Finish.DarkLeaf, "#4E7659", ground);
            Add(Finish.Earth, "#AD906C", ground);
            Add(Finish.Road, "#D1B48B", ground);
            Add(Finish.Gravel, "#D5C5A8", ground);
            Add(Finish.Water, "#5D9294", null, .43f);
            Add(Finish.Ripple, "#8EB3B1", null, .15f);
            Add(Finish.Paper, "#F4EACF", fabric);
            Add(Finish.GreenCloth, "#558077", fabric);
            Add(Finish.Canvas, "#C8AB78", fabric);
            Add(Finish.Red, "#A74535", wood, .27f);
            Add(Finish.Indigo, "#43566C", fabric);
            Add(Finish.Steel, "#535F64", stone, .45f);
            Add(Finish.Ember, "#FBC477", null, .34f, new Color(1f, .42f, .12f) * .8f);
        }

        public Material this[Finish finish] => materials[finish];

        static void Folder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name))
                AssetDatabase.CreateFolder(parent, name);
        }

        void Add(Finish finish, string hex, Texture2D texture, float gloss = .08f, Color? emission = null)
        {
            string path = $"{MaterialFolder}/{finish}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) throw new InvalidOperationException("找不到 URP Lit 材质。");
                material = new Material(shader) { name = finish.ToString() };
                AssetDatabase.CreateAsset(material, path);
            }
            ColorUtility.TryParseHtmlString(hex, out Color color);
            material.SetColor("_BaseColor", color);
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_Smoothness", gloss);
            if (emission.HasValue)
            {
                material.SetColor("_EmissionColor", emission.Value);
                material.EnableKeyword("_EMISSION");
            }
            EditorUtility.SetDirty(material);
            materials.Add(finish, material);
        }

        static Texture2D Texture(string name, Func<float, float, float> shade)
        {
            string path = $"{TextureFolder}/{name}.asset";
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGB24, true)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 3
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    byte value = (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(shade(x / (float)size, y / (float)size)));
                    pixels[y * size + x] = new Color32(value, value, value, 255);
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            AssetDatabase.CreateAsset(texture, path);
            return texture;
        }

        static float Noise(float x, float y, int u, int? v = null)
        {
            int rows = v ?? u;
            float a = x * u;
            float b = y * rows;
            int col = Mathf.FloorToInt(a), row = Mathf.FloorToInt(b);
            float fx = Mathf.SmoothStep(0, 1, a - col), fy = Mathf.SmoothStep(0, 1, b - row);
            float n0 = Mathf.Lerp(Hash(col % u, row % rows), Hash((col + 1) % u, row % rows), fx);
            float n1 = Mathf.Lerp(Hash(col % u, (row + 1) % rows), Hash((col + 1) % u, (row + 1) % rows), fx);
            return Mathf.Lerp(n0, n1, fy);
        }

        static float Hash(int x, int y)
        {
            uint n = unchecked((uint)(x * 374761393 + y * 668265263 + 977));
            n = (n ^ (n >> 13)) * 1274126177u;
            return ((n ^ (n >> 16)) & 1023) / 1023f;
        }
    }

    sealed class VillageMesh
    {
        readonly List<Vector3> vertices = new();
        readonly List<Vector2> uv = new();
        readonly SortedDictionary<Finish, List<int>> triangles = new();

        public void Face(Finish finish, Vector3 a, Vector3 b, Vector3 c) => AddFace(finish, a, b, c, null);
        public void Face(Finish finish, Vector3 a, Vector3 b, Vector3 c, Vector3 d) => AddFace(finish, a, b, c, d);

        void AddFace(Finish finish, Vector3 a, Vector3 b, Vector3 c, Vector3? d)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < .0000000001f) return;
            int index = vertices.Count;
            Vector3 horizontal = Vector3.Cross(Vector3.up, normal).normalized;
            if (horizontal.sqrMagnitude < .01f) horizontal = Vector3.right;
            Vector3 vertical = Vector3.Cross(normal.normalized, horizontal);
            AddVertex(a, horizontal, vertical);
            AddVertex(b, horizontal, vertical);
            AddVertex(c, horizontal, vertical);
            if (!triangles.TryGetValue(finish, out List<int> indices))
            {
                indices = new List<int>();
                triangles.Add(finish, indices);
            }
            indices.Add(index);
            indices.Add(index + 1);
            indices.Add(index + 2);
            if (d.HasValue)
            {
                AddVertex(d.Value, horizontal, vertical);
                indices.Add(index);
                indices.Add(index + 2);
                indices.Add(index + 3);
            }
        }

        void AddVertex(Vector3 point, Vector3 horizontal, Vector3 vertical)
        {
            vertices.Add(point);
            uv.Add(new Vector2(Vector3.Dot(point, horizontal), Vector3.Dot(point, vertical)) * .46f);
        }

        public void Box(Finish finish, Vector3 center, Vector3 size, float yaw = 0)
        {
            Vector3 half = size * .5f;
            Quaternion r = Quaternion.Euler(0, yaw, 0);
            Vector3 Point(float x, float y, float z) => center + r * Vector3.Scale(half, new Vector3(x, y, z));
            Vector3 a = Point(-1, -1, -1), b = Point(1, -1, -1), c = Point(1, -1, 1), d = Point(-1, -1, 1);
            Vector3 e = Point(-1, 1, -1), f = Point(1, 1, -1), g = Point(1, 1, 1), h = Point(-1, 1, 1);
            Face(finish, e, h, g, f);
            Face(finish, a, b, c, d);
            Face(finish, a, e, f, b);
            Face(finish, d, c, g, h);
            Face(finish, a, d, h, e);
            Face(finish, b, f, g, c);
        }

        public void Beam(Finish finish, Vector3 from, Vector3 to, float width, float depth)
        {
            Vector3 axis = (to - from).normalized;
            Vector3 v = Vector3.Cross(axis, Mathf.Abs(axis.y) > .92f ? Vector3.right : Vector3.up).normalized * (width * .5f);
            Vector3 u = Vector3.Cross(axis, v).normalized * (depth * .5f);
            Vector3 a = from - u - v, b = from + u - v, c = from + u + v, d = from - u + v;
            Vector3 e = to - u - v, f = to + u - v, g = to + u + v, h = to - u + v;
            Face(finish, a, b, c, d);
            Face(finish, e, h, g, f);
            Face(finish, a, e, f, b);
            Face(finish, b, f, g, c);
            Face(finish, c, g, h, d);
            Face(finish, d, h, e, a);
        }

        public void Tube(Finish finish, Vector3 from, Vector3 to, float lower, float upper, int sides = 7, bool cap = true)
        {
            Vector3 axis = (to - from).normalized;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) > .92f ? Vector3.right : Vector3.up).normalized;
            Vector3 v = Vector3.Cross(axis, u).normalized;
            for (int i = 0; i < sides; i++)
            {
                float a = i * 2 * Mathf.PI / sides;
                float b = (i + 1) * 2 * Mathf.PI / sides;
                Vector3 r = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                Vector3 s = u * Mathf.Cos(b) + v * Mathf.Sin(b);
                Face(finish, from + s * lower, to + s * upper, to + r * upper, from + r * lower);
                if (cap)
                {
                    Face(finish, to, to + r * upper, to + s * upper);
                    Face(finish, from, from + s * lower, from + r * lower);
                }
            }
        }

        public void Blob(Finish finish, Vector3 center, Vector3 size, int sides = 8, float phase = 0)
        {
            Vector3 Ring(int n, float y, float radius)
            {
                float a = n * 2 * Mathf.PI / sides + phase;
                float roughness = .91f + .09f * Mathf.Sin(2 * a + 1.2f);
                return center + Vector3.Scale(size, new Vector3(Mathf.Cos(a) * radius * roughness, y, Mathf.Sin(a) * radius));
            }
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Ring(i, -.28f, .37f);
                Vector3 b = Ring(i + 1, -.28f, .37f);
                Vector3 c = Ring(i, .16f, .5f);
                Vector3 d = Ring(i + 1, .16f, .5f);
                Face(finish, c, d, b, a);
                Face(finish, d, c, center + Vector3.up * size.y * .5f);
                Face(finish, a, b, center - Vector3.up * size.y * .5f);
            }
        }

        public void Patch(Finish finish, Vector3 center, float width, float depth, int sides = 10, float shape = 1)
        {
            Vector3 Edge(int index)
            {
                float a = index * Mathf.PI * 2 / sides;
                float r = .86f + .12f * Mathf.Cos(3 * a + shape);
                return center + new Vector3(Mathf.Cos(a) * width * r, 0, Mathf.Sin(a) * depth * r);
            }
            for (int i = 0; i < sides; i++)
                Face(finish, center, Edge(i + 1), Edge(i));
        }

        public Material[] Populate(Mesh mesh, VillagePalette palette)
        {
            mesh.Clear();
            mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = triangles.Count;
            var materials = new Material[triangles.Count];
            int subMesh = 0;
            foreach (var pair in triangles)
            {
                mesh.SetTriangles(pair.Value, subMesh, false);
                materials[subMesh++] = palette[pair.Key];
            }
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return materials;
        }
    }
}




