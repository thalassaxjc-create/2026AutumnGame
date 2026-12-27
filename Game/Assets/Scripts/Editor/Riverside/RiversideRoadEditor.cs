using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using static GuiLian.Riverside.RiversideLayout;

namespace GuiLian.Riverside
{
    internal sealed class RiversideRoadEditor : EditorWindow
    {
        static readonly Color Centre = new(.13f, .92f, 1f);
        static readonly Color Edge = new(1f, .71f, .18f);
        static readonly Color Pinned = new(.78f, .8f, .85f);
        [SerializeField] string street = "石板主街";
        [SerializeField] int point;
        [SerializeField] bool editing = true;
        [SerializeField] bool showInsert = true;
        List<RiversideRoad> defaults;
        string[] names;
        Transform streets;
        RiversideRoad saved, draft;
        int index, drag;
        string notice;
        bool warning;
        Vector2 scroll;

        [MenuItem("宣纸帘/河湾场景/道路编辑器")]
        static void Open()
        {
            var window = GetWindow<RiversideRoadEditor>("道路编辑器");
            window.editing = true;
            window.OnSelectionChange();
            window.Frame(false);
        }

        void OnEnable()
        {
            minSize = new Vector2(290, 300);
            defaults = DefaultRoads();
            names = defaults.Select(r => r.name).ToArray();
            Reload();
            SceneView.duringSceneGui += SceneGUI;
            Undo.undoRedoPerformed += Reload;
            EditorApplication.playModeStateChanged += PlayModeChanged;
        }

        void OnDisable()
        {
            SceneView.duringSceneGui -= SceneGUI;
            Undo.undoRedoPerformed -= Reload;
            EditorApplication.playModeStateChanged -= PlayModeChanged;
            CancelDrag();
            SceneView.RepaintAll();
        }

        void PlayModeChanged(PlayModeStateChange state)
        {
            streets = null;
            CancelDrag();
            if (state == PlayModeStateChange.EnteredEditMode) Reload();
        }

        bool Ready()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                PrefabStageUtility.GetCurrentPrefabStage() != null) return false;
            if (streets) return true;
            var scene = SceneManager.GetSceneByPath(SceneTransitionState.WorldScenePath);
            if (!scene.isLoaded) return false;
            var root = scene.GetRootGameObjects().FirstOrDefault(go => go.name == RootName);
            streets = root ? root.transform.Find("街巷 · 石板路") : null;
            return streets;
        }

        void OnSelectionChange()
        {
            if (names == null || !Ready()) return;
            var selected = Selection.activeTransform;
            while (selected && selected.parent != streets) selected = selected.parent;
            if (selected && selected.name != street && Array.IndexOf(names, selected.name) >= 0)
                Choose(selected.name);
        }

        void Choose(string name)
        {
            street = name;
            point = 0;
            Reload();
        }

        void Reload()
        {
            CancelDrag();
            index = Mathf.Max(0, Array.IndexOf(names, street));
            street = names[index];
            var profiles = RiversideRoadProfiles.Load();
            saved = (profiles?.Find(street) ?? defaults[index]).Copy();
            draft = saved.Copy();
            point = Mathf.Clamp(point, 0, draft.nodes.Length-1);
            notice = null;
            Repaint();
            SceneView.RepaintAll();
        }

        void CancelDrag()
        {
            if (drag == 0) return;
            if (GUIUtility.hotControl == drag) GUIUtility.hotControl = 0;
            drag = 0;
            draft = saved.Copy();
        }

        void Frame(bool single)
        {
            var view = SceneView.lastActiveSceneView;
            if (!Ready() || !view) return;
            Vector3 offset = Flat(RoadShift(streets, defaults[index]));
            Vector3 World(Vector2 p) => streets.TransformPoint(RoadPoint(p) + offset);
            var bounds = new Bounds(World(draft.nodes[point]), Vector3.zero);
            if (!single)
                foreach (var p in draft.nodes) bounds.Encapsulate(World(p));
            bounds.Expand((single ? draft.widths[point] : draft.widths.Max()) + 3f);
            view.Frame(bounds, false);
        }

        void Apply()
        {
            drag = 0;
            if (draft.SameAs(saved)) return;
            try
            {
                int count = ApplyRoad(streets, defaults, index, saved, draft);
                saved = draft.Copy();
                notice = count > 1 ? $"已保存 {street}，同步更新 {count-1} 条相邻道路的接缝。" : $"已保存 {street}。";
                warning = false;
            }
            catch (Exception ex)
            {
                Reload();
                notice = ex.Message;
                SceneView.lastActiveSceneView?.ShowNotification(new GUIContent(notice), 3);
                warning = true;
                if (ex is not InvalidOperationException) Debug.LogException(ex);
            }
            Repaint();
            SceneView.RepaintAll();
        }

        // Derive control availability from the last committed state for the
        // whole gesture. Even crossing a locked point must not change handle IDs.
        bool Junction(int i) => FixedJunction(defaults, street, saved.nodes[i]);
        bool CanSplit(int i) => i >= 0 && i+1 < saved.nodes.Length &&
            !StairSpan(saved.nodes[i], saved.nodes[i+1]) &&
            (saved.nodes[i+1]-saved.nodes[i]).sqrMagnitude >= .25f;

        void Insert(int i)
        {
            draft.InsertAfter(i);
            point = i+1;
            Apply();
        }

        static float Width(float value) => Mathf.Clamp(value, RiversideRoad.MinWidth, RiversideRoad.MaxWidth);

        void OnGUI()
        {
            if (!Ready())
            {
                EditorGUILayout.HelpBox("请在编辑模式打开 WorldScene 并退出预制体模式。", MessageType.Info);
                return;
            }
            scroll = EditorGUILayout.BeginScrollView(scroll);
            using (new EditorGUILayout.HorizontalScope())
            {
                int next = EditorGUILayout.Popup(index, names);
                if (next != index) { Choose(names[next]); Frame(false); }
                if (GUILayout.Button("定位整条路", GUILayout.Width(92))) Frame(false);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                editing = GUILayout.Toggle(editing, "Scene 编辑", EditorStyles.miniButtonLeft);
                showInsert = GUILayout.Toggle(showInsert, "显示加点按钮", EditorStyles.miniButtonRight);
                if (EditorGUI.EndChangeCheck()) { CancelDrag(); SceneView.RepaintAll(); }
            }
            EditorGUILayout.Space(6);
            using (new EditorGUI.DisabledScope(drag != 0))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    int next = EditorGUILayout.IntSlider(point+1, 1, draft.nodes.Length);
                    if (EditorGUI.EndChangeCheck()) { point = next-1; SceneView.RepaintAll(); }
                    if (GUILayout.Button("定位此点", GUILayout.Width(92))) Frame(true);
                }
                bool landing = FixedLanding(draft.nodes[point]);
                bool pinned = landing || Junction(point);
                EditorGUILayout.LabelField($"控制点 {point+1} / {draft.nodes.Length}" +
                    (landing ? "    台阶或桥头已锁定" : pinned ? "    共用路口，位置锁定" : ""), EditorStyles.boldLabel);
                using (new EditorGUI.DisabledScope(pinned))
                {
                    var shift = RoadShift(streets, defaults[index]);
                    var p = draft.nodes[point] + shift;
                    EditorGUI.BeginChangeCheck();
                    p.x = EditorGUILayout.DelayedFloatField("村内 X（米）", p.x);
                    p.y = EditorGUILayout.DelayedFloatField("村内 Z（米）", p.y);
                    if (EditorGUI.EndChangeCheck()) { draft.nodes[point] = p - shift; Apply(); }
                }
                using (new EditorGUI.DisabledScope(landing))
                {
                    EditorGUI.BeginChangeCheck();
                    float width = EditorGUILayout.DelayedFloatField("此处路宽（米）", draft.widths[point]);
                    if (EditorGUI.EndChangeCheck()) { draft.widths[point] = Width(width); Apply(); }
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(!CanSplit(point)))
                        if (GUILayout.Button("在后方加点")) Insert(point);
                    using (new EditorGUI.DisabledScope(pinned || point == 0 || point == draft.nodes.Length-1))
                        if (GUILayout.Button("删除此点"))
                        {
                            draft.Remove(point);
                            point--;
                            Apply();
                        }
                }
                EditorGUILayout.Space(8);
                EditorGUILayout.LabelField("整条道路", EditorStyles.boldLabel);
                if (GUILayout.Button("将此宽度用于全路（保留台阶、桥头）"))
                {
                    float width = draft.widths[point];
                    for (int i = 0; i < draft.nodes.Length; i++)
                        if (!FixedLanding(draft.nodes[i])) draft.widths[i] = width;
                    Apply();
                }
                EditorGUI.BeginChangeCheck();
                float rough = EditorGUILayout.DelayedFloatField("路沿起伏（0 – 2）", draft.roughness);
                if (EditorGUI.EndChangeCheck() && float.IsFinite(rough))
                {
                    draft.roughness = Mathf.Clamp(rough, 0, 2);
                    Apply();
                }
                using (new EditorGUI.DisabledScope(saved.SameAs(defaults[index])))
                    if (GUILayout.Button("恢复这条路的初始形状")) { draft = defaults[index].Copy(); point = 0; Apply(); }
            }
            EditorGUILayout.Space(6);
            if (!string.IsNullOrEmpty(notice))
                EditorGUILayout.HelpBox(notice, warning ? MessageType.Warning : MessageType.None);
            EditorGUILayout.HelpBox("拖青色圆点改走向，拖橙色方块调宽。灰点固定，点击圆圈里的 + 加点。\n松手保存，Esc 取消拖动，Ctrl+Z 撤销。", MessageType.Info);
            EditorGUILayout.EndScrollView();
        }

        static Vector3 Flat(Vector2 v) => new(v.x, 0, v.y);

        void SceneGUI(SceneView view)
        {
            if (!editing || !Ready() || !view.camera) return;
            var e = Event.current;
            if (drag != 0 && e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                CancelDrag();
                e.Use();
                Repaint();
                SceneView.RepaintAll();
                return;
            }

            var offsetMatrix = Matrix4x4.Translate(Flat(RoadShift(streets, defaults[index])));
            using var scope = new Handles.DrawingScope(streets.localToWorldMatrix * offsetMatrix);
            var zTest = Handles.zTest;
            Handles.zTest = CompareFunction.Always;
            try
            {
                int insert = -1;
                var nodes = draft.nodes;
                for (int i = 0; i < nodes.Length; i++)
                {
                    var centre = RoadPoint(nodes[i]);
                    var across = Flat(RoadAcross(nodes, i));
                    var offset = across * (draft.widths[i]*.5f);
                    if (i < nodes.Length-1 && !StairSpan(saved.nodes[i],saved.nodes[i+1]))
                    {
                        var next = RoadPoint(nodes[i+1]);
                        var other = Flat(RoadAcross(nodes, i+1)) * (draft.widths[i+1]*.5f);
                        if (e.type == EventType.Repaint)
                        {
                            Handles.color = new Color(.05f, .75f, 1, drag == 0 ? .09f : .22f);
                            Handles.DrawAAConvexPolygon(centre-offset, centre+offset, next+other, next-other);
                            Handles.color = Centre;
                            Handles.DrawAAPolyLine(2.5f, centre, next);
                            Handles.color = Edge;
                            Handles.DrawAAPolyLine(2.5f, centre-offset, next-other);
                            Handles.DrawAAPolyLine(2.5f, centre+offset, next+other);
                        }
                        if (showInsert && CanSplit(i))
                        {
                            Vector3 mid = (centre+next)*.5f;
                            float size = Mathf.Min(.074f*HandleUtility.GetHandleSize(mid), (centre-next).magnitude*.14f);
                            Handles.color = Color.white;
                            var rot = Quaternion.Inverse(streets.rotation) * view.camera.transform.rotation;
                            if (Handles.Button(mid,rot,size,size*1.25f,Handles.CircleHandleCap)) insert = i;
                            var x = rot*Vector3.right*(size*.68f);
                            var y = rot*Vector3.up*(size*.68f);
                            Handles.DrawLine(mid-x,mid+x,2);
                            Handles.DrawLine(mid-y,mid+y,2);
                        }
                    }

                    float radius = Mathf.Min(HandleUtility.GetHandleSize(centre)*.092f, draft.widths[i]*.19f);
                    if (point == i)
                    {
                        Handles.color = Color.white;
                        Handles.DrawLine(centre-offset, centre+offset, 2);
                    }

                    bool landing = FixedLanding(saved.nodes[i]);
                    if (landing || Junction(i))
                    {
                        Handles.color = Pinned;
                        if (Handles.Button(centre, Quaternion.identity, radius, radius*1.3f, Handles.DotHandleCap))
                        {
                            point = i;
                            Repaint();
                        }
                    }
                    else
                    {
                        Handles.color = point == i ? Color.white : Centre;
                        int id = GUIUtility.GetControlID(3100 + i*3, FocusType.Passive);
                        EditorGUI.BeginChangeCheck();
                        var moved = Handles.Slider2D(id, centre, Vector3.up, Vector3.right, Vector3.forward,
                            radius, Handles.DotHandleCap, Vector2.zero);
                        bool changed = EditorGUI.EndChangeCheck();
                        if (Track(id, i) && changed)
                        {
                            draft.nodes[i] = new Vector2(moved.x,moved.z);
                            Repaint();
                        }
                    }
                    if (landing) continue;
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        Handles.color = Edge;
                        int id = GUIUtility.GetControlID(3101 + i*3 + (sign > 0 ? 1 : 0), FocusType.Passive);
                        EditorGUI.BeginChangeCheck();
                        var moved = Handles.Slider(id, centre+sign*offset, sign*across.normalized,
                            radius*1.1f, Handles.CubeHandleCap, 0);
                        bool changed = EditorGUI.EndChangeCheck();
                        if (Track(id, i) && changed)
                        {
                            float width = sign*2*Vector3.Dot(moved-centre, across)/Mathf.Max(.001f,across.sqrMagnitude);
                            draft.widths[i] = Width(width);
                            Repaint();
                        }
                    }
                }
                var focus = RoadPoint(nodes[point]);
                Handles.Label(focus + Vector3.up * HandleUtility.GetHandleSize(focus)*.16f,
                    $"  {point+1}   {draft.widths[point]:0.00} m", EditorStyles.whiteBoldLabel);
                if (insert >= 0 && drag == 0) Insert(insert);
                if (drag != 0 && e.rawType == EventType.MouseUp) Apply();
                else if (drag != 0 && e.type == EventType.Ignore) CancelDrag();
            }
            finally { Handles.zTest = zTest; }
        }

        bool Track(int id, int i)
        {
            if (GUIUtility.hotControl == id && drag == 0)
            {
                point = i;
                drag = id;
                notice = null;
                Repaint();
            }
            return drag == id;
        }
    }
}
