using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class VillageAtmospherePreview
{
    const string Output = "Logs/BambooHarvest/Daylight";

    [MenuItem("宣纸帘/昼夜与大气/编辑全局大气与光照")]
    static void SelectLighting()
    {
        var settings = Resources.Load<VillageAtmosphereSettings>(VillageAtmosphereSettings.ResourceName);
        if (!settings)
        {
            Debug.LogWarning("找不到 Assets/Resources/Rendering/VillageAtmosphereSettings.asset。");
            return;
        }
        Selection.activeObject = settings;
        EditorGUIUtility.PingObject(settings);
    }

    [MenuItem("宣纸帘/昼夜与大气/定位试玩中的时间预览")]
    static void SelectPreview()
    {
        var atmosphere = UnityEngine.Object.FindFirstObjectByType<VillageAtmosphere>();
        if (atmosphere != null) Selection.activeObject = atmosphere;
        else Debug.Log("进入正式游戏后再选择预览。勾选 Village Atmosphere 的 Preview，拖动 Preview Hour。");
    }

    [MenuItem("宣纸帘/昼夜与大气/导出住宅与室内图册")]
    public static void CaptureHouses()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling
            || SceneManager.sceneCount != 1 || SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("请在单个已保存场景内取景。");
        var current = SceneManager.GetActiveScene();
        if (current.path != SceneTransitionState.WorldScenePath && current.path != SceneTransitionState.HomeScenePath
            && current.path != SceneTransitionState.WorkshopScenePath)
        {
            Capture();
            return;
        }
        // Preview needs a disposable copy: the photo pass dresses NPCs and hides the HUD.
        // Leave the user's saved setup and selection in place when the album is finished.
        var setup = EditorSceneManager.GetSceneManagerSetup();
        var saved = Selection.objects.Select(o => GlobalObjectId.GetGlobalObjectIdSlow(o)).ToArray();
        var stage = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(stage);
            if (current.isDirty || !EditorSceneManager.CloseScene(current, true))
                throw new InvalidOperationException("当前场景正在编辑。");
            Capture();
        }
        finally
        {
            if (!current.isLoaded)
            {
                EditorSceneManager.RestoreSceneManagerSetup(setup);
                Selection.objects = saved.Select(id => GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id))
                    .Where(obj => obj != null).ToArray();
            }
            else
            {
                SceneManager.SetActiveScene(current);
                if (stage.isLoaded) EditorSceneManager.CloseScene(stage, true);
            }
        }
    }

    [MenuItem("宣纸帘/昼夜与大气/导出分时对比图")]
    public static void Capture()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            throw new InvalidOperationException("请在带图形设备的编辑模式导出。");
        // Leave unrelated scenes (including an unsaved menu) open and untouched.
        var active = SceneManager.GetActiveScene();
        Scene previewScene = default;
        bool asyncShaders = ShaderUtil.allowAsyncCompilation;
        Directory.CreateDirectory(Output);
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            foreach (string path in new[] { SceneTransitionState.WorldScenePath, SceneTransitionState.WorkshopScenePath,
                         SceneTransitionState.HomeScenePath })
            {
                if (previewScene.IsValid())
                {
                    SceneManager.SetActiveScene(active);
                    EditorSceneManager.CloseScene(previewScene, true);
                }
                if (SceneManager.GetSceneByPath(path).isLoaded)
                    throw new InvalidOperationException("请在主菜单场景导出，避免改动已打开的场景。");
                var scene = previewScene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                SceneManager.SetActiveScene(scene);
                var lens = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Camera>())
                    .First(c => c.CompareTag("MainCamera") && c.enabled);
                lens.GetComponent<CameraFollow>().SnapToTarget();
                lens.aspect = 16f / 9f;
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var actor in root.GetComponentsInChildren<NpcCharacter>()) actor.PreviewCostume();
                    foreach (var canvas in root.GetComponentsInChildren<Canvas>()) canvas.enabled = false;
                    foreach (var text in root.GetComponentsInChildren<TextMesh>())
                        if (text.TryGetComponent<Renderer>(out var ink)) ink.enabled = false;
                }
                using var lighting = new VillageLighting(lens);
                void Shot(string name, float hour)
                {
                    lighting.Apply(hour);
                    PrintStyleValidation.Render(lens, $"{Output}/{name}-{hour:00}.png");
                }
                // Warm up first-use shadow maps and shader variants before recording the same view.
                Shot(scene.name, 12);
                Shot(scene.name, 12);
                Shot(scene.name, 22);
                void Place(string name, Vector3 centre, float distance, float elevation, float heading=0)
                {
                    var direction=Quaternion.Euler(elevation,heading,0);
                    lens.transform.SetPositionAndRotation(centre-direction*Vector3.forward*distance,direction);
                    Shot(name, 12);
                    Shot(name, 18);
                }
                if (path == SceneTransitionState.WorkshopScenePath)
                {
                    Place("WorkBench",new Vector3(.4f,1.32f,6.45f),11.3f,22f,-4f);
                    Place("Room",new Vector3(0,.3f,.66f),23.4f,37f);
                    Place("LacquerBay",new Vector3(3.14f,1.08f,-4.06f),13.3f,35f,-8f);
                    Place("Loom",new Vector3(-8.8f,1.04f,-3.0f),12f,35f);
                }
                if (path == SceneTransitionState.HomeScenePath)
                {
                    Place("Hall",new Vector3(0,.8f,2.4f),15.3f,31f);
                    Place("Hearth",new Vector3(0,1.04f,12.08f),9.45f,32f);
                    Place("Bed",new Vector3(-2.27f,1.03f,-12.38f),9.82f,36f);
                }
                if (path != SceneTransitionState.WorldScenePath) continue;
                Shot("WorldScene", 6);
                Shot("WorldScene", 18);
                Place("Entrance",new Vector3(8,2.91f,59.8f),16f,26f,53f);
                Place("OverBridge",new Vector3(-7,2.9f,52),26f,35f);
                Place("SouthLane",new Vector3(-64.5f,.95f,-25f),27f,40f);
                Place("LionGate",new Vector3(-12.9f,4.86f,33.21f),14.1f,22f,17f);
                Place("NewLane",new Vector3(8.62f,4.15f,69.5f),19.77f,28f);
                Place("Steps",new Vector3(8.93f,1.07f,18.31f),15.7f,26f,63f);
                Place("DyeHouse",new Vector3(-21.69f,3.39f,-4.36f),13.19f,27f,15f);
                Place("Backstreet",new Vector3(-30.1f,3.84f,32.85f),26.73f,34f);
                Place("Riverside",new Vector3(-2,2.01f,24.41f),29.2f,35f);
                Place("Court",new Vector3(-51.64f,3.52f,3.3f),22f,35f);
                Place("Studio",new Vector3(-79.56f,3.1f,10.6f),20.788f,34f);
                Place("Bazaar",new Vector3(-32.91f,7.59f,51.95f),18.81f,26f);
                Place("Grocery",new Vector3(-33.64f,6.14f,52.923f),8.123f,23f);
                Place("Forge",new Vector3(-25,6.45f,53.01f),8.189f,21f);
                Place("Lane",new Vector3(-46.1f,2.62f,37.39f),12.59f,32f);
                Place("BambooGate",new Vector3(-66.12f,1.28f,43.2f),13.18f,23f,-19f);
                Place("Forest",new Vector3(-65.91f,1.614f,41.8f),23.46f,35f);
                Place("WestGrove",new Vector3(-84.42f,1.6f,37.2f),18.6f,30f,-12f);
                Place("PathToGrove",new Vector3(-73.31f,1.6f,33.5f),17.7f,35f,16f);
                Place("RearLane",new Vector3(-49.43f,2.07f,19.4f),19.2f,51f);
                Place("RearPlan",new Vector3(-50f,1.82f,19.2f),26.9f,86f);
                Place("MarketStalls",new Vector3(-35.4f,6.7f,51.63f),24f,33f);
                var follow = lens.GetComponent<CameraFollow>();
                if (follow.Target)
                {
                    Vector3 spawn = follow.Target.position;
                    follow.Target.position = new Vector3(-46.51f,2.04f,16.29f);
                    follow.SnapToTarget();
                    lighting.UpdateSightline(1f);
                    Shot("BackWalk",12);
                    Shot("BackWalk",6);
                    var focus = new Vector3(-48.26f,2.51f,19.82f);
                    var angle = Quaternion.Euler(35,0,0);
                    lens.transform.SetPositionAndRotation(focus-angle*Vector3.forward*15.2f,angle);
                    lighting.UpdateSightline(1f);
                    Shot("BackWalkDetail",12);
                    Shot("BackWalkDetail",6);
                    follow.Target.position = spawn;
                    follow.SnapToTarget();
                    lighting.UpdateSightline(1f);
                }
                lens.transform.rotation=Quaternion.Euler(35,0,0);
                var tea = GameObject.Find("王老板茶摊").transform;
                lens.transform.position = tea.position + new Vector3(10, 20.7f, -29);
                foreach (int hour in new[] { 6, 12, 18, 19, 22 }) Shot("Market", hour);
                void Detail(string label, string anchor, Vector3 localAim, float distance, float heading)
                {
                    var centre = GameObject.Find(anchor);
                    if (!centre) return;
                    var focus = centre.transform.TransformPoint(localAim);
                    var direction = centre.transform.rotation * Quaternion.Euler(19f, heading, 0);
                    lens.transform.SetPositionAndRotation(focus - direction * Vector3.forward * distance, direction);
                    Shot(label, 9);
                    Shot(label, 18);
                }
                Detail("Tea", "王老板茶摊", new Vector3(0, 1.45f, -1.36f), 8.9f, 9f);
                Detail("Weaver", "篾帘展架", new Vector3(1.5f, 1.7f, .12f), 14.5f, -8f);
                Detail("Gate", "悬灯牌楼", new Vector3(0, 2.45f, 0), 12.3f, 18f);
                lens.transform.SetPositionAndRotation(tea.position + Vector3.up * 10, Quaternion.Euler(2, 125, 0));
                Shot("Sky", 12);
                lens.transform.rotation = Quaternion.Euler(-5, -109, 0);
                Shot("Sky", 18);
                lens.transform.rotation = Quaternion.Euler(-28, -41, 0);
                Shot("Sky", 22);
            }
            Debug.Log("昼夜对比图已保存到 " + Output);
        }
        finally
        {
            ShaderUtil.allowAsyncCompilation = asyncShaders;
            if (active.IsValid()) SceneManager.SetActiveScene(active);
            if (previewScene.IsValid()) EditorSceneManager.CloseScene(previewScene, true);
        }
    }
}
