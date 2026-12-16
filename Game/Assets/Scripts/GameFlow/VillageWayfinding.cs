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
    Transform uncle, zhou;
    CharacterController controller;
    VillageRouteTracker tracker;
    float heading;
    int destination;
    bool pointing, arrived;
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
        zhou = GameObject.Find("老周")?.transform;
        controller = player.GetComponent<CharacterController>();
        tracker = new VillageRouteTracker(points, edges);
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
            pointing = false;
            names?.Hide();
            Show(arrow, false);
            Show(homeName, false);
            Show(workshopName, false);
            return;
        }

        // Keep the names on the roofs, away from the family and the door prompts.
        Label(homeName, home.position, new Vector3(0, 7.35f, 2.6f));
        Label(workshopName, workshop.position, new Vector3(0, 7.35f, -2.75f));
        UpdateDirection(order);
        names.Draw(view, player.position, homeName, workshopName, arrow);
    }

    void UpdateDirection(WorkshopOrder order)
    {
        var phase = order.CurrentPhase;
        bool family = phase == WorkshopOrder.Phase.Home || order.ReturnToZhou ||
            (order.IsTeachingDay && phase == WorkshopOrder.Phase.OrderComplete);
        bool shop = phase == WorkshopOrder.Phase.NewOrder || (!family && phase == WorkshopOrder.Phase.ReadyToSubmit);
        int goal = order.DayEnded ? 0 : family ? (order.ReturnToZhou && zhou ? 2 : 1) : shop ? 3 : 0;
        if (destination != goal)
        {
            tracker.Reset();
            destination = goal;
            pointing = arrived = false;
        }
        if (goal == 0) { Show(arrow, false); return; }

        Vector3 foot = player.position;
        foot.y = controller && controller.enabled ? controller.bounds.min.y : foot.y - 1f;
        Vector3 feet = transform.InverseTransformPoint(foot);
        var route = family ? toHome : toWorkshop;
        if (!tracker.TryAim(route, feet, out Vector3 aim)) { HideArrow(); return; }

        // Only guide directly to the visitor after reaching the courtyard level.
        // Elsewhere the player must follow a gate, including the west stairs.
        if (family)
        {
            Vector3 person = transform.InverseTransformPoint(goal == 2 ? zhou.position : uncle.position);
            person.y -= 1;
            if (Mathf.Abs(feet.y - person.y) < .6f && (feet - person).sqrMagnitude < 49f)
                aim = person;
        }

        float stop = family ? 2.1f : 1.45f;
        if (arrived) stop += .55f;
        arrived = false;
        for (int i = 0; i < points.Length; i++)
        {
            if (route.next[i] >= 0 || route.distance[i] > .01f) continue;
            Vector3 target = family ? (goal == 2 ? zhou.position : uncle.position) : transform.TransformPoint(points[i]);
            Vector3 gap = target - player.position;
            if (Mathf.Abs(gap.y) <= 1.4f && gap.x * gap.x + gap.z * gap.z < stop * stop)
            {
                arrived = true;
                break;
            }
        }
        Vector3 step = transform.TransformPoint(aim) - foot;
        step.y = 0;
        if (arrived || step.sqrMagnitude < .01f) { HideArrow(); return; }

        // Project a level stride through the actual game camera. Fix the pivot
        // above the player; rotating the arrow never moves it across the screen.
        Vector3 center = view.WorldToViewportPoint(player.position);
        Vector3 origin = view.WorldToViewportPoint(foot);
        Vector2 size = hud.rect.size;
        Vector2 dir = Vector2.Scale(view.WorldToViewportPoint(foot + step.normalized) - origin, size);
        if (center.z <= 0 || dir.sqrMagnitude < .01f) { HideArrow(); return; }
        float angle = Mathf.Atan2(-dir.x, dir.y) * Mathf.Rad2Deg;
        if (!pointing || Mathf.Abs(Mathf.DeltaAngle(heading, angle)) > 110f) heading = angle;
        else heading = Mathf.LerpAngle(heading, angle, 1 - Mathf.Exp(-17f * Time.unscaledDeltaTime));
        pointing = true;
        arrow.anchoredPosition = Vector2.Scale((Vector2)center - new Vector2(.5f, .5f), size) + Vector2.up * 102;
        arrow.localRotation = Quaternion.Euler(0, 0, heading);
        Show(arrow, true);
    }

    void HideArrow()
    {
        pointing = false;
        Show(arrow, false);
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
        float depth = Mathf.Max(290, names.HintDepth + 40);
        if (x < 805 + half && y > size.y - depth)
        {
            // A distant roof must never pin its name onto a nearer house.
            if (y > size.y - 198)
            {
                if (x < 235 + half) { Show(label, false); return; }
                y = Mathf.Max(y, size.y - 102);
            }
            else y = size.y - depth;
        }
        if (x > size.x * .5f && y < 162) y = 162;
        label.anchoredPosition = new Vector2(x - size.x * .5f, y - size.y * .5f);
        Show(label, true);
    }

    static void Show(RectTransform item, bool visible)
    {
        if (item && item.gameObject.activeSelf != visible) item.gameObject.SetActive(visible);
    }
}
