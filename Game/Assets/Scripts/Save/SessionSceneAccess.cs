using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GamePersistence
{
    /// <summary>Uses the existing scene manager; virtual boundary permits deterministic load-failure tests.</summary>
    public class SessionSceneAccess
    {
        public virtual AsyncOperation Load(string path) => SceneTransitionManager.LoadForSession(path);
        public virtual AsyncOperation Unload(Scene scene) => SceneManager.UnloadSceneAsync(scene);
        public virtual bool Validate(Scene scene, out string error)
        {
            error = null;
            int players = 0, cameras = 0, transitions = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (PlayerController p in root.GetComponentsInChildren<PlayerController>(true))
                    if (p.gameObject.activeInHierarchy) players++;
                foreach (Camera c in root.GetComponentsInChildren<Camera>(true))
                    if (c.isActiveAndEnabled && c.CompareTag("MainCamera")) cameras++;
                transitions += root.GetComponentsInChildren<SceneTransitionManager>(true).Length;
            }
            if (players == 1 && cameras == 1 && transitions == 1) return true;
            error = $"目标场景缺少唯一的玩家、主摄像机或场景交互管理器（{players}/{cameras}/{transitions}）。";
            return false;
        }

        internal static PlayerController Player(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var player in root.GetComponentsInChildren<PlayerController>(true))
                    if (player.gameObject.activeInHierarchy) return player;
            return null;
        }

        internal static SceneSpawnPoint Spawn(Scene scene, string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            SceneSpawnPoint match = null;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var point in root.GetComponentsInChildren<SceneSpawnPoint>(true))
                    if (point.SpawnId == id && point.gameObject.activeInHierarchy)
                    {
                        if (match != null) return null;
                        match = point;
                    }
            return match;
        }

        internal static bool SafePosition(PlayerController player, Vector3 position)
        {
            if (position.sqrMagnitude > 100000000f) return false;
            var body = player.GetComponent<CharacterController>();
            if (body == null) return false;
            Vector3 scale = player.transform.lossyScale;
            float radius = body.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float height = Mathf.Max(body.height * Mathf.Abs(scale.y), radius * 2);
            Vector3 center = position + Vector3.Scale(body.center, scale);
            float bottom = center.y - height * .5f;
            bool ground = false;
            foreach (var hit in Physics.RaycastAll(new Vector3(center.x, bottom + .5f, center.z), Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(player.transform)) continue;
                if (hit.normal.y >= Mathf.Cos(body.slopeLimit * Mathf.Deg2Rad) && Mathf.Abs(hit.point.y - bottom) < .65f)
                    ground = true;
            }
            if (!ground) return false;
            float innerRadius = Mathf.Max(.03f, radius - Mathf.Max(.04f, body.skinWidth));
            Vector3 lower = center - Vector3.up * (height * .5f - radius);
            Vector3 upper = center + Vector3.up * (height * .5f - radius);
            foreach (var collider in Physics.OverlapCapsule(lower, upper, innerRadius, ~0, QueryTriggerInteraction.Ignore))
                if (!collider.transform.IsChildOf(player.transform)) return false;
            return true;
        }

        internal static bool RestorePosition(Scene scene, PlayerController player, PlayerController.LocationSnapshot saved)
        {
            Physics.SyncTransforms();
            if (SafePosition(player, saved.Position)) { player.RestoreLocationSnapshot(saved); return false; }
            var fallback = Spawn(scene, saved.SafeSpawnId);
            Vector3 position = player.transform.position;
            bool useSpawn = fallback != null && TrySpawnPosition(player, fallback.transform.position, out position);
            if (!useSpawn && !TrySpawnPosition(player, player.transform.position, out position))
                throw new InvalidOperationException("存档位置及安全出生点均不可用，已取消读档。");
            Quaternion rotation = useSpawn ? fallback.transform.rotation : player.transform.rotation;
            player.RestoreLocationSnapshot(new PlayerController.LocationSnapshot { ScenePath = scene.path,
                Position = position, Rotation = rotation, SafeSpawnId = saved.SafeSpawnId });
            return true;
        }

        internal static bool TrySpawnPosition(PlayerController player, Vector3 origin, out Vector3 position)
        {
            position = origin;
            if (SafePosition(player, origin)) return true;
            var body = player.GetComponent<CharacterController>();
            Vector3 scale = player.transform.lossyScale;
            float height = Mathf.Max(body.height * Mathf.Abs(scale.y), body.radius * 2);
            float bottomOffset = Vector3.Scale(body.center, scale).y - height * .5f;
            float nearest = float.MaxValue;
            // Authored spawns may start slightly inside/above the floor; project to nearby supported ground.
            // Search is bounded around the existing spawn, never around an arbitrary invalid saved coordinate.
            for (int ring = 0; ring <= 2; ring++)
                for (int direction = 0; direction < (ring == 0 ? 1 : 8); direction++)
                {
                    float angle = direction * Mathf.PI / 4;
                    Vector3 sample = origin + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * ring;
                    foreach (var hit in Physics.RaycastAll(sample + Vector3.up * 8, Vector3.down, 24, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (hit.transform.IsChildOf(player.transform) || hit.normal.y < Mathf.Cos(body.slopeLimit * Mathf.Deg2Rad)) continue;
                        Vector3 candidate = new(sample.x, hit.point.y - bottomOffset + Mathf.Max(.02f, body.skinWidth * .5f), sample.z);
                        float distance = (candidate - origin).sqrMagnitude;
                        if (distance >= nearest || !SafePosition(player, candidate)) continue;
                        nearest = distance; position = candidate;
                    }
                    if (ring == 0 && nearest < float.MaxValue) return true;
                }
            return nearest < float.MaxValue;
        }
    }
}
