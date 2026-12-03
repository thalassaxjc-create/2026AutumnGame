using System;
using UnityEngine;

public sealed partial class LacquerMinigameController
{
    const string MusicFolder = "Audio/Lacquer/";
    static readonly string[] TrackKeys = { "encanto", "shoudie", "orchid" };

    [Serializable]
    sealed class MusicChart
    {
        public float sweepSeconds;
        public MusicCue[] cues;
    }

    [Serializable]
    struct MusicCue
    {
        public float start;
        public float end;
    }

    MusicChart musicChart;
    AudioClip musicClip;
    AudioSource musicSource;
    int trackIndex = -1;
    double musicDspStart;
    bool musicClockActive;

    void SelectMusic(int day)
    {
        int index = Mathf.Clamp(day, 1, TrackKeys.Length) - 1;
        if (index != trackIndex)
        {
            StopMusic();
            trackIndex = index;
            string path = MusicFolder + TrackKeys[index];
            musicClip = Resources.Load<AudioClip>(path);
            TextAsset chartAsset = Resources.Load<TextAsset>(path + "_Chart");
            try
            {
                musicChart = chartAsset != null ? JsonUtility.FromJson<MusicChart>(chartAsset.text) : null;
            }
            catch (ArgumentException)
            {
                musicChart = null;
            }
            if (!CuesFitAudio())
            {
                musicClip = null;
                musicChart = null;
                Debug.LogWarning("刷大漆音乐或谱面无效 " + path, this);
            }
            musicSource.clip = musicClip;
            if (musicClip != null && musicClip.loadState == AudioDataLoadState.Unloaded)
                musicClip.LoadAudioData();
        }
    }

    bool CuesFitAudio()
    {
        if (musicClip == null || musicChart?.cues == null || musicChart.cues.Length == 0 ||
            !(musicChart.sweepSeconds >= 2f && musicChart.sweepSeconds <= musicClip.length))
            return false;
        float previousEnd = 0f;
        foreach (MusicCue cue in musicChart.cues)
        {
            if (!(cue.start > previousEnd) || (cue.end != 0f && !(cue.end > cue.start)))
                return false;
            previousEnd = Mathf.Max(cue.start, cue.end);
        }
        return previousEnd + goodWindow < musicClip.length;
    }

    void PrepareMusic()
    {
        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.loop = false;
        musicSource.spatialBlend = 0f;
        musicSource.volume = 0.58f;
        musicSource.priority = 32;
    }

    void StartMusic()
    {
        if (musicChart == null)
            return;

        float leadIn = Mathf.Max(0.15f, preShowTime - musicChart.cues[0].start);
        musicDspStart = AudioSettings.dspTime + leadIn;
        songTime = -leadIn;
        musicSource.timeSamples = 0;
        musicClockActive = true;
        musicSource.PlayScheduled(musicDspStart);
    }

    void StopMusic()
    {
        musicClockActive = false;
        if (musicSource != null)
            musicSource.Stop();
    }
}
