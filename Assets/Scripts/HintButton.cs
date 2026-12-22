using UnityEngine;
using TMPro;
using Ommy.Prefs;
using Ommy.Audio;
public class HintButton : BaseButton
{
    public int HintCount => GamePreference.hintCount;
    public TMP_Text hintCountText;
    const string HintPlacement = "hint_rewarded";
    bool _adOfferLogged;
    private void Start() 
    {
        UpdateHintCountText();
    }
    public void UpdateHintCountText()
    {
        hintCountText.text = HintCount > 0 ? HintCount.ToString() : "AD";
        hintCountText.color = HintCount > 0 ? Color.white : Color.yellow;
        if (HintCount <= 0 && ArcadiaSdkManager.Agent != null)
        {
            ArcadiaSdkManager.Agent.PrepareRewarded();
            // Once per level: the button now offers an ad for a hint.
            if (!_adOfferLogged)
            {
                _adOfferLogged = true;
                AA_AnalyticsManager.Agent.TrackRewarded("offered", HintPlacement);
            }
        }
    }
    public override void OnClick()
    {
        AudioManager.Instance.PlaySFX(SFX.Click);
        // Some tasks have no hint (e.g. facing the Nanny), so don't spend a hint or an ad on them.
        if (!HintManager.Instance.HasCurrentHint()) return;
        if(HintCount <= 0) RechargeAndShowHint();
        else ShowHint();
    }
    public void RechargeAndShowHint()
    {
        ArcadiaSdkManager.CurrentAdPlacement = HintPlacement;
        ArcadiaSdkManager.Agent.ShowRewardedAd((int x) =>
        {
            GamePreference.hintCount++;
            ShowHint();
        });
    }
    public void ShowHint()
    {
        // return if already activated
        //if(HintManager.Instance.IsCurrentHintActive()) return;   
        HintManager.Instance.ShowCurrentHint();
        GamePreference.hintCount--;
        AnalyticsTracker.OnHintUsed();
        UpdateHintCountText();
    }
}
