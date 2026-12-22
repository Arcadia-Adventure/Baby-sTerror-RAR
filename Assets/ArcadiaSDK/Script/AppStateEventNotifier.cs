using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum AppState
{
    Foreground,
    Background
}

public class AppStateEventNotifier : MonoBehaviour
{
    public static event Action<AppState> AppStateChanged;
    private static AppStateEventNotifier _instance;
    
    public static AppStateEventNotifier Instance
    {
        get
        {
            if (_instance == null)
            {
                GameObject go = new GameObject("AppStateEventNotifier");
                _instance = go.AddComponent<AppStateEventNotifier>();
                DontDestroyOnLoad(go);
            }
            return _instance;
        }
    }
    
    void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else if (_instance != this)
        {
            Destroy(gameObject);
        }
    }
    
    // Focus and pause both fire for the same trip to the background, so only state changes count.
    bool _inBackground;
    // Set when focus was lost to a full-screen ad, so its return isn't treated as a new session.
    bool _backgroundedByAd;

    void OnApplicationFocus(bool hasFocus) => SetBackground(!hasFocus, hasFocus ? "app_foreground" : "backgrounded");

    void OnApplicationPause(bool pauseStatus) => SetBackground(pauseStatus, pauseStatus ? "paused" : "app_foreground");

    void SetBackground(bool background, string reason)
    {
        if (background == _inBackground)
            return;
        _inBackground = background;

        if (background)
        {
            // An interstitial or rewarded ad covers the game and takes focus, but the player
            // never left: no session_end, and no app-open ad when it closes.
            _backgroundedByAd = ArcadiaSdkManager.IsShowingFullScreenAd;
            if (_backgroundedByAd)
                return;

            AppStateChanged?.Invoke(AppState.Background);
            AA_AnalyticsManager.Agent?.TrackSessionEnd(reason, SceneManager.GetActiveScene().name);
        }
        else
        {
            if (_backgroundedByAd)
            {
                _backgroundedByAd = false;
                return;
            }

            AnalyticsTracker.OnAppForeground();
            AppStateChanged?.Invoke(AppState.Foreground);
            AA_AnalyticsManager.Agent?.TrackScreenView(reason);
        }
    }
}