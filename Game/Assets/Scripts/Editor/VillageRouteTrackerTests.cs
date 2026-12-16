using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class VillageRouteTrackerTests
{
    [Test]
    public void NearEqualExitsDoNotFlipOnSmallPositionChanges()
    {
        var points = new[] { Vector3.zero, Vector3.right * 10, Vector3.right * 20, Vector3.right * 30 };
        var map = new VillageRouteTracker(points, new[] { 0, 1, 1, 2, 2, 3 });
        var route = new VillageWayfinding.Route { next = new[] { -1, 0, 3, -1 }, distance = new[] { 0f, 10, 10, 0 } };
        for (int i = 0; i < 25; i++)
        {
            Vector3 feet = Vector3.right * (i % 2 == 0 ? 14.8f : 15.2f);
            Assert.That(map.TryAim(route, feet, out var target), Is.True);
            Assert.That(target.x, Is.LessThan(feet.x));
        }
        Assert.That(map.TryAim(route, Vector3.right * 17, out var corrected), Is.True);
        Assert.That(corrected.x, Is.GreaterThan(17f));
    }

    [TestCase("toHome")]
    [TestCase("toWorkshop")]
    public void WalkBakedVillageStreetsWithoutTurningBack(string field)
    {
        EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
        var guide = Object.FindFirstObjectByType<VillageWayfinding>();
        Assert.That(guide, Is.Not.Null);
        T Read<T>(string name) => (T)typeof(VillageWayfinding)
            .GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(guide);
        var points = Read<Vector3[]>("points");
        var tracker = new VillageRouteTracker(points, Read<int[]>("edges"));
        var route = Read<VillageWayfinding.Route>(field);
        for (int start = 0; start < points.Length; start++)
        {
            tracker.Reset();
            Vector3 previous = default;
            int node = start;
            for (int turns = 0; route.next[node] >= 0; turns++)
            {
                Assert.That(turns, Is.LessThan(points.Length), "Route loop");
                Vector3 a = points[node], b = points[route.next[node]];
                int count = Mathf.CeilToInt(Vector3.Distance(a, b) / .55f);
                for (int j = 0; j < count; j++)
                {
                    Vector3 p = Vector3.Lerp(a, b, (float)j / count);
                    if (!tracker.TryAim(route, p, out var target)) Assert.Fail($"No route at {node}");
                    Vector3 direction = Vector3.ProjectOnPlane(target - p, Vector3.up).normalized;
                    if (Vector3.Dot(previous, direction) < -.35f) Assert.Fail($"Reversal near point {node} from {start}");
                    previous = direction;
                }
                node = route.next[node];
            }
        }
    }
}
