using System;
using System.Reflection;
using NUnit.Framework;

public sealed class SceneBgmSequenceTests
{
    object sequence;
    Type sequenceType;

    [SetUp]
    public void CreateSequence()
    {
        sequenceType = typeof(SceneBgmController).Assembly.GetType("SceneBgmSequence", true);
        sequence = Activator.CreateInstance(sequenceType, true);
    }

    [TestCase(-1f, 8f)]
    [TestCase(8f, 8f)]
    [TestCase(14f, 14f)]
    [TestCase(20f, 20f)]
    [TestCase(40f, 20f)]
    public void CompletionKeepsSilenceWithinEightToTwentySeconds(float requested, float expected)
    {
        Complete(requested);
        Assert.That(IsWaiting, Is.True);
        Assert.That(Original, Is.False);
        Assert.That(RemainingSilence, Is.EqualTo(expected));
        Assert.That(Tick(expected), Is.True);
        Assert.That(IsWaiting, Is.False);
        Assert.That(RemainingSilence, Is.Zero);
        Assert.That(Original, Is.False);
        Assert.That(Tick(1f), Is.False);
    }

    [Test]
    public void ZeroDeltaPreservesTheWholeSilence()
    {
        Complete(12f);
        for (int i = 0; i < 20; i++) Assert.That(Tick(0f), Is.False);
        Assert.That(IsWaiting, Is.True);
        Assert.That(RemainingSilence, Is.EqualTo(12f));
    }

    [Test]
    public void OriginalRequestChangesVariantWithoutStartingSilence()
    {
        Reset(false);
        RequestOriginal();
        RequestOriginal();
        Assert.That(Original, Is.True);
        Assert.That(IsWaiting, Is.False);
        Assert.That(RemainingSilence, Is.Zero);
        Assert.That(Tick(100f), Is.False);
        Assert.That(Original, Is.True);
    }

    [Test]
    public void OriginalRequestDuringSilenceQueuesWithoutShorteningTheGap()
    {
        Complete(12f);
        Assert.That(Tick(3f), Is.False);
        RequestOriginal();
        RequestOriginal();
        Assert.That(Original, Is.False);
        Assert.That(IsWaiting, Is.True);
        Assert.That(RemainingSilence, Is.EqualTo(9f));
        Assert.That(Tick(8f), Is.False);
        Assert.That(Original, Is.False);
        Assert.That(Tick(1f), Is.True);
        Assert.That(Original, Is.True);
    }

    [Test]
    public void RepeatedCompletionPreservesElapsedSilenceAndQueuedRequest()
    {
        Complete(12f);
        Tick(4f);
        RequestOriginal();
        Complete(20f);
        Assert.That(RemainingSilence, Is.EqualTo(8f));
        Assert.That(Tick(8f), Is.True);
        Assert.That(Original, Is.True);
    }

    [Test]
    public void OriginalReturnsToAmbientAfterOneFinishedPlayback()
    {
        Reset(true);
        RequestOriginal();
        Complete(10f);
        Assert.That(Original, Is.False);
        Assert.That(Tick(10f), Is.True);
        Assert.That(Original, Is.False);
        Complete(8f);
        Tick(8f);
        Assert.That(Original, Is.False);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void SceneResetClearsSilenceAndQueuedOriginal(bool playOriginal)
    {
        Complete(20f);
        Tick(2f);
        RequestOriginal();
        Reset(playOriginal);
        Assert.That(Original, Is.EqualTo(playOriginal));
        Assert.That(IsWaiting, Is.False);
        Assert.That(RemainingSilence, Is.Zero);
        Assert.That(Tick(100f), Is.False);
        Complete(8f);
        Tick(8f);
        Assert.That(Original, Is.False, "A request queued before the scene reset must not leak into the next track.");
    }

    [TestCase(-1f)]
    [TestCase(float.NaN)]
    [TestCase(float.PositiveInfinity)]
    [TestCase(float.NegativeInfinity)]
    public void InvalidDeltaDoesNotAdvanceOrPoisonTheGap(float delta)
    {
        Complete(10f);
        Assert.That(Tick(delta), Is.False);
        Assert.That(RemainingSilence, Is.EqualTo(10f));
        Assert.That(IsWaiting, Is.True);
        Assert.That(Tick(10f), Is.True);
        Assert.That(RemainingSilence, Is.Zero);
    }

    [Test]
    public void OversizedFiniteDeltaEndsSilenceOnlyOnce()
    {
        Complete(20f);
        Assert.That(Tick(float.MaxValue), Is.True);
        Assert.That(RemainingSilence, Is.Zero);
        Assert.That(Tick(float.MaxValue), Is.False);
    }

    [TestCase(float.NaN, 8f)]
    [TestCase(float.PositiveInfinity, 20f)]
    [TestCase(float.NegativeInfinity, 8f)]
    public void NonFiniteSilenceCannotCreateAnEndlessWait(float requested, float expected)
    {
        Complete(requested);
        Assert.That(RemainingSilence, Is.EqualTo(expected));
        Assert.That(Tick(expected), Is.True);
        Assert.That(IsWaiting, Is.False);
    }

    [Test]
    public void EntryRestWaitsForTheWholeFadeThenTwoSecondsOfSilence()
    {
        var entry = NewEntry();
        EntryCall(entry, "Begin", 2f);
        Assert.That(EntryProperty<bool>(entry, "WaitingForFade"), Is.True);
        Assert.That(EntryTick(entry, 20f, false), Is.False);
        Assert.That(EntryProperty<float>(entry, "RemainingSilence"), Is.EqualTo(2f));
        Assert.That(EntryTick(entry, 20f, true), Is.False, "The first silent frame starts the clock after the outgoing fade.");
        Assert.That(EntryProperty<bool>(entry, "WaitingForFade"), Is.False);
        Assert.That(EntryTick(entry, 1.9f, true), Is.False);
        Assert.That(EntryProperty<bool>(entry, "IsPending"), Is.True);
        Assert.That(EntryTick(entry, .11f, true), Is.True);
        Assert.That(EntryProperty<bool>(entry, "IsPending"), Is.False);
        Assert.That(EntryTick(entry, 2f, true), Is.False);
    }

    [Test]
    public void EntryRestCancellationClearsBothPhasesAndCanStartFresh()
    {
        var entry = NewEntry();
        EntryCall(entry, "Begin", 2f);
        EntryCall(entry, "Cancel");
        Assert.That(EntryProperty<bool>(entry, "WaitingForFade"), Is.False);
        Assert.That(EntryTick(entry, 100f, true), Is.False);
        EntryCall(entry, "Begin", 2f);
        EntryTick(entry, 1f, true);
        EntryTick(entry, 1f, true);
        EntryCall(entry, "Cancel");
        Assert.That(EntryProperty<bool>(entry, "IsPending"), Is.False);
        Assert.That(EntryProperty<float>(entry, "RemainingSilence"), Is.Zero);
        EntryCall(entry, "Begin", 2f);
        Assert.That(EntryProperty<float>(entry, "RemainingSilence"), Is.EqualTo(2f));
        Assert.That(EntryProperty<bool>(entry, "WaitingForFade"), Is.True);
    }

    [TestCase(0f)]
    [TestCase(-1f)]
    [TestCase(float.NaN)]
    [TestCase(float.PositiveInfinity)]
    [TestCase(float.NegativeInfinity)]
    public void EntryRestDoesNotAdvanceOnInvalidOrPausedDelta(float delta)
    {
        var entry = NewEntry();
        EntryCall(entry, "Begin", 2f);
        EntryTick(entry, .1f, true);
        Assert.That(EntryTick(entry, delta, true), Is.False);
        Assert.That(EntryProperty<float>(entry, "RemainingSilence"), Is.EqualTo(2f));
        Assert.That(EntryTick(entry, 2f, true), Is.True);
    }

    [Test]
    public void EntryRestIsIndependentOfTheEightToTwentySecondTrackGap()
    {
        Complete(12f);
        var entry = NewEntry();
        EntryCall(entry, "Begin", 2f);
        EntryTick(entry, 1f, true);
        Assert.That(EntryTick(entry, 2f, true), Is.True);
        Assert.That(RemainingSilence, Is.EqualTo(12f));
        Assert.That(IsWaiting, Is.True);
    }

    object NewEntry() => Activator.CreateInstance(typeof(SceneBgmController).Assembly.GetType("SceneBgmEntrySilence", true), true);
    T EntryProperty<T>(object entry, string name) => (T)entry.GetType().GetProperty(name).GetValue(entry, null);
    object EntryCall(object entry, string name, params object[] args) => entry.GetType().GetMethod(name).Invoke(entry, args);
    bool EntryTick(object entry, float delta, bool silent) => (bool)EntryCall(entry, "Tick", delta, silent);

    bool Original => Property<bool>("Original");
    bool IsWaiting => Property<bool>("IsWaiting");
    float RemainingSilence => Property<float>("RemainingSilence");

    T Property<T>(string name) => (T)sequenceType.GetProperty(name).GetValue(sequence, null);
    void Reset(bool playOriginal) => Invoke("Reset", playOriginal);
    void RequestOriginal() => Invoke("RequestOriginal");
    void Complete(float silenceSeconds) => Invoke("Complete", silenceSeconds);
    bool Tick(float delta) => (bool)Invoke("Tick", delta);

    object Invoke(string name, params object[] arguments)
    {
        return sequenceType.GetMethod(name, BindingFlags.Instance | BindingFlags.Public).Invoke(sequence, arguments);
    }
}
