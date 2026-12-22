using System;
using Ommy.Prefs;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class AnalyticsTracker
{
    static bool _initialized;

    const string SessionCountKey = "AA_SessionCount";
    const string FailCountKeyPrefix = "AA_FailCount_";
    const string AttemptCountKeyPrefix = "AA_Attempts_";

    public static string SessionId { get; private set; }
    public static float SessionStartTime { get; private set; }
    public static float LevelStartTime { get; private set; }
    /// <summary>Fails on the current night since it was last completed. Survives app restarts.</summary>
    public static int LevelFailCount { get; private set; }
    /// <summary>How many times the current night has been started, this one included.</summary>
    public static int LevelAttempt { get; private set; }
    public static int CurrentLevel { get; private set; }
    public static int CurrentObjectiveIndex { get; private set; }
    public static int HintsUsedThisLevel { get; private set; }
    public static int RevivesThisLevel { get; private set; }
    public static bool IsFirstSession { get; private set; }

    public static string LastAdType { get; set; }
    public static string LastAdPlacement { get; set; }
    public static float LastAdTime { get; set; }

    public static int TotalSessions => PlayerPrefs.GetInt(SessionCountKey, 0);
    public static float TimeSinceSessionStart => Time.realtimeSinceStartup - SessionStartTime;
    public static float TimeSinceLevel => Time.realtimeSinceStartup - LevelStartTime;

    public static void Initialize()
    {
        if (_initialized) return;
        _initialized = true;

        SessionId = Guid.NewGuid().ToString("N").Substring(0, 12);
        SessionStartTime = Time.realtimeSinceStartup;
        IsFirstSession = PlayerPrefs.GetInt(SessionCountKey, 0) == 0;
        PlayerPrefs.SetInt(SessionCountKey, PlayerPrefs.GetInt(SessionCountKey, 0) + 1);
        LevelFailCount = 0;
        CurrentObjectiveIndex = 0;
        LastAdType = "";
        LastAdPlacement = "";
    }

    /// <summary>
    /// The app came back to the foreground. realtimeSinceStartup keeps running while backgrounded
    /// on mobile, so session_end durations count from here rather than from launch.
    /// </summary>
    public static void OnAppForeground()
    {
        SessionStartTime = Time.realtimeSinceStartup;
    }

    public static int GetFailCount(int level) => PlayerPrefs.GetInt(FailCountKeyPrefix + level, 0);

    public static void OnLevelStart(int level)
    {
        CurrentLevel = level;
        LevelStartTime = Time.realtimeSinceStartup;
        CurrentObjectiveIndex = 0;
        HintsUsedThisLevel = 0;
        RevivesThisLevel = 0;
        LevelFailCount = GetFailCount(level);

        LevelAttempt = PlayerPrefs.GetInt(AttemptCountKeyPrefix + level, 0) + 1;
        PlayerPrefs.SetInt(AttemptCountKeyPrefix + level, LevelAttempt);
    }

    public static void OnLevelFailed(int level)
    {
        LevelFailCount = GetFailCount(level) + 1;
        PlayerPrefs.SetInt(FailCountKeyPrefix + level, LevelFailCount);
    }

    /// <summary>A win wipes the night's fail streak, so assist only helps players who are stuck now.</summary>
    public static void OnLevelCompleted(int level)
    {
        PlayerPrefs.DeleteKey(FailCountKeyPrefix + level);
    }

    public static void OnObjectiveCompleted(int objectiveIndex)
    {
        CurrentObjectiveIndex = objectiveIndex + 1;
    }

    public static void OnHintUsed() => HintsUsedThisLevel++;

    public static void OnRevived() => RevivesThisLevel++;

    public static void OnAdShown(string adType, string placement)
    {
        LastAdType = adType;
        LastAdPlacement = placement;
        LastAdTime = Time.realtimeSinceStartup;
    }

    public static string GetCurrentScene()
    {
        return SceneManager.GetActiveScene().name;
    }

    public static int GetOpenLevels()
    {
        return GamePreference.openLevels;
    }

    public static bool HasRemovedAds()
    {
        return PlayerPrefs.GetInt("removeAds", 0) == 1;
    }

    public static bool IsPayer()
    {
        return HasRemovedAds() || PlayerPrefs.GetInt(PrefKeys.UnlockAllLevels, 0) == 1;
    }
}
