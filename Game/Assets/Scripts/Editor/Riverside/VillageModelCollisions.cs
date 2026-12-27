using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GuiLian.Riverside
{
    // Add scene overrides on the actual model transforms. Do not rebuild the map or its prefabs.
    internal static class VillageModelCollisions
    {
        const string Title = "更新模型碰撞";

        [MenuItem("宣纸帘/河湾场景/" + Title)]
        internal static void Apply()
        {
            var scene = SceneManager.GetSceneByPath(SceneTransitionState.WorldScenePath);
            if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.isLoaded)
                throw new InvalidOperationException("请在编辑模式打开 WorldScene。");

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(Title);
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
                {
                    if (!filter.sharedMesh || !filter.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.enabled) continue;
                    Fit(filter, renderer);
                }
                foreach (var c in root.GetComponentsInChildren<MeshCollider>())
                    if (c.name == "V4_Tree_ContinuousWood" && c.TryGetComponent<MeshRenderer>(out var oldTree) && !oldTree.enabled)
                        Enable(c, false);
                foreach (var box in root.GetComponentsInChildren<BoxCollider>())
                {
                    // Old whitebox trees and the market block are no longer at the visible footprints.
                    if (box.name == "树干碰撞" && !VisibleTrunk(box.transform.parent) ||
                        box.name == "建筑碰撞" && box.transform.parent.name.StartsWith("原构件 · 北市楼", StringComparison.Ordinal))
                        Enable(box, false);
                }
            }
            Undo.CollapseUndoOperations(group);
            Physics.SyncTransforms();
            if (scene.isDirty && !EditorSceneManager.SaveScene(scene))
                throw new IOException("WorldScene 保存失败。");
        }

        static bool VisibleTrunk(Transform tree)
        {
            var trunk = tree.Find("树干");
            return trunk && trunk.gameObject.activeInHierarchy && trunk.TryGetComponent<MeshRenderer>(out var r) && r.enabled;
        }

        static void Enable(Collider c, bool enabled)
        {
            if (c.enabled == enabled || c.isTrigger) return;
            Undo.RecordObject(c, Title);
            c.enabled = enabled;
            Record(c);
        }

        static void Record(Component c)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(c))
                PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }

        static void Box(GameObject go, Vector3 center, Vector3 size)
        {
            var c = Undo.AddComponent<BoxCollider>(go);
            c.center = center;
            c.size = size;
            Record(c);
        }

        static void MeshSolid(MeshFilter filter)
        {
            var c = Undo.AddComponent<MeshCollider>(filter.gameObject);
            c.sharedMesh = filter.sharedMesh;
            Record(c);
        }

        // The well bank combines turf, boulders, blades and petals in one renderer.
        // Keep the continuous ground surface and the stones tagged by HewanBackLane.
        static Mesh BankSurface(Mesh source)
        {
            const string path = "Assets/Art/Riverside/Meshes/CherryBankWalk.asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved) return saved;
            var vertices = source.vertices;
            var uv = source.uv;
            var indices = source.triangles;
            var unique = new Dictionary<Vector3, int>();
            var sets = new int[vertices.Length];
            int Root(int i)
            {
                while (sets[i] >= 0) i = sets[i];
                return i;
            }
            void Join(int a, int b)
            {
                a = Root(a);
                b = Root(b);
                if (a == b) return;
                if (sets[a] > sets[b]) (a,b) = (b,a);
                sets[a] += sets[b];
                sets[b] = a;
            }
            for (int i = 0; i < vertices.Length; i++)
            {
                sets[i] = -1;
                if (unique.TryGetValue(vertices[i], out int same)) Join(i, same);
                else unique.Add(vertices[i], i);
            }
            for (int i = 0; i < indices.Length; i += 3)
            {
                Join(indices[i], indices[i+1]);
                Join(indices[i], indices[i+2]);
            }
            int turf = Array.IndexOf(sets, sets.Min());
            var points = new List<Vector3>();
            var triangles = new List<int>();
            unique.Clear();
            for (int i = 0; i < indices.Length; i += 3)
            {
                if (uv[indices[i]].y < -1.5f && Root(indices[i]) != turf) continue;
                for (int j = 0; j < 3; j++)
                {
                    var point = vertices[indices[i+j]];
                    if (!unique.TryGetValue(point, out int index))
                    {
                        unique.Add(point, index = points.Count);
                        points.Add(point);
                    }
                    triangles.Add(index);
                }
            }
            var surface = new Mesh { name = "CherryBankWalk" };
            surface.SetVertices(points);
            surface.SetTriangles(triangles, 0);
            AssetDatabase.CreateAsset(surface, path);
            return surface;
        }

        static void Fit(MeshFilter filter, MeshRenderer renderer)
        {
            var t = filter.transform;
            var go = filter.gameObject;
            var mesh = filter.sharedMesh;
            string id = mesh.name;
            var b = mesh.bounds;
            if (t.name == "树干" && id.EndsWith("_Trunk", StringComparison.Ordinal))
            {
                var tree = t.parent;
                var site = tree.Find("树干碰撞");
                var box = (site && site.gameObject.activeInHierarchy ? site : tree).GetComponent<BoxCollider>();
                if (!box) box = Undo.AddComponent<BoxCollider>(tree.gameObject);
                Enable(box, true);
                // Authored crowns are independently scaled. Only the base of the trunk is solid.
                var localBase = box.transform.InverseTransformPoint(t.position);
                float height = Mathf.Clamp(b.size.y * .40f, 1.3f, 2.4f);
                float width = Mathf.Clamp(b.size.y * .09f, .29f, .57f);
                var s = box.transform.lossyScale;
                var scale = t.lossyScale;
                var size = new Vector3(width * scale.x / s.x, height * scale.y / s.y, width * scale.z / s.z);
                var center = localBase + Vector3.up * (size.y * .42f);
                if (box.size != size || box.center != center)
                {
                    Undo.RecordObject(box, Title);
                    box.size = size;
                    box.center = center;
                    Record(box);
                }
                return;
            }

            if (id == "Town_CherryBank")
            {
                if (!go.GetComponent<MeshCollider>())
                {
                    var walk = BankSurface(mesh);
                    var solid = Undo.AddComponent<MeshCollider>(go);
                    solid.sharedMesh = walk;
                    Record(solid);
                }
                // The old planted bed is now a walkable mound around the well.
                var legacy = t.root.Find("南街 · 舅舅宅院与工坊/堂屋后巷 · 花木");
                if (legacy)
                    foreach (var old in legacy.GetComponentsInChildren<BoxCollider>()) Enable(old, false);
                return;
            }
            if (id == "PavilionFrame")
            {
                // The rotated pavilion mesh has six unrotated sibling blockers in the old layout.
                foreach (Transform child in t.parent)
                    if ((child.name is "西南柱" or "西北柱" or "东南柱" or "东北柱" or "南座" or "北座") &&
                        child.TryGetComponent<BoxCollider>(out var old)) Enable(old, false);
            }
            if (go.TryGetComponent<Collider>(out _)) return;

            if (id.EndsWith("_Wall", StringComparison.Ordinal) && t.parent.name == "墙身")
            {
                // Keep manually fitted house bases. Copies from the distant street may have none.
                var lot = t.parent.parent.parent;
                if (lot.GetComponentsInChildren<BoxCollider>().Any(x => x.enabled && x.name == "建筑碰撞")) return;
                Box(go, b.center, b.size - new Vector3(.15f, 0, .18f));
            }
            else if (id == "shed_Frame")
            {
                // Back screen, two corner posts and an open front.
                Box(go, new Vector3(0, 1, 1.39f), new Vector3(6.65f, 3, .36f));
                foreach (int side in new[] { -1, 1 })
                    Box(go, new Vector3(side * 3.2f, 1, -1.45f), new Vector3(.28f, 3, .28f));
            }
            else if (id == "SQ_01_Plaster")
            {
                // The stair flight runs outside the main wall on the negative local X side.
                Box(go, new Vector3(.73f, 2.48f, -.04f), new Vector3(6.21f, 6.1f, 7.2f));
            }
            else if (id is "A | passage right pier" or "B | lower plaster walls")
            {
                // The imported facade overlaps the upper landing. Leave a capsule's turning
                // space at the last tread. The FBX depth axis is local Y.
                float inset = 1.94f / t.lossyScale.y;
                Box(go, b.center + Vector3.up * (.5f * inset), b.size - Vector3.up * inset);
            }
            else if (id is "SQ_04_Steps" or "SQ_05_Paving" or "SQ_03_Stone" or "Town_GateWalls" or
                     "Town_LanternKitchen" or "Town_StewardKitchen" or "Town_LanternEast" or "Town_RiversideB" or
                     "Town_CoveB" or "PavilionFrame" or "A | curved front gable" or "A | passage rear" ||
                     id.StartsWith("Town_Moss_", StringComparison.Ordinal))
                MeshSolid(filter);
            else if (id == "NightStand")
                Box(go, new Vector3(0, .41f, 0), new Vector3(2.2f, .82f, .77f));
            else if (id == "Bicycle")
                Box(go, b.center, Vector3.Scale(b.size, new Vector3(.96f, .86f, .64f)));
            else if (id == "BambooRack" || id == "Prop_Logs" || (id is "Ware_Table" or "Ware_Seat" && renderer.bounds.min.y > 9))
                Box(go, b.center, b.size);
            else if (id is "Part_Planter" or "Part_Jar" or "Part_Basket" or "赤陶水瓮" ||
                     id == "提梁吊桶" && t.name == "备用木桶")
            {
                if (renderer.bounds.size.y < .48f || OnShopShelf(t)) return;
                var c = Undo.AddComponent<CapsuleCollider>(go);
                c.center = b.center;
                c.radius = Mathf.Min(b.extents.x, b.extents.z) * .89f;
                c.height = b.size.y;
                Record(c);
            }
            else if (id.StartsWith("WestCane_", StringComparison.Ordinal) &&
                     (t.parent.name.StartsWith("庭竹 ", StringComparison.Ordinal) ||
                      t.parent.name.StartsWith("NatureBamboo_", StringComparison.Ordinal)))
            {
                var c = Undo.AddComponent<CapsuleCollider>(go);
                c.center = Vector3.up;
                c.height = 2.65f;
                c.radius = .115f;
                Record(c);
            }
        }

        static bool OnShopShelf(Transform t)
        {
            for (; t; t = t.parent)
                if (t.name is "建筑 · 杂货铺" or "建筑 · 铁匠铺") return true;
            return false;
        }
    }
}
