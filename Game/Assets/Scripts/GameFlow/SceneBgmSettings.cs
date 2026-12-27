using UnityEngine;
using UnityEngine.Audio;

/// <summary>持久的场景音乐资源、初始音量及切换时长。</summary>
[CreateAssetMenu(menuName = "宣纸帘/场景音乐配置")]
public sealed class SceneBgmSettings : ScriptableObject
{
    public const string ResourcePath = "Audio/Audio/BGM/SceneBgmSettings";
    public AudioClip workshop;
    public AudioClip villageNight;
    public AudioClip villageDay;
    public AudioClip workshopAmbient;
    public AudioClip villageDayAmbient;
    public AudioMixer mixer;
    [Range(0f, 1f)] public float workshopVolume = .20f;
    [Range(0f, 1f)] public float villageDayVolume = .18f;
    [Min(.1f)] public float villageDayFadeSeconds = 2f;
    [Min(.1f)] public float crossfadeSeconds = 1.5f;
    [Min(0f), Tooltip("村庄 Ambient 淡出后、工坊 Ambient 淡入前的静音时间，单位为现实秒。")]
    public float workshopAmbientEntrySilenceSeconds = 2f;
    [Range(0f, 1f)] public float workshopAmbientGain = .845f;
    [Range(0f, 1f)] public float villageDayAmbientGain = .887f;
    [Range(8f, 20f), Tooltip("曲目自然结束后的最短环境声时间，单位为现实秒。")]
    public float silenceMinSeconds = 8f;
    [Range(8f, 20f), Tooltip("曲目自然结束后的最长环境声时间，单位为现实秒。")]
    public float silenceMaxSeconds = 20f;
}
