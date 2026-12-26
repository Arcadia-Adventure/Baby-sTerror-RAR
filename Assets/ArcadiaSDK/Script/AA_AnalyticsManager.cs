using Ommy.Prefs;
using UnityEngine;
using UnityEngine.Events;

public class AA_AnalyticsManager : MonoBehaviour
{
    private static AA_AnalyticsManager _instance = null;

    static public AA_AnalyticsManager Agent
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType(typeof(AA_AnalyticsManager)) as AA_AnalyticsManager;
                if (_instance == null)
                {
                    GameObject obj = new GameObject("AA_AnalyticsManager");
                    DontDestroyOnLoad(obj);
                    _instance = obj.AddComponent<AA_AnalyticsManager>();
                }
            }
            return _instance;
        }
    }
    void Awake()
    {
        if (_instance == null)
        {
            _instance = this.gameObject.GetComponent<AA_AnalyticsManager>();
            DontDestroyOnLoad(this);
        }
        else
        {
            if (this != _instance)
                Destroy(this.gameObject);
        }
    }

    public UnityEvent<bool> onGameAnalyticsInitialize;
    public UnityEvent<bool> onFirebaseInitialize;
    public void OnEnable()
    {
        InitializeAnalytics();
    }
    public void InitializeAnalytics()
    {
        GameAnalyticsManager.OnInitialize=onGameAnalyticsInitialize;
        FirebaseManager.onInitialize=onFirebaseInitialize;
        GameAnalyticsManager.Initialize();
        FirebaseManager.InitializeFirebase();
    }
    public void GameStartAnalytics(int levelNo)
    {
        FirebaseManager.LogLevelStartEvent(levelNo);
        GameAnalyticsManager.GameStartAnalytics(levelNo);
    }
    /// <param name="failCause">What killed the player, e.g. nanny_hit or pulled_from_hiding.</param>
    public void GameFailAnalytics(int levelNo, string failCause = "unknown")
    {
        FirebaseManager.LogLevelFailEvent(levelNo, LevelEndDetails(
            new Firebase.Analytics.Parameter("fail_cause", failCause ?? "unknown")));
        GameAnalyticsManager.GameFailAnalytics(levelNo);
        GameAnalyticsManager.DesignEvent("level:fail_cause:" + levelNo + ":" + (failCause ?? "unknown"));
    }
    public void GameCompleteAnalytics(int levelNo)
    {
        FirebaseManager.LogLevelCompleteEvent(levelNo, LevelEndDetails());
        GameAnalyticsManager.GameCompleteAnalytics(levelNo);
        SetUserProperties();
    }

    // How the attempt went, sent with both level_fail and level_complete.
    static Firebase.Analytics.Parameter[] LevelEndDetails(params Firebase.Analytics.Parameter[] extra)
    {
        var details = new System.Collections.Generic.List<Firebase.Analytics.Parameter>
        {
            new Firebase.Analytics.Parameter("time_in_level", (int)AnalyticsTracker.TimeSinceLevel),
            new Firebase.Analytics.Parameter("objective_index", AnalyticsTracker.CurrentObjectiveIndex),
            new Firebase.Analytics.Parameter("attempt", AnalyticsTracker.LevelAttempt),
            new Firebase.Analytics.Parameter("fail_count", AnalyticsTracker.LevelFailCount),
            new Firebase.Analytics.Parameter("hints_used", AnalyticsTracker.HintsUsedThisLevel),
            new Firebase.Analytics.Parameter("revived", AnalyticsTracker.RevivesThisLevel)
        };
        details.AddRange(extra);
        return details.ToArray();
    }

    /// <summary>Lets retention and funnels be split by how far and how often someone plays.</summary>
    public void SetUserProperties()
    {
        FirebaseManager.SetUserProperty("max_night_reached", (GamePreference.openLevels + 1).ToString());
        FirebaseManager.SetUserProperty("total_sessions", AnalyticsTracker.TotalSessions.ToString());
        FirebaseManager.SetUserProperty("is_payer", AnalyticsTracker.IsPayer() ? "1" : "0");
    }
    public void CustomEvent(string param, string value)
    {
        FirebaseManager.LogEvent("custom", param, value);
        GameAnalyticsManager.CustomEvent(param, value);
    }

    public void TrackScreenView(string screenName)
    {
        FirebaseManager.LogScreenView(screenName);
        GameAnalyticsManager.DesignEvent("screen:" + screenName);
    }

    public void TrackButtonClick(string buttonName)
    {
        FirebaseManager.LogEvent("button_click", "button", buttonName);
        GameAnalyticsManager.DesignEvent("button:" + buttonName);
    }

    public void TrackLevelSelected(int level, int openLevels)
    {
        FirebaseManager.LogDesignEvent("level_selected",
            new Firebase.Analytics.Parameter("level", level),
            new Firebase.Analytics.Parameter("open_levels", openLevels));
        GameAnalyticsManager.DesignEvent("level_selected:" + level, openLevels);
    }

    public void TrackObjectiveCompleted(int level, int objectiveIndex, string taskType)
    {
        FirebaseManager.LogDesignEvent("objective_completed",
            new Firebase.Analytics.Parameter("level", level),
            new Firebase.Analytics.Parameter("objective_index", objectiveIndex),
            new Firebase.Analytics.Parameter("task_type", taskType),
            new Firebase.Analytics.Parameter("time_in_level", (int)AnalyticsTracker.TimeSinceLevel));
        GameAnalyticsManager.DesignEvent("objective:completed:" + level + ":" + objectiveIndex);
    }

    public void TrackObjectiveStalled(int level, int objectiveIndex, float elapsedSeconds)
    {
        FirebaseManager.LogDesignEvent("objective_stalled",
            new Firebase.Analytics.Parameter("level", level),
            new Firebase.Analytics.Parameter("objective_index", objectiveIndex),
            new Firebase.Analytics.Parameter("stall_seconds", (int)elapsedSeconds));
        GameAnalyticsManager.DesignEvent("objective:stalled:" + level + ":" + objectiveIndex, elapsedSeconds);
    }

    // The fail itself is logged when it happens (GameFailAnalytics), so a retry must not log another.
    public void TrackLevelRetry(int level)
    {
        FirebaseManager.LogDesignEvent("level_retry",
            new Firebase.Analytics.Parameter("level", level),
            new Firebase.Analytics.Parameter("fail_count", AnalyticsTracker.LevelFailCount),
            new Firebase.Analytics.Parameter("attempt", AnalyticsTracker.LevelAttempt));
        GameAnalyticsManager.DesignEvent("level:retry:" + level, AnalyticsTracker.LevelFailCount);
    }

    public void TrackLevelRevive(int level)
    {
        FirebaseManager.LogDesignEvent("level_revive",
            new Firebase.Analytics.Parameter("level", level),
            new Firebase.Analytics.Parameter("objective_index", AnalyticsTracker.CurrentObjectiveIndex),
            new Firebase.Analytics.Parameter("time_in_level", (int)AnalyticsTracker.TimeSinceLevel));
        GameAnalyticsManager.DesignEvent("level:revive:" + level);
    }

    /// <summary>Adaptive help kicked in because the player kept failing this night.</summary>
    public void TrackAssistApplied(int level, int failCount)
    {
        FirebaseManager.LogDesignEvent("assist_applied",
            new Firebase.Analytics.Parameter("level", level),
            new Firebase.Analytics.Parameter("fail_count", failCount));
        GameAnalyticsManager.DesignEvent("level:assist:" + level, failCount);
    }

    public void TrackAutoHint(int level, int objectiveIndex)
    {
        FirebaseManager.LogDesignEvent("auto_hint",
            new Firebase.Analytics.Parameter("level", level),
            new Firebase.Analytics.Parameter("objective_index", objectiveIndex));
        GameAnalyticsManager.DesignEvent("objective:auto_hint:" + level + ":" + objectiveIndex, 1);
    }

    /// <summary>
    /// Rewarded funnel. Stages: offered (the choice was put on screen), accepted (the player asked
    /// for the ad), granted (the ad paid out the reward).
    /// </summary>
    public void TrackRewarded(string stage, string placement)
    {
        FirebaseManager.LogDesignEvent("rewarded_" + stage,
            new Firebase.Analytics.Parameter("placement", placement),
            new Firebase.Analytics.Parameter("level", AnalyticsTracker.CurrentLevel));
        GameAnalyticsManager.DesignEvent("rewarded:" + stage + ":" + placement);
    }

    public void TrackLevelAbandon(int level, string reason)
    {
        FirebaseManager.LogDesignEvent("level_abandon",
            new Firebase.Analytics.Parameter("level", level),
            new Firebase.Analytics.Parameter("reason", reason),
            new Firebase.Analytics.Parameter("objective_index", AnalyticsTracker.CurrentObjectiveIndex),
            new Firebase.Analytics.Parameter("time_in_level", (int)AnalyticsTracker.TimeSinceLevel),
            new Firebase.Analytics.Parameter("fail_count", AnalyticsTracker.LevelFailCount));
        GameAnalyticsManager.DesignEvent("level:abandon:" + level + ":" + reason);
    }

    public void TrackAdEvent(string eventType, string adType, string placement)
    {
        FirebaseManager.LogAdEvent(eventType, adType, placement);
        GameAnalyticsManager.AdTrackingAnalytics(adType, eventType + ":" + placement);
    }

    public void TrackSessionEnd(string reason, string scene)
    {
        float duration = AnalyticsTracker.TimeSinceSessionStart;
        FirebaseManager.LogSessionEnd(reason, scene, duration);
        GameAnalyticsManager.DesignEvent("session:end:" + reason, duration);
    }
}
