using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static WorkshopStoryUI;

public sealed partial class WorkshopDayOverlay
{
    RectTransform closeSweep;
    float closePress;
    bool closing;

    void BindClockKeys()
    {
        static void KeyCap(Button parent, string key, int width)
        {
            var root = Panel(parent.transform, "时钟键签", new Rect(.5f,0,0,0), new Color32(30,47,40,242)).rectTransform;
            root.pivot = new Vector2(.5f,1);
            root.anchoredPosition = new Vector2(0,-4);
            root.sizeDelta = new Vector2(width,27);
            Label(root, "键", key, new Rect(.04f,.035f,.92f,.93f), 19, DialogueInk.Gold, bold:true);
        }

        for (int i=0; i<speedButtons.Length; i++) KeyCap(speedButtons[i], (i+1).ToString(), 31);
        KeyCap(waitForRack, "F", 38);
        KeyCap(endDay, "按住 R", 90);
        closeSweep=Panel(endDay.transform,"收工按住进度", new Rect(0,0,0,.09f), DialogueInk.Gold).rectTransform;
    }

    void ReadTimeKeys()
    {
        if (!clockBar || !clockExpanded || !clockBar.activeInHierarchy || tutorialPreview ||
            WorkshopHudV2.DismissedThisFrame || GameFlowModalState.IsInteractionBlocked ||
            SceneTransitionState.IsLoading || FeatureTutorialOverlay.ConsumesInput ||
            GamePersistence.SaveMenuUI.ConsumesInput || GamePersistence.GameSessionBootstrap.IsSwitching)
        {
            ResetHold();
            return;
        }

        var keys = Keyboard.current;
        if (keys == null) { ResetHold(); return; }

        if (keys.digit1Key.wasPressedThisFrame || keys.numpad1Key.wasPressedThisFrame) SelectSpeed(Speeds[0]);
        else if (keys.digit2Key.wasPressedThisFrame || keys.numpad2Key.wasPressedThisFrame) SelectSpeed(Speeds[1]);
        else if (keys.digit3Key.wasPressedThisFrame || keys.numpad3Key.wasPressedThisFrame) SelectSpeed(Speeds[2]);
        else if (keys.digit4Key.wasPressedThisFrame || keys.numpad4Key.wasPressedThisFrame) SelectSpeed(Speeds[3]);
        else if (keys.fKey.wasPressedThisFrame && waitForRack.isActiveAndEnabled && waitForRack.IsInteractable())
        {
            ResetHold();
            WaitAtClock();
            return;
        }

        if (!endDay.isActiveAndEnabled || !endDay.IsInteractable() || !keys.rKey.isPressed ||
            keys.escapeKey.wasPressedThisFrame || keys.tKey.wasPressedThisFrame)
        {
            ResetHold();
            return;
        }
        if (keys.rKey.wasPressedThisFrame)
        {
            closing=true;
            closePress=Time.unscaledTime;
        }
        if (!closing) return;
        float amount = Mathf.Clamp01((Time.unscaledTime-closePress)/.75f);
        closeSweep.anchorMax=new Vector2(amount,.09f);
        if (amount<1) return;
        ResetHold();
        EndDay();
    }

    void ResetHold()
    {
        if (!closing) return;
        closing=false;
        if(closeSweep) closeSweep.anchorMax=new Vector2(0,.09f);
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused) ResetHold();
    }
}
