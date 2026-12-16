using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Scene-bound directions for the two principal buildings of the village.</summary>
[DefaultExecutionOrder(400)]
public sealed class VillageWayfinding : MonoBehaviour
{
    [Serializable]
    public struct Route
    {
        public int[] next;
        public float[] distance;
    }

    [SerializeField] Transform player, home, workshop;
    [SerializeField] Vector3[] points;
    [SerializeField] int[] edges;
    [SerializeField] Route toHome, toWorkshop;

    RectTransform hud, homeName, workshopName, arrow;
    Camera view;
    Transform uncle;
    VillageNameplates names;

#if UNITY_EDITOR
    public void Configure(Transform actor, Transform familyLot, Transform shopLot, Vector3[] nodes,
        int[] links, Route familyRoute, Route shopRoute)
    {
        player = actor;
        home = familyLot;
        workshop = shopLot;
        points = nodes;
        edges = links;
        toHome = familyRoute;
        toWorkshop = shopRoute;
    }
#endif

    public void Bind(RectTransform canvas, Camera camera, Transform family)
    {
        if (hud == canvas || !canvas || !camera || !player || !home || !workshop) return;
        view = camera;
        hud = canvas;
        names = new VillageNameplates(hud);
        uncle = family;
        homeName = VillageGuideGraphic.Plaque(canvas, "舅舅家");
        workshopName = VillageGuideGraphic.Plaque(canvas, "宣纸帘工坊");
        arrow = VillageGuideGraphic.Arrow(canvas);
    }

    void LateUpdate()
    {
        if (!hud) return;
        var order = WorkshopOrder.Current;
        if (!view || !player || !uncle || !home || !workshop || order == null ||
            order.CurrentPhase == WorkshopOrder.Phase.Opening || GameFlowModalState.IsModalOpen ||
            SceneTransitionState.IsLoading)
        {
            names?.Hide();
            Show(arrow, false);
            Show(homeName, false);
            Show(workshopName, false);
            return;
        }

        // Keep the names on the roofs, away from the family and the door prompts.
        Label(homeName, home.position, new Vector3(0, 7.35f, 2.6f));
        Label(workshopName, workshop.position, new Vector3(0, 7.35f, -2.75f));
        names.Draw(view, player.position, homeName, workshopName);
        var phase = order.CurrentPhase;
        bool family = phase == WorkshopOrder.Phase.Home || order.ReturnToZhou ||
            (order.IsTeachingDay && phase == WorkshopOrder.Phase.OrderComplete);
        bool shop = phase == WorkshopOrder.Phase.NewOrder || (!family && phase == WorkshopOrder.Phase.ReadyToSubmit);
        if (order.DayEnded || (!family && !shop) ||
            (family && (player.position - uncle.position).sqrMagnitude < 8f) ||
            !LookAhead(family ? toHome : toWorkshop, out Vector3 aim))
        {
            Show(arrow, false);
            return;
        }

        // Project a short stride at foot level. A distant roof or elevated terrace
        // would otherwise tip the arrow uphill even when the route turns sideways.
        Vector3 foot = player.position + Vector3.down * .68f;
        Vector3 step = aim - foot;
        step.y = 0;
        Vector3 screen = view.WorldToScreenPoint(foot);
        Vector2 dir = view.WorldToScreenPoint(foot + step.normalized) - screen;
        if (screen.z <= 0 || dir.sqrMagnitude < .1f)
        {
            Show(arrow, false);
            return;
        }
        Vector2 local = view.WorldToViewportPoint(foot);
        local = Vector2.Scale(hud.rect.size, local - new Vector2(.5f, .5f));
        dir.Normalize();
        float offset = 77f + 37f * Mathf.Max(dir.y, 0) + 4f * Mathf.Sin(4f * Time.unscaledTime);
        arrow.anchoredPosition = local + dir * offset;
        arrow.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(-dir.x, dir.y) * Mathf.Rad2Deg);
        Show(arrow, true);
    }

    void Label(RectTransform label, Vector3 building, Vector3 offset)
    {
        var pt = view.WorldToViewportPoint(building + offset);
        var size = hud.rect.size;
        float half = label.sizeDelta.x * .5f + 12f;
        if (pt.z <= 0 || pt.x < .018f || pt.x > .982f || pt.y < .13f || pt.y > 1)
        {
            Show(label, false);
            return;
        }
        float x = Mathf.Clamp(pt.x * size.x, half, size.x - half);
        float y = Mathf.Min(pt.y * size.y, size.y - 52);
        // Leave the clock, task lines and bag bar unobstructed.
        if (x < 735 && y > size.y - 290)
        {
            // A distant roof must never pin its name onto a nearer house.
            if (y > size.y - 198)
            {
                if (x < 235 + half) { Show(label, false); return; }
                y = Mathf.Max(y, size.y - 102);
            }
            else y = size.y - 290;
        }
        if (x > size.x * .5f && y < 162) y = 162;
        label.anchoredPosition = new Vector2(x - size.x * .5f, y - size.y * .5f);
        Show(label, true);
    }

    static void Show(RectTransform item, bool visible)
    {
        if (item && item.gameObject.activeSelf != visible) item.gameObject.SetActive(visible);
    }

    // Project onto the nearest lane, not merely onto a waypoint. The cost to
    // each exit of that lane is precomputed, including both courtyard gates.
    bool LookAhead(Route route, out Vector3 aim)
    {
        aim = default;
        if (edges == null || edges.Length == 0) return false;
        var feet = player.position - transform.position - Vector3.up;
        float closest = float.MaxValue;
        int turn = -1;
        Vector3 projection = default;
        for (int i = 0; i < edges.Length; i += 2)
        {
            int a = edges[i], b = edges[i+1];
            var line = points[b] - points[a];
            float length2 = line.sqrMagnitude;
            float t = Mathf.Clamp01(Vector3.Dot(feet - points[a], line) / length2);
            var p = points[a] + line * t;
            var gap = feet - p;
            gap.y *= 2.5f;
            float score = gap.sqrMagnitude;
            if (score >= closest) continue;
            closest = score;
            projection = p;
            turn = route.distance[a] + (2*t-1) * Mathf.Sqrt(length2) < route.distance[b] ? a : b;
        }
        if (turn < 0) return false;
        var goal = points[turn];
        if ((feet - goal).sqrMagnitude < 1.45f)
        {
            turn = route.next[turn];
            if (turn < 0) return false;
            goal = points[turn];
        }
        aim = transform.position + Vector3.MoveTowards(projection, goal, 3.1f);
        return true;
    }
}
