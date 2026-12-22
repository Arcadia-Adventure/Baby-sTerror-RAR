using Ommy.Audio;
using Ommy.Prefs;
using Ommy.Singleton;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuManager : Singleton<MainMenuManager>
{

    [Header("Panels")]
    public GameObject settingPanel;
    public GameObject quitPanel;

    [Header("Settings")]
    public Slider slider;
    public AudioSettingsController audioSettings;
    public GameObject restoreButton;
    public TMP_Text versionText;

    [Header("Play")]
    [Tooltip("Names the night Play continues from. Shown only when Play goes straight into the next night.")]
    public TMP_Text nextNightCaption;
    [Tooltip("Opens level select (wire OnClick to AllNightsBtn). Shown only when Play goes straight into the next night.")]
    public GameObject allNightsButton;
    [Tooltip("Covers the menu while Play loads the night.")]
    public GameObject loadingScreen;

    bool _loadingGame;

    /// <summary>The night Play continues from: the newest unlocked one.</summary>
    static int NextNight => Mathf.Clamp(GamePreference.openLevels + 1, 1, Mathf.Max(1, LevelConfigLoader.LevelCount));

    // Once the story is finished there's no "next" night, so Play goes back to choosing one.
    static bool PlayOpensNextNight =>
        FirebaseManager.GameSettings.play_opens_next_night && !GamePreference.gameFinished;

    private void Start()
    {
        if (Application.platform == RuntimePlatform.Android)
            restoreButton.SetActive(false);

        slider.value = PlayerPrefs.GetFloat(PrefKeys.MouseSensitivity);
        audioSettings.LoadSavedSettings();

        if (versionText != null)
            versionText.text = "v" + Application.version;

        AudioManager.Instance.StartGame();
        ShowPlayShortcut();

        ArcadiaSdkManager.CurrentAdPlacement = "main_menu_banner";
        ArcadiaSdkManager.Agent.ShowBanner(BannerScreen.MainMenu);
        AA_AnalyticsManager.Agent.TrackScreenView("main_menu");
    }

    #region Navigation

    public void PlayBtn()
    {
        if (_loadingGame) return;
        AudioManager.Instance.PlaySFX(SFX.Click);
        AA_AnalyticsManager.Agent.TrackButtonClick("play");

        if (!PlayOpensNextNight)
        {
            SceneManager.LoadScene("LevelSelection");
            return;
        }

        // One tap from the menu into the night, instead of a detour through level select.
        _loadingGame = true;
        int night = NextNight;
        loadingScreen.SetActive(true);
        AA_AnalyticsManager.Agent.TrackLevelSelected(night, GamePreference.openLevels);
        GamePreference.selectedLevel = night;
        SceneLoad.Load("GamePlay");
    }

    public void AllNightsBtn()
    {
        if (_loadingGame) return;
        AudioManager.Instance.PlaySFX(SFX.Click);
        AA_AnalyticsManager.Agent.TrackButtonClick("all_nights");
        SceneManager.LoadScene("LevelSelection");
    }

    /// <summary>
    /// When Play goes straight into the next night, names that night in the caption and shows
    /// All Nights for level select. Otherwise both stay hidden, since Play opens level select itself.
    /// </summary>
    void ShowPlayShortcut()
    {
        bool opensNextNight = PlayOpensNextNight;

        if (allNightsButton != null)
            allNightsButton.SetActive(opensNextNight);

        if (nextNightCaption != null)
        {
            nextNightCaption.gameObject.SetActive(opensNextNight);
            if (opensNextNight)
            {
                LevelDefinition next = LevelConfigLoader.GetLevelData(NextNight);
                nextNightCaption.text = next != null && !string.IsNullOrEmpty(next.missionName)
                    ? $"Night {next.level}: {next.missionName}"
                    : $"Night {NextNight}";
            }
        }
    }

    public void SettingBtn()
    {
        settingPanel.SetActive(true);
        AudioManager.Instance.PlaySFX(SFX.Click);
        AA_AnalyticsManager.Agent.TrackButtonClick("settings");
    }

    public void BackBtn()
    {
        settingPanel.SetActive(false);
        AudioManager.Instance.PlaySFX(SFX.Click);
    }

    public void QuitBtn()
    {
        quitPanel.SetActive(true);
        AudioManager.Instance.PlaySFX(SFX.Click);
    }

    public void QuitBtnYes()
    {
        AudioManager.Instance.PlaySFX(SFX.Click);
        AA_AnalyticsManager.Agent.TrackSessionEnd("quit_button", "MainMenu");
        Application.Quit();
    }

    public void QuitBtnNo()
    {
        quitPanel.SetActive(false);
        AudioManager.Instance.PlaySFX(SFX.Click);
    }

    #endregion

    #region Settings Controls

    public void SensivitySlider()
    {
        PlayerPrefs.SetFloat(PrefKeys.MouseSensitivity, slider.value);
    }

    public void MusicBtn() => audioSettings.ToggleMusic();
    public void SoundBtn() => audioSettings.ToggleSound();

    #endregion

    #region Links

    public void MoreGames()
    {
#if UNITY_ANDROID
        Application.OpenURL("https://play.google.com/store/apps/developer?id=Arcadia+Adventures");
#elif UNITY_IOS
        Application.OpenURL("https://apps.apple.com/us/developer/muhammad-umar-shafaqat/id1671095846");
#endif
    }

    public void RateUs()
    {
#if UNITY_ANDROID
        Application.OpenURL("market://details?id=" + Application.identifier);
#elif UNITY_IOS
        Application.OpenURL("itms-apps://itunes.apple.com/app/" + "1672844290");
#endif
    }

    public void PrivacyPolicy()
    {
#if UNITY_ANDROID
        Application.OpenURL("https://sites.google.com/view/arcadia-adventures/home");
#elif UNITY_IOS
        Application.OpenURL("https://sites.google.com/view/ommygames/home");
#endif
    }

    #endregion
}
