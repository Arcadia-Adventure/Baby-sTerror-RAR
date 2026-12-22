using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using ControlFreak2;
using ControlFreak2.UI;
using Ommy.Prefs;
using Ommy.Audio;
using Ommy.Singleton;

public class UIManager : Singleton<UIManager>
{
    [Header("Level Complete")]
    public GameObject nextButton;
    public GameObject rateusButton;
    public GameObject levelCompletePanel;

    [Header("Next Night Teaser")]
    [Tooltip("Group on the win screen that previews the next night, to pull the player into it.")]
    public GameObject nextNightGroup;
    [Tooltip("The Next Night caption; the auto-next countdown is added to it.")]
    public TextMeshProUGUI nextNightLabel;
    public Image nextNightThumbnail;
    [Tooltip("On the thumbnail, so the picture crops to its slot instead of stretching.")]
    public AspectRatioFitter nextNightThumbnailFitter;
    public TextMeshProUGUI nextNightTitle;
    public TextMeshProUGUI nextNightTeaser;

    [Header("Level Fail")]
    [Tooltip("Optional until the fail screen is built. Reuse ReplayBtn and HomeBtn for its buttons.")]
    public GameObject levelFailPanel;

    [Header("Revive")]
    [Tooltip("On the fail panel, hidden until the player dies with a revive left. Its OnClick calls ReviveBtn.")]
    public Button reviveButton;
    public TextMeshProUGUI reviveLabel;

    [Header("Pause")]
    public GameObject pausePanel;

    [Header("Crosshair")]
    public Sprite knobImage;
    public Sprite doorOpenImage;
    public Sprite doorCloseImage;
    public Sprite pickImage;
    public Sprite dropImage;
    [Tooltip("Crosshair for Interact prompts (phone, collectible...). Falls back to the pick icon.")]
    public Sprite interactImage;
    [Tooltip("Crosshair for Hide prompts. Falls back to the door icon.")]
    public Sprite hideImage;
    public Image crossHairDetection;
    public TextMeshProUGUI detectionTxt;
    public RectTransform rt;

    [Header("Touch Buttons")]
    public TouchButtonSpriteAnimator door;
    public TouchButtonSpriteAnimator pick;
    public TouchButtonSpriteAnimator useDevice;
    [Tooltip("Text on the Use button: what the held item does.")]
    public TextMeshProUGUI useDeviceLabel;
    [Tooltip("Optional until the button exists in the scene. Presses E.")]
    public TouchButtonSpriteAnimator interact;
    [Tooltip("Text on the Interact button: Use, Hide, Leave...")]
    public TextMeshProUGUI interactLabel;
    [Tooltip("Optional until the button exists in the scene. Presses C.")]
    public TouchButtonSpriteAnimator crouch;
    [Tooltip("Optional until the button exists in the scene. Presses L.")]
    public TouchButtonSpriteAnimator flashlight;
    [Tooltip("Optional until the button exists in the scene. Holds LeftShift.")]
    public TouchButtonSpriteAnimator sprint;

    [Header("Touch Button Sprites")]
    public Sprite crouchSprite;
    public Sprite standSprite;
    public Sprite flashlightOnSprite;
    public Sprite flashlightOffSprite;

    [Header("Settings")]
    public FirstPersonController fps;
    public Slider sl;

    CrosshairState currentCrosshairState = CrosshairState.None;

    public CrosshairState CurrentCrosshairState => currentCrosshairState;

    private void Start()
    {
        Time.timeScale = 1f;
        sl.value = PlayerPrefs.GetFloat(PrefKeys.MouseSensitivity);
        fps.mouseSensitivity = PlayerPrefs.GetFloat(PrefKeys.MouseSensitivity);
        crossHairDetection.sprite = knobImage;
        detectionTxt.text = string.Empty;

        SetUseDeviceButton(false, null, 0f);
        SetInteractButton(false, null, 0f);
        SetButtonVisible(flashlight, false, null, 0f);
        SetCrouchState(false);
        SetButtonVisible(crouch, false, null, 0f);
        SetSprintButtonVisible(true);
    }

    #region Crosshair

    public void SetCrosshair(CrosshairState state, string detectionText)
    {
        // Called every frame. TMP only skips an unchanged text when both values are non-null, so
        // assigning null would rebuild the text and its canvas every frame.
        detectionText ??= string.Empty;
        detectionTxt.text = detectionText;
        if (currentCrosshairState == state) return;
        currentCrosshairState = state;
        TweenUtilities.Kill(crossHairDetection);

        switch (state)
        {
            case CrosshairState.None:
                rt.sizeDelta = new Vector2(20, 20);
                crossHairDetection.sprite = knobImage;
                // Keep any text passed in, e.g. "Need Feeder" or "Put the baby down to hide".
                detectionTxt.text = detectionText;
                break;
            case CrosshairState.Interact:
                SetCrosshairSprite(interactImage != null ? interactImage : pickImage);
                break;
            case CrosshairState.Hide:
                SetCrosshairSprite(hideImage != null ? hideImage : doorOpenImage);
                break;
            case CrosshairState.Pick:
                SetCrosshairSprite(pickImage);
                break;
            case CrosshairState.Drop:
                SetCrosshairSprite(dropImage);
                break;
            case CrosshairState.DoorOpen:
                SetCrosshairSprite(doorOpenImage);
                break;
            case CrosshairState.DoorClose:
                SetCrosshairSprite(doorCloseImage);
                break;
        }
    }

    void SetCrosshairSprite(Sprite sprite)
    {
        rt.sizeDelta = new Vector2(50, 50);
        crossHairDetection.sprite = sprite;
        TweenUtilities.Fade(crossHairDetection, 1f, 1f);
    }

    #endregion

    #region Button Visibility

    public void SetDoorButtonVisible(bool visible) => SetButtonVisible(door, visible);
    public void SetPickButtonVisible(bool visible) => SetButtonVisible(pick, visible);
    public void SetCrouchButtonVisible(bool visible) => SetButtonVisible(crouch, visible);
    public void SetFlashlightButtonVisible(bool visible) => SetButtonVisible(flashlight, visible);
    public void SetSprintButtonVisible(bool visible) => SetButtonVisible(sprint, visible);

    /// <summary>Shows or hides the Use button, labelled with what the held item does.</summary>
    public void SetUseDeviceButton(bool visible, string label = null, float fadeDuration = 0.3f)
    {
        if (visible)
            useDeviceLabel.text = label;

        SetButtonVisible(useDevice, visible, useDeviceLabel, fadeDuration);
    }

    /// <summary>Shows or hides the Interact button, labelled with what it'll do.</summary>
    public void SetInteractButton(bool visible, string label = null, float fadeDuration = 0.3f)
    {
        if (interact == null)
            return;

        if (visible)
            interactLabel.text = label;

        SetButtonVisible(interact, visible, interactLabel, fadeDuration);
    }

    public void SetCrouchState(bool crouched)
    {
        Sprite icon = crouched ? standSprite : crouchSprite;
        if (crouch != null && icon != null)
            crouch.SetSprite(icon);
    }

    public void SetFlashlightState(bool on)
    {
        Sprite icon = on ? flashlightOnSprite : flashlightOffSprite;
        if (flashlight != null && icon != null)
            flashlight.SetSprite(icon);
    }

    void HideAllActionButtons()
    {
        SetDoorButtonVisible(false);
        SetPickButtonVisible(false);
        SetUseDeviceButton(false);
        SetInteractButton(false);
        SetCrouchButtonVisible(false);
        SetSprintButtonVisible(false);
        SetFlashlightButtonVisible(false);
    }

    // Whether each button was last asked to show or hide. A button hidden and shown again in the
    // same frame (entering a hiding spot) is still opaque while its fade-out runs, so its alpha
    // can't say which way it's going.
    readonly Dictionary<TouchButtonSpriteAnimator, bool> _buttonVisible = new();

    void SetButtonVisible(TouchButtonSpriteAnimator button, bool visible, TextMeshProUGUI label = null, float fadeDuration = 0.3f)
    {
        button.sourceControl.enabled = visible;

        if (_buttonVisible.TryGetValue(button, out bool wasVisible) && wasVisible == visible)
            return;
        _buttonVisible[button] = visible;

        float alpha = visible ? 1f : 0f;
        if (fadeDuration <= 0f)
        {
            // A zero-length tween still waits for DOTween's next update, so the button shows for a frame.
            SetAlpha(button.image, alpha);
            if (label != null)
                SetAlpha(label, alpha);
            return;
        }

        TweenUtilities.Fade(button.image, alpha, fadeDuration);
        if (label != null)
            TweenUtilities.Fade(label, alpha, fadeDuration);
    }

    static void SetAlpha(Graphic graphic, float alpha)
    {
        graphic.DOKill();
        Color c = graphic.color;
        c.a = alpha;
        graphic.color = c;
    }

    #endregion

    #region Game UI Actions

    bool _sceneChangeInProgress;

    public void LevelComplete()
    {
        HideAllActionButtons();
        levelCompletePanel.SetActive(true);
        LevelDefinition next = LevelConfigLoader.Database.GetNext(GamePreference.selectedLevel);
        bool isLastLevel = next == null;
        nextButton.SetActive(!isLastLevel);
        rateusButton.SetActive(isLastLevel);
        ShowNextNightTeaser(next);
        ArcadiaSdkManager.Agent.PrepareRewarded();
        ArcadiaSdkManager.Agent.PrepareInterstitial();

        int autoNextSeconds = FirebaseManager.GameSettings.auto_next_seconds;
        if (!isLastLevel && autoNextSeconds > 0)
            StartCoroutine(AutoNextCountdown(autoNextSeconds));
    }

    /// <summary>Keeps the session going: counts down on the Next Night card, then starts it.</summary>
    IEnumerator AutoNextCountdown(int seconds)
    {
        string baseText = nextNightLabel.text;

        for (int remaining = seconds; remaining > 0; remaining--)
        {
            if (_sceneChangeInProgress) yield break;
            nextNightLabel.text = $"{baseText}  ({remaining})";
            yield return new WaitForSecondsRealtime(1f);
        }

        if (!_sceneChangeInProgress)
            NextBtn();
    }

    /// <summary>The cliffhanger: the next night's name, picture and hook, or the ending after the last.</summary>
    void ShowNextNightTeaser(LevelDefinition next)
    {
        if (nextNightGroup == null)
            return;

        LevelDatabase database = LevelConfigLoader.Database;
        string title;
        string teaser;
        Sprite thumbnail = null;

        if (next != null)
        {
            title = $"Night {next.level}: {next.missionName}";
            teaser = next.teaser;
            thumbnail = next.thumbnail;
        }
        else
        {
            title = database.endingTitle;
            teaser = database.endingText;
        }

        bool hasContent = !string.IsNullOrEmpty(title) || !string.IsNullOrEmpty(teaser);
        nextNightGroup.SetActive(hasContent);
        if (!hasContent)
            return;

        if (nextNightTitle != null)
            nextNightTitle.text = title;
        if (nextNightTeaser != null)
            nextNightTeaser.text = teaser;
        if (nextNightThumbnail != null)
        {
            nextNightThumbnail.sprite = thumbnail;
            nextNightThumbnail.gameObject.SetActive(thumbnail != null);

            // The picture covers its masked slot, so it needs the sprite's own shape to crop instead of stretch.
            if (thumbnail != null)
                nextNightThumbnailFitter.aspectRatio = thumbnail.rect.width / thumbnail.rect.height;
        }

        if (next != null)
            AA_AnalyticsManager.Agent.CustomEvent("teaser_shown", "night_" + next.level);
    }

    public void LevelFailed()
    {
        SetCrosshair(CrosshairState.None, null);
        HideAllActionButtons();
        SetReviveButtonVisible(false);

        if (levelFailPanel == null)
        {
            Debug.LogWarning("[UIManager] Level failed, but no levelFailPanel is assigned yet.");
            return;
        }

        levelFailPanel.SetActive(true);
        ArcadiaSdkManager.Agent.PrepareRewarded();
    }

    #region Revive

    Coroutine _reviveCountdown;
    bool _reviveAdRequested;

    const string RevivePlacement = "revive_rewarded";

    /// <summary>
    /// The death screen with a way back: the fail panel opens with a Revive button that counts down.
    /// Watching the ad revives; letting it run out, Replay or Home fail the level as usual.
    /// </summary>
    public void ShowReviveOffer()
    {
        if (levelFailPanel == null)
        {
            GamePlayManager.Instance.DeclineRevive();
            LevelFailed();
            return;
        }

        SetCrosshair(CrosshairState.None, null);
        HideAllActionButtons();
        levelFailPanel.SetActive(true);
        SetReviveButtonVisible(true);
        reviveButton.interactable = true;
        _reviveAdRequested = false;

        // Freeze the house (Nanny, survive timers) while the player decides.
        Time.timeScale = 0f;

        if (_reviveCountdown != null)
            StopCoroutine(_reviveCountdown);
        _reviveCountdown = StartCoroutine(ReviveCountdown(Mathf.Max(1, FirebaseManager.GameSettings.revive_countdown)));

        AA_AnalyticsManager.Agent.TrackRewarded("offered", RevivePlacement);
    }

    IEnumerator ReviveCountdown(int seconds)
    {
        for (int remaining = seconds; remaining > 0; remaining--)
        {
            reviveLabel.text = $"Revive ({remaining})";
            yield return new WaitForSecondsRealtime(1f);
        }

        _reviveCountdown = null;
        EndReviveOffer();
    }

    public void ReviveBtn()
    {
        if (_reviveAdRequested || !GamePlayManager.Instance.IsAwaitingRevive) return;
        _reviveAdRequested = true;

        if (_reviveCountdown != null)
        {
            StopCoroutine(_reviveCountdown);
            _reviveCountdown = null;
        }

        reviveButton.interactable = false;
        reviveLabel.text = "Revive";
        AudioManager.Instance.PlaySFX(SFX.Click);

        ArcadiaSdkManager.CurrentAdPlacement = RevivePlacement;
        ArcadiaSdkManager.Agent.ShowRewardedAd(
            _ => StartCoroutine(ReviveWhenAdCloses()),
            EndReviveOffer);
    }

    // The reward arrives when the video ends, while its end card can stay up for as long as the
    // player likes, so wait for the ad to close before the house starts moving again, or the
    // Nanny's knockdown would tick away behind it. (The flag gives up on its own after a while.)
    IEnumerator ReviveWhenAdCloses()
    {
        while (ArcadiaSdkManager.IsShowingFullScreenAd)
            yield return null;

        SetReviveButtonVisible(false);
        levelFailPanel.SetActive(false);
        Time.timeScale = 1f;

        SetCrouchButtonVisible(false);
        SetSprintButtonVisible(true);
        if (GamePlayManager.Instance.player != null && GamePlayManager.Instance.player.Flashlight.HasFlashlight)
            SetFlashlightButtonVisible(true);

        GamePlayManager.Instance.Revive();
    }

    /// <summary>No revive after all (timed out, declined or the ad failed): the plain fail panel stays.</summary>
    void EndReviveOffer()
    {
        if (_reviveCountdown != null)
        {
            StopCoroutine(_reviveCountdown);
            _reviveCountdown = null;
        }

        SetReviveButtonVisible(false);
        Time.timeScale = 1f;
        GamePlayManager.Instance.DeclineRevive();
    }

    void SetReviveButtonVisible(bool visible) => reviveButton.gameObject.SetActive(visible);

    #endregion

    public void RateUsClick()
    {
        Application.OpenURL("market://details?id=" + Application.identifier);
        AA_AnalyticsManager.Agent.TrackButtonClick("rate_us");
    }

    #endregion

    #region Pause & Navigation

    public void DoorOpenCloseBtn()
    {
        PickDropController.Instance.DoorOpenCloseBtn();
    }

    public void PauseBtn()
    {
        Time.timeScale = 0;
        pausePanel.SetActive(true);
        AudioManager.Instance.PlaySFX(SFX.Click);
        AudioManager.Instance.PauseAll();
        AudioManager.Instance.SetBGSetting(true);
        AudioManager.Instance.StartGame();
        AA_AnalyticsManager.Agent.TrackButtonClick("pause");
        if (FirebaseManager.GameSettings.interstitial_on_pause)
        {
            ArcadiaSdkManager.CurrentAdPlacement = "pause_interstitial";
            ArcadiaSdkManager.Agent.ShowInterstitialAd();
        }
    }

    public void ResumeBtn()
    {
        Time.timeScale = 1;
        pausePanel.SetActive(false);
        AudioManager.Instance.PlaySFX(SFX.Click);
        AudioManager.Instance.ResumeAll();
        AudioManager.Instance.GameEnd();
        AudioManager.Instance.SetBGSetting(false);
        AA_AnalyticsManager.Agent.TrackButtonClick("resume");
        ArcadiaSdkManager.Agent.ShowBanner(BannerScreen.Gameplay);
    }

    public void HomeBtn()
    {
        if (_sceneChangeInProgress) return;
        _sceneChangeInProgress = true;
        Time.timeScale = 1;
        KillUiTweens();
        AudioManager.Instance.PlaySFX(SFX.Click);
        StopReviveOfferForNavigation();
        AA_AnalyticsManager.Agent.TrackLevelAbandon(GamePreference.selectedLevel, "home_button");
        SceneLoad.Load("MainMenu");
    }

    public void ReplayBtn()
    {
        if (_sceneChangeInProgress) return;
        _sceneChangeInProgress = true;
        Time.timeScale = 1;
        KillUiTweens();
        AudioManager.Instance.PlaySFX(SFX.Click);
        StopReviveOfferForNavigation();
        AA_AnalyticsManager.Agent.TrackLevelRetry(GamePreference.selectedLevel);

        // A forced ad on every retry drove players away right after a fail; it's now opt-in remotely.
        if (FirebaseManager.GameSettings.replay_ad)
        {
            ArcadiaSdkManager.CurrentAdPlacement = "replay_rewarded";
            ShowRewardedThenLoadScene();
        }
        else
        {
            LoadCurrentScene();
        }
    }

    // Leaving the fail panel while the revive offer runs counts as declining it.
    void StopReviveOfferForNavigation()
    {
        if (GamePlayManager.Instance != null && GamePlayManager.Instance.IsAwaitingRevive)
            EndReviveOffer();
    }

    public void NextBtn()
    {
        if (_sceneChangeInProgress) return;
        _sceneChangeInProgress = true;
        Time.timeScale = 1;
        KillUiTweens();
        GamePreference.selectedLevel++;
        AudioManager.Instance.PlaySFX(SFX.Click);
        AA_AnalyticsManager.Agent.TrackButtonClick("next_level");
        ArcadiaSdkManager.CurrentAdPlacement = "next_interstitial";
        ArcadiaSdkManager.Agent.ShowInterstitialAd(LoadCurrentScene, LoadCurrentScene);
    }

    void ShowRewardedThenLoadScene()
    {
        if (ArcadiaSdkManager.Agent != null && !ArcadiaSdkManager.Agent.removeAds)
        {
            ArcadiaSdkManager.Agent.ShowRewardedAd(
                _ => LoadCurrentScene(),
                LoadCurrentScene);
            return;
        }

        LoadCurrentScene();
    }

    void LoadCurrentScene()
    {
        KillUiTweens();
        SceneLoad.Load(SceneManager.GetActiveScene().buildIndex);
    }

    public void SensivitySlider()
    {
        PlayerPrefs.SetFloat(PrefKeys.MouseSensitivity, sl.value);
        fps.mouseSensitivity = PlayerPrefs.GetFloat(PrefKeys.MouseSensitivity);
    }

    #endregion

    #region Lifecycle

    void KillUiTweens()
    {
        TweenUtilities.Kill(crossHairDetection);
        if (door != null) TweenUtilities.Kill(door.image);
        if (pick != null) TweenUtilities.Kill(pick.image);
        if (useDevice != null) TweenUtilities.Kill(useDevice.image);
        if (interact != null) TweenUtilities.Kill(interact.image);
        if (crouch != null) TweenUtilities.Kill(crouch.image);
        if (flashlight != null) TweenUtilities.Kill(flashlight.image);
        if (sprint != null) TweenUtilities.Kill(sprint.image);
    }

    private void OnDisable()
    {
        KillUiTweens();
    }

    private void OnDestroy()
    {
        KillUiTweens();
    }

    private void OnApplicationQuit()
    {
        AA_AnalyticsManager.Agent.TrackLevelAbandon(GamePreference.selectedLevel, "app_quit");
        AA_AnalyticsManager.Agent.TrackSessionEnd("app_quit", AnalyticsTracker.GetCurrentScene());
    }

    #endregion
}
