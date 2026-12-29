using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class SceneBgmControllerTests
{
    const string PreferenceBackup = "SceneBgmControllerTests.Previous";

    [SetUp]
    public void RememberAudioPreferences()
    {
        SessionState.SetBool(PreferenceBackup + "HadVolume", PlayerPrefs.HasKey(SceneBgmController.VolumeKey));
        SessionState.SetFloat(PreferenceBackup + "Volume", PlayerPrefs.GetFloat(SceneBgmController.VolumeKey, 1f));
        SessionState.SetBool(PreferenceBackup + "Pause", AudioListener.pause);
        SessionState.SetBool(PreferenceBackup + "Changed", false);
        SessionState.SetString(PreferenceBackup + "Scene", "");
        SessionState.SetBool(PreferenceBackup + "SceneSetup", false);
    }

    [UnityTearDown]
    public IEnumerator RestoreAudioPreferences()
    {
        AudioListener.pause = SessionState.GetBool(PreferenceBackup + "Pause", false);
        if (Application.isPlaying) yield return new ExitPlayMode();
        string scene = SessionState.GetString(PreferenceBackup + "Scene", "");
        if (SessionState.GetBool(PreferenceBackup + "SceneSetup", false))
        {
            if (!string.IsNullOrEmpty(scene)) EditorSceneManager.OpenScene(scene);
            SessionState.EraseString(PreferenceBackup + "Scene");
            SessionState.EraseBool(PreferenceBackup + "SceneSetup");
            SessionState.SetBool(WorkshopPracticeMode.PreferenceKey, SessionState.GetBool(PreferenceBackup + "Practice", false));
            SessionState.SetBool("BambooHarvest.StartPreview", SessionState.GetBool(PreferenceBackup + "Preview", false));
        }
        if (SessionState.GetBool(PreferenceBackup + "Changed", false))
        {
            SceneBgmController.SetMusicVolume(SessionState.GetFloat(PreferenceBackup + "Volume", 1f));
            if (!SessionState.GetBool(PreferenceBackup + "HadVolume", false))
            { PlayerPrefs.DeleteKey(SceneBgmController.VolumeKey); PlayerPrefs.Save(); }
            SessionState.EraseBool(PreferenceBackup + "Changed");
        }
    }

    [Test]
    public void MusicAssetsUseStereoStreamingAndASeparateRhythmBus()
    {
        var settings = Resources.Load<SceneBgmSettings>(SceneBgmSettings.ResourcePath);
        Assert.That(settings, Is.Not.Null);
        Assert.That(settings.workshop, Is.Not.Null);
        Assert.That(settings.villageNight, Is.Not.Null);
        Assert.That(settings.villageDay, Is.Not.Null);
        Assert.That(settings.workshop.channels, Is.EqualTo(2));
        Assert.That(settings.workshop.frequency, Is.EqualTo(48000));
        Assert.That(settings.workshop.length, Is.EqualTo(76.8681875f).Within(.01f));
        Assert.That(settings.villageDay.channels, Is.EqualTo(2));
        Assert.That(settings.villageDay.frequency, Is.EqualTo(48000));
        Assert.That(settings.villageDay.length, Is.EqualTo(98.75f).Within(.01f));
        Assert.That(settings.villageDayFadeSeconds, Is.EqualTo(2f));
        Assert.That(settings.workshopAmbientEntrySilenceSeconds, Is.EqualTo(2f));
        Assert.That(settings.mixer, Is.Not.Null);
        Assert.That(settings.mixer.FindMatchingGroups("SceneMusic"), Has.Length.EqualTo(1));
        Assert.That(settings.mixer.FindMatchingGroups("RhythmMusic"), Has.Length.EqualTo(1));
        Assert.That(settings.mixer.GetFloat("BGMVolume", out _), Is.True);
        Assert.That(settings.mixer.GetFloat("RhythmVolume", out _), Is.True);
        var importer = (AudioImporter)AssetImporter.GetAtPath(WorkshopMusicSetup.ClipPath);
        Assert.That(importer.defaultSampleSettings.loadType, Is.EqualTo(AudioClipLoadType.Streaming));
        Assert.That(importer.defaultSampleSettings.preloadAudioData, Is.False);
        Assert.That(importer.forceToMono, Is.False);
        var dayImporter = (AudioImporter)AssetImporter.GetAtPath(WorkshopMusicSetup.VillageDayClipPath);
        Assert.That(dayImporter, Is.Not.Null);
        Assert.That(dayImporter.defaultSampleSettings.loadType, Is.EqualTo(AudioClipLoadType.Streaming));
        Assert.That(dayImporter.defaultSampleSettings.compressionFormat, Is.EqualTo(AudioCompressionFormat.Vorbis));
        Assert.That(dayImporter.defaultSampleSettings.quality, Is.EqualTo(.85f).Within(.001f));
        Assert.That(dayImporter.defaultSampleSettings.sampleRateSetting, Is.EqualTo(AudioSampleRateSetting.PreserveSampleRate));
        Assert.That(dayImporter.defaultSampleSettings.preloadAudioData, Is.False);
        Assert.That(dayImporter.loadInBackground, Is.True);
        Assert.That(dayImporter.forceToMono, Is.False);
        AssertAmbientImport(settings.workshopAmbient, WorkshopMusicSetup.WorkshopAmbientClipPath);
        AssertAmbientImport(settings.villageDayAmbient, WorkshopMusicSetup.VillageDayAmbientClipPath);
    }

    static void AssertAmbientImport(AudioClip clip, string path)
    {
        Assert.That(clip, Is.Not.Null, "Ambient 变体应保留在共享场景音乐配置中。");
        Assert.That(AssetDatabase.GetAssetPath(clip), Is.EqualTo(path));
        Assert.That(clip.channels, Is.EqualTo(2));
        Assert.That(clip.frequency, Is.EqualTo(48000));
        Assert.That(clip.length, Is.GreaterThan(1f));
        var importer = (AudioImporter)AssetImporter.GetAtPath(path);
        Assert.That(importer, Is.Not.Null);
        Assert.That(importer.defaultSampleSettings.loadType, Is.EqualTo(AudioClipLoadType.Streaming));
        Assert.That(importer.defaultSampleSettings.compressionFormat, Is.EqualTo(AudioCompressionFormat.Vorbis));
        Assert.That(importer.defaultSampleSettings.quality, Is.EqualTo(.85f).Within(.001f));
        Assert.That(importer.defaultSampleSettings.sampleRateSetting, Is.EqualTo(AudioSampleRateSetting.PreserveSampleRate));
        Assert.That(importer.defaultSampleSettings.preloadAudioData, Is.False);
        Assert.That(importer.loadInBackground, Is.True);
        Assert.That(importer.forceToMono, Is.False);
        // The import source stays lossless PCM; Unity applies its own Vorbis
        // streaming encoding once, without an intermediate lossy file.
        using (var stream = System.IO.File.OpenRead(path))
        using (var reader = new System.IO.BinaryReader(stream))
        {
            Assert.That(new string(reader.ReadChars(4)), Is.EqualTo("RIFF"));
            reader.ReadUInt32();
            Assert.That(new string(reader.ReadChars(4)), Is.EqualTo("WAVE"));
            bool foundFormat = false;
            while (stream.Position + 8 <= stream.Length)
            {
                string chunk = new string(reader.ReadChars(4));
                uint size = reader.ReadUInt32();
                long next = stream.Position + size + (size & 1);
                if (chunk == "fmt ")
                {
                    ushort format = reader.ReadUInt16();
                    Assert.That(format == 1 || format == 65534, Is.True, "源 WAV 应采用 PCM 或 PCM Extensible 格式。");
                    Assert.That(reader.ReadUInt16(), Is.EqualTo(2));
                    Assert.That(reader.ReadUInt32(), Is.EqualTo(48000));
                    reader.ReadUInt32();
                    reader.ReadUInt16();
                    Assert.That(reader.ReadUInt16(), Is.EqualTo(24));
                    if (format == 65534)
                    {
                        Assert.That(size, Is.GreaterThanOrEqualTo(40));
                        Assert.That(reader.ReadUInt16(), Is.GreaterThanOrEqualTo(22));
                        Assert.That(reader.ReadUInt16(), Is.EqualTo(24));
                        reader.ReadUInt32();
                        Assert.That(reader.ReadUInt32(), Is.EqualTo(1), "扩展格式的子类型也应为 PCM。");
                    }
                    foundFormat = true;
                    break;
                }
                stream.Position = next;
            }
            Assert.That(foundFormat, Is.True, "源 WAV 应包含有效的格式块。");
        }
    }

    [TestCase(0f, 1f, 1f, false, true)]
    [TestCase(5f + 59f / 60f, 1f, 1f, false, true)]
    [TestCase(6f, 1f, 1f, true, false)]
    [TestCase(17f + 59f / 60f, 1f, 1f, true, false)]
    [TestCase(18f, 1f, 0f, true, false)]
    [TestCase(18.25f, .84375f, 0f, true, false)]
    [TestCase(18.5f, .5f, 0f, true, false)]
    [TestCase(18.75f, .15625f, 0f, true, false)]
    [TestCase(19f, 0f, 0f, false, false)]
    [TestCase(19f + 4f / 60f, 0f, 0f, false, false)]
    [TestCase(19f + 5f / 60f, 0f, 0f, false, true)]
    [TestCase(19f + 8.75f / 60f, 0f, .15625f, false, true)]
    [TestCase(19f + 12.5f / 60f, 0f, .5f, false, true)]
    [TestCase(19f + 16.25f / 60f, 0f, .84375f, false, true)]
    [TestCase(19f + 20f / 60f, 0f, 1f, false, true)]
    [TestCase(23f + 59f / 60f, 0f, 1f, false, true)]
    public void VillageScheduleUsesGameTimeForTwilightAndKeepsTheSilentGap(
        float hour, float dayEnvelope, float nightEnvelope, bool isDay, bool isNight)
    {
        Assert.That(EvaluateSchedule<float>("DayEnvelopeAt", hour), Is.EqualTo(dayEnvelope).Within(.0001f),
            "白天音量应在18:00至19:00按游戏时间平滑减弱。");
        Assert.That(EvaluateSchedule<float>("NightEnvelopeAt", hour), Is.EqualTo(nightEnvelope).Within(.0001f),
            "夜间音量应在19:05至19:20按游戏时间平滑增强；清晨保留场景淡出音量。");
        Assert.That(EvaluateSchedule<bool>("IsDayTimeAt", hour), Is.EqualTo(isDay),
            "白天曲目只在06:00至19:00前选中。");
        Assert.That(EvaluateSchedule<bool>("IsNightTimeAt", hour), Is.EqualTo(isNight),
            "夜间曲目从19:05选中，并持续到次日06:00前；19:00至19:05不选曲。");
    }

    static T EvaluateSchedule<T>(string methodName, float hour)
    {
        var method = typeof(VillageNightMusic).GetMethod(methodName, BindingFlags.Static | BindingFlags.NonPublic);
        Assert.That(method, Is.Not.Null, "缺少时段计算方法：" + methodName);
        return (T)method.Invoke(null, new object[] { hour });
    }

    [UnityTest]
    public IEnumerator ScriptReloadRebindsTheExistingSceneSources()
    {
        yield return new EnterPlayMode();
        var director = Object.FindFirstObjectByType<SceneBgmController>();
        Assert.IsNotNull(director);
        var attached = director.GetComponents<AudioSource>();
        Assert.That(attached, Has.Length.EqualTo(5));
        var cache = (AudioSource[])typeof(SceneBgmController)
            .GetField("sources", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(director);
        for (int i = 0; i < 3; ++i)
        {
            director.enabled = false;
            System.Array.Clear(cache, 0, cache.Length);
            director.enabled = true;
            yield return null;
            CollectionAssert.AreEqual(attached, cache);
            CollectionAssert.AreEqual(attached, director.GetComponents<AudioSource>());
        }
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator WorkshopMusicCrossfadesAndSurvivesBambooWeavingAndPause()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty) Assert.Ignore("保留未保存场景；请保存后再运行场景音频测试。");
        var originalScene = SceneManager.GetActiveScene();
        SessionState.SetString(PreferenceBackup + "Scene", originalScene.IsValid() ? originalScene.path : "");
        SessionState.SetBool(PreferenceBackup + "SceneSetup", true);
        SessionState.SetBool(PreferenceBackup + "Practice", SessionState.GetBool(WorkshopPracticeMode.PreferenceKey, false));
        SessionState.SetBool(PreferenceBackup + "Preview", SessionState.GetBool("BambooHarvest.StartPreview", false));
        SessionState.SetBool(WorkshopPracticeMode.PreferenceKey, false);
        SessionState.SetBool("BambooHarvest.StartPreview", false);
        EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
        yield return new EnterPlayMode();
        yield return null;
        // Create captured LINQ state after EnterPlayMode's domain reload.
        yield return PlayWorkshopScenario();
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator WorkshopSettlementDoesNotRestartMusicBeforeNextDayDeparture()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty) Assert.Ignore("保留未保存场景；请保存后再运行场景音频测试。");
        var originalScene = SceneManager.GetActiveScene();
        SessionState.SetString(PreferenceBackup + "Scene", originalScene.IsValid() ? originalScene.path : "");
        SessionState.SetBool(PreferenceBackup + "SceneSetup", true);
        SessionState.SetBool(PreferenceBackup + "Practice", SessionState.GetBool(WorkshopPracticeMode.PreferenceKey, false));
        SessionState.SetBool(PreferenceBackup + "Preview", SessionState.GetBool("BambooHarvest.StartPreview", false));
        SessionState.SetBool(WorkshopPracticeMode.PreferenceKey, false);
        SessionState.SetBool("BambooHarvest.StartPreview", false);
        EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
        yield return new EnterPlayMode();
        yield return null;
        // Construct captured state only after the Play Mode domain reload.
        yield return PlayWorkshopSettlementScenario();
        yield return new ExitPlayMode();
    }

    static IEnumerator PlayWorkshopScenario()
    {
        AudioListener.pause = false;
        var launch = GamePersistence.GameSessionBootstrap.StartNewGame(openingAlreadyShown: true);
        double deadline = Time.realtimeSinceStartupAsDouble + 60;
        while (!launch.IsDone) { Assert.That(Time.realtimeSinceStartupAsDouble, Is.LessThan(deadline)); yield return null; }
        Assert.That(launch.Result.Success, Is.True, launch.Result.Message);
        var order = WorkshopOrder.Current;
        Assert.That(order, Is.Not.Null, "正式会话启动后应有订单状态。");
        yield return null;
        var director = Object.FindFirstObjectByType<SceneBgmController>();
        Assert.That(director, Is.Not.Null);
        var settings = Resources.Load<SceneBgmSettings>(SceneBgmSettings.ResourcePath);
        Assert.That(settings, Is.Not.Null, "Play Mode 中应能加载场景音乐配置。");
        var sources = director.GetComponents<AudioSource>();
        Assert.That(sources, Has.Length.EqualTo(5));
        var day = sources.Single(s => s.clip == settings.villageDay);
        var night = sources.Single(s => s.clip == settings.villageNight);
        var workshop = sources.Single(s => s.clip == settings.workshop);
        var dayAmbient = sources.Single(s => s.clip == settings.villageDayAmbient);
        var workshopAmbient = sources.Single(s => s.clip == settings.workshopAmbient);
        int[] ids = sources.Select(s => s.GetInstanceID()).ToArray();
        Assert.That(dayAmbient.isPlaying, Is.True);
        foreach (var source in sources)
        {
            Assert.That(source.pitch, Is.EqualTo(1f));
            Assert.That(source.spatialBlend, Is.EqualTo(0f));
            Assert.That(source.loop, Is.EqualTo(source == night), "仅夜间音乐继续原有循环，其余曲目自然结束后留白。");
            Assert.That(source.outputAudioMixerGroup.name, Is.EqualTo("SceneMusic"));
        }
        float dayAmbientVolume = settings.villageDayVolume * settings.villageDayAmbientGain;
        // New-game loading can finish after the fade has already begun. Use a
        // controlled audio-component lifecycle to measure a fresh fade instead.
        director.enabled = false;
        double fadeClock = Time.realtimeSinceStartupAsDouble;
        director.enabled = true;
        yield return null;
        double firstFadeFrame = Time.unscaledDeltaTime;
        yield return Wait(.8f);
        Assert.That(dayAmbient.volume, Is.GreaterThan(.001f));
        // A long Editor frame can legitimately consume the entire fade. Do not
        // infer an early sample from a requested wait when the actual wait grew.
        double fadeObservation = Time.realtimeSinceStartupAsDouble - fadeClock + firstFadeFrame;
        TestContext.WriteLine("Day Ambient fade observation: " + fadeObservation + " s, volume=" + dayAmbient.volume);
        if (fadeObservation < 1.2)
            Assert.That(dayAmbient.volume, Is.LessThan(dayAmbientVolume * .95f), "白天音乐应仍在两秒淡入过程中。");
        yield return Wait(1.5f);
        Assert.That(dayAmbient.volume, Is.EqualTo(dayAmbientVolume).Within(.001f));
        Assert.That(day.isPlaying, Is.False);
        Assert.That(night.isPlaying, Is.False);
        Assert.That(workshop.isPlaying, Is.False);
        Assert.That(workshopAmbient.isPlaying, Is.False);

        int dayPosition = dayAmbient.timeSamples;
        order.CloseIntroduction(WorkshopOrder.Phase.Village);
        Assert.That(order.CurrentPhase, Is.EqualTo(WorkshopOrder.Phase.Home));
        yield return Wait(.25f);
        Assert.That(dayAmbient.timeSamples, Is.GreaterThan(dayPosition), "普通剧情阶段变化不能重播村庄 Ambient 音乐。");
        dayPosition = dayAmbient.timeSamples;
        order.CloseIntroduction(WorkshopOrder.Phase.Village);
        yield return Wait(.25f);
        Assert.That(dayAmbient.timeSamples, Is.GreaterThan(dayPosition), "重复同一阶段操作不能重播村庄 Ambient 音乐。");
        CollectionAssert.AreEqual(ids, director.GetComponents<AudioSource>().Select(s => s.GetInstanceID()).ToArray());

        int worldHandle = SceneManager.GetActiveScene().handle;
        dayPosition = dayAmbient.timeSamples;
        SceneTransitionManager.Request(SceneTransitionState.WorldSceneName, SceneTransitionState.SpawnWorkshopNorth);
        Assert.That(SceneTransitionState.IsLoading, Is.True);
        yield return TransitionComplete();
        yield return Wait(.35f);
        Assert.That(SceneManager.GetActiveScene().handle, Is.Not.EqualTo(worldHandle), "应实际重载同一路径的村庄场景。");
        Assert.That(dayAmbient.timeSamples, Is.GreaterThan(dayPosition), "同一路径的场景重载不能重播白天 Ambient 音乐。");
        CollectionAssert.AreEqual(ids, director.GetComponents<AudioSource>().Select(s => s.GetInstanceID()).ToArray());

        SceneBgmController.NotifyVillageStoryBeat("test.main", order);
        double storyFadeClock = Time.realtimeSinceStartupAsDouble;
        yield return Wait(.65f);
        if (Time.realtimeSinceStartupAsDouble - storyFadeClock < 1.1)
        {
            Assert.That(dayAmbient.volume, Is.GreaterThan(.001f), "剧情切换中旧 Ambient 应平滑淡出。");
            Assert.That(day.volume, Is.GreaterThan(.001f), "剧情切换中原曲应平滑淡入。");
            Assert.That(day.volume, Is.LessThan(settings.villageDayVolume * .95f));
        }
        yield return Wait(1.65f);
        Assert.That(day.isPlaying, Is.True, "白天剧情事件应切换至保留的原曲。");
        Assert.That(day.volume, Is.EqualTo(settings.villageDayVolume).Within(.001f));
        Assert.That(dayAmbient.isPlaying, Is.False);
        dayPosition = day.timeSamples;
        SceneBgmController.NotifyVillageStoryBeat("test.main", order);
        yield return Wait(.25f);
        Assert.That(day.timeSamples, Is.GreaterThan(dayPosition), "重复同一剧情提示不能重播原曲。");
        dayPosition = day.timeSamples;
        SceneBgmController.NotifyVillageStoryBeat("test.side", order);
        yield return Wait(.25f);
        Assert.That(day.timeSamples, Is.GreaterThan(dayPosition), "原曲播放中触发另一剧情提示也不能重置进度。");

        // Seek to the natural finish; this checks the rest and variant change,
        // rather than claiming a complete uninterrupted listening pass.
        day.timeSamples = day.clip.samples - day.clip.frequency;
        Assert.That(day.timeSamples, Is.GreaterThan(day.clip.samples - day.clip.frequency * 2));
        double finishClock = Time.realtimeSinceStartupAsDouble;
        yield return Wait(1.4f);
        Assert.That(day.isPlaying, Is.False, "原白天曲目到达结尾后应停止并留白。");
        Assert.That(sources.Any(s => s.isPlaying), Is.False, "曲间只保留环境音，不应有另一个 BGM 叠加。");
        AssertSequenceWaiting(director, Time.realtimeSinceStartupAsDouble - finishClock);
        EndSequenceSilence(director);
        yield return Wait(2.3f);
        Assert.That(dayAmbient.isPlaying, Is.True, "原曲结束并留白后应恢复村庄 Ambient。");
        Assert.That(day.isPlaying, Is.False);
        Assert.That(dayAmbient.volume, Is.EqualTo(dayAmbientVolume).Within(.001f));

        order.AcceptCourtyardOrder();
        order.ReadOrder();
        order.CloseComputer();
        Assert.That(order.CurrentPhase, Is.EqualTo(WorkshopOrder.Phase.Production), "首次进工坊前应已接单并进入正式制作阶段。");
        SetFunds(order, 100, 200, 50);

        SceneTransitionManager.Request(SceneTransitionState.WorkshopSceneName, SceneTransitionState.SpawnWorkshopEntrance);
        yield return TransitionComplete();
        double crossfadeClock = Time.realtimeSinceStartupAsDouble;
        yield return Wait(.65f);
        if (Time.realtimeSinceStartupAsDouble - crossfadeClock < 1.1)
        {
            Assert.That(dayAmbient.volume, Is.GreaterThan(.001f), "切换中旧 Ambient BGM 应继续播放。");
            Assert.That(workshop.volume, Is.GreaterThan(.001f), "切换中新 BGM 应开始播放。");
        }
        yield return Wait(1.1f);
        Assert.That(workshop.isPlaying, Is.True, "资金低于小皮时，首次进工坊应使用原曲。");
        Assert.That(EntryFlag(director, "IsPending"), Is.False, "原曲切换不应等待 Ambient 入场空档。");
        Assert.That(day.isPlaying, Is.False);
        Assert.That(dayAmbient.isPlaying, Is.False);
        Assert.That(workshopAmbient.isPlaying, Is.False);
        Assert.That(night.isPlaying, Is.False);
        Assert.That(workshop.pitch, Is.EqualTo(1f));
        Assert.That(workshop.spatialBlend, Is.EqualTo(0f));
        Assert.That(workshop.loop, Is.False);
        Assert.That(settings.mixer.GetFloat("RhythmVolume", out float rhythmDb), Is.True);
        Assert.That(rhythmDb, Is.EqualTo(-80f).Within(.01f));

        int position = workshop.timeSamples;
        var bamboo = Object.FindFirstObjectByType<BambooWorkbench>();
        GreenBambooBag.AddOne();
        var player = Object.FindFirstObjectByType<PlayerController>();
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = bamboo.transform.position + Vector3.up * .85f;
        body.enabled = true;
        Physics.SyncTransforms();
        GameFlowModalState.NotifyInteractReleased();
        Assert.That(bamboo.Open(), Is.True, "测试已准备正式订单和青竹，并移动玩家至工位范围内。");
        yield return Wait(.3f);
        bamboo.Close();
        var weaving = Object.FindFirstObjectByType<WeavingMinigameController>();
        weaving.OpenPreview();
        var table = Object.FindFirstObjectByType<WeavingTablePreview>();
        var rhythm = table.GetComponents<AudioSource>().Single(s => s.clip != null);
        Assert.That(rhythm.outputAudioMixerGroup.name, Is.EqualTo("RhythmMusic"));
        deadline = Time.realtimeSinceStartupAsDouble + 20;
        while (rhythm.clip.loadState != AudioDataLoadState.Loaded)
        { Assert.That(Time.realtimeSinceStartupAsDouble, Is.LessThan(deadline)); yield return null; }
        typeof(WeavingMinigameController).GetMethod("StartRound", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(weaving, null);
        yield return Wait(1.6f);
        Assert.That(rhythm.isPlaying, Is.True, "原乐曲仍运行谱面时钟。");
        Assert.That(table.GetComponents<AudioSource>().Any(s => s.outputAudioMixerGroup == null), Is.True,
            "落梭等操作音效不能被原乐曲的静音分组影响。");
        weaving.Close();
        Assert.That(workshop.timeSamples, Is.GreaterThan(position), "工位和小游戏切换不能把工坊音乐重置到片头。");
        CollectionAssert.AreEqual(ids, director.GetComponents<AudioSource>().Select(s => s.GetInstanceID()).ToArray());
        Assert.That(Object.FindObjectsByType<SceneBgmController>(FindObjectsSortMode.None), Has.Length.EqualTo(1));

        AudioListener.pause = true;
        int pausedAt = workshop.timeSamples;
        yield return Wait(.3f);
        Assert.That(workshop.timeSamples, Is.EqualTo(pausedAt).Within(1024));
        AudioListener.pause = false;
        yield return Wait(.35f);
        Assert.That(workshop.timeSamples, Is.GreaterThan(pausedAt));
        SessionState.SetBool(PreferenceBackup + "Changed", true);
        SceneBgmController.SetMusicVolume(.5f);
        Assert.That(settings.mixer.GetFloat("BGMVolume", out float volumeDb), Is.True);
        Assert.That(volumeDb, Is.EqualTo(-6.0206f).Within(.02f));

        int originalPosition = workshop.timeSamples;
        SetFunds(order, 100, 50, 200);
        yield return Wait(.25f);
        Assert.That(workshop.isPlaying, Is.True, "仅低于小白时也应继续使用原工坊曲。");
        Assert.That(workshop.timeSamples, Is.GreaterThan(originalPosition), "仍符合原曲条件时不得重新播放。");
        workshop.timeSamples = workshop.clip.samples - workshop.clip.frequency;
        finishClock = Time.realtimeSinceStartupAsDouble;
        yield return Wait(1.4f);
        AssertSequenceWaiting(director, Time.realtimeSinceStartupAsDouble - finishClock);
        Assert.That(sources.Any(s => s.isPlaying), Is.False, "原工坊曲自然结束后也应保留八至二十秒环境音时间。");
        SetFunds(order, 100, 100, 100);
        yield return Wait(.25f);
        AssertSequenceWaiting(director, Time.realtimeSinceStartupAsDouble - finishClock);
        Assert.That(sources.Any(s => s.isPlaying), Is.False, "曲终留白中的资金变化不得提前恢复音乐。");
        EndSequenceSilence(director);
        yield return Wait(1.8f);
        Assert.That(workshopAmbient.isPlaying, Is.True, "原曲留白结束后应按最新打平的资金状态选择 Ambient。");
        Assert.That(workshop.isPlaying, Is.False);
        Assert.That(EntryFlag(director, "IsPending"), Is.False, "同一工坊中的资金切换不应重做入场空档。");

        SceneTransitionManager.Request(SceneTransitionState.WorldSceneName, SceneTransitionState.SpawnWorkshopNorth);
        yield return TransitionComplete();
        yield return Wait(2.3f);
        Assert.That(dayAmbient.isPlaying, Is.True);
        Assert.That(dayAmbient.volume, Is.EqualTo(dayAmbientVolume).Within(.001f));
        Assert.That(day.isPlaying, Is.False);
        Assert.That(night.isPlaying, Is.False);
        Assert.That(workshop.isPlaying, Is.False);
        Assert.That(workshopAmbient.isPlaying, Is.False);
        Assert.That(settings.mixer.GetFloat("RhythmVolume", out rhythmDb), Is.True);
        Assert.That(rhythmDb, Is.EqualTo(0f).Within(.01f));
        CollectionAssert.AreEqual(ids, director.GetComponents<AudioSource>().Select(s => s.GetInstanceID()).ToArray());

        SceneTransitionManager.Request(SceneTransitionState.WorkshopSceneName, SceneTransitionState.SpawnWorkshopEntrance);
        yield return TransitionComplete();
        yield return WorkshopEntryIsSilent(director, sources);
        float remainingEntrySilence = EntryRemaining(director);
        Assert.That(remainingEntrySilence, Is.InRange(0f, 2f));
        Assert.That(remainingEntrySilence, Is.GreaterThan(0f));
        TestContext.WriteLine("Observed workshop entry silence remaining: " + remainingEntrySilence + " s");
        AudioListener.pause = true;
        yield return Wait(.3f);
        Assert.That(EntryRemaining(director), Is.EqualTo(remainingEntrySilence).Within(.001f),
            "暂停音频时应冻结入场留白计时。");
        AudioListener.pause = false;
        double entrySilenceClock = Time.realtimeSinceStartupAsDouble;
        deadline = entrySilenceClock + 10;
        while (EntryFlag(director, "IsPending"))
        {
            Assert.That(Time.realtimeSinceStartupAsDouble, Is.LessThan(deadline));
            Assert.That(sources.Any(s => s.isPlaying), Is.False, "两秒入场空档应只保留环境声。");
            yield return null;
        }
        Assert.That(Time.realtimeSinceStartupAsDouble - entrySilenceClock,
            Is.GreaterThanOrEqualTo(remainingEntrySilence - .1f), "新工坊 Ambient 不得提前结束两秒留白。");
        yield return Wait(1.8f);
        Assert.That(workshopAmbient.isPlaying, Is.True, "资金不落后时应在两秒空档后淡入工坊 Ambient。");
        Assert.That(workshop.isPlaying, Is.False);
        Assert.That(workshopAmbient.volume, Is.EqualTo(settings.workshopVolume * settings.workshopAmbientGain).Within(.001f));
        CollectionAssert.AreEqual(ids, director.GetComponents<AudioSource>().Select(s => s.GetInstanceID()).ToArray());
        workshopAmbient.timeSamples = workshopAmbient.clip.samples - workshopAmbient.clip.frequency;
        finishClock = Time.realtimeSinceStartupAsDouble;
        yield return Wait(1.4f);
        AssertSequenceWaiting(director, Time.realtimeSinceStartupAsDouble - finishClock);
        Assert.That(sources.Any(s => s.isPlaying), Is.False);
        Assert.That(settings.mixer.GetFloat("RhythmVolume", out rhythmDb), Is.True);
        Assert.That(rhythmDb, Is.EqualTo(-80f).Within(.01f), "工坊留白期间也不能泄漏节奏小游戏的原乐曲。");
        EndSequenceSilence(director);
        yield return Wait(1.8f);
        Assert.That(workshopAmbient.isPlaying, Is.True);
        Assert.That(workshop.isPlaying, Is.False);
        SceneTransitionManager.Request(SceneTransitionState.WorldSceneName, SceneTransitionState.SpawnWorkshopNorth);
        yield return TransitionComplete();
        yield return Wait(2.3f);
        Assert.That(dayAmbient.isPlaying, Is.True);
        Assert.That(workshopAmbient.isPlaying, Is.False);
        Assert.That(settings.mixer.GetFloat("RhythmVolume", out rhythmDb), Is.True);
        Assert.That(rhythmDb, Is.EqualTo(0f).Within(.01f));
        CollectionAssert.AreEqual(ids, director.GetComponents<AudioSource>().Select(s => s.GetInstanceID()).ToArray());

        SceneTransitionManager.Request(SceneTransitionState.WorkshopSceneName, SceneTransitionState.SpawnWorkshopEntrance);
        yield return TransitionComplete();
        yield return WorkshopEntryIsSilent(director, sources);
        SetFunds(order, 100, 50, 200);
        yield return Wait(1.8f);
        Assert.That(EntryFlag(director, "IsPending"), Is.False, "入场留白期间资金落后应立即取消等待。");
        Assert.That(workshop.isPlaying, Is.True, "取消等待后应正常淡入原工坊曲。");
        Assert.That(workshopAmbient.isPlaying, Is.False);
        CollectionAssert.AreEqual(ids, director.GetComponents<AudioSource>().Select(s => s.GetInstanceID()).ToArray());
        SceneTransitionManager.Request(SceneTransitionState.WorldSceneName, SceneTransitionState.SpawnWorkshopNorth);
        yield return TransitionComplete();
        yield return Wait(2.3f);
        Assert.That(dayAmbient.isPlaying, Is.True);
        Assert.That(workshop.isPlaying, Is.False);
        Assert.That(workshopAmbient.isPlaying, Is.False);
        Assert.That(EntryFlag(director, "IsPending"), Is.False);
        Assert.That(settings.mixer.GetFloat("RhythmVolume", out rhythmDb), Is.True);
        Assert.That(rhythmDb, Is.EqualTo(0f).Within(.01f));

        order.SetClockSpeed(WorkshopOrder.ClockSpeed.Paused);
        // AdvanceTime preserves the partial minute. Remove that fraction once
        // so the following boundary checks observe exact paused clock times.
        typeof(WorkshopOrder).GetField("realSecondAccumulator", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(order, 0f);
        order.AdvanceTime(Mathf.Max(0, 18 * 60 + 30 - order.Hour * 60 - order.Minute));
        yield return Wait(.2f);
        Assert.That(dayAmbient.isPlaying, Is.True, "18:30应继续播放白天 Ambient 曲目。");
        Assert.That(dayAmbient.volume, Is.EqualTo(dayAmbientVolume * .5f).Within(.001f),
            "18:30应位于一小时白天渐弱的半音量点。");
        Assert.That(night.isPlaying, Is.False);
        float frozenHour = order.TimeOfDayHours;
        yield return Wait(.2f);
        Assert.That(order.TimeOfDayHours, Is.EqualTo(frozenHour), "暂停游戏时钟后时段包络不能继续推进。");
        Assert.That(dayAmbient.volume, Is.EqualTo(dayAmbientVolume * .5f).Within(.001f));

        order.AdvanceTime(30);
        yield return Wait(.2f);
        Assert.That(day.volume, Is.EqualTo(0f).Within(.0001f), "19:00白天曲目应完全静音。");
        Assert.That(dayAmbient.volume, Is.EqualTo(0f).Within(.0001f));
        Assert.That(night.volume, Is.EqualTo(0f).Within(.0001f));
        Assert.That(day.isPlaying, Is.False, "19:00应立即停止已静音的白天音源。");
        Assert.That(dayAmbient.isPlaying, Is.False);
        Assert.That(night.isPlaying, Is.False);

        order.AdvanceTime(4);
        yield return Wait(.2f);
        Assert.That(day.volume, Is.EqualTo(0f).Within(.0001f));
        Assert.That(dayAmbient.volume, Is.EqualTo(0f).Within(.0001f));
        Assert.That(night.volume, Is.EqualTo(0f).Within(.0001f));
        Assert.That(day.isPlaying, Is.False, "19:04仍应保持无村庄音乐的空档。");
        Assert.That(dayAmbient.isPlaying, Is.False);
        Assert.That(night.isPlaying, Is.False);

        order.AdvanceTime(1);
        yield return Wait(.2f);
        Assert.That(night.isPlaying, Is.True, "19:05应启动夜间音源，即使渐强起点音量为零。");
        Assert.That(night.volume, Is.EqualTo(0f).Within(.0001f));
        Assert.That(day.isPlaying, Is.False);
        Assert.That(dayAmbient.isPlaying, Is.False);

        order.AdvanceTime(15);
        yield return Wait(.2f);
        float configuredNightVolume = (float)typeof(VillageNightMusic)
            .GetProperty("Volume", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        Assert.That(night.isPlaying, Is.True);
        Assert.That(night.volume, Is.EqualTo(configuredNightVolume).Within(.001f),
            "19:20夜间曲目应达到配置音量，无需额外等待实时淡入。");
        Assert.That(day.isPlaying, Is.False);
        Assert.That(dayAmbient.isPlaying, Is.False);
        Assert.That(workshop.isPlaying, Is.False);
        Assert.That(workshopAmbient.isPlaying, Is.False);
        CollectionAssert.AreEqual(ids, director.GetComponents<AudioSource>().Select(s => s.GetInstanceID()).ToArray());
    }

    static IEnumerator PlayWorkshopSettlementScenario()
    {
        AudioListener.pause = false;
        var launch = GamePersistence.GameSessionBootstrap.StartNewGame(openingAlreadyShown: true);
        double deadline = Time.realtimeSinceStartupAsDouble + 60;
        while (!launch.IsDone)
        { Assert.That(Time.realtimeSinceStartupAsDouble, Is.LessThan(deadline)); yield return null; }
        Assert.That(launch.Result.Success, Is.True, launch.Result.Message);
        var order = WorkshopOrder.Current;
        Assert.That(order, Is.Not.Null);
        order.CloseIntroduction(WorkshopOrder.Phase.Village);
        order.AcceptCourtyardOrder();
        order.ReadOrder();
        order.CloseComputer();
        Assert.That(order.CurrentPhase, Is.EqualTo(WorkshopOrder.Phase.Production));
        order.SetClockSpeed(WorkshopOrder.ClockSpeed.Paused);
        SetFunds(order, 100, 100, 100);
        yield return null;

        var director = Object.FindFirstObjectByType<SceneBgmController>();
        Assert.That(director, Is.Not.Null);
        var settings = Resources.Load<SceneBgmSettings>(SceneBgmSettings.ResourcePath);
        Assert.That(settings, Is.Not.Null);
        var sources = director.GetComponents<AudioSource>();
        Assert.That(sources, Has.Length.EqualTo(5));
        int[] ids = sources.Select(s => s.GetInstanceID()).ToArray();
        var workshop = sources.Single(s => s.clip == settings.workshop);
        var workshopAmbient = sources.Single(s => s.clip == settings.workshopAmbient);
        var dayAmbient = sources.Single(s => s.clip == settings.villageDayAmbient);
        Assert.That(dayAmbient.isPlaying, Is.True);

        SceneTransitionManager.Request(SceneTransitionState.WorkshopSceneName, SceneTransitionState.SpawnWorkshopEntrance);
        yield return TransitionComplete();
        deadline = Time.realtimeSinceStartupAsDouble + 12;
        while (!workshopAmbient.isPlaying ||
            workshopAmbient.volume < settings.workshopVolume * settings.workshopAmbientGain * .99f)
        {
            Assert.That(Time.realtimeSinceStartupAsDouble, Is.LessThan(deadline));
            Assert.That(workshop.isPlaying, Is.False, "资金打平时不得播放原工坊曲。");
            yield return null;
        }
        Assert.That(WorkshopDeparturePending(director), Is.False);
        int ambientPosition = workshopAmbient.timeSamples;
        int previousDay = order.Days;
        order.AdvanceTime(order.MinutesUntilClose);
        Assert.That(order.DayEnded, Is.True);
        Assert.That(order.Hour, Is.EqualTo(24));
        Assert.That(order.Funds < order.XiaoPiFunds || order.Funds < order.XiaoBaiFunds, Is.True,
            "午夜结算应实际增加竞争者资金，以触发此前错误的原曲选曲条件。");

        double observeUntil = Time.realtimeSinceStartupAsDouble + .4;
        do
        {
            yield return null;
            Assert.That(workshop.isPlaying, Is.False, "午夜结算后的资金变化不能短暂触发原工坊曲。");
            Assert.That(workshopAmbient.isPlaying, Is.True, "结算面板出现后应继续当前 Ambient 曲目。");
            Assert.That(WorkshopDeparturePending(director), Is.True);
            Assert.That(EntryFlag(director, "IsPending"), Is.False);
        } while (Time.realtimeSinceStartupAsDouble < observeUntil);
        Assert.That(workshopAmbient.timeSamples, Is.GreaterThan(ambientPosition), "结算不得重置当前曲目的播放进度。");

        // Let the existing song finish naturally after seeking near its tail.
        // Settlement must suppress every subsequent start, not just retain the
        // previously selected variant for one frame.
        workshopAmbient.timeSamples = workshopAmbient.clip.samples - workshopAmbient.clip.frequency;
        observeUntil = Time.realtimeSinceStartupAsDouble + 1.4;
        while (Time.realtimeSinceStartupAsDouble < observeUntil)
        {
            Assert.That(workshop.isPlaying, Is.False);
            yield return null;
        }
        Assert.That(sources.Any(s => s.isPlaying), Is.False, "结算后当前曲结束时应保持环境声留白。");
        Assert.That(settings.mixer.GetFloat("RhythmVolume", out float rhythmDb), Is.True);
        Assert.That(rhythmDb, Is.EqualTo(-80f).Within(.01f), "待离开工坊期间仍应静音节奏小游戏音乐分组。");

        var storyUi = typeof(WorkshopOrder).Assembly.GetType("WorkshopStoryUI");
        Assert.That(storyUi, Is.Not.Null);
        var advanceDay = storyUi.GetMethod("AdvanceDay", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.That(advanceDay, Is.Not.Null);
        Assert.That((bool)advanceDay.Invoke(null, new object[] { order }), Is.True,
            "使用结算界面的真实下一天入口发起村庄场景切换。");
        Assert.That(order.Days, Is.EqualTo(previousDay + 1));
        deadline = Time.realtimeSinceStartupAsDouble + 60;
        while (SceneTransitionState.IsLoading || SceneManager.GetActiveScene().path != SceneTransitionState.WorldScenePath)
        {
            Assert.That(Time.realtimeSinceStartupAsDouble, Is.LessThan(deadline));
            Assert.That(workshop.isPlaying, Is.False, "下一天日期已更新但仍在工坊或加载时，原曲不能闪现。");
            Assert.That(workshopAmbient.isPlaying, Is.False);
            yield return null;
        }
        yield return Wait(2.3f);
        Assert.That(dayAmbient.isPlaying, Is.True, "下一天到达村庄后应正常恢复白天 Ambient。");
        Assert.That(workshop.isPlaying, Is.False);
        Assert.That(workshopAmbient.isPlaying, Is.False);
        Assert.That(WorkshopDeparturePending(director), Is.False, "实际离开工坊后应解除待离场锁定。");
        Assert.That(settings.mixer.GetFloat("RhythmVolume", out rhythmDb), Is.True);
        Assert.That(rhythmDb, Is.EqualTo(0f).Within(.01f));

        SceneTransitionManager.Request(SceneTransitionState.WorkshopSceneName, SceneTransitionState.SpawnWorkshopEntrance);
        yield return TransitionComplete();
        yield return Wait(1.8f);
        Assert.That(workshop.isPlaying, Is.True, "新一天真实重进工坊后，应重新按落后的资金选择原曲。");
        Assert.That(workshopAmbient.isPlaying, Is.False);
        Assert.That(WorkshopDeparturePending(director), Is.False);
        CollectionAssert.AreEqual(ids, director.GetComponents<AudioSource>().Select(s => s.GetInstanceID()).ToArray());

        // A second day in the same Play cycle covers settlement from an existing
        // between-song rest. Advance the model through midnight and immediately
        // to the next day before Update, so the date-change guard is exercised
        // even when no rendered frame observes DayEnded == true.
        workshop.timeSamples = workshop.clip.samples - workshop.clip.frequency;
        double finishClock = Time.realtimeSinceStartupAsDouble;
        yield return Wait(1.4f);
        AssertSequenceWaiting(director, Time.realtimeSinceStartupAsDouble - finishClock);
        Assert.That(sources.Any(s => s.isPlaying), Is.False);
        previousDay = order.Days;
        order.AdvanceTime(order.MinutesUntilClose);
        Assert.That(order.DayEnded, Is.True);
        Assert.That(order.TryStartNextDay(), Is.True);
        Assert.That(order.Days, Is.EqualTo(previousDay + 1));
        Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(SceneTransitionState.WorkshopScenePath));
        EndSequenceSilence(director);
        observeUntil = Time.realtimeSinceStartupAsDouble + 2;
        do
        {
            yield return null;
            Assert.That(sources.Any(s => s.isPlaying), Is.False,
                "曲终留白中跨日且尚未真正离开工坊时，不得启动任一 BGM。");
            Assert.That(WorkshopDeparturePending(director), Is.True);
            Assert.That(EntryFlag(director, "IsPending"), Is.False);
        } while (Time.realtimeSinceStartupAsDouble < observeUntil);
        Assert.That(settings.mixer.GetFloat("RhythmVolume", out rhythmDb), Is.True);
        Assert.That(rhythmDb, Is.EqualTo(-80f).Within(.01f));
        CollectionAssert.AreEqual(ids, director.GetComponents<AudioSource>().Select(s => s.GetInstanceID()).ToArray());
    }

    static bool WorkshopDeparturePending(SceneBgmController director)
    {
        return (bool)typeof(SceneBgmController)
            .GetField("workshopDeparturePending", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(director);
    }

    static void SetFunds(WorkshopOrder order, int funds, int xiaoPiFunds, int xiaoBaiFunds)
    {
        foreach (var item in new[]
        {
            new { Name = nameof(WorkshopOrder.Funds), Value = funds },
            new { Name = nameof(WorkshopOrder.XiaoPiFunds), Value = xiaoPiFunds },
            new { Name = nameof(WorkshopOrder.XiaoBaiFunds), Value = xiaoBaiFunds }
        })
        {
            var property = typeof(WorkshopOrder).GetProperty(item.Name, BindingFlags.Instance | BindingFlags.Public);
            Assert.That(property, Is.Not.Null);
            property.GetSetMethod(true).Invoke(order, new object[] { item.Value });
        }
    }

    static object EntrySilence(SceneBgmController director)
    {
        return typeof(SceneBgmController).GetField("entrySilence", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(director);
    }

    static bool EntryFlag(SceneBgmController director, string property)
    {
        object entry = EntrySilence(director);
        return (bool)entry.GetType().GetProperty(property).GetValue(entry);
    }

    static float EntryRemaining(SceneBgmController director)
    {
        object entry = EntrySilence(director);
        return (float)entry.GetType().GetProperty("RemainingSilence").GetValue(entry);
    }

    static IEnumerator WorkshopEntryIsSilent(SceneBgmController director, AudioSource[] sources)
    {
        double deadline = Time.realtimeSinceStartupAsDouble + 10;
        while (!EntryFlag(director, "IsPending") || EntryFlag(director, "WaitingForFade"))
        {
            Assert.That(Time.realtimeSinceStartupAsDouble, Is.LessThan(deadline),
                "村庄 Ambient 进入工坊时应先淡出，再开始独立的两秒空档。");
            yield return null;
        }
        Assert.That(sources.Any(s => s.isPlaying), Is.False, "入场空档只能在旧曲完全停止后开始。");
    }

    static object Sequence(SceneBgmController director)
    {
        return typeof(SceneBgmController).GetField("sequence", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(director);
    }

    static void AssertSequenceWaiting(SceneBgmController director, double observedWait)
    {
        var sequence = Sequence(director);
        var type = sequence.GetType();
        Assert.That((bool)type.GetProperty("IsWaiting").GetValue(sequence), Is.True);
        float remaining = (float)type.GetProperty("RemainingSilence").GetValue(sequence);
        Assert.That(remaining, Is.GreaterThan(0f));
        Assert.That(remaining, Is.LessThanOrEqualTo(20f));
        Assert.That(remaining, Is.GreaterThanOrEqualTo(Mathf.Max(0f, 8f - (float)observedWait - .1f)),
            "曲间留白初始应不少于8秒；允许真实等待过程中消耗的时间。");
    }

    static void EndSequenceSilence(SceneBgmController director)
    {
        var sequence = Sequence(director);
        Assert.That((bool)sequence.GetType().GetMethod("Tick").Invoke(sequence, new object[] { 20f }), Is.True,
            "定向推进已存在的留白，不需要在测试中真实等待20秒。");
    }

    static IEnumerator Wait(float seconds)
    {
        double until = Time.realtimeSinceStartupAsDouble + seconds;
        while (Time.realtimeSinceStartupAsDouble < until) yield return null;
    }

    static IEnumerator TransitionComplete()
    {
        double deadline = Time.realtimeSinceStartupAsDouble + 60;
        while (SceneTransitionState.IsLoading)
        { Assert.That(Time.realtimeSinceStartupAsDouble, Is.LessThan(deadline)); yield return null; }
    }
}
