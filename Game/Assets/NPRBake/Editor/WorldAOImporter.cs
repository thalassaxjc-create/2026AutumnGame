using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NprBakeKit
{
    // Keep source control small and let the asset importer own both GPU textures.
    [ScriptedImporter(1, "villageao")]
    public sealed class WorldAOImporter : ScriptedImporter
    {
        [SerializeField, Range(0,1), InspectorName("室外 AO 强度")] float strength = .5f;
        internal const int Magic = 0x314F4156;
        public override void OnImportAsset(AssetImportContext ctx)
        {
            using var file = File.OpenRead(ctx.assetPath);
            using var stream = new DeflateStream(file, CompressionMode.Decompress);
            using var input = new BinaryReader(stream);
            if (input.ReadInt32() != Magic) throw new InvalidDataException("AO file version");
            var map = ScriptableObject.CreateInstance<WorldAmbientOcclusion>();
            map.strength = strength;
            map.origin = new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
            map.spacing = input.ReadSingle();
            map.brickSize = input.ReadInt32();
            ctx.AddObjectToAsset("WorldAO", map);
            Texture3D Read(string key, bool lut)
            {
                int x=input.ReadInt32(),y=input.ReadInt32(),z=input.ReadInt32();
                if (x<1 || y<1 || z<1 || x>1024 || y>1024 || z>1024 || (long)x*y*z>160000000)
                    throw new InvalidDataException("AO texture dimensions");
                int length=checked(x*y*z*(lut?4:1));
                var raw = input.ReadBytes(length);
                if (raw.Length!=length) throw new EndOfStreamException();
                var image = new Texture3D(x,y,z, lut ? UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm
                    : UnityEngine.Experimental.Rendering.GraphicsFormat.R8_UNorm, UnityEngine.Experimental.Rendering.TextureCreationFlags.None)
                {
                    name=key, wrapMode=TextureWrapMode.Clamp, filterMode=lut?FilterMode.Point:FilterMode.Bilinear
                };
                ctx.AddObjectToAsset(key,image);
                image.SetPixelData(raw,0);
                image.Apply(false,true);
                return image;
            }
            map.index=Read("AOIndex",true);
            map.atlas=Read("AOAtlas",false);
            ctx.SetMainObject(map);
        }
    }

    [CustomEditor(typeof(WorldAOImporter))]
    internal sealed class WorldAOInspector : ScriptedImporterEditor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("strength"));
            serializedObject.ApplyModifiedProperties();
            ApplyRevertGUI();
        }
    }

    internal sealed class WorldAORefresh : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] previous)
        {
            const string path="Assets/Resources/"+WorldAmbientOcclusion.Resource+".villageao";
            if (AssetDatabase.IsAssetImportWorkerProcess() ||
                (System.Array.IndexOf(imported,path)<0 && System.Array.IndexOf(deleted,path)<0)) return;
            EditorApplication.delayCall += WorldAOPreview.Reload;
        }
    }

    [InitializeOnLoad]
    internal static class WorldAOPreview
    {
        const string PreviewMenu="宣纸帘/场景光照/预览室外环境遮蔽";
        static bool preview=true;

        [MenuItem(PreviewMenu)]
        static void Toggle()
        {
            preview=!preview;
            Reload();
            SceneView.RepaintAll();
        }

        [MenuItem(PreviewMenu,true)]
        static bool Available()
        {
            Menu.SetChecked(PreviewMenu,preview);
            return !EditorApplication.isPlayingOrWillChangePlaymode &&
                SceneManager.GetActiveScene().path==SceneTransitionState.WorldScenePath &&
                PrefabStageUtility.GetCurrentPrefabStage()==null;
        }

        static WorldAOPreview()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess()) return;
            EditorApplication.delayCall += Reload;
            // A shader reimport can clear its globals without changing the active scene.
            EditorApplication.projectChanged += Reload;
            EditorSceneManager.activeSceneChangedInEditMode += Changed;
            PrefabStage.prefabStageOpened += EnterPrefab;
            PrefabStage.prefabStageClosing += ExitPrefab;
            EditorApplication.playModeStateChanged += Play;
            AssemblyReloadEvents.beforeAssemblyReload += Dispose;
            EditorApplication.quitting += Dispose;
        }

        static void Changed(Scene prev, Scene next) => Reload();
        static void EnterPrefab(PrefabStage stage) => WorldAmbientOcclusion.Bind(null);
        static void ExitPrefab(PrefabStage stage) => EditorApplication.delayCall += Reload;
        static void Play(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode) WorldAmbientOcclusion.Bind(null);
            if (state == PlayModeStateChange.ExitingPlayMode) WorldAmbientOcclusion.Shutdown();
            if (state == PlayModeStateChange.EnteredEditMode) Reload();
        }
        internal static void Reload()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage()!=null) return;
            if (preview) WorldAmbientOcclusion.Refresh();
            else WorldAmbientOcclusion.Bind(null);
        }
        static void Dispose()
        {
            EditorApplication.delayCall -= Reload;
            EditorApplication.projectChanged -= Reload;
            EditorSceneManager.activeSceneChangedInEditMode -= Changed;
            PrefabStage.prefabStageOpened -= EnterPrefab;
            PrefabStage.prefabStageClosing -= ExitPrefab;
            EditorApplication.playModeStateChanged -= Play;
            AssemblyReloadEvents.beforeAssemblyReload -= Dispose;
            EditorApplication.quitting -= Dispose;
            WorldAmbientOcclusion.Shutdown();
        }
    }
}
