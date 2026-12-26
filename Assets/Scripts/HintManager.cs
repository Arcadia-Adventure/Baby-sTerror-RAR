using System.Collections;
using System.Collections.Generic;
using Ommy.Prefs;
using Ommy.Singleton;
using SickscoreGames.HUDNavigationSystem;
using UnityEngine;

public class HintManager : Singleton<HintManager>
{
    // Legacy: read once by Baby's Terror > Migrate Scenes To Level System. Hints now live on each LevelSceneSetup.
    [HideInInspector] public List<LevelObject> levelObjects;
    [SerializeField] RingbufferFootSteps footStepTrail;

    LevelSceneSetup[] _setups;

    // The hint the player paid for stays up until the task changes, and moves with it (see Update).
    bool _hintShown;
    // Can be a drop point's indicator that no level lists in its taskHints, so it's tracked to switch off.
    GameObject _activeIndicator;
    PickableItem _lastHeld;

    float _secondsOnTask;
    bool _autoHintChecked;

    protected override void Awake()
    {
        base.Awake();
        if (footStepTrail == null)
            footStepTrail = FindFirstObjectByType<RingbufferFootSteps>(FindObjectsInactive.Include);
        _setups = LevelSceneSetup.FindAll();
        DeactiveAllIndicators();
    }

    // Picking something up or putting it down can move the current hint (see AimAwayFromHeldItem),
    // so a hint already on screen follows it.
    void Update()
    {
        TickAutoHint();

        PickableItem held = HeldItem;
        if (held == _lastHeld)
            return;

        _lastHeld = held;
        int level = GamePreference.selectedLevel - 1;
        int task = ObjectiveUIController.Instance.CurrentTaskIndex;
        if (_hintShown)
            ActivateIndicator(level, task);
        if (_hintShown || AutoTrailOn)
            RetargetTrail(level, task);
    }

    // Night 1 has no Nanny, so a player who quits there was lost, not scared off.
    void TickAutoHint()
    {
        if (_hintShown || _autoHintChecked)
            return;

        _secondsOnTask += Time.deltaTime;
        int night = GamePreference.selectedLevel;
        if (!IsAutoHintDue(night, _secondsOnTask, FirebaseManager.GameSettings))
            return;

        _autoHintChecked = true;
        // Some tasks have no hint.
        if (!HasCurrentHint())
            return;

        ShowCurrentHint();
        AA_AnalyticsManager.Agent.TrackAutoHint(night, ObjectiveUIController.Instance.CurrentTaskIndex);
    }

    public static bool IsAutoHintDue(int night, float secondsOnTask, GameRemoteSettings settings) =>
        settings.auto_hint_seconds > 0 &&
        night <= settings.auto_hint_until_night &&
        secondsOnTask >= settings.auto_hint_seconds;

    static PickableItem HeldItem => PickDropController.Instance.heldPickable;

    static bool AutoTrailOn => LevelConfigLoader.GetLevelData(GamePreference.selectedLevel).showFootstepTrail;

    IEnumerator Start()
    {
        // The trail clears itself in its own Start, so wait for that before starting it.
        yield return null;
        StartAutoTrail();
    }

    void OnEnable() => ObjectiveUIController.OnTaskReceived += OnTaskReceived;
    void OnDisable() => ObjectiveUIController.OnTaskReceived -= OnTaskReceived;

    void OnTaskReceived(TaskType _)
    {
        _secondsOnTask = 0f;
        _autoHintChecked = false;
        UpdateHint();
        StartAutoTrail();
    }

    void StartAutoTrail()
    {
        if (!AutoTrailOn || !HasCurrentHint())
            return;

        StartTrailToHint(GamePreference.selectedLevel - 1, ObjectiveUIController.Instance.CurrentTaskIndex);
    }

    public void ShowCurrentHint()
    {
        int level = GamePreference.selectedLevel - 1;
        int task = ObjectiveUIController.Instance.CurrentTaskIndex;
        ActivateIndicator(level, task);
        StartTrailToHint(level, task);
        _hintShown = true;
    }

    public bool HasCurrentHint() =>
        GetIndicator(GamePreference.selectedLevel - 1, ObjectiveUIController.Instance.CurrentTaskIndex) != null;

    public bool IsCurrentHintActive()
    {
        int level = GamePreference.selectedLevel - 1;
        int task = ObjectiveUIController.Instance.CurrentTaskIndex;
        return IsIndicatorActivated(level, task) || (footStepTrail != null && footStepTrail.IsTrailing);
    }

    public void UpdateHint()
    {
        _hintShown = false;
        DeactiveAllIndicators();
        if (footStepTrail != null)
            footStepTrail.StopTrail();
    }

    public void ActivateIndicator(int level, int task = 0)
    {
        DeactiveAllIndicators();
        var indicator = GetIndicator(level, task);
        if (indicator != null)
            indicator.SetActive(true);
        _activeIndicator = indicator;
    }

    public bool IsIndicatorActivated(int level, int task = 0)
    {
        var indicator = GetIndicator(level, task);
        return indicator != null && indicator.activeSelf;
    }

    public void DeactiveAllIndicators()
    {
        if (_activeIndicator != null)
        {
            _activeIndicator.SetActive(false);
            _activeIndicator = null;
        }

        if (_setups == null)
            return;

        foreach (LevelSceneSetup setup in _setups)
        {
            if (setup == null || setup.taskHints == null)
                continue;

            foreach (GameObject indicator in setup.taskHints)
            {
                if (indicator != null)
                    indicator.SetActive(false);
            }

            foreach (Collectible piece in setup.GetComponentsInChildren<Collectible>(true))
            {
                var hud = piece.GetComponentInChildren<HUDNavigationElement>(true);
                if (hud != null)
                    hud.gameObject.SetActive(false);
            }
        }
    }

    void StartTrailToHint(int level, int task)
    {
        if (footStepTrail == null)
            return;

        var destination = GetHintDestination(level, task);
        if (destination == null)
        {
            Debug.LogWarning($"[HintManager] No HUD navigation destination for level {level + 1}, task {task}.");
            footStepTrail.StopTrail();
            return;
        }

        footStepTrail.StartTrail(destination);
    }

    // Restarting the trail wipes its footsteps, so leave it be if it's already headed there.
    void RetargetTrail(int level, int task)
    {
        Transform destination = GetHintDestination(level, task);
        if (destination == null || (footStepTrail.IsTrailing && footStepTrail.destination == destination))
            return;

        footStepTrail.StartTrail(destination);
    }

    Transform GetHintDestination(int level, int task)
    {
        var indicator = GetIndicator(level, task);
        if (indicator == null)
            return null;

        var hud = indicator.GetComponent<HUDNavigationElement>()
            ?? indicator.GetComponentInChildren<HUDNavigationElement>(true);
        return hud != null ? hud.transform : indicator.transform;
    }

    /// <param name="level">Zero-based, so level 1 is 0.</param>
    GameObject GetIndicator(int level, int task)
    {
        if (_setups == null)
            return null;

        foreach (LevelSceneSetup setup in _setups)
        {
            if (setup == null || setup.LevelNumber != level + 1)
                continue;

            TaskType taskType = TaskTypeOf(setup, task);

            // "Find the pieces": point at the nearest piece still lying around, not a fixed one
            // that may already be picked up.
            if (taskType == TaskType.CollectPieces && TryNearestPieceHint(setup, out GameObject pieceHint))
                return pieceHint;

            return AimAwayFromHeldItem(setup.GetTaskHint(task), taskType);
        }

        return null;
    }

    // task is past the end once every task is done.
    static TaskType TaskTypeOf(LevelSceneSetup setup, int task)
    {
        TaskData[] tasks = setup.definition.tasks;
        return task < tasks.Length ? tasks[task].taskType : TaskType.None;
    }

    /// <summary>
    /// Tasks like "take the baby to the washroom" or "find the diaper and change the baby" hint at
    /// the item. Once it's in the player's hands that hint shows nothing (the marker is in their arms
    /// and the trail has already arrived), so point at where the item goes instead.
    /// </summary>
    static GameObject AimAwayFromHeldItem(GameObject hint, TaskType taskType)
    {
        PickableItem held = HeldItem;
        if (hint == null || held == null || !hint.transform.IsChildOf(held.transform))
            return hint;

        GameObject destination = held is BabyController
            ? DropPointIndicator(taskType)
            : BabyIndicatorFor(held);
        return destination != null ? destination : hint;
    }

    /// <summary>The indicator on the drop point that completes this task, e.g. the washroom's.</summary>
    static GameObject DropPointIndicator(TaskType taskType)
    {
        foreach (DropPoint point in GamePlayManager.Instance.allDropPoints)
        {
            if (point.onDropTaskType == taskType && point.gameObject.activeInHierarchy)
                return point.GetComponentInChildren<HUDNavigationElement>(true).gameObject;
        }

        return null;
    }

    /// <summary>The baby's indicator, when the item in hand is the one the baby is waiting for.</summary>
    static GameObject BabyIndicatorFor(PickableItem item)
    {
        BabyController baby = BabyController.Instance;
        return baby.requireItem == item.itemType ? baby.hUDNavigationElement.gameObject : null;
    }

    static bool TryNearestPieceHint(LevelSceneSetup setup, out GameObject hint)
    {
        hint = null;
        PlayerController player = GamePlayManager.Instance != null ? GamePlayManager.Instance.player : null;
        Vector3 from = player != null ? player.transform.position : setup.transform.position;
        float best = float.MaxValue;

        foreach (Collectible piece in setup.GetComponentsInChildren<Collectible>(false))
        {
            if (piece.IsCollected)
                continue;

            var hud = piece.GetComponentInChildren<HUDNavigationElement>(true);
            if (hud == null)
                continue;

            float distance = (piece.transform.position - from).sqrMagnitude;
            if (distance < best)
            {
                best = distance;
                hint = hud.gameObject;
            }
        }

        return hint != null;
    }
}

/// <summary>Legacy per-level hint list, kept only so the scene migration can read it.</summary>
[System.Serializable]
public class LevelObject
{
    public List<LevelTask> levelTasks;

    [System.Serializable]
    public class LevelTask
    {
        public GameObject indicator;
    }
}
