using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class PlayerVisualTests
{
    [TestCase(SceneTransitionState.WorkshopScenePath)]
    [TestCase(SceneTransitionState.HomeScenePath)]
    [TestCase(SceneTransitionState.WorldScenePath)]
    public void SceneKeepsPlayerControlsAndUsesAlignedSharedVisual(string path)
    {
        Scene scene = SceneManager.GetSceneByPath(path);
        bool opened = !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            var players = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlayerController>(true)).ToArray();
            Assert.That(players.Length, Is.EqualTo(1));
            PlayerController player = players[0];
            CharacterController controller = player.GetComponent<CharacterController>();
            Assert.That(controller.enabled && player.enabled, Is.True);
            Assert.That(player.GameplayCamera, Is.Not.Null);
            Assert.That(player.CompareTag("Player"), Is.True);
            Assert.That(player.GetComponent<MeshRenderer>().enabled, Is.False);
            Transform visual = player.transform.Find("ProtagonistVisual");
            Assert.That(visual, Is.Not.Null);
            Assert.That(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(visual.gameObject), Is.EqualTo(PlayerVisualSetup.PrefabPath));
            var skins = visual.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Assert.That(skins.Length, Is.EqualTo(1));
            Assert.That(skins[0].sharedMesh, Is.Not.Null);
            Assert.That(skins[0].bones.All(b => b != null), Is.True);
            Assert.That(skins[0].sharedMaterials.All(m => m != null && m.shader.isSupported), Is.True);
            Assert.That(visual.GetComponentsInChildren<Collider>(true), Is.Empty, "人物外观不能增加阻碍移动的碰撞体。");
            var animators = visual.GetComponentsInChildren<Animator>(true);
            Assert.That(animators.Length, Is.EqualTo(1));
            Assert.That(animators[0].enabled && !animators[0].applyRootMotion, Is.True);
            var locomotion = animators[0].runtimeAnimatorController;
            Assert.That(AssetDatabase.GetAssetPath(locomotion), Is.EqualTo(PlayerVisualSetup.ControllerPath));
            var clips = locomotion.animationClips;
            Assert.That(clips.Select(c => c.name), Is.EquivalentTo(new[]
                { "Standing Idle", "Running", "Fast Run", "Run To Stop" }));
            Assert.That(clips.All(c => c.humanMotion && c.length > 0f && c.isLooping == (c.name != "Run To Stop")), Is.True);
            Assert.That(animators[0].avatar, Is.Not.Null);
            Assert.That(animators[0].avatar.isValid && animators[0].avatar.isHuman, Is.True);
            for (int bone = 0; bone < HumanTrait.BoneCount; bone++)
                if (HumanTrait.RequiredBone(bone))
                    Assert.That(animators[0].GetBoneTransform((HumanBodyBones)bone), Is.Not.Null, HumanTrait.BoneName[bone]);
            Bounds bounds = PlayerVisualSetup.MeshBounds(visual.gameObject);
            Assert.That(bounds.size.y, Is.EqualTo(controller.height).Within(.02f));
            Assert.That(bounds.min.y, Is.EqualTo(controller.center.y - controller.height * .5f).Within(.02f));
            Assert.That(((ModelImporter)AssetImporter.GetAtPath(PlayerVisualSetup.ModelPath)).isReadable, Is.False);
        }
        finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
    }

    [UnityTest]
    public IEnumerator ImportedCharacterMovesWithExistingKeyboardControls()
    {
        const string evidence = "Logs/BambooHarvest/PlayerVisual";
        System.IO.Directory.CreateDirectory(evidence);
        EditorSceneManager.OpenScene(SceneTransitionState.WorkshopScenePath);
        yield return new EnterPlayMode();
        var oldBackground = InputSystem.settings.backgroundBehavior;
        var oldEditor = InputSystem.settings.editorInputBehaviorInPlayMode;
        bool oldRunInBackground = Application.runInBackground;
        float oldCaptureDeltaTime = Time.captureDeltaTime;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        GameObject floor = null;
        try
        {
            Application.runInBackground = true;
            Time.captureDeltaTime = 1f / 30f;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.EnableDevice(keyboard);
            keyboard.MakeCurrent();
            var player = Object.FindFirstObjectByType<PlayerController>();
            var visual = player.transform.Find("ProtagonistVisual");
            Assert.That(visual, Is.Not.Null);
            var body = player.GetComponent<CharacterController>();
            var animator = visual.GetComponentInChildren<Animator>();
            Assert.That(visual.GetComponentInChildren<SkinnedMeshRenderer>().enabled, Is.True);
            yield return InputForSeconds(keyboard, default, .2f);
            ScreenCapture.CaptureScreenshot(evidence + "/protagonist-in-workshop.png");
            yield return null;
            // Exercise the scene's real player and camera on a clear stretch of ground.
            floor = new GameObject("Locomotion test floor");
            floor.transform.position = Vector3.up * 50f;
            floor.AddComponent<BoxCollider>().size = new Vector3(120f, 1f, 120f);
            body.enabled = false;
            player.transform.position = floor.transform.position + Vector3.up * (.51f + body.height / 2f - body.center.y);
            body.enabled = true;
            Physics.SyncTransforms();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            yield return InputForSeconds(keyboard, new KeyboardState(Key.LeftShift), .25f);
            AssertState(animator, "Standing Idle");
            var before = player.transform.position;
            yield return InputForSeconds(keyboard, new KeyboardState(Key.W), .3f);
            AssertState(animator, "Running");
            var normalSpeed = Vector3.ProjectOnPlane(body.velocity, Vector3.up).magnitude;
            Assert.That(normalSpeed, Is.GreaterThan(0f));
            Assert.That(Vector3.ProjectOnPlane(player.transform.position - before, Vector3.up).magnitude, Is.GreaterThan(.2f));
            var leg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            var arm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var legPose = leg.localRotation;
            var armPose = arm.localRotation;
            yield return InputForSeconds(keyboard, new KeyboardState(Key.W), .16f);
            Assert.That(Quaternion.Angle(legPose, leg.localRotation) + Quaternion.Angle(armPose, arm.localRotation),
                Is.GreaterThan(1f), "跑步片段应实际驱动主角的手脚骨骼。");
            foreach (var shift in new[] { Key.LeftShift, Key.RightShift })
            {
                yield return InputForSeconds(keyboard, new KeyboardState(Key.W, shift), .3f);
                AssertState(animator, "Fast Run");
                Assert.That(Vector3.ProjectOnPlane(body.velocity, Vector3.up).magnitude, Is.EqualTo(normalSpeed * 1.5f).Within(.1f));
                yield return InputForSeconds(keyboard, new KeyboardState(Key.W), .3f);
                AssertState(animator, "Running");
                Assert.That(Vector3.ProjectOnPlane(body.velocity, Vector3.up).magnitude, Is.EqualTo(normalSpeed).Within(.1f));
            }
            yield return InputForSeconds(keyboard, default, .20f);
            AssertState(animator, "Run To Stop");
            yield return InputForSeconds(keyboard, new KeyboardState(Key.W, Key.LeftShift), .3f);
            AssertState(animator, "Fast Run");
            yield return InputForSeconds(keyboard, default, .2f);
            AssertState(animator, "Run To Stop");
            var stopped = player.transform.position;
            yield return InputForSeconds(keyboard, default, 1.2f);
            AssertState(animator, "Standing Idle");
            Assert.That(Vector3.ProjectOnPlane(player.transform.position - stopped, Vector3.up).magnitude, Is.LessThan(.01f));
            yield return InputForSeconds(keyboard, new KeyboardState(Key.S), .45f);
            AssertState(animator, "Running");
            Assert.That(Vector3.Dot(player.transform.forward, body.velocity.normalized), Is.GreaterThan(.9f));
            yield return InputForSeconds(keyboard, new KeyboardState(Key.S, Key.LeftShift), .2f);
            AssertState(animator, "Fast Run");
            Assert.That(Vector3.ProjectOnPlane(body.velocity, Vector3.up).magnitude, Is.EqualTo(normalSpeed * 1.5f).Within(.1f));
            player.enabled = false;
            yield return InputForSeconds(keyboard, default, .2f);
            AssertState(animator, "Standing Idle");
        }
        finally
        {
            if (floor != null) Object.Destroy(floor);
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.backgroundBehavior = oldBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = oldEditor;
            Application.runInBackground = oldRunInBackground;
            Time.captureDeltaTime = oldCaptureDeltaTime;
        }
        yield return new ExitPlayMode();
    }

    static void AssertState(Animator animator, string expected)
    {
        var player = animator.GetComponentInParent<PlayerController>();
        var clips = animator.GetCurrentAnimatorClipInfo(0);
        var state = animator.GetCurrentAnimatorStateInfo(0);
        Assert.That(state.IsName("Base Layer." + expected), Is.True,
            $"Expected {expected}, playing {string.Join(", ", clips.Select(c => c.clip.name))}, " +
            $"state {state.fullPathHash} at {state.normalizedTime}, next {animator.GetNextAnimatorStateInfo(0).fullPathHash}, " +
            $"gait {animator.GetInteger("Gait")}, controls enabled {player.enabled}, " +
            $"velocity {player.GetComponent<CharacterController>().velocity}, loading {SceneTransitionState.IsLoading}.");
    }

    [UnityTearDown]
    public IEnumerator LeavePlayMode()
    {
        if (Application.isPlaying) yield return new ExitPlayMode();
    }

    static IEnumerator InputForSeconds(Keyboard keyboard, KeyboardState state, float duration)
    {
        float start = -1;
        System.Action queue = () =>
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            // Hold the real binding across dynamic frames, including focus changes in batch mode.
            InputState.Change(keyboard, state);
            if (start < 0) start = Time.time;
        };
        InputSystem.onAfterUpdate += queue;
        double deadline = EditorApplication.timeSinceStartup + 15;
        try
        {
            while (start < 0 || Time.time - start < duration)
            {
                Assert.That(EditorApplication.timeSinceStartup, Is.LessThan(deadline), "等待人物移动游戏帧。");
                yield return null;
            }
        }
        finally { InputSystem.onAfterUpdate -= queue; }
    }
}
