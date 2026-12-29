using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static NprBakeKit.ArtMaskPreview;

namespace NprBakeKit
{
    public sealed class ArtMaskWindow : EditorWindow
    {
        static readonly string[] Channels = { "明暗", "冷暖" };
        static readonly string[] ValueTools = { "压暗", "提亮", "恢复" };
        static readonly string[] ColorTools = { "偏冷", "偏暖", "恢复" };
        static readonly string[] Views = { "原画面", "绘制效果", "明暗图", "冷暖图", "灰度" };
        static readonly string[] Picking = { "贴合表面", "固定高度" };
        [SerializeField] float radius = 6, strength = .28f, softness = .78f, planeHeight;
        [SerializeField] int channel, tool, picking;
        [SerializeField] bool showArea;
        Vector2 scroll, last;
        [System.NonSerialized] bool painting, modified, connected;
        [System.NonSerialized] byte[] original, coverage;
        [System.NonSerialized] ArtMaskStroke stroke;
        [System.NonSerialized] Texture2D canvas;
        [System.NonSerialized] int control, strokeAction;

        [MenuItem("宣纸帘/渲染风格/Art Mask 场景绘制")]
        [MenuItem("Tools/NPR Bake/Art Mask 场景绘制")]
        public static void Open()
        {
            var window = GetWindow<ArtMaskWindow>("Art Mask");
            window.minSize = new Vector2(310, 350);
            window.Show();
        }

        void OnEnable()
        {
            SceneView.duringSceneGui += OnScene;
            EditorApplication.playModeStateChanged += PlayChanged;
        }

        void OnDisable()
        {
            SceneView.duringSceneGui -= OnScene;
            EditorApplication.playModeStateChanged -= PlayChanged;
            Stop();
            if (View != 1) SetView(1);
            original = coverage = null;
        }

        void PlayChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode) Stop();
            Repaint();
        }

        void Stop()
        {
            EndStroke(true);
            painting = false;
            SceneView.RepaintAll();
            Repaint();
        }

        void OnGUI()
        {
            if (!InWorld)
            {
                if (painting) Stop();
                EditorGUILayout.HelpBox("请在编辑模式打开 WorldScene，并退出 Prefab 编辑模式。试玩时只显示已保存的效果。", MessageType.Info);
                return;
            }
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("WorldScene  /  区域光照", EditorStyles.boldLabel);
            EditorGUILayout.Space(3);
            if (GUILayout.Button(painting ? "结束绘制    Esc" : "开始绘制", GUILayout.Height(30)))
            {
                if (painting) Stop();
                else
                {
                    Prepare();
                    if (View == 0) SetView(1);
                    painting = true;
                    SceneView.RepaintAll();
                }
            }
            EditorGUILayout.Space(6);
            int nextChannel = GUILayout.Toolbar(channel, Channels, GUILayout.Height(24));
            if (nextChannel != channel)
            {
                channel = nextChannel;
                if (View == 2 || View == 3) SetView(channel + 2);
            }
            tool = GUILayout.Toolbar(tool, channel == 0 ? ValueTools : ColorTools, GUILayout.Height(23));
            EditorGUILayout.Space(6);
            float label = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 82;
            radius = EditorGUILayout.Slider("半径 (米)", radius, .5f, 30);
            strength = EditorGUILayout.IntSlider("强度 (%)", Mathf.RoundToInt(100 * strength), 1, 100) * .01f;
            softness = EditorGUILayout.IntSlider("柔边 (%)", Mathf.RoundToInt(100 * softness), 0, 100) * .01f;
            picking = EditorGUILayout.Popup("落笔位置", picking, Picking);
            if (picking == 1) planeHeight = EditorGUILayout.FloatField("高度 Y", planeHeight);
            EditorGUIUtility.labelWidth = label;
            EditorGUILayout.Space(7);
            EditorGUILayout.LabelField("预览", EditorStyles.boldLabel);
            int next = GUILayout.Toolbar(View, Views, GUILayout.Height(23));
            if (View != next)
            {
                if (next > 1) Prepare();
                if (next == 2 || next == 3) channel = next - 2;
                if (next == 0) Stop();
                SetView(next);
            }
            EditorGUI.BeginChangeCheck();
            showArea = EditorGUILayout.ToggleLeft("在 Scene 中显示覆盖边界  ·  384 × 288 米", showArea);
            if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
            EditorGUILayout.HelpBox("左键拖动绘制，Shift 反向，滚轮调整半径。Alt 可操作视角。Esc 取消当前笔或退出绘制。\n按世界 XZ 投射，同一位置的屋顶、树和地面会一起变化。", MessageType.None);
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("松手自动保存   ·   Ctrl+Z 撤销   ·   Ctrl+Y 重做", EditorStyles.miniLabel);
            using (new EditorGUI.DisabledScope(!Asset))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("定位遮罩资源")) EditorGUIUtility.PingObject(Asset);
                if (GUILayout.Button("导出 PNG 副本"))
                {
                    string path = EditorUtility.SaveFilePanel("导出 Art Mask 副本", "", "WorldArtMask", "png");
                    if (!string.IsNullOrEmpty(path))
                    {
                        Prepare();
                        System.IO.File.WriteAllBytes(path, Map.EncodeToPNG());
                    }
                }
            }
            EditorGUILayout.EndScrollView();
        }

        bool Hit(Vector2 mouse, out Vector3 point)
        {
            if (picking == 0 && HandleUtility.PlaceObject(mouse, out point, out _)) return true;
            Ray ray = HandleUtility.GUIPointToWorldRay(mouse);
            var plane = new Plane(Vector3.up, picking == 1 ? -planeHeight : 0);
            bool hit = plane.Raycast(ray, out float distance);
            point = ray.GetPoint(distance);
            return hit;
        }

        void OnScene(SceneView scene)
        {
            if (!InWorld || (painting && !Map))
            {
                if (painting) Stop();
                return;
            }
            var e = Event.current;
            if (showArea && e.type == EventType.Repaint)
            {
                Rect a = WorldArtMask.Area;
                Handles.DrawWireCube(new Vector3(a.center.x, 0, a.center.y), new Vector3(a.width, 0, a.height));
            }
            if (!painting) return;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                if (stroke != null) EndStroke(false);
                else Stop();
                e.Use();
                return;
            }
            int id = GUIUtility.GetControlID("VillageArtMaskBrush".GetHashCode(), FocusType.Passive);
            if (stroke != null && canvas != Map) EndStroke(false);
            if (e.type == EventType.MouseLeaveWindow) connected = false;
            if (stroke != null && e.type == EventType.MouseDown && GUIUtility.hotControl == 0) EndStroke(true);
            if (control != 0 && e.rawType == EventType.MouseUp && e.button == 0)
            {
                EndStroke(true);
                e.Use();
                return;
            }
            if (e.alt || Tools.viewToolActive)
            {
                connected = false;
                return;
            }
            if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(id);
            if (e.type == EventType.ScrollWheel && GUIUtility.hotControl == 0)
            {
                radius = Mathf.Clamp(radius * Mathf.Pow(1.055f, -e.delta.y), .5f, 30f);
                Repaint();
                scene.Repaint();
                e.Use();
                return;
            }
            if (e.type == EventType.MouseMove) scene.Repaint();
            if (e.type != EventType.MouseDown && e.type != EventType.MouseDrag && e.type != EventType.Repaint) return;
            if (!Hit(e.mousePosition, out var point)) { connected = false; return; }
            Vector2 xz = new Vector2(point.x, point.z);
            bool inside = WorldArtMask.Area.Contains(xz);
            int action = stroke != null ? strokeAction : tool == 2 ? 2 : e.shift ? 1 - tool : tool;
            if (e.type == EventType.Repaint)
            {
                Color color = !inside ? Color.red : action == 2 ? Color.white :
                    action == 0 ? new Color(.32f, .79f, 1f) : new Color(1, .77f, .24f);
                var previous = Handles.zTest;
                Handles.zTest = CompareFunction.Always;
                using (new Handles.DrawingScope(color))
                {
                    Handles.DrawWireDisc(point, Vector3.up, radius, 2);
                    Handles.DrawWireDisc(point, Vector3.up, Mathf.Max(.04f, radius * (1 - softness)));
                    Handles.DrawSolidDisc(point, Vector3.up, HandleUtility.GetHandleSize(point) * .045f);
                }
                Handles.zTest = previous;
                Handles.Label(point, inside ? "   " + (channel == 0 ? ValueTools : ColorTools)[action] + "  " + radius.ToString("0.0") + " m" : "   超出覆盖区");
                return;
            }
            if (!inside) { connected = false; return; }
            if (e.button != 0) return;
            if (e.type == EventType.MouseDown && GUIUtility.hotControl == 0 && HandleUtility.nearestControl == id)
            {
                canvas = Map;
                strokeAction = action;
                original ??= new byte[canvas.width * canvas.height];
                coverage ??= new byte[original.Length];
                byte target = (byte)(action == 2 ? 128 : action == 1 ? 255 : 0);
                stroke = new ArtMaskStroke(canvas.width, canvas.height, WorldArtMask.Area, channel, target,
                    radius, strength, softness, original, coverage);
                GUIUtility.hotControl = control = id;
                connected = false;
            }
            if (stroke == null || GUIUtility.hotControl != control || control != id) return;
            modified |= stroke.Sweep(canvas, connected ? last : xz, xz);
            last = xz;
            connected = true;
            Refresh();
            e.Use();
        }

        void EndStroke(bool save)
        {
            if (stroke == null) return;
            if (GUIUtility.hotControl == control) GUIUtility.hotControl = 0;
            bool changed = modified && canvas && canvas == Map && Asset && InWorld;
            stroke = null;
            control = 0;
            modified = connected = false;
            canvas = null;
            if (!changed) return;
            if (save) Commit(Asset, Map);
            else Restore();
            Refresh();
        }
    }
}
