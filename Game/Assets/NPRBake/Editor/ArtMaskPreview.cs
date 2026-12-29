using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace NprBakeKit
{
    // Keep the saved effect visible even when the tool is closed. The editor and the player
    // each own one texture, with an explicit hand-off when domain reload is disabled.
    [InitializeOnLoad]
    internal static class ArtMaskPreview
    {
        internal const string Path = "Assets/Resources/" + WorldArtMask.Resource + ".asset";
        internal const string UndoName = "绘制 Art Mask";
        internal static Texture2D Map { get; private set; }
        internal static WorldArtMask Asset { get; private set; }
        internal static int View { get; private set; } = 1;
        internal static bool InWorld => !EditorApplication.isPlayingOrWillChangePlaymode
            && SceneManager.GetActiveScene().path == SceneTransitionState.WorldScenePath
            && PrefabStageUtility.GetCurrentPrefabStage() == null;

        static ArtMaskPreview()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess()) return;
            EditorApplication.delayCall += Load;
            EditorSceneManager.activeSceneChangedInEditMode += SceneChanged;
            PrefabStage.prefabStageOpened += OpenPrefab;
            PrefabStage.prefabStageClosing += ClosePrefab;
            Undo.undoRedoEvent += UndoRedo;
            EditorApplication.playModeStateChanged += ChangeMode;
            EditorApplication.quitting += Dispose;
            AssemblyReloadEvents.beforeAssemblyReload += Dispose;
        }

        static void Dispose()
        {
            EditorApplication.delayCall -= Load;
            EditorSceneManager.activeSceneChangedInEditMode -= SceneChanged;
            PrefabStage.prefabStageOpened -= OpenPrefab;
            PrefabStage.prefabStageClosing -= ClosePrefab;
            Undo.undoRedoEvent -= UndoRedo;
            EditorApplication.playModeStateChanged -= ChangeMode;
            EditorApplication.quitting -= Dispose;
            AssemblyReloadEvents.beforeAssemblyReload -= Dispose;
            Clear();
            if (EditorApplication.isPlaying) WorldArtMask.Shutdown();
        }

        static void ChangeMode(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode) Clear();
            if (state == PlayModeStateChange.ExitingPlayMode) WorldArtMask.Shutdown();
            if (state == PlayModeStateChange.EnteredEditMode) Load();
        }

        static void SceneChanged(Scene before, Scene after) => Load();
        static void OpenPrefab(PrefabStage stage) => Clear();
        static void ClosePrefab(PrefabStage stage) => EditorApplication.delayCall += Load;

        static void Clear()
        {
            WorldArtMask.Bind(null);
            if (Map) Object.DestroyImmediate(Map);
            Map = null;
            Asset = null;
            View = 1;
        }

        static void Load()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Clear();
            if (!InWorld) return;
            Asset = AssetDatabase.LoadAssetAtPath<WorldArtMask>(Path);
            if (Asset && Asset.HasPaint) Restore();
        }

        internal static void Prepare()
        {
            if (!InWorld) throw new InvalidOperationException("请在编辑模式打开 WorldScene。");
            if (!Asset) Asset = AssetDatabase.LoadAssetAtPath<WorldArtMask>(Path);
            if (!Asset)
            {
                if (System.IO.File.Exists(Path)) throw new InvalidOperationException("Art Mask 已有同名文件，未覆盖。");
                var asset = ScriptableObject.CreateInstance<WorldArtMask>();
                AssetDatabase.CreateAsset(asset, Path);
                if (!AssetDatabase.Contains(asset))
                {
                    Object.DestroyImmediate(asset);
                    throw new InvalidOperationException("无法创建 Art Mask 资源。");
                }
                Asset = asset;
            }
            if (!Map) Restore();
        }

        internal static void Restore()
        {
            if (!InWorld || !Asset) return;
            var old = Map;
            Map = Asset.Decode(true);
            SetView(View);
            if (old) Object.DestroyImmediate(old);
        }

        internal static void SetView(int view)
        {
            View = view;
            if (!InWorld) return;
            WorldArtMask.Bind(Map, view);
            Refresh();
        }

        internal static void Refresh()
        {
            SceneView.RepaintAll();
            EditorApplication.QueuePlayerLoopUpdate();
        }

        internal static void Commit(WorldArtMask asset, Texture2D texture)
        {
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(UndoName);
            Undo.RegisterCompleteObjectUndo(asset, UndoName);
            asset.Store(texture);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
            Undo.IncrementCurrentGroup();
        }

        static void UndoRedo(in UndoRedoInfo info)
        {
            if (info.undoName != UndoName) return;
            var saved = AssetDatabase.LoadAssetAtPath<WorldArtMask>(Path);
            if (saved) AssetDatabase.SaveAssetIfDirty(saved);
            if (!InWorld || !saved) return;
            Asset = saved;
            Restore();
        }
    }
}
