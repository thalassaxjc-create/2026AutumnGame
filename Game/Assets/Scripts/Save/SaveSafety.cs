using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GamePersistence
{
    public enum SaveBlockReason { None, NoSession, Loading, ModalInteraction, UnconfirmedResult,
        PracticeOrTimedInteraction, StateChanging, ExplicitBlock, NoPlayer }

    /// <summary>One conservative gate shared by manual and automatic capture. No gameplay is replayed.</summary>
    public static class SaveSafety
    {
        static readonly HashSet<Scope> scopes = new();
        static int unstableFrame = -1;

        sealed class Scope : IDisposable
        {
            internal readonly bool Pause;
            internal readonly string Reason;
            internal Scope(string reason, bool pause) { Reason = reason; Pause = pause; }
            public void Dispose() => scopes.Remove(this);
        }

        /// <summary>For future save-list/explicit pause UI. Dispose on close and OnDisable.</summary>
        public static IDisposable Pause(string reason) => Add(reason, true);
        /// <summary>For future asynchronous transactions. Blocks capture, but not play-time accumulation.</summary>
        public static IDisposable Block(string reason) => Add(reason, false);
        static IDisposable Add(string reason, bool pause)
        {
            var scope = new Scope(string.IsNullOrWhiteSpace(reason) ? "临时操作尚未结束。" : reason, pause);
            scopes.Add(scope); return scope;
        }

        // Called before business notifications: event listeners must not capture half a purchase/reward.
        internal static void StateChanging() { if (Application.isPlaying) unstableFrame = Time.frameCount; }

        public static bool CanAccumulate(bool focused)
        {
            if (!Application.isPlaying || !focused || Time.timeScale <= 0 || GameSessionBootstrap.IsSwitching ||
                SceneTransitionState.IsLoading || SceneManager.sceneCount != 1 ||
                string.IsNullOrEmpty(GameSessionBootstrap.PlaythroughId) || !FormalScene() ||
                WorkshopOrder.Current.Speed == WorkshopOrder.ClockSpeed.Paused ||
                WorkshopPracticeMode.IsSandbox || GameFlowModalState.HasOwner<WorkshopHudV2>()) return false;
            foreach (var scope in scopes) if (scope.Pause) return false;
            return true;
        }

        public static SaveBlockReason Check(out string message)
        {
            SaveBlockReason reason;
            if (!Application.isPlaying || string.IsNullOrEmpty(GameSessionBootstrap.PlaythroughId) || !FormalScene())
                { reason = SaveBlockReason.NoSession; message = "当前不在正式游戏会话中。"; }
            else if (GameSessionBootstrap.IsSwitching || SceneTransitionState.IsLoading || SceneManager.sceneCount != 1)
                { reason = SaveBlockReason.Loading; message = "正在加载或恢复场景。"; }
            else if (WorkshopPracticeMode.IsSandbox || VillageSpottedGrove.IsSneaking)
                { reason = SaveBlockReason.PracticeOrTimedInteraction; message = "请先结束试玩或限时交互。"; }
            else if (WorkshopOrder.Current.HasUnconfirmedRhythm)
                { reason = SaveBlockReason.UnconfirmedResult; message = "请先完成小游戏并确认结果。"; }
            else if (GameFlowModalState.IsInteractionBlocked)
                { reason = SaveBlockReason.ModalInteraction; message = "请先结束对话、选项或制作界面，并松开交互键。"; }
            else if (scopes.Count > 0)
            {
                reason = SaveBlockReason.ExplicitBlock; message = "临时操作尚未结束。";
                foreach (var scope in scopes) { message = scope.Reason; break; }
            }
            else if (unstableFrame == Time.frameCount)
                { reason = SaveBlockReason.StateChanging; message = "交易或材料状态正在更新，请稍后保存。"; }
            else if (RhythmOpen())
                { reason = SaveBlockReason.UnconfirmedResult; message = "请先关闭小游戏及结果确认界面。"; }
            else { reason = SaveBlockReason.None; message = ""; }
            return reason;
        }

        // Only queried on a save attempt, not on every normal gameplay frame.
        static bool RhythmOpen()
        {
            foreach (var game in UnityEngine.Object.FindObjectsByType<WeavingMinigameController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (game.IsOpen) return true;
            foreach (var game in UnityEngine.Object.FindObjectsByType<LacquerMinigameController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (game.IsOpen) return true;
            return false;
        }

        static bool FormalScene()
        {
            string path = SceneManager.GetActiveScene().path;
            return path == SceneTransitionState.WorldScenePath || path == SceneTransitionState.HomeScenePath ||
                path == SceneTransitionState.WorkshopScenePath;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { scopes.Clear(); unstableFrame = -1; }
        internal static void SessionCommitted() => Reset();
    }
}
