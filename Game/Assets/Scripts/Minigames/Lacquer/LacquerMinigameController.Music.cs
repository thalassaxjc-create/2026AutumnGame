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
        public float excerptStart;
        public MusicCue[] sprint;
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
    float musicLead;
    bool musicClockActive;
    bool shortRound;
    bool staged;
    float chartDuration;
    float excerptStart;

    void SelectMusic(int day)
    {
        staged = day >= 1 && day <= 3;
        int index = Mathf.Clamp(day, 1, TrackKeys.Length) - 1;
        StopMusic();
        trackIndex = index;
        string path = MusicFolder + TrackKeys[index];
        musicClip = Resources.Load<AudioClip>(path);
        TextAsset chartAsset = staged ? Resources.Load<TextAsset>(path + "_Stages") : null;
        if (!chartAsset) chartAsset = Resources.Load<TextAsset>(path + "_Chart");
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
            Debug.LogWarning("漆台音频或落漆数据无效 " + path, this);
        }
        excerptStart = 0;
        if (shortRound && musicChart != null) SelectExcerpt(index + 1);
        chartDuration = 0f;
        if (musicChart != null)
        {
            var last = musicChart.cues[^1];
            chartDuration = Mathf.Max(last.start, last.end);
        }
        musicSource.clip = musicClip;
        if (musicClip != null && musicClip.loadState == AudioDataLoadState.Unloaded)
            musicClip.LoadAudioData();
    }

    void SelectExcerpt(int day)
    {
        var original = musicClip;
        var chart = musicChart;
        string key = "Audio/Challenge/Lacquer" + day;
        var replacement = Resources.Load<AudioClip>(key);
        var asset = replacement ? Resources.Load<TextAsset>(key + "_Chart") : null;
        if (asset)
        {
            try
            {
                musicClip = replacement;
                musicChart = JsonUtility.FromJson<MusicChart>(asset.text);
                if (CuesFitAudio()) return;
            }
            catch (ArgumentException) { }
            musicClip = original;
            musicChart = chart;
        }
        if (chart.sprint?.Length > 0 && chart.excerptStart >= 0f)
        {
            musicChart = new MusicChart { cues = chart.sprint, sweepSeconds = chart.sweepSeconds };
            if (replacement)
            {
                musicClip = replacement;
                if (CuesFitAudio()) return;
                musicClip = original;
            }
            if (CuesFitAudio(chart.excerptStart))
            {
                excerptStart = chart.excerptStart;
                return;
            }
            musicChart = chart;
        }
        var cues = chart.cues;
        int last = cues.Length - 1;
        int first = last;
        float end = Mathf.Max(cues[last].start, cues[last].end);
        float span = replacement && replacement.length >= 10 ? Mathf.Min(28f, replacement.length - 1.6f) : 28f;
        while (first > 0 && end - cues[first - 1].start <= span) first--;
        // Start on a tap so the first gesture is visible before the player needs to hold a key.
        if (first < last && cues[first].end > 0) first++;
        // Never cut a stroke in half. Time zero is the new sweep origin.
        excerptStart = Mathf.Max(0, cues[first].start - .85f);
        var take = new MusicCue[cues.Length - first];
        for (int i = 0; i < take.Length; i++)
        {
            take[i] = cues[i + first];
            take[i].start -= excerptStart;
            if (take[i].end > 0) take[i].end -= excerptStart;
        }
        musicChart = new MusicChart { cues = take, sweepSeconds = chart.sweepSeconds };
        if (replacement && replacement.length > end - excerptStart + goodWindow)
        {
            musicClip = replacement;
            excerptStart = 0;
        }
    }

    bool CuesFitAudio(float offset = 0f)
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
        return offset + previousEnd + goodWindow < musicClip.length;
    }

    void PrepareMusic()
    {
        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.playOnAwake = false;
        SceneBgmController.RouteRhythmMusic(musicSource);
        musicSource.loop = false;
        musicSource.spatialBlend = 0f;
        musicSource.volume = 0.58f;
        musicSource.priority = 32;
    }

    void StartMusic()
    {
        if (musicChart == null)
            return;

        float leadIn = Mathf.Max(0.15f, preShowTime * schedule[0].rhythm.Approach - musicChart.cues[0].start);
        // Compensate only the playback device. The guide, chart and judgement share the original clock.
        musicLead = MusicLeadMs * .001f;
        leadIn += Mathf.Max(0f, musicLead);
        musicDspStart = AudioSettings.dspTime + leadIn;
        songTime = -leadIn;
        musicSource.timeSamples = Mathf.RoundToInt(excerptStart * musicClip.frequency);
        musicClockActive = true;
        musicSource.PlayScheduled(musicDspStart - musicLead);
    }

    void StopMusic()
    {
        musicClockActive = false;
        if (musicSource != null)
            musicSource.Stop();
    }
}
