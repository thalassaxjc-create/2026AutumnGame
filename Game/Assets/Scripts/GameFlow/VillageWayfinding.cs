using System;
using Stop = WorkshopJourney.Stop;
using Errand = WorkshopJourney.Errand;
using UnityEngine;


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

    RectTransform hud, homeName, workshopName;
    Camera view;
    Transform uncle, zhou, visitor, elder, grocer, tripTarget;
    NpcDialogueInteraction doorstep;
    WorkshopOrderGuide journal;
    readonly Transform[] hosts = new Transform[(int)Errand.Tools + 1];
    Route detour;
    Vector3 junction;
    CharacterController controller;
    VillageRouteTracker tracker;
    readonly GroveFootpath trail = new GroveFootpath();
    int destination;
    bool arrived;
    internal Vector3 SuggestedStep { get; private set; }
    internal bool HasNextStep => !arrived && SuggestedStep.sqrMagnitude >= .01f;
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
        visitor = GameObject.Find("艾琳")?.transform;
        elder = GameObject.Find("村口大爷")?.transform;
        journal = canvas.GetComponent<WorkshopOrderGuide>();
        hosts[(int)Errand.Review] = GameObject.Find("茶客徐姐")?.transform;
        hosts[(int)Errand.Scuffle] = GameObject.Find("北街阿旺")?.transform;
        hosts[(int)Errand.Register] = GameObject.Find("补贴登记员")?.transform;
        foreach (var merchant in FindObjectsByType<VillageMarketDialogue>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            switch (merchant.MerchantRole)
            {
                case VillageMarketDialogue.Role.TeaOwner:
                    hosts[(int)Errand.Notice] = hosts[(int)Errand.Tip] = merchant.transform; break;
                case VillageMarketDialogue.Role.GoodsMerchant: grocer=merchant.transform; break;
                case VillageMarketDialogue.Role.Blacksmith: hosts[(int)Errand.Tools] = merchant.transform; break;
                case VillageMarketDialogue.Role.Collector: hosts[(int)Errand.Collector] = merchant.transform; break;
                case VillageMarketDialogue.Role.OfficialSteward: hosts[(int)Errand.Paper] = merchant.transform; break;
            }
        }
        controller = player.GetComponent<CharacterController>();
        tracker = new VillageRouteTracker(points, edges);
        homeName = VillageGuideGraphic.Plaque(canvas, "舅舅家");
        workshopName = VillageGuideGraphic.Plaque(canvas, "宣纸帘工坊");
    }

    void LateUpdate()
    {
        if (!hud) return;
        var order = WorkshopOrder.Current;
        if (!view || !player || !uncle || !home || !workshop || order == null ||
            order.CurrentPhase == WorkshopOrder.Phase.Opening || VillageSpottedGrove.IsSneaking || GameFlowModalState.IsModalOpen ||
            SceneTransitionState.IsLoading)
        {
            names?.Hide();
            Show(homeName, false);
            Show(workshopName, false);
            return;
        }

        // Keep the names on the roofs, away from the family and the door prompts.
        if (VillageLighting.HallObstructsView) Show(homeName, false);
        else Label(homeName, home.position, new Vector3(0, 7.35f, 2.6f));
        Label(workshopName, workshop.position, new Vector3(0, 7.35f, -2.75f));
        names.Draw(view, player.position, homeName, workshopName);
    }

    // The map requests a fresh projection on movement. The shortest-path
    // tree and the current street survive until the destination changes.
    internal void ProjectRoute(WorkshopOrder order, WorkshopJourney.Cue cue, Errand side, RouteSheet book = null)
    {
        SuggestedStep = Vector3.zero;
        if (!journal || !player || order == null || order.DayEnded) return;
        Vector3 foot = player.position;
        foot.y = controller && controller.enabled ? controller.bounds.min.y : foot.y - 1f;
        Vector3 feet = transform.InverseTransformPoint(foot);
        if (book) book.StartRoute(foot);
        if (side == Errand.None && cue.Place == Stop.Reserve) side=Errand.Tools;
        Transform person = hosts[(int)side];
        bool aside = person && person.gameObject.activeInHierarchy;
        bool family = !aside && (cue.Place == Stop.Uncle || cue.Place == Stop.Zhou ||
            cue.Place == Stop.Ailin && !order.LessonPrepared);
        bool grove = !aside && cue.Place == Stop.Grove;
        bool shop = !aside && (cue.AtWorkshop || cue.Place == Stop.Wait || cue.Place == Stop.Ailin && order.LessonPrepared);
        if (!aside)
            person = family ? (cue.Place == Stop.Zhou && zhou ? zhou : cue.Place == Stop.Ailin && visitor ? visitor : uncle) :
                grove ? journal.ForestAim : cue.Place == Stop.Elder ? elder : null;
        if (!person && !shop) { destination = -1; return; }
        int goal = aside ? 100 + (int)side : (int)cue.Place;
        if (destination != goal || tripTarget != person)
        {
            tracker.Reset();
            trail.Reset();
            destination = goal;
            tripTarget = person;
            doorstep = family && person ? person.GetComponent<NpcDialogueInteraction>() : null;
            arrived = false;
            if (!shop && !family)
            {
                // Use the path through the grove gate, even for a stalk a few metres off the lane.
                Vector3 target = grove ? BambooHarvest.PathAnchor : person.position;
                detour = SolveApproach(points, edges, transform.InverseTransformPoint(target), out junction);
            }
        }

        var route = family ? toHome : shop ? toWorkshop : detour;
        if (!tracker.TryAim(route, feet, out Vector3 aim)) return;
        bool direct = false;

        float stop = grove ? 1.4f : person ? 1.63f : 1.45f;
        if (arrived) stop += .32f;
        arrived = false;
        if (person)
        {
            Vector3 face = transform.InverseTransformPoint(person.position);
            Vector3 gap = face - feet;
            float dy = Mathf.Abs(gap.y);
            gap.y = 0;
            Vector3 approach = face - junction;
            approach.y = 0;
            float lastLeg = family ? 7 : Mathf.Max(grove ? 10 : 5, approach.magnitude + 1.2f);
            if (dy < 1.65f && gap.sqrMagnitude <= lastLeg * lastLeg)
            {
                aim = face;
                direct = true;
                // At the east window the guest and Xiao Pi have overlapping talk radii.
                // Keep routing until E can reach the intended neighbour.
                arrived = gap.sqrMagnitude < stop * stop &&
                    (!doorstep || (doorstep.PlayerIsInRange && doorstep.isActiveAndEnabled));
            }
        }
        else for (int i = 0; i < points.Length; i++)
        {
            if (route.next[i] >= 0 || route.distance[i] > .01f) continue;
            Vector3 gap = points[i] - feet;
            if (Mathf.Abs(gap.y) <= 1.4f && gap.x * gap.x + gap.z * gap.z < stop * stop)
            {
                arrived = true;
                break;
            }
        }
        // The last baked segment cuts across the tea table and its loose bench.
        // Keep a walker on the outer lip of the terrace in BOTH directions.
        var tea = hosts[(int)Errand.Notice];
        if (tea && !arrived)
            aim = AroundTeaBench(feet, aim, transform.InverseTransformPoint(tea.position), aside && person == tea);

        Vector3 step = transform.TransformPoint(aim) - foot;
        step.y = 0;
        // Don't steer off the lane at its entrance or around the fence.
        if (!arrived && foot.x < BambooHarvest.PathAnchor.x - 4 && foot.z > 29 && Mathf.Abs(foot.y) < .65f)
            step = trail.Steer(controller, foot, step);
        else trail.Reset();
        SuggestedStep = step;
        if (!book) return;
        if (!direct)
        {
            book.Travel(transform.TransformPoint(tracker.OnStreet));
            int node = tracker.ExitNode;
            for (int i = 0; i < points.Length && node >= 0; i++)
            {
                book.Travel(transform.TransformPoint(points[node]));
                node = route.next[node];
            }
        }
        else if (person == tea && HasNextStep && (aim - transform.InverseTransformPoint(person.position)).sqrMagnitude > .01f)
        {
            book.Travel(transform.TransformPoint(aim));
            book.Travel(tea.position + Vector3.back * 1.85f);
        }
        if (person) book.Travel(person.position);
    }

    // Existing map edges    // Existing map edges already follow the bridges and landings. Solve only when a
    // destination changes, using height so an actor above a retaining wall gets the upper street.
    internal static Vector3 AroundTeaBench(Vector3 feet, Vector3 aim, Vector3 owner, bool visiting)
    {
        Vector3 d = feet - owner;
        if (Mathf.Abs(d.y)>1.15f || d.z < -3.6f || d.z > .9f || d.x < -1.3f || d.x > 5.2f)
            return aim;

        // In the owner's coordinates the front edge of the bench is at z = -1.106.
        // Allow the character radius, and some tolerance for diagonal steering.
        const float lane = -1.85f;
        if (visiting && d.x > .70f)
        {
            if (d.z > lane+.23f && d.x < 4.35f)
                return owner + new Vector3(d.x,0,lane);
            return owner + new Vector3(d.x>4.1f ? 3.64f : .12f,0,lane);
        }
        if (!visiting && d.x < 3.92f && aim.x > owner.x+1)
        {
            if (d.z > lane+.23f) return owner + new Vector3(d.x,0,lane);
            return owner + new Vector3(4.15f,0,lane);
        }
        return aim;
    }

    internal static Route SolveApproach(Vector3[] nodes, int[] links, Vector3 target, out Vector3 entrance)
    {
        entrance = default;
        if (nodes == null || nodes.Length == 0 || links == null) return default;
        int n = nodes.Length;
        var result = new Route { next = new int[n], distance = new float[n] };
        var visited = new bool[n];
        int root = 0;
        float best = float.PositiveInfinity;
        for (int i = 0; i < n; ++i)
        {
            result.next[i] = -1;
            result.distance[i] = float.PositiveInfinity;
            var gap = nodes[i] - target;
            gap.y *= 3.2f;
            if (gap.sqrMagnitude >= best) continue;
            best = gap.sqrMagnitude;
            root = i;
        }
        entrance = nodes[root];
        result.distance[root] = 0;
        for (int pass = 0; pass < n; ++pass)
        {
            int pick = -1;
            for (int i=0; i<n; ++i)
                if (!visited[i] && (pick < 0 || result.distance[i] < result.distance[pick])) pick = i;
            if (pick < 0 || float.IsInfinity(result.distance[pick])) break;
            visited[pick] = true;
            for (int e=0; e+1<links.Length; e+=2)
            {
                int neighbour = links[e] == pick ? links[e+1] : links[e+1] == pick ? links[e] : -1;
                if (neighbour < 0 || visited[neighbour]) continue;
                float cost = result.distance[pick] + Vector3.Distance(nodes[pick],nodes[neighbour]);
                if (cost >= result.distance[neighbour]) continue;
                result.next[neighbour] = pick;
                result.distance[neighbour] = cost;
            }
        }
        return result;
    }

    internal void Landmarks(RouteSheet book)
    {
        if (home) book.Landmark(home.position,"舅舅家");
        if (workshop) book.Landmark(workshop.position,"工坊");
        book.Landmark(BambooHarvest.PathAnchor,"竹林");
        if (elder) book.Landmark(elder.position,"村口");
        if (hosts[(int)Errand.Notice]) book.Landmark(hosts[(int)Errand.Notice].position,"茶摊");
        if (grocer) book.Landmark(grocer.position,"杂货摊");
        if (hosts[(int)Errand.Tools]) book.Landmark(hosts[(int)Errand.Tools].position,"铁匠铺");
        if (hosts[(int)Errand.Paper]) book.Landmark(hosts[(int)Errand.Paper].position,"东府");
        if (hosts[(int)Errand.Collector]) book.Landmark(hosts[(int)Errand.Collector].position,"东市");
        var li = GameObject.Find("李婶");
        if (li) book.Landmark(li.transform.position,"李婶家");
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
