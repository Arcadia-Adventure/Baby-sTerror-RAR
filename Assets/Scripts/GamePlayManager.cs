using System;
using System.Collections.Generic;
using Ommy.Attributes;
using Ommy.Audio;
using Ommy.Prefs;
using Ommy.Singleton;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Serialization;

public class GamePlayManager : Singleton<GamePlayManager>
{
    [Header("House")]
    public PlayerController player;
    public BabyController baby;
    public NannyStateManager nanny;
    public MyAudioSource RainBG;

    [Header("Shared Scene Objects")]
    [Tooltip("Every drop point in the house. They all start off; levels switch on the ones they use.")]
    public DropPoint[] allDropPoints;
    public DropPoint cradleDropPoint;
    public GameObject[] flyingFurniture;
    public FireArea bedroomFireArea;

    #region Legacy (read once by Baby's Terror > Migrate Scenes To Level System)

    [Serializable]
    public class LevelConfig
    {
        public GameObject levelObject;
        public Transform playerSpawnPoint, babySpawnPoint;
        public DropPoint initDropPoint;
        public CullingArea spawnCullingArea;
        public Transform nannySpawnPoint;
        public Transform nannyPatrolRoute;
    }

    [HideInInspector] public List<LevelConfig> levelConfigs = new();
    [HideInInspector] public GameObject levelsParent;
    [HideInInspector] public Transform playerSpawnPointsParent;
    [HideInInspector] public Transform babySpawnPointsParent;
    [HideInInspector, FormerlySerializedAs("babyRoomDoor")] public DoorController upperRoomDoor;
    [HideInInspector] public DoorController houseExitDoor;

    #endregion

    public LevelDefinition CurrentLevel { get; private set; }
    public LevelSceneSetup CurrentSetup { get; private set; }

    int Level => GamePreference.selectedLevel;

    LevelRunner _runner;
    bool _levelEnded;

    // Revive: between the death and the player's choice the level is neither failed nor running.
    const float ReviveInvulnerableSeconds = 2f;
    bool _awaitingRevive;
    int _revivesUsed;
    string _pendingFailCause;

    /// <summary>The player is dead and being offered a revive; the level hasn't failed yet.</summary>
    public bool IsAwaitingRevive => _awaitingRevive;

    #region Editor Setup

    /// <summary>
    /// First pass for level design: gives every level that lacks them a Nanny spawn point and a
    /// four-waypoint route on the NavMesh around the baby, with the spawn kept far from the player.
    /// Drag the generated points into place afterwards.
    /// </summary>
    [InspectorButton("Create Missing Nanny Points")]
    public void SetupNannyPoints()
    {
        const string rootName = "NannyPoints";
        GameObject rootObject = GameObject.Find(rootName);
        if (rootObject == null)
            rootObject = new GameObject(rootName);
        Transform root = rootObject.transform;

        foreach (LevelSceneSetup setup in LevelSceneSetup.FindAll())
        {
            if (setup.nannySpawnPoint != null && setup.nannyPatrolRoute != null)
                continue;

            Transform levelRoot = GetOrCreateChild(root, $"Level {setup.LevelNumber}");
            Vector3 anchor = setup.babySpawnPoint != null ? setup.babySpawnPoint.position
                : setup.playerSpawnPoint != null ? setup.playerSpawnPoint.position
                : root.position;
            Vector3 playerSpawn = setup.playerSpawnPoint != null ? setup.playerSpawnPoint.position : anchor;

            if (setup.nannySpawnPoint == null)
            {
                Vector3 spawn = anchor;
                float bestDistance = -1f;
                for (int attempt = 0; attempt < 24; attempt++)
                {
                    if (!TrySampleNavMeshNear(anchor, 15f, out Vector3 candidate))
                        continue;

                    float distance = Vector3.Distance(candidate, playerSpawn);
                    if (distance > bestDistance)
                    {
                        bestDistance = distance;
                        spawn = candidate;
                    }
                }

                setup.nannySpawnPoint = GetOrCreateChild(levelRoot, "Spawn");
                setup.nannySpawnPoint.position = spawn;
            }

            if (setup.nannyPatrolRoute == null)
            {
                setup.nannyPatrolRoute = GetOrCreateChild(levelRoot, "Route");
                for (int w = setup.nannyPatrolRoute.childCount; w < 4; w++)
                {
                    Transform waypoint = GetOrCreateChild(setup.nannyPatrolRoute, $"Waypoint {w + 1}");
                    waypoint.position = TrySampleNavMeshNear(anchor, 10f, out Vector3 point) ? point : anchor;
                }
            }

#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(setup);
#endif
        }

#if UNITY_EDITOR
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
    }

    static Transform GetOrCreateChild(Transform parent, string childName)
    {
        Transform child = parent.Find(childName);
        if (child != null)
            return child;

        child = new GameObject(childName).transform;
        child.SetParent(parent, false);
        return child;
    }

    static bool TrySampleNavMeshNear(Vector3 center, float radius, out Vector3 point)
    {
        Vector2 offset = UnityEngine.Random.insideUnitCircle * radius;
        if (NavMesh.SamplePosition(center + new Vector3(offset.x, 0f, offset.y), out NavMeshHit hit, 2f, NavMesh.AllAreas))
        {
            point = hit.position;
            return true;
        }

        point = center;
        return false;
    }

    #endregion

    private void OnEnable() => ObjectiveUIController.OnTaskReceived += OnTaskReceived;

    private void OnDisable()
    {
        ObjectiveUIController.OnTaskReceived -= OnTaskReceived;
        // Static event, so subscribers would otherwise leak into the next level load.
        OnLevelFailed = null;
    }

    private void Start()
    {
        RainBG.Play();
        AudioManager.Instance.GameEnd();
        AudioManager.Instance.SetBGSetting(false);

        CurrentLevel = LevelConfigLoader.GetLevelData(Level);
        CurrentSetup = LevelSceneSetup.FindFor(CurrentLevel);
        if (CurrentSetup == null)
        {
            Debug.LogError($"[GamePlayManager] No LevelSceneSetup in the scene for level {Level}. " +
                           "Run Baby's Terror > Migrate Scenes To Level System, or add one to the level's object.", this);
            return;
        }

        PlacePlayer(CurrentSetup.playerSpawnPoint);
        CullingManager.Instance.SetActiveArea(CurrentSetup.spawnCullingArea);

        // A root saved active in the scene would leak its items into every other level.
        foreach (LevelSceneSetup setup in LevelSceneSetup.FindAll())
        {
            if (setup != CurrentSetup)
                setup.gameObject.SetActive(false);
        }
        CurrentSetup.gameObject.SetActive(true);

        ResetHouse();
        // Before the runner, so the fail streak is known when the Nanny gets configured.
        AnalyticsTracker.OnLevelStart(Level);
        ApplyAssistIfStuck();
        _runner = new LevelRunner(new LevelContext(CurrentLevel, CurrentSetup, this));
        _runner.Start();

        ArcadiaSdkManager.CurrentLevel = Level;
        ArcadiaSdkManager.CurrentAdPlacement = "gameplay_banner";
        ArcadiaSdkManager.Agent.ShowBanner(BannerScreen.Gameplay);
        ArcadiaSdkManager.Agent.PrepareInterstitial();
        if (CanOfferRevive())
            ArcadiaSdkManager.Agent.PrepareRewarded();
        AA_AnalyticsManager.Agent.TrackScreenView("gameplay");
        AA_AnalyticsManager.Agent.GameStartAnalytics(Level);
    }

    const string AssistHintKeyPrefix = "AA_AssistHint_";

    /// <summary>Assist starts once the fail streak reaches the threshold; 0 or less turns it off.</summary>
    public static bool ShouldAssist(int failCount, int assistAfterFails) =>
        assistAfterFails > 0 && failCount >= assistAfterFails;

    /// <summary>A bad remote value can't make her faster or crawl to a stop.</summary>
    public static float AssistSpeedScale(float remoteMultiplier) => Mathf.Clamp(remoteMultiplier, 0.5f, 1f);

    /// <summary>
    /// Adaptive difficulty: after assist_after_fails fails in a row on this night, she moves a little
    /// slower and the player gets one free hint (once per night), so a wall doesn't end the game.
    /// </summary>
    void ApplyAssistIfStuck()
    {
        GameRemoteSettings settings = FirebaseManager.GameSettings;
        int fails = AnalyticsTracker.LevelFailCount;
        if (!ShouldAssist(fails, settings.assist_after_fails))
            return;

        if (nanny != null)
            nanny.SpeedScale = AssistSpeedScale(settings.assist_speed_mult);

        string hintKey = AssistHintKeyPrefix + Level;
        if (PlayerPrefs.GetInt(hintKey, 0) == 0)
        {
            PlayerPrefs.SetInt(hintKey, 1);
            GamePreference.hintCount++;
            // The button may already have drawn its count this frame.
            HintButton hintButton = FindFirstObjectByType<HintButton>();
            if (hintButton != null)
                hintButton.UpdateHintCountText();
        }

        AA_AnalyticsManager.Agent.TrackAssistApplied(Level, fails);
    }

    void PlacePlayer(Transform spawnPoint)
    {
        player.gameObject.transform.SetPositionAndRotation(spawnPoint.position, spawnPoint.rotation);

        float spawnPitch = spawnPoint.eulerAngles.x;
        if (spawnPitch > 180f) spawnPitch -= 360f;
        player.InitializeCameraPitch(spawnPitch);
    }

    // The same starting point for every level; modules then change only what their level needs.
    void ResetHouse()
    {
        foreach (DropPoint point in allDropPoints)
        {
            if (point != null)
                point.gameObject.SetActive(false);
        }

        if (baby != null)
            baby.babyEyesRed.color = Color.white;

        if (nanny == null)
            nanny = FindFirstObjectByType<NannyStateManager>(FindObjectsInactive.Include);
        // She waits hidden until her module brings her in, so she can't be stumbled on early.
        if (nanny != null)
            nanny.gameObject.SetActive(false);
    }

    public void OnInteractableInteract(ItemType itemType)
    {
        if (itemType == ItemType.UpperRoomDoor)
            ObjectiveUIController.OnTaskEventReceived(TaskType.CheckBabyRoom);
    }

    public void SetupFlyingFurniture(bool isFly = true)
    {
        foreach (var furniture in flyingFurniture)
        {
            var rb = furniture.GetComponent<Rigidbody>();
            rb.isKinematic = false;
            rb.useGravity = !isFly;
            if (isFly) rb.AddForce(10, 10, 10);
        }
    }

    public void LevelComplete()
    {
        if (_levelEnded) return;
        _levelEnded = true;

        _runner?.End(won: true);

        TweenUtilities.DelayedCall(2f, () =>
        {
            UIManager.Instance.LevelComplete();
            AudioManager.Instance.PlaySFX(SFX.LevelComplete);

            // openLevels counts the levels unlocked after the first one.
            int currentOpen = GamePreference.openLevels;
            if (currentOpen < LevelConfigLoader.LevelCount - 1 && Level == currentOpen + 1)
                GamePreference.openLevels = currentOpen + 1;
            // openLevels stops at the last night, so this is how the menu knows the story is done.
            if (LevelConfigLoader.Database.GetNext(Level) == null)
                GamePreference.gameFinished = true;

            AA_AnalyticsManager.Agent.GameCompleteAnalytics(Level);
            AnalyticsTracker.OnLevelCompleted(Level);
            int rateUsLevel = FirebaseManager.GameSettings.rate_us_level;
            if (rateUsLevel > 0 && Level == rateUsLevel)
                ArcadiaSdkManager.Agent.ShowRateUs();
        }, this);
    }

    /// <summary>Fired when the player is killed, so UI and audio can react without a hard reference.</summary>
    public static event Action OnLevelFailed;

    // Delayed so the death camera on the Nanny reads before a panel covers it.
    const float FailPanelDelay = 2.5f;

    /// <summary>Called by PlayerHealth on death: offers a revive if one is available, else fails.</summary>
    public void PlayerDied(string failCause)
    {
        if (_levelEnded || _awaitingRevive) return;

        if (!CanOfferRevive() || !ArcadiaSdkManager.Agent.IsRewardedReady)
        {
            LevelFailed(failCause);
            return;
        }

        _awaitingRevive = true;
        _pendingFailCause = failCause;
        TweenUtilities.DelayedCall(FailPanelDelay, () =>
        {
            if (_awaitingRevive)
                UIManager.Instance.ShowReviveOffer();
        }, this);
    }

    bool CanOfferRevive()
    {
        GameRemoteSettings settings = FirebaseManager.GameSettings;
        return settings.revive_enabled && _revivesUsed < settings.revives_per_night
            && ArcadiaSdkManager.Agent != null && FirebaseManager.AdsSettings.rewarded;
    }

    /// <summary>The revive ad paid out: back on your feet, with the Nanny knocked down to give a head start.</summary>
    public void Revive()
    {
        if (!_awaitingRevive) return;
        _awaitingRevive = false;
        _revivesUsed++;

        PlayerHealth health = player.Health;
        if (health != null)
            health.Revive(ReviveInvulnerableSeconds);
        player.ReleaseForcedLook(restoreCameraControl: false);
        player.ResumeMovement();

        if (nanny != null && nanny.CanBeHurt)
            nanny.KnockDown();

        AnalyticsTracker.OnRevived();
        AA_AnalyticsManager.Agent.TrackLevelRevive(Level);
    }

    /// <summary>The revive was declined or timed out (the fail panel is already showing).</summary>
    public void DeclineRevive()
    {
        if (!_awaitingRevive) return;
        _awaitingRevive = false;
        FailLevel(_pendingFailCause, showPanelAfter: -1f);
    }

    public void LevelFailed() => LevelFailed(PlayerHealth.CauseNannyHit);

    public void LevelFailed(string failCause)
    {
        _awaitingRevive = false;
        FailLevel(failCause, showPanelAfter: FailPanelDelay);
    }

    /// <param name="showPanelAfter">Seconds until the fail panel opens, or negative if it's already open.</param>
    void FailLevel(string failCause, float showPanelAfter)
    {
        if (_levelEnded) return;
        _levelEnded = true;

        _runner?.End(won: false);

        AnalyticsTracker.OnLevelFailed(Level);
        AA_AnalyticsManager.Agent.GameFailAnalytics(Level, failCause);
        OnLevelFailed?.Invoke();

        if (showPanelAfter >= 0f)
            TweenUtilities.DelayedCall(showPanelAfter, () => UIManager.Instance.LevelFailed(), this);
    }

    void OnTaskReceived(TaskType taskType) => _runner?.TaskCompleted(taskType);
}
