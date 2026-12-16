using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Project village names into the existing HUD. The world pivots still own
/// availability, including visitors who leave and return during the same day.
/// </summary>
internal sealed class VillageNameplates
{
    sealed class Entry
    {
        public Transform pivot;
        public Text source, caption;
        public RectTransform group;
        public Vector3 offset;
        public string title;
        public bool place;
        public VillageSpottedGrove grove;
    }

    readonly RectTransform layer, notice;
    readonly Text[] tasks;
    readonly Text news;
    readonly WorkshopHudV2 overlay;
    public float HintDepth { get; private set; }
    readonly List<Entry> entries = new();
    readonly List<Rect> occupied = new(24);

    internal VillageNameplates(RectTransform hud)
    {
        layer = new GameObject("河湾地名与人名", typeof(RectTransform)).GetComponent<RectTransform>();
        layer.SetParent(hud, false);
        layer.SetAsFirstSibling();
        layer.anchorMin = Vector2.zero;
        layer.anchorMax = Vector2.one;
        layer.offsetMin = layer.offsetMax = Vector2.zero;

        Text Hint(string name) => hud.Find(name)?.GetComponent<Text>();
        tasks = new[] { Hint("任务提示"), Hint("茶摊支线提示"), Hint("富商情报提示") };
        news = Hint("北街快报");
        overlay = hud.GetComponent<WorkshopHudV2>();
        notice = hud.Find("夜间小贩提示") as RectTransform;

        // Bind once, after scene actors and the day's visitors have been created.
        var actors = Object.FindObjectsByType<NpcCharacter>(FindObjectsSortMode.InstanceID);
        foreach (var actor in actors)
        {
            if (actor.gameObject.scene != hud.gameObject.scene) continue;
            var pivot = actor.transform.Find("Nameplate");
            if (!pivot || !pivot.TryGetComponent(out Canvas original)) continue;
            original.enabled = false;
            var entry = new Entry { pivot = pivot, title = actor.DisplayName, place = actor.name == "店名" };
            if (entry.place)
            {
                entry.group = VillageGuideGraphic.Plaque(layer, actor.DisplayName);
                var sign = actor.transform.parent;
                entry.grove = actor.GetComponentInParent<VillageSpottedGrove>();
                var board = sign.Find("木牌");
                if (board && board.TryGetComponent(out Renderer renderer)) renderer.enabled = false;
                // The old wooden strips were attached to one side of each stall.
                // Aim the new plaque at the middle of the awning or roof.
                entry.offset = sign.name switch
                {
                    "茶摊招牌" or "杂货摊招牌" or "铁匠铺招牌" =>
                        sign.parent.position + Vector3.up * 3.60f - pivot.position,
                    "李婶家招牌" => sign.parent.position + Vector3.up * 4.6f - pivot.position,
                    _ => Vector3.up * .6f
                };
            }
            else
            {
                var name = MakeText(layer, "姓名 · " + actor.DisplayName, 27);
                name.text = actor.DisplayName;
                entry.group = name.rectTransform;
                entry.group.sizeDelta = new Vector2(Mathf.Max(68, name.preferredWidth + 12), 38);
                // Some NPCs have floor pivots, others have torso pivots.
                foreach (var renderer in actor.GetComponentsInChildren<Renderer>(true))
                    if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
                        entry.offset.y = Mathf.Max(entry.offset.y, renderer.bounds.max.y - pivot.position.y);
                var marker = actor.transform.Find("DialogueMarker");
                if (marker && marker.TryGetComponent(out Canvas markerCanvas))
                {
                    entry.source = marker.GetComponentInChildren<Text>(true);
                    if (entry.source)
                    {
                        markerCanvas.enabled = false;
                        entry.caption = MakeText(entry.group, "交互", 24);
                    }
                }
            }
            entries.Add(entry);
        }
        // Give people priority over shop plaques at crowded stalls.
        entries.Sort((a, b) => a.place.CompareTo(b.place));
    }

    static Text MakeText(Transform parent, string name, int size)
    {
        var text = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline)).GetComponent<Text>();
        text.transform.SetParent(parent, false);
        text.alignment = TextAnchor.MiddleCenter;
        text.fontSize = size;
        text.fontStyle = FontStyle.Normal;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        InteractionPromptUI.EnsureChineseFont(text);
        var outline = text.GetComponent<Outline>();
        outline.effectColor = new Color32(43, 30, 18, 238);
        outline.effectDistance = new Vector2(1.65f, -1.65f);
        return text;
    }

    static void Show(RectTransform item, bool active)
    {
        if (item.gameObject.activeSelf != active) item.gameObject.SetActive(active);
    }

    internal void Hide() => Show(layer, false);

    internal void Draw(Camera camera, Vector3 player, RectTransform home, RectTransform shop, RectTransform arrow)
    {
        Show(layer, true);
        Vector2 size = layer.rect.size;
        occupied.Clear();
        occupied.Add(new Rect(0, size.y - 136, 244, 136));
        foreach (var task in tasks)
        {
            if (!task || !task.isActiveAndEnabled) continue;
            var r = task.rectTransform;
            float width = Mathf.Min(r.rect.width, task.preferredWidth) + 12;
            occupied.Add(new Rect(r.anchoredPosition.x - 6, size.y + r.anchoredPosition.y - r.rect.height, width, r.rect.height));
        }
        if (notice && notice.gameObject.activeInHierarchy)
            occupied.Add(new Rect(notice.anchoredPosition.x, size.y + notice.anchoredPosition.y - notice.rect.height,
                notice.rect.width, notice.rect.height));
        HintDepth = 250;
        if (notice && notice.gameObject.activeInHierarchy)
            HintDepth = Mathf.Max(HintDepth, -notice.anchoredPosition.y + notice.rect.height);
        if (overlay)
        {
            overlay.ReserveGains(occupied, size.y);
            HintDepth = Mathf.Max(HintDepth, overlay.GainsBottom);
        }
        if (news && news.isActiveAndEnabled)
        {
            Vector2 extent = news.rectTransform.sizeDelta;
            occupied.Add(new Rect(Vector2.Scale(news.rectTransform.anchorMin, size) - extent * .5f, extent));
        }
        occupied.Add(new Rect(size.x - 1145, 0, 1145, 144));
        Reserve(home, size);
        Reserve(shop, size);
        Reserve(arrow, size);
        foreach (var e in entries)
        {
            if (!e.pivot || !e.pivot.gameObject.activeInHierarchy || (e.grove && e.grove.ShowingEntranceHint))
            {
                Show(e.group, false);
                continue;
            }

            var anchor = e.pivot.position + e.offset;
            var pt = camera.WorldToViewportPoint(anchor);
            if (pt.z <= 0 || pt.x < 0 || pt.x > 1 || pt.y < .02f || pt.y > 1)
            {
                Show(e.group, false);
                continue;
            }

            Vector2 box = e.group.sizeDelta;
            float extra = 0;
            if (e.caption)
            {
                bool active = e.source && e.source.isActiveAndEnabled;
                Show(e.caption.rectTransform, active);
                if (active)
                {
                    string value = e.source.text;
                    bool icon = value == "!" || value == "◆";
                    if (!icon && value.EndsWith(e.title, System.StringComparison.Ordinal)) value = "按 E 交谈";
                    var label = e.caption;
                    if (label.text != value)
                    {
                        label.text = value;
                        label.fontSize = icon ? (value == "!" ? 38 : 25) : 23;
                        label.rectTransform.sizeDelta = new Vector2(label.preferredWidth + 10, 42);
                    }
                    label.color = e.source.color;
                    box.x = Mathf.Max(box.x, label.rectTransform.sizeDelta.x);
                    extra = icon ? 40 : 34;
                    float bounce = icon ? 3 * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4.5f)) : 0;
                    label.rectTransform.anchoredPosition = Vector2.up * (32 + bounce);
                }
            }

            float scale = Mathf.Lerp(1, .74f, Mathf.InverseLerp(12, 30, Vector3.Distance(player, anchor)));
            e.group.localScale = Vector3.one * scale;
            float w = (box.x + 10) * scale, h = (box.y + extra + (e.place ? 14 : 4)) * scale;
            float x = Mathf.Clamp(pt.x * size.x - w * .5f, 6, size.x - w - 6);
            float y = Mathf.Clamp(pt.y * size.y + 5, 6, size.y - h - 6);
            var area = FreeSpace(new Rect(x, y, w, h), size.y);
            occupied.Add(area);
            e.group.anchoredPosition = new Vector2(area.center.x, area.y + (box.y * .5f + (e.place ? 11 : 0)) * scale) - size * .5f;
            Show(e.group, true);
        }
    }

    void Reserve(RectTransform plaque, Vector2 size)
    {
        if (!plaque.gameObject.activeSelf) return;
        var corner = plaque.anchoredPosition + (size - plaque.sizeDelta) * .5f;
        occupied.Add(new Rect(corner - Vector2.up * 14, plaque.sizeDelta + Vector2.up * 16));
    }

    Rect FreeSpace(Rect original, float height)
    {
        Rect above = original, below = original;
        // A conflict can move a label past each earlier rectangle at most once.
        for (int i = 0; i <= occupied.Count; ++i)
        {
            bool up = false, down = false;
            foreach (var used in occupied)
            {
                if (above.Overlaps(used)) { above.y = used.yMax + 2; up = true; }
                if (below.Overlaps(used)) { below.y = used.yMin - below.height - 2; down = true; }
            }
            if (!up && !down) break;
        }
        if (above.yMax <= height - 4 && (below.yMin < 4 || above.y - original.y <= original.y - below.y)) return above;
        return below.yMin >= 4 ? below : original;
    }
}
