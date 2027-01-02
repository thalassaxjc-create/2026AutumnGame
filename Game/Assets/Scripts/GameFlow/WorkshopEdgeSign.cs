using UnityEngine;
using UnityEngine.UI;
using Stop = WorkshopJourney.Stop;

internal sealed class WorkshopEdgeSign
{
    readonly RectTransform label;
    readonly RectTransform pin;
    readonly RectTransform panel;
    readonly Text name;
    bool on;

    internal WorkshopEdgeSign(RectTransform root)
    {
        panel = root;
        label = WorkshopStoryUI.Region(root,"工坊门签",new Rect(.5f,.5f,0,0));
        label.sizeDelta = new Vector2(156,53);
        pin = WorkshopStoryUI.Panel(label,"引角", new Rect(.5f,.5f,0,0), DialogueInk.Gold).rectTransform;
        pin.sizeDelta = new Vector2(17,17);
        pin.localRotation = Quaternion.Euler(0,0,45);
        DialogueInk.Back(label, "门签墨底");
        pin.SetAsFirstSibling();
        name = WorkshopStoryUI.Label(label,"去处","",new Rect(.045f,.09f,.91f,.82f),24,DialogueInk.Ivory,bold:true);
        name.raycastTarget=false;
        label.gameObject.SetActive(false);
    }

    internal void Hide()
    {
        if (on) label.gameObject.SetActive(false);
        on = false;
    }

    // Project against the HUD's available space, not Screen.width. The west
    // exit can be out of shot while the player is still at the computer.
    internal bool Anchor(Vector3 uv, Stop stop, bool toGrove, bool toMarket)
    {
        Vector2 size = panel.rect.size;
        Vector2 p = new((uv.x - .5f) * size.x, (uv.y - .5f) * size.y);
        float topMargin = p.x < -size.x * .04f ? 259 : 58;
        float lowMargin = p.x > -size.x * .29f ? 174 : 60;
        float xRoom = Mathf.Max(1, size.x*.5f - 104);
        float yRoom = Mathf.Max(1, size.y*.5f - (p.y < 0 ? lowMargin : topMargin));
        if (uv.z <= 0 || (Mathf.Abs(p.x) < size.x*.5f-30 && Mathf.Abs(p.y) < yRoom+5))
        {
            Hide();
            return false;
        }
        string destination = toGrove ? "竹林侧门" : toMarket ? "南街正门" : stop switch
        {
            Stop.Computer => "工坊电脑",
            Stop.Bench => "篾竹台",
            Stop.Brush => "漆台",
            Stop.Loom => "编帘台",
            Stop.Rack => "晾晒架",
            Stop.Pattern => "纹样台",
            Stop.Edge => "包边台",
            _ => ""
        };
        if (destination.Length == 0) { Hide(); return false; }

        if (!on) label.gameObject.SetActive(true);
        on=true;
        name.text=destination;
        // Keep edge margins in canvas units on resizes and when a UI camera
        // replaces the screen camera. Pinned corners must not move into the HUD.
        Vector2 pinTo = uv;
        Vector2 inset = Vector2.zero;
        if (p.x < -xRoom) { pinTo.x = 0; inset.x = 104; }
        if (p.x > xRoom) { pinTo.x = 1; inset.x = -104; }
        if (p.y > yRoom || (p.x < 0 && uv.y > .69f))
        {
            pinTo.y = 1;
            inset.y = -Mathf.Max(uv.x < .5f ? 315 : 62,topMargin);
        }
        else if (p.y < -yRoom || (p.x > -.29f * size.x && uv.y < .22f))
        {
            pinTo.y = 0;
            inset.y = Mathf.Max(205,lowMargin);
        }
        label.anchorMin = label.anchorMax = pinTo;
        label.anchoredPosition = inset;
        pin.anchoredPosition = Mathf.Abs(p.x)/xRoom >= Mathf.Abs(p.y)/yRoom
            ? new Vector2(Mathf.Sign(p.x)*78,0) : new Vector2(0,Mathf.Sign(p.y)*26);
        return true;
    }
}
