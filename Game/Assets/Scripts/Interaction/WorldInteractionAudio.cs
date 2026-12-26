using UnityEngine;

/// <summary>共享导入的世界交互音效。资源归 Unity 管理，不销毁 AudioClip 资产。</summary>
public static class WorldInteractionAudio
{
    public const string Chop1Path = "Audio/Audio/SFX/Bamboo/BambooChop1";
    public const string Chop2Path = "Audio/Audio/SFX/Bamboo/BambooChop2";
    public const string PickupPath = "Audio/Audio/SFX/World/ItemPickup";

    // 以素材原音高为宫：宫、商、角、徵、羽对应 0、2、4、7、9 半音。
    static readonly int[] ChopSemitones = { 0, 2, 4, 7, 9 };
    static System.Random pitchRandom = new System.Random();
    static int lastChopDegree = -1;
    static bool loaded;
    static AudioClip chop1, chop2, pickup;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCache()
    {
        loaded = false;
        chop1 = chop2 = pickup = null;
        pitchRandom = new System.Random();
        lastChopDegree = -1;
    }

    public static void Preload()
    {
        if (loaded) return;
        chop1 = Resources.Load<AudioClip>(Chop1Path);
        chop2 = Resources.Load<AudioClip>(Chop2Path);
        pickup = Resources.Load<AudioClip>(PickupPath);
        loaded = true;
    }

    public static AudioClip Chop(int hitIndex)
    {
        Preload();
        return (hitIndex & 1) == 0 ? (chop1 != null ? chop1 : chop2) : (chop2 != null ? chop2 : chop1);
    }

    public static float NextChopPitch()
    {
        // 独立随机源避免影响游戏判定；相邻砍击避免重复同一音级。
        int degree = pitchRandom.Next(ChopSemitones.Length - (lastChopDegree >= 0 ? 1 : 0));
        if (lastChopDegree >= 0 && degree >= lastChopDegree) degree++;
        lastChopDegree = degree;
        return Mathf.Pow(2f, ChopSemitones[degree] / 12f);
    }

    public static AudioClip Pickup
    {
        get { Preload(); return pickup; }
    }
}
