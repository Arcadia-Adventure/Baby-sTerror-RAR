using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Guards the v43 retention changes: remote config defaults, the per-night fail streak behind
/// adaptive assist, and the Nanny speed scale it applies.
/// Run from Window > General > Test Runner (EditMode).
/// </summary>
public class RetentionTests
{
    // Far past any real night, so the tests never touch a player's real progress keys.
    const int TestLevel = 9001;

    [TearDown]
    public void ClearTestKeys()
    {
        PlayerPrefs.DeleteKey("AA_FailCount_" + TestLevel);
        PlayerPrefs.DeleteKey("AA_Attempts_" + TestLevel);
    }

    [Test]
    public void GameSettings_Defaults_AreTheRetentionVariant()
    {
        var settings = new GameRemoteSettings();

        Assert.IsFalse(settings.replay_ad, "Replay should no longer force an ad.");
        Assert.IsFalse(settings.interstitial_on_pause, "Pause should no longer show an interstitial.");
        Assert.IsTrue(settings.revive_enabled);
        Assert.AreEqual(1, settings.revives_per_night);
        Assert.Greater(settings.revive_countdown, 0);
        Assert.AreEqual(2, settings.assist_after_fails);
        Assert.AreEqual(0.9f, settings.assist_speed_mult, 0.0001f);
        Assert.AreEqual(0, settings.auto_next_seconds, "Auto-next stays off until it's tested.");
        Assert.IsTrue(settings.play_opens_next_night);
        Assert.AreEqual(45, settings.auto_hint_seconds);
        Assert.AreEqual(1, settings.auto_hint_until_night);
    }

    [TestCase(1, 44f, 45, 1, false)]
    [TestCase(1, 45f, 45, 1, true)]
    [TestCase(2, 60f, 45, 1, false)]
    [TestCase(1, 999f, 0, 1, false)]
    public void AutoHint_IsDue_OnlyOnEarlyNightsAfterTheWait(int night, float seconds, int wait, int untilNight, bool expected)
    {
        var settings = new GameRemoteSettings { auto_hint_seconds = wait, auto_hint_until_night = untilNight };
        Assert.AreEqual(expected, HintManager.IsAutoHintDue(night, seconds, settings));
    }

    [Test]
    public void GameSettings_PartialConsoleJson_KeepsDefaultsForMissingKeys()
    {
        // FirebaseManager overwrites a copy of the defaults, so the console JSON only needs the
        // keys an experiment changes.
        var settings = new GameRemoteSettings();
        JsonUtility.FromJsonOverwrite("{\"replay_ad\":true,\"assist_after_fails\":3}", settings);

        Assert.IsTrue(settings.replay_ad);
        Assert.AreEqual(3, settings.assist_after_fails);
        Assert.IsTrue(settings.revive_enabled, "A key left out of the JSON must keep its default.");
        Assert.IsTrue(settings.require_internet);
        Assert.AreEqual(1, settings.rate_us_level);
    }

    [Test]
    public void FailStreak_SurvivesLevelRestarts_AndClearsOnWin()
    {
        AnalyticsTracker.OnLevelStart(TestLevel);
        Assert.AreEqual(0, AnalyticsTracker.LevelFailCount);
        Assert.AreEqual(1, AnalyticsTracker.LevelAttempt);

        AnalyticsTracker.OnLevelFailed(TestLevel);
        AnalyticsTracker.OnLevelStart(TestLevel);
        AnalyticsTracker.OnLevelFailed(TestLevel);
        Assert.AreEqual(2, AnalyticsTracker.GetFailCount(TestLevel));

        // A reload (Replay) must not reset the streak, or assist could never trigger.
        AnalyticsTracker.OnLevelStart(TestLevel);
        Assert.AreEqual(2, AnalyticsTracker.LevelFailCount);
        Assert.AreEqual(3, AnalyticsTracker.LevelAttempt);

        AnalyticsTracker.OnLevelCompleted(TestLevel);
        Assert.AreEqual(0, AnalyticsTracker.GetFailCount(TestLevel));
    }

    [Test]
    public void FailStreak_ResetsPerLevelCounters_OnStart()
    {
        AnalyticsTracker.OnLevelStart(TestLevel);
        AnalyticsTracker.OnHintUsed();
        AnalyticsTracker.OnRevived();
        AnalyticsTracker.OnObjectiveCompleted(1);

        AnalyticsTracker.OnLevelStart(TestLevel);
        Assert.AreEqual(0, AnalyticsTracker.HintsUsedThisLevel);
        Assert.AreEqual(0, AnalyticsTracker.RevivesThisLevel);
        Assert.AreEqual(0, AnalyticsTracker.CurrentObjectiveIndex);
    }

    [TestCase(0, 2, false)]
    [TestCase(1, 2, false)]
    [TestCase(2, 2, true)]
    [TestCase(5, 2, true)]
    [TestCase(9, 0, false)]
    [TestCase(9, -1, false)]
    public void Assist_StartsAtTheFailThreshold(int fails, int threshold, bool expected)
    {
        Assert.AreEqual(expected, GamePlayManager.ShouldAssist(fails, threshold));
    }

    [TestCase(0.9f, 0.9f)]
    [TestCase(1.5f, 1f)]
    [TestCase(0.1f, 0.5f)]
    public void Assist_SpeedScale_IsClamped(float remote, float expected)
    {
        Assert.AreEqual(expected, GamePlayManager.AssistSpeedScale(remote), 0.0001f);
    }

    [Test]
    public void Nanny_SpeedScale_AppliesToConfigureAndRetune()
    {
        var go = new GameObject("NannyUnderTest");
        // Inactive, so Retune skips the NavMeshAgent refresh (Awake never runs in EditMode).
        go.SetActive(false);
        try
        {
            var nanny = go.AddComponent<NannyStateManager>();
            nanny.SpeedScale = 0.9f;

            nanny.Configure(new NannyModule { patrolSpeed = 1f, chaseSpeed = 3f }, Array.Empty<Transform>());
            AssertSpeeds(nanny, patrol: 0.9f, chase: 2.7f);

            nanny.Retune(new NannyRetune { changeSpeeds = true, patrolSpeed = 2f, chaseSpeed = 4f });
            AssertSpeeds(nanny, patrol: 1.8f, chase: 3.6f);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    static void AssertSpeeds(NannyStateManager nanny, float patrol, float chase)
    {
        var so = new SerializedObject(nanny);
        Assert.AreEqual(patrol, so.FindProperty("patrolSpeed").floatValue, 0.0001f, "patrolSpeed");
        Assert.AreEqual(chase, so.FindProperty("chaseSpeed").floatValue, 0.0001f, "chaseSpeed");
    }
}
