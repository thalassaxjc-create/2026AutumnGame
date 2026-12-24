using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GuiLian.Riverside
{
    internal sealed partial class RiversideLayout
    {
        // Only edit the live WorldScene. Do not regenerate districts or move scene anchors.
        [MenuItem("宣纸帘/美术/更新后巷树坡与清理旧树池")]
        internal static void UpdateBackLane()
        {
            var scene = SceneManager.GetSceneByPath(SceneTransitionState.WorldScenePath);
            if (!scene.isLoaded || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请在已保存的村庄场景中更新后巷。");
            var village = scene.GetRootGameObjects().Single(o => o.name == "河湾山村");
            RestoreGarden(village.transform);
            new RiversideLayout(scene, village.transform).BakeStoneLight(atlasOnly: true);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("村庄未保存。");
        }

        internal static void RestoreGarden(Transform village)
        {
            // Both old planter types were standalone decorative children. Keep their
            // parent trees, walls, triggers and all harvest markers intact.
            foreach (var part in village.GetComponentsInChildren<Transform>(true))
            {
                if (!part || part.name != "根边苔草") continue;
                var filter = part.GetComponentInChildren<MeshFilter>(true);
                if (!filter || !filter.sharedMesh) continue;
                string mesh = filter.sharedMesh.name;
                if (mesh.StartsWith("HedgeFoot", StringComparison.Ordinal) ||
                    mesh.StartsWith("CitrusFoot", StringComparison.Ordinal))
                    UnityEngine.Object.DestroyImmediate(part.gameObject);
            }
            var verge = village.Find("阶边 · 果木与矮灌");
            if (verge)
                for (int n=30; n<=33; n++)
                {
                    var old = verge.Find($"阶畔灌丛 {n}");
                    if (old) old.gameObject.SetActive(false);
                }

            var street = village.Find("南街 · 舅舅宅院与工坊");
            if (!street) return;
            const string label = "堂屋后巷 · 花木";
            var bed = street.Find(label);
            if (!bed) { bed = new GameObject(label).transform; bed.SetParent(street, false); }
            // Match the bank's contour in HewanBackLane.py. The lane, stair landing
            // and the route between the east tip and the retaining wall stay open.
            void Span(string name, float left, float right, float front, float back)
            {
                var part=bed.Find(name);
                if (!part) { part = new GameObject(name).transform; part.SetParent(bed,false); }
                part.position=new Vector3((left+right)*.5f,1.02f,(front+back)*.5f);
                if (!part.TryGetComponent(out BoxCollider box)) box=part.gameObject.AddComponent<BoxCollider>();
                box.size=new Vector3(right-left,1.22f,back-front);
                box.center=Vector3.up*.60f;
            }
            Span("西梢",-55.42f,-53.92f,20.84f,22.18f);
            Span("西丛",-54.04f,-52.30f,20.40f,23.55f);
            Span("桃树根",-52.45f,-50.65f,20.29f,25.46f);
            Span("中丛",-50.78f,-48.54f,20.03f,26.63f);
            Span("青树根",-48.68f,-47.25f,19.82f,26.20f);
            Span("东丛",-47.40f,-45.69f,19.80f,24.62f);
            Span("东梢",-45.83f,-44.41f,20.38f,23.30f);
        }
    }
}
