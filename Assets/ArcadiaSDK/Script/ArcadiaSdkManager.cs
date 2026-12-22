using System.Collections.Generic;
using System.Collections;
using UnityEngine;
using System;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class ArcadiaSdkManager : MonoBehaviour
{
    //============================== Variables_Region ============================== 
    #region Variables_Region
    private static ArcadiaSdkManager _instance = null;
    public enum RewardedPlacementName
    {
        DoubleCoin = 0, ExtraCoin = 1, Claim = 2, UnlockItem = 3, UnlockLevel = 4, SkipLevel = 5, ReviveHealth = 6, ReviveTime = 7, BonusLevel = 8, Retry = 9
    }
    public enum InterstitialPlacementName
    {
        LevelComplete, LevelFail, SelectionScreen, BackButton, HomeButton, PauseButton
    }
    public enum Audience
    {
        General,
        Mature,
        Child,
        Teen,
        None
    }

    [Header("[v25.7.13]")]
    public int initializationDelay = 2;
    public bool removeAds = false;
    public bool useTestIDs;
    public bool preCache = false;
    public int adLoadTimeout = 8;
    public bool showAvaiableUpdateInStart = true;
    [SerializeField]
    private bool InternetRequired = true;

    [Header("Banner")]
    public bool showBannerInStart = false;
    public AdPosition bannerAdPosition = AdPosition.Top;
    public BannerType bannerType = BannerType.AdoptiveBanner;
    [Header("MRec Banner")]
    public AdPosition mRecBannerAdPosition = AdPosition.BottomRight;
    public BannerType mRecBannerType = BannerType.MediumRectangle;
    [Header("Ads Setting")]
    public Audience audience;
    public GameObject loadingScreen;
    Text loadingText;
    private static GameIDs gameids = new GameIDs();

    [Space(20)]
    public static IDs myGameIds = new IDs();
    [Space(20)]
    [SerializeField]
    private IDs Ids = myGameIds;
    [Space(10)]
    [Header("-------- Enable/Disable Logs --------")]
    public bool enableLogs = false;
    private Action<int> rewardedCallBack;
    
    private IAdsManager adsManager;
    
    // App Open Ad Best Practices (per AdMob documentation)
    private DateTime _appOpenAdLoadTime;
    private DateTime _lastFullScreenAdShownTime = DateTime.MinValue;
    private const int APP_OPEN_AD_EXPIRATION_HOURS = 4; // AdMob docs: 4-hour timeout
    private const int COOLDOWN_AFTER_FULLSCREEN_AD_SECONDS = 5; // Prevent back-to-back ads
    private bool _isBannerVisible = false; // Track banner visibility
    private bool _wasBannerVisibleBeforeAppOpen = false; // Restore banner after App Open Ad
    private bool _interstitialLoading;
    private int _interstitialRequests;
    private int _interstitialsShownThisSession;
    private bool _rewardedLoading;
    private bool _rewardedRewardGranted;
    private Action _pendingRewardedFail;
    private Coroutine _showInterstitialCoroutine;
    private Coroutine _showRewardedCoroutine;
    #endregion

    //============================== Singleton_Region ============================== 
    #region Singleton_Region
    static public ArcadiaSdkManager Agent
    {
        get
        {
            return _instance;
        }
    }
    void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            DontDestroyOnLoad(this);
            SeedRemoteConfigDefaults();
        }
        else
        {
            if (this != _instance)
                Destroy(this.gameObject);
        }
    }

    void SeedRemoteConfigDefaults()
    {
        FirebaseManager.SetRemoteConfigDefaults(
            new AdsRemoteSettings { precache = preCache, ad_load_timeout = adLoadTimeout },
            new GameRemoteSettings
            {
                require_internet = InternetRequired,
                show_update_on_start = showAvaiableUpdateInStart
            });
    }
    #endregion
    
    public void SetLog(bool value)
    {
        PlayerPrefs.SetInt(nameof(enableLogs), value ? 1 : 0);
        enableLogs = value;
    }
    public bool GetLog()
    {
        enableLogs = (PlayerPrefs.GetInt(nameof(enableLogs), enableLogs ? 1 : 0) == 1) ? true : false;
        return enableLogs;
    }
    
    //================================ Start_Region ================================
    #region Start_Region

    void Start()
    {
        removeAds = PlayerPrefs.GetInt(nameof(removeAds), 0) == 1;
        if (loadingText == null) loadingText = GetComponentInChildren<Text>(true);
        StartCoroutine(ApplyGameSettingsAfterRemoteConfig());
        StartCoroutine(InitializeAdsManager());
    }

    IEnumerator ApplyGameSettingsAfterRemoteConfig()
    {
        yield return FirebaseManager.WaitForRemoteConfig();
        InternetCheckerInit();
        if (FirebaseManager.GameSettings.show_update_on_start)
            ShowAvailbleUpdate();
    }
    
    private IEnumerator InitializeAdsManager()
    {
        // Initialize AppStateEventNotifier
        if (AppStateEventNotifier.Instance != null)
        {
            AppStateEventNotifier.Instance.gameObject.SetActive(true);
        }
        
        // Try to find an active ads manager
        adsManager = FindAdsManager();
        
        if (adsManager == null)
        {
            Debug.LogError("No ads manager found! Please ensure either AppLovinAdsManager or AdMobAdsManager is active in the scene.");
            yield break;
        }
        
        yield return FirebaseManager.WaitForRemoteConfig();
        // Initialize the ads manager
        string sdkKey = GetSdkKey();
        adsManager.OnAdsInitialized+=LoadAds;
        adsManager.OnAdFailedToLoad += OnAdFailedToLoad;
        adsManager.OnAdShown += OnAdShown;
        adsManager.OnAdClosed += OnAdClosed;
        adsManager.OnAdLoaded += OnAdLoaded;
        adsManager.Initialize(sdkKey, enableLogs);

        yield return new WaitForSeconds(initializationDelay);
        // Subscribe to events
        LoadNextScene();
    }
    
    private IAdsManager FindAdsManager()
    {
#if UNITY_APPLOVIN
        // Try AppLovin first
        if (AppLovinAdsManager.Instance != null)
        {
            return AppLovinAdsManager.Instance;
        }
        else
        {
            //Create AppLovinAdsManager if not found
            GameObject applovinManagerObj = new ("AppLovinAdsManager");
            AppLovinAdsManager applovinManager = applovinManagerObj.AddComponent<AppLovinAdsManager>();
            DontDestroyOnLoad(applovinManagerObj);
        }
#endif

#if UNITY_ADMOB
        // Try AdMob
        if (AdMobAdsManager.Instance != null)
        {
            return AdMobAdsManager.Instance;
        }
        else
        {
            //Create AdMobAdsManager if not found
            GameObject admobManagerObj = new ("AdMobAdsManager");
            AdMobAdsManager admobManager = admobManagerObj.AddComponent<AdMobAdsManager>();
            DontDestroyOnLoad(admobManagerObj);
        }
#endif

        // If no ads manager is found, return null
        Debug.LogWarning("No ads manager found. Please ensure either AppLovin or AdMob SDK is properly imported and configured.");
        return null;
    }
    
    private string GetSdkKey()
    {
        // Return appropriate SDK key based on which ads manager is being used
#if UNITY_APPLOVIN
        if (adsManager is AppLovinAdsManager)
        {
            return myGameIds.appLovinSdkKey;
        }
#elif UNITY_ADMOB
        if (adsManager is AdMobAdsManager)
        {
            return myGameIds.admobAppId;
        }
#endif
        
        return "";
    }
    
    public void LoadNextScene()
    {
        SceneManager.LoadSceneAsync(SceneManager.GetActiveScene().buildIndex+1);
    }
    
    public void OnRemoveAds()
    {
        removeAds = true;
        PlayerPrefs.SetInt(nameof(removeAds), 1);
        if (adsManager != null)
        {
            adsManager.DestroyBanner(myGameIds.bannerAdId);
            adsManager.DestroyMRec(myGameIds.mrecAdId);
        }
    }

    public void LoadAds()
    {
        if (adsManager == null || !adsManager.IsInitialized)
        {
            Debug.LogWarning("Ads manager not initialized. Cannot load ads.");
            return;
        }

        AdsRemoteSettings ads = FirebaseManager.AdsSettings;
        
        if (ads.precache)
        {
            PrepareRewarded();
            PrepareInterstitial();
        }
        
        // App Open stays cached so resume can show without waiting
        if (ads.app_open && !removeAds && myGameIds.appOpenAdId.Length > 1)
        {
            adsManager.LoadAppOpen(myGameIds.appOpenAdId);
            AppStateEventNotifier.AppStateChanged -= OnAppStateChanged;
            AppStateEventNotifier.AppStateChanged += OnAppStateChanged;
        }
        
        // Load and show banner ads
        if (ads.banner && !removeAds && myGameIds.bannerAdId.Length > 1)
        {
            if (ads.precache)
                adsManager.LoadBanner(myGameIds.bannerAdId, ConvertAdPosition(bannerAdPosition));
            if (showBannerInStart)
                ShowBanner();
        }
        
        // Load MRec ads
        if (ads.precache && !removeAds && myGameIds.mrecAdId.Length > 1)
        {
            adsManager.LoadMRec(myGameIds.mrecAdId, ConvertAdPosition(mRecBannerAdPosition));
        }
    }
    
    private BannerPosition ConvertAdPosition(AdPosition adPosition)
    {
        switch (adPosition)
        {
            case AdPosition.Top:
                return BannerPosition.Top;
            case AdPosition.Bottom:
                return BannerPosition.Bottom;
            case AdPosition.TopLeft:
                return BannerPosition.TopLeft;
            case AdPosition.TopRight:
                return BannerPosition.TopRight;
            case AdPosition.BottomLeft:
                return BannerPosition.BottomLeft;
            case AdPosition.BottomRight:
                return BannerPosition.BottomRight;
            case AdPosition.Center:
                return BannerPosition.Center;
            default:
                return BannerPosition.Bottom;
        }
    }
    
    public void OnAppStateChanged(AppState state)
    {
        ArcadiaSdkManager.PrintStatus("App State is " + state);
        
        if (removeAds || adsManager == null || !FirebaseManager.AdsSettings.app_open)
        {
            return;
        }
        
        if (state == AppState.Foreground)
        {
            // Check if ad unit ID is valid
            if (string.IsNullOrEmpty(myGameIds.appOpenAdId) || myGameIds.appOpenAdId.Length <= 1)
            {
                return;
            }
            
            // Check if we recently showed a fullscreen ad (prevents back-to-back ads)
            TimeSpan timeSinceLastAd = DateTime.Now - _lastFullScreenAdShownTime;
            if (timeSinceLastAd.TotalSeconds < COOLDOWN_AFTER_FULLSCREEN_AD_SECONDS)
            {
                PrintStatus($"App Open Ad skipped - fullscreen ad shown {timeSinceLastAd.TotalSeconds:F1}s ago");
                return;
            }
            
            // Check if ad is available and not expired (4-hour timeout per AdMob docs)
            if (!IsAppOpenAdAvailable())
            {
                PrintStatus("App Open Ad not available or expired - reloading");
                adsManager.LoadAppOpen(myGameIds.appOpenAdId);
                return;
            }
            
            // Hide banner before showing App Open Ad to prevent overlap
            _wasBannerVisibleBeforeAppOpen = _isBannerVisible;
            if (_isBannerVisible)
            {
                adsManager.HideBanner(myGameIds.bannerAdId);
                PrintStatus("Banner hidden before App Open Ad");
            }
            
            SetShowingFullScreenAd(true);
            adsManager.ShowAppOpen(myGameIds.appOpenAdId, onFail: () => SetShowingFullScreenAd(false));
        }
    }
    
    /// <summary>
    /// Checks if the App Open Ad is available and not expired.
    /// Per AdMob documentation, App Open Ads have a 4-hour timeout.
    /// </summary>
    private bool IsAppOpenAdAvailable()
    {
        if (adsManager == null || !adsManager.IsAppOpenLoaded(myGameIds.appOpenAdId))
        {
            return false;
        }
        
        // Check 4-hour expiration (AdMob documentation requirement)
        TimeSpan timeSinceLoad = DateTime.Now - _appOpenAdLoadTime;
        bool isExpired = timeSinceLoad.TotalHours >= APP_OPEN_AD_EXPIRATION_HOURS;
        
        if (isExpired)
        {
            PrintStatus($"App Open Ad expired after {timeSinceLoad.TotalHours:F1} hours");
        }
        
        return !isExpired;
    }
    
    // Banner Methods
    public void ShowBanner()
    {
        if (removeAds || adsManager == null || !FirebaseManager.AdsSettings.banner) return;
        if (!adsManager.IsBannerLoaded(myGameIds.bannerAdId) && myGameIds.bannerAdId.Length > 1)
            adsManager.LoadBanner(myGameIds.bannerAdId, ConvertAdPosition(bannerAdPosition));
        adsManager.ShowBanner(myGameIds.bannerAdId);
        _isBannerVisible = true;
    }

    // The native banner survives scene loads, so a screen with banners off has to hide it.
    public void ShowBanner(BannerScreen screen)
    {
        if (IsBannerEnabledOn(screen))
            ShowBanner();
        else
            HideBanner();
    }

    bool IsBannerEnabledOn(BannerScreen screen)
    {
        AdsRemoteSettings ads = FirebaseManager.AdsSettings;
        return screen switch
        {
            BannerScreen.MainMenu => ads.banner_main_menu,
            BannerScreen.LevelSelect => ads.banner_level_select,
            BannerScreen.Gameplay => ads.banner_gameplay,
            _ => true
        };
    }
    
    public void HideBanner()
    {
        if (adsManager == null) return;
        adsManager.HideBanner(myGameIds.bannerAdId);
        _isBannerVisible = false;
    }
    
    public void DestroyBannerAd()
    {
        if (adsManager == null) return;
        adsManager.DestroyBanner(myGameIds.bannerAdId);
        _isBannerVisible = false;
    }
    
    // MRec Methods
    public void ShowMRecBanner()
    {
        if (removeAds || adsManager == null) return;
        adsManager.ShowMRec(myGameIds.mrecAdId);
    }
    
    public void HideMRecBanner()
    {
        if (adsManager == null) return;
        adsManager.HideMRec(myGameIds.mrecAdId);
    }
    
    public void DestroyMRecBannerAd()
    {
        if (adsManager == null) return;
        adsManager.DestroyMRec(myGameIds.mrecAdId);
    }
    
    // Interstitial Methods
    public void PrepareInterstitial()
    {
        if (removeAds || adsManager == null || !adsManager.IsInitialized) return;
        if (!FirebaseManager.AdsSettings.interstitial) return;
        if (string.IsNullOrEmpty(myGameIds.interstitialAdId) || myGameIds.interstitialAdId.Length <= 1) return;
        if (adsManager.IsInterstitialLoaded(myGameIds.interstitialAdId) || _interstitialLoading) return;

        _interstitialLoading = true;
        PrintStatus("Preparing interstitial ad");
        adsManager.LoadInterstitial(myGameIds.interstitialAdId);
    }

    public void ShowInterstitialAd(int timer, Action successCallBack = null, Action failCallBack = null)
    {
        if (SkipInterstitial(successCallBack)) return;
        PrepareInterstitial();
        StartCoroutine(ShowAdWithDelay(ShowInterstitialNow, successCallBack, failCallBack, timer));
    }
    
    public void ShowInterstitialAd(Action successCallBack = null, Action failCallBack = null)
    {
        if (SkipInterstitial(successCallBack)) return;
        ShowInterstitialNow(successCallBack, failCallBack);
    }

    bool SkipInterstitial(Action successCallBack)
    {
        if (!ShouldSkipInterstitial()) return false;
        ShowLoadingScreen(false);
        successCallBack?.Invoke();
        return true;
    }

    // Counts toward interstitial_every_n, so call it once per show request.
    bool ShouldSkipInterstitial()
    {
        AdsRemoteSettings ads = FirebaseManager.AdsSettings;
        if (removeAds || adsManager == null || !ads.interstitial) return true;

        string capReason = null;
        if (CurrentLevel < ads.interstitial_start_level)
            capReason = $"level {CurrentLevel} is below start level {ads.interstitial_start_level}";
        else if (ads.interstitial_max_per_session > 0 && _interstitialsShownThisSession >= ads.interstitial_max_per_session)
            capReason = $"session max of {ads.interstitial_max_per_session} reached";
        else if ((DateTime.Now - _lastFullScreenAdShownTime).TotalSeconds < ads.interstitial_cooldown)
            capReason = $"{ads.interstitial_cooldown}s cooldown not over";
        else if (++_interstitialRequests % Mathf.Max(1, ads.interstitial_every_n) != 0)
            capReason = $"request {_interstitialRequests} is not on the every-{ads.interstitial_every_n} step";

        if (capReason == null) return false;
        PrintStatus("Interstitial skipped: " + capReason);
        return true;
    }

    void ShowInterstitialNow(Action successCallBack, Action failCallBack)
    {
        if (CurrentAdPlacement == "unknown") CurrentAdPlacement = "interstitial_generic";
        if (_showInterstitialCoroutine != null)
            StopCoroutine(_showInterstitialCoroutine);
        _showInterstitialCoroutine = StartCoroutine(ShowInterstitialWhenReady(successCallBack, failCallBack));
    }

    IEnumerator ShowInterstitialWhenReady(Action successCallBack, Action failCallBack)
    {
        string adUnitId = myGameIds.interstitialAdId;
        if (!adsManager.IsInterstitialLoaded(adUnitId))
        {
            PrepareInterstitial();
            ShowLoadingScreen(true);
            yield return WaitForAdReady(() => adsManager.IsInterstitialLoaded(adUnitId), () => _interstitialLoading);
        }

        if (adsManager != null && adsManager.IsInterstitialLoaded(adUnitId))
        {
            SetShowingFullScreenAd(true);
            adsManager.ShowInterstitial(adUnitId, successCallBack, () =>
            {
                SetShowingFullScreenAd(false);
                ShowLoadingScreen(false);
                failCallBack?.Invoke();
            });
        }
        else
        {
            ShowLoadingScreen(false);
            failCallBack?.Invoke();
        }
    }
    
    // Rewarded Methods
    public void PrepareRewarded()
    {
        if (adsManager == null || !adsManager.IsInitialized) return;
        if (!FirebaseManager.AdsSettings.rewarded) return;
        if (string.IsNullOrEmpty(myGameIds.rewardedVideoAdId) || myGameIds.rewardedVideoAdId.Length <= 1) return;
        if (adsManager.IsRewardedLoaded(myGameIds.rewardedVideoAdId) || _rewardedLoading) return;

        _rewardedLoading = true;
        PrintStatus("Preparing rewarded ad");
        adsManager.LoadRewarded(myGameIds.rewardedVideoAdId);
    }

    public void ShowRewardedAd(int timer, Action<int> successCallBack = null, Action failCallBack = null)
    {
        PrepareRewarded();
        StartCoroutine(ShowAdWithDelay(ShowRewardedAd, successCallBack, failCallBack, timer));
    }
    
    public void ShowRewardedAd(Action<int> successCallBack = null, Action failCallBack = null)
    {
        if (adsManager == null || !FirebaseManager.AdsSettings.rewarded)
        {
            ShowLoadingScreen(false);
            failCallBack?.Invoke();
            return;
        }

        if (CurrentAdPlacement == "unknown") CurrentAdPlacement = "rewarded_generic";
        AA_AnalyticsManager.Agent.TrackRewarded("accepted", CurrentAdPlacement);
        if (_showRewardedCoroutine != null)
            StopCoroutine(_showRewardedCoroutine);
        _showRewardedCoroutine = StartCoroutine(ShowRewardedWhenReady(successCallBack, failCallBack));
    }

    IEnumerator ShowRewardedWhenReady(Action<int> successCallBack, Action failCallBack)
    {
        string adUnitId = myGameIds.rewardedVideoAdId;
        if (!adsManager.IsRewardedLoaded(adUnitId))
        {
            PrepareRewarded();
            ShowLoadingScreen(true);
            yield return WaitForAdReady(() => adsManager.IsRewardedLoaded(adUnitId), () => _rewardedLoading);
        }

        if (adsManager != null && adsManager.IsRewardedLoaded(adUnitId))
        {
            _rewardedRewardGranted = false;
            _pendingRewardedFail = failCallBack;
            string placement = CurrentAdPlacement;
            SetShowingFullScreenAd(true);
            adsManager.ShowRewarded(adUnitId, reward =>
            {
                _rewardedRewardGranted = true;
                _pendingRewardedFail = null;
                AA_AnalyticsManager.Agent.TrackRewarded("granted", placement);
                successCallBack?.Invoke(reward);
            }, () =>
            {
                SetShowingFullScreenAd(false);
                _pendingRewardedFail = null;
                ShowLoadingScreen(false);
                failCallBack?.Invoke();
            });
        }
        else
        {
            ShowLoadingScreen(false);
            failCallBack?.Invoke();
        }
    }

    IEnumerator WaitForAdReady(Func<bool> isLoaded, Func<bool> isLoading)
    {
        float timeout = GetAdLoadTimeout();
        float elapsed = 0f;
        while (elapsed < timeout)
        {
            if (isLoaded())
                yield break;
            if (!isLoading())
                yield break;
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    float GetAdLoadTimeout()
    {
        int remoteTimeout = FirebaseManager.AdsSettings.ad_load_timeout;
        if (remoteTimeout > 0)
            return remoteTimeout;
        return Mathf.Max(1, adLoadTimeout);
    }
    
    private IEnumerator ShowAdWithDelay(Action<Action, Action> AD, Action successCallBack = null, Action failCallBack = null, int timer = 0)
    {
        ShowLoadingScreen(true);
        while (timer > 0)
        {
            UpdateLoadingText($"Loading ad... \n{timer}s left.");
            yield return new WaitForSecondsRealtime(1);
            timer--;
        }
        AD.Invoke(successCallBack, failCallBack);
    }
    
    private IEnumerator ShowAdWithDelay(Action<Action<int>, Action> AD, Action<int> successCallBack = null, Action failCallBack = null, int timer = 0)
    {
        ShowLoadingScreen(true);
        while (timer > 0)
        {
            UpdateLoadingText($"Loading ad... \n{timer}s left.");
            yield return new WaitForSecondsRealtime(1);
            timer--;
        }
        AD.Invoke(successCallBack, failCallBack);
    }
    
    private void UpdateLoadingText(string text)
    {
        if (loadingText != null)
        {
            loadingText.text = text;
        }
    }
    
    public void ShowLoadingScreen(bool active)
    {
        if (loadingScreen == null) return;
        loadingScreen.SetActive(active);
    }
    
    // Ad Event Handlers
    private void OnAdLoaded(string adUnitId)
    {
        PrintStatus($"Ad loaded: {adUnitId}");
        if (adUnitId == myGameIds.interstitialAdId)
            _interstitialLoading = false;
        else if (adUnitId == myGameIds.rewardedVideoAdId)
            _rewardedLoading = false;
        
        // Track when app open ad was loaded for 4-hour expiration check
        if (adUnitId == myGameIds.appOpenAdId)
        {
            _appOpenAdLoadTime = DateTime.Now;
            PrintStatus($"App Open Ad load time recorded: {_appOpenAdLoadTime}");
        }
    }
    
    private void OnAdFailedToLoad(string adUnitId, string error)
    {
        PrintStatus($"Ad failed to load: {adUnitId}, Error: {error}");
        if (adUnitId == myGameIds.interstitialAdId)
            _interstitialLoading = false;
        else if (adUnitId == myGameIds.rewardedVideoAdId)
            _rewardedLoading = false;
        string adType = ResolveAdType(adUnitId);
        AA_AnalyticsManager.Agent.TrackAdEvent("failed", adType, CurrentAdPlacement);
    }
    
    private void OnAdShown(string adUnitId)
    {
        PrintStatus($"Ad shown: {adUnitId}");
        ShowLoadingScreen(false);
        if (adUnitId == myGameIds.interstitialAdId)
            _interstitialsShownThisSession++;
        string adType = ResolveAdType(adUnitId);
        AA_AnalyticsManager.Agent.TrackAdEvent("shown", adType, CurrentAdPlacement);
        AnalyticsTracker.OnAdShown(adType, CurrentAdPlacement);
    }
    
    private void OnAdClosed(string adUnitId)
    {
        PrintStatus($"Ad closed: {adUnitId}");
        ShowLoadingScreen(false);
        string adType = ResolveAdType(adUnitId);
        AA_AnalyticsManager.Agent.TrackAdEvent("closed", adType, CurrentAdPlacement);
        
        // Track when fullscreen ads are closed to prevent back-to-back ads
        // This is when the app returns to foreground, so we start cooldown here
        if (adUnitId == myGameIds.interstitialAdId || 
            adUnitId == myGameIds.rewardedVideoAdId ||
            adUnitId == myGameIds.appOpenAdId)
        {
            SetShowingFullScreenAd(false);
            _lastFullScreenAdShownTime = DateTime.Now;
            PrintStatus($"Fullscreen ad close time recorded: {_lastFullScreenAdShownTime}");
        }
        
        AdsRemoteSettings ads = FirebaseManager.AdsSettings;

        if (adUnitId == myGameIds.interstitialAdId)
        {
            if (ads.precache)
                PrepareInterstitial();
        }
        else if (adUnitId == myGameIds.rewardedVideoAdId)
        {
            if (!_rewardedRewardGranted)
            {
                Action fail = _pendingRewardedFail;
                _pendingRewardedFail = null;
                fail?.Invoke();
            }
            if (ads.precache)
                PrepareRewarded();
        }
        else if (adUnitId == myGameIds.appOpenAdId)
        {
            if (ads.app_open)
                adsManager.LoadAppOpen(myGameIds.appOpenAdId);
            
            // Restore banner if it was visible before App Open Ad
            if (_wasBannerVisibleBeforeAppOpen && !removeAds && ads.banner)
            {
                adsManager.ShowBanner(myGameIds.bannerAdId);
                PrintStatus("Banner restored after App Open Ad");
            }
            _wasBannerVisibleBeforeAppOpen = false;
        }
    }
    
    public static string ResolveAdType(string adUnitId)
    {
        if (adUnitId == myGameIds.bannerAdId) return "banner";
        if (adUnitId == myGameIds.interstitialAdId) return "interstitial";
        if (adUnitId == myGameIds.rewardedVideoAdId) return "rewarded";
        if (adUnitId == myGameIds.appOpenAdId) return "app_open";
        if (adUnitId == myGameIds.mrecAdId) return "mrec";
        return "unknown";
    }

    public static string CurrentAdPlacement { get; set; } = "unknown";
    public static int CurrentLevel { get; set; }

    // Set just before an interstitial, rewarded or app open ad is asked to show and cleared when it
    // closes, so the focus loss it causes isn't mistaken for the player leaving the app. Capped in
    // case a close callback never arrives.
    static float _fullScreenAdStartedAt = -1f;
    const float FullScreenAdMaxSeconds = 120f;

    public static bool IsShowingFullScreenAd =>
        _fullScreenAdStartedAt >= 0f && Time.realtimeSinceStartup - _fullScreenAdStartedAt < FullScreenAdMaxSeconds;

    static void SetShowingFullScreenAd(bool showing) =>
        _fullScreenAdStartedAt = showing ? Time.realtimeSinceStartup : -1f;

    /// <summary>A rewarded ad is loaded and allowed, so an offer that needs one can be shown.</summary>
    public bool IsRewardedReady =>
        adsManager != null && adsManager.IsInitialized && FirebaseManager.AdsSettings.rewarded
        && !string.IsNullOrEmpty(myGameIds.rewardedVideoAdId) && myGameIds.rewardedVideoAdId.Length > 1
        && adsManager.IsRewardedLoaded(myGameIds.rewardedVideoAdId);

    public static void PrintStatus(string message)
    {
        if (ArcadiaSdkManager.Agent && ArcadiaSdkManager.Agent.enableLogs)
            print(message);
    }
    #endregion

    //============================= SDKs_InIt_Region ============================= 

    public static string GetAdmobAppID()
    {
        string idsfile = Resources.Load<TextAsset>("GameIdsFile").ToString();
        gameids = JsonUtility.FromJson<GameIDs>(idsfile);
        GetIdByName();
        return myGameIds.admobAppId;
    }
    
    public static string GetAppLovinSdkKey()
    {
        string idsfile = Resources.Load<TextAsset>("GameIdsFile").ToString();
        gameids = JsonUtility.FromJson<GameIDs>(idsfile);
        GetIdByName();
        return myGameIds.appLovinSdkKey;
    }

    public void LoadGameIds()
    {
        string idsfile = Resources.Load<TextAsset>("GameIdsFile").ToString();
        gameids = JsonUtility.FromJson<GameIDs>(idsfile);
        GetIdByName();
#if UNITY_EDITOR
        PlayerSettings.productName = myGameIds.gameName;
        PlayerSettings.companyName = "Arcadia Adventure";
        PlayerSettings.bundleVersion = GetDatedVersion();
        if (GetPlatformName() == "Android")
        {
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PrintStatus("Set IL2CPP Architecture");
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, myGameIds.bundleId);
            SetARM64TargetArchitecture();
        }
        else if (GetPlatformName() == "IOS")
        {
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, myGameIds.bundleId);
        }
        Ids = myGameIds;
#endif
    }
    
#if UNITY_EDITOR
    public static string GetDatedVersion()
    {
        DateTime currentDate = DateTime.Now;
        string formattedDate = currentDate.ToString("yy.M.d");
        return formattedDate;
    }
    
    static void SetARM64TargetArchitecture()
    {
        AndroidArchitecture targetArchitectures = PlayerSettings.Android.targetArchitectures;
        targetArchitectures |= AndroidArchitecture.ARM64;
        PlayerSettings.Android.targetArchitectures = targetArchitectures;
        PrintStatus("Set Arm64 Architecture");
    }
#endif
    
    static void GetIdByName()
    {
        IDs[] adids = gameids.id.ToArray();
        myGameIds = Array.Find(adids, id => id.platform == GetPlatformName());
        
        // Fallback if no matching platform found
        if (myGameIds == null)
        {
            myGameIds = new IDs();
            Debug.LogWarning($"No game IDs found for platform: {GetPlatformName()}");
        }
    }

    static string GetPlatformName()
    {
#if UNITY_ANDROID
        return "Android";
#elif UNITY_IOS || UNITY_IPHONE
        return "IOS";
#else
        Debug.LogError("Platform not supported. Please build for Android or iOS.");
        return "unknown";
#endif
    }

    public void ShowRateUs()
    {
        StoreReviewManager obj = FindFirstObjectByType<StoreReviewManager>();
        if (obj == null)
        {
            var rate = new GameObject("StoreReviewManager");
            obj = rate.AddComponent<StoreReviewManager>();
            obj.RateUs();
        }
        else
        {
            obj.RateUs();
        }
    }
    
    public void ShowAvailbleUpdate()
    {
        UpdateManager obj = FindFirstObjectByType<UpdateManager>();
        if (obj == null)
        {
            var updateManager = new GameObject("UpdateManager");
            obj = updateManager.AddComponent<UpdateManager>();
            obj.ShowAvailbleUpdate();
        }
        else
        {
            obj.ShowAvailbleUpdate();
        }
    }
    
    public void InternetCheckerInit()
    {
// #if UNITY_EDITOR
//         // Skip internet check in editor
//         return;
// #endif
        if (FirebaseManager.GameSettings.require_internet && !removeAds)
        {
            InternetManager obj = FindFirstObjectByType<InternetManager>();
            if (obj == null)
            {
                var net = new GameObject("InternetManager");
                net.AddComponent<InternetManager>();
                DontDestroyOnLoad(net);
            }
        }
    }
    
    void OnDestroy()
    {
        // Unsubscribe from events
        if (_showInterstitialCoroutine != null)
            StopCoroutine(_showInterstitialCoroutine);
        if (_showRewardedCoroutine != null)
            StopCoroutine(_showRewardedCoroutine);

        if (adsManager != null)
        {
            adsManager.OnAdLoaded -= OnAdLoaded;
            adsManager.OnAdFailedToLoad -= OnAdFailedToLoad;
            adsManager.OnAdShown -= OnAdShown;
            adsManager.OnAdClosed -= OnAdClosed;
        }
        
        // Unsubscribe from app state events
        AppStateEventNotifier.AppStateChanged -= OnAppStateChanged;
    }
}

[Serializable]
public class GameIDs
{
    public List<IDs> id = new List<IDs>();
}

[Serializable]
public class IDs
{
    public string platform;
    public string gameName;
    public string bundleId;
    public string admobAppId;
    public string appLovinSdkKey;
    public string appOpenAdId;
    public string bannerAdId;
    public string mrecAdId;
    public string interstitialAdId;
    public string rewardedVideoAdId;
    public string gameKey_GameAnaytics;
    public string secretKey_GameAnaytics;
}

public enum BannerType
{
    AdoptiveBanner,
    SmartBanner,
    Banner,
    MediumRectangle,
    IABBanner,
    Leaderboard,
}

public enum BannerScreen
{
    MainMenu,
    LevelSelect,
    Gameplay
}

public enum AdPosition
{
    Top,
    Bottom,
    TopLeft,
    TopRight,
    BottomLeft,
    BottomRight,
    Center
}