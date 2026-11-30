using UnityEngine;

[DisallowMultipleComponent]
public sealed class VillageNightLantern : MonoBehaviour
{
    [SerializeField] VillageMarketDialogue vendor;
    [SerializeField] GameObject lightAndGlow;

    public void Configure(VillageMarketDialogue nightVendor, GameObject glow)
    {
        vendor = nightVendor;
        lightAndGlow = glow;
        lightAndGlow.SetActive(false);
    }

    void OnEnable() => Refresh();
    void LateUpdate() => Refresh();

    void Refresh()
    {
        if (lightAndGlow == null) return;
        bool open = vendor != null && vendor.IsDialogueAvailable;
        if (lightAndGlow.activeSelf != open)
            lightAndGlow.SetActive(open);
    }
}

