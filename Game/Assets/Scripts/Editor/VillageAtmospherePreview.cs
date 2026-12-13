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

    [MenuItem("宣纸帘/昼夜与大气/定位试玩中的时间预览")]
    static void SelectPreview()
    {
        var atmosphere = UnityEngine.Object.FindFirstObjectByType<VillageAtmosphere>();
        if (atmosphere != null) Selection.activeObject = atmosphere;
        else Debug.Log("进入正式游戏后再选择预览。勾选 Village Atmosphere 的 Preview，拖动 Preview Hour。");
    }

    [MenuItem("宣纸帘/昼夜与大气/导出分时对比图")]
    public static void Capture()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            throw new InvalidOperationException("请在带图形设备的编辑模式导出。");
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty)
                throw new InvalidOperationException("请先保存场景。");
        var setup = EditorSceneManager.GetSceneManagerSetup();
        bool asyncShaders = ShaderUtil.allowAsyncCompilation;
        Directory.CreateDirectory(Output);
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            foreach (string path in new[] { SceneTransitionState.WorldScenePath, SceneTransitionState.WorkshopScenePath,
                         SceneTransitionState.HomeScenePath })
            {
                var scene = EditorSceneManager.OpenScene(path);
                var lens = Camera.main;
                lens.GetComponent<CameraFollow>().SnapToTarget();
                lens.aspect = 16f / 9f;
                using var lighting = new VillageLighting(lens);
                void Shot(string name, float hour)
                {
                    lighting.Apply(hour);
                    PrintStyleValidation.Render(lens, $"{Output}/{name}-{hour:00}.png");
                }
                // Warm up first-use shadow maps and shader variants before recording the same view.
                if (path == SceneTransitionState.WorldScenePath) Shot(scene.name, 12);
                Shot(scene.name, 12);
                Shot(scene.name, 22);
                if (path != SceneTransitionState.WorldScenePath) continue;
                Shot("WorldScene", 6);
                Shot("WorldScene", 18);
                var tea = GameObject.Find("王老板茶摊").transform;
                lens.transform.position = tea.position + new Vector3(10, 20.7f, -29);
                foreach (int hour in new[] { 6, 12, 18, 19, 22 }) Shot("Market", hour);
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
            if (setup.Any(s => s.isActive && s.isLoaded)) EditorSceneManager.RestoreSceneManagerSetup(setup);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
    }
}
