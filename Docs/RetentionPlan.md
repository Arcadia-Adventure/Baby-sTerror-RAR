# Retention & Playtime Plan: Baby's Terror: Escape the Nanny

Last updated: **2026-12-23**. Branch: `BabyRagdoll-PickController-Improvement`.

This is the working plan for raising retention and playtime. It records the starting numbers, what has been done, how to check that it worked, and what to build next. Update the **Status** section whenever something ships or a test ends.

---

## 1. Goals

| Metric | Baseline (Nov–Dec 2026) | Target | Expected to move with |
|---|---|---|---|
| Night 1 completion (of starters) | 70% | ≥ 85% | Night 1 fix, ads test |
| Players reaching Night 5 (of Night 1 starters) | ~26% | ≥ 40% | Release A (revive, assist, free Replay) |
| D1 retention | ~22% | ≥ 28% | Ads test, Release A |
| Avg engagement time per active user (30 days) | 13m 44s | ≥ 20m | Release A, then B |
| DAU/MAU | 4.4% | ≥ 8% | Release B |
| D7 retention | ~3% | ≥ 6% | Release B |
| D30 retention | ~0–1% | ≥ 2% | Release C |
| ARPDAU | current | no worse than −5% | Revive and x2 rewarded ads offset fewer interstitials |

Healthy casual horror benchmarks are about D1 30–40%, D7 8–12% and DAU/MAU 10–20%.

---

## 2. Baseline data (why we're doing this)

Source: Firebase (Nov 11 – Dec 10, 2026) and GameAnalytics (last 30 days). Players were mostly on the live v41 build, which had 10 nights.

### Where players leave

| Night (v41) | ≈Started | Completed | Lost inside the night | Notes |
|---|---|---|---|---|
| 1 Who's at the Door? | ~2,560 | 1,780 | **~30%** | No Nanny, so nobody can die. Players leave from confusion, controls or boredom. |
| 2 | ~1,580 | 1,242 | ~21% | Plus 11% lost between N1 and N2. First `next_interstitial` fires here. |
| 3 | ~1,140 | 881 | ~23% | |
| 4 | ~820 | 656 | ~20% | |
| 5 Baby's Silent Tears | ~655 | 448 | **~32%** | Difficulty wall: fail/complete 61%. First Nanny at chase speed 3.0 with 34 damage. |
| 6–9 | 437 → 262 | 376 → 260 | 1–18% | Players who get this far are engaged. |
| 10 (finale) | ~263 | **230** | 12% | Only **9%** of starters finish, then there's nothing left to do. |

### Engagement

- 4.2k active users, of whom 3.4k are new, so **81% of actives are brand new**.
- Lifetime playtime is about **14 minutes** over 2 engaged sessions (about 1–2 nights each).
- DAU/MAU is 4.4%, DAU/WAU 18.1%, WAU/MAU 24.2%.

### What it means

1. **The first session is the biggest leak.** About 82% of players are gone before Night 6, and Night 1 alone loses 30%. Ads from Night 1 (Replay, Pause, Next) add friction exactly where players decide whether to stay.
2. **Night 5 is a difficulty wall.** v42 softened it, and revive and assist now soften walls like it in general.
3. **The best players run out of content.** Finishers cleared everything in a day or two and had no daily reason to return. This is the D7/D30 collapse.
4. **Playtime is short because players leave early.** Each extra night cleared adds about 3–5 minutes.

### Data problems found and fixed in v43

- Fails were counted twice in GameAnalytics: once on death and again on Replay.
- `session_end` was inflated about 6× because every full-screen ad looked like the app going to the background.
- `fail_count` was always 0.
- Level-end events had no fail cause or time in level.

Don't log `ad_impression` manually. AdMob already sends it to Firebase with revenue (about 35k events a month), so a manual one would double-count revenue.

---

## 3. Status: what's done

### 3.1 Firebase A/B test: fewer early interstitials (live, no build needed)

Set up **2026-12-11** in Remote Config → Add A/B testing experiment, on parameter `ads_settings`.

| Setting | Value |
|---|---|
| Targeting condition | **Android new users**: App = baby terror android AND First open after 12/11/2026 2:00 AM (PKT) |
| Exposure | **100%** (Firebase splits it 50/50 between Baseline and Variant A) |
| Activation event | none. The condition already selects new users, and `first_open` fires before the experiment is received. |
| Primary goal | Retention (1 day) |
| Other goals | Retention (4–7 days), Estimated AdMob or total revenue, `level_complete` |
| Run time | 4–5 weeks. **Review around 2027-01-15.** |

**Baseline** is the current live value:

```json
{
  "precache": false, "app_open": false, "interstitial": true, "rewarded": true, "banner": true,
  "ad_load_timeout": 8, "interstitial_cooldown": 0, "interstitial_max_per_session": 0,
  "interstitial_start_level": 0, "interstitial_every_n": 1,
  "banner_main_menu": true, "banner_level_select": true, "banner_gameplay": true
}
```

**Variant A** changes only two values: no interstitials on Nights 1–2, and after that at least 90 s since the last full-screen ad (interstitial, rewarded or app open).

```json
{
  "precache": false, "app_open": false, "interstitial": true, "rewarded": true, "banner": true,
  "ad_load_timeout": 8, "interstitial_cooldown": 90, "interstitial_max_per_session": 0,
  "interstitial_start_level": 3, "interstitial_every_n": 1,
  "banner_main_menu": true, "banner_level_select": true, "banner_gameplay": true
}
```

**How to decide**
- **Roll out Variant A to everyone** if Retention (1 day) is higher and revenue per user is no more than about 5% lower.
- **Keep Baseline** if retention is flat and revenue drops.
- **Run it longer** if the result is still unclear after 5 weeks. With about 110 installs a day, a 3-point D1 change needs roughly 3,000 users per group.

These caps apply to every interstitial (Next, Pause, Replay) through `ShouldSkipInterstitial` in `ArcadiaSdkManager.cs`, and the live v41/v42 builds already read them.

### 3.2 Release A (v43): submitted to Google Play on 2026-12-23

Commit `1ec47c16`, tag `26.12.23(43)`, version code 43, together with the ANR fixes.

Every behaviour change is behind a `game_settings` key (see section 6), so it can be A/B tested or switched off without a new build.

#### A1. Measurement fixes

| Change | Where |
|---|---|
| GameAnalytics no longer logs a second fail on Replay | `AA_AnalyticsManager.TrackLevelRetry` |
| Fail count and attempts persist per night (`AA_FailCount_<n>`, `AA_Attempts_<n>`). The fail count is cleared on a win. | `AnalyticsTracker.cs` |
| `level_fail`, `level_complete` and `level_end` carry `time_in_level`, `objective_index`, `attempt`, `fail_count`, `hints_used` and `revived`. Fails add `fail_cause` (`nanny_hit` / `pulled_from_hiding`). The always-−1 score was removed. | `FirebaseManager.LogLevelEnd`, `AA_AnalyticsManager.LevelEndDetails` |
| GameAnalytics design event `level:fail_cause:<night>:<cause>` | `AA_AnalyticsManager.GameFailAnalytics` |
| `session_end` and `app_foreground` fire once per real background trip. Focus lost to a full-screen ad is ignored. | `AppStateEventNotifier.SetBackground`, `ArcadiaSdkManager.IsShowingFullScreenAd` |
| Rewarded funnel: `rewarded_offered`, `rewarded_accepted`, `rewarded_granted` with `placement` (`revive_rewarded`, `hint_rewarded`, `replay_rewarded`) | `AA_AnalyticsManager.TrackRewarded`, `ArcadiaSdkManager`, `HintButton`, `UIManager` |
| New events `level_revive` and `assist_applied` | `AA_AnalyticsManager` |
| User properties `max_night_reached`, `total_sessions` and `is_payer`, set on each win | `AA_AnalyticsManager.SetUserProperties` |

#### A3. Less ad friction

- **Replay** reloads instantly with no ad (`replay_ad = false`). See `UIManager.ReplayBtn`.
- **Pause** shows no interstitial (`interstitial_on_pause = false`). See `UIManager.PauseBtn`.

#### A4. Revive with a rewarded ad

- On death, if `revive_enabled` is on, fewer than `revives_per_night` revives have been used, and a rewarded ad is loaded, the fail panel waits:
  - The death camera plays for 2.5 s, then a **Revive (5)** countdown appears with time frozen.
  - Revive takes Home's slot, Home moves to Replay's slot, and Replay moves to the free slot.
- **Accepting** shows the rewarded ad. When the ad closes:
  - health is full and the player has 2 s of invulnerability;
  - movement, crouch, sprint and the flashlight button are restored;
  - **the Nanny is knocked down** so the player has time to escape.
- **Declining**, or letting the countdown run out, ends in the normal fail, logged once.
- Files:
  - `GamePlayManager.PlayerDied / Revive / DeclineRevive / FailLevel`
  - `UIManager` revive region
  - `PlayerHealth.Revive`
  - `PlayerController.ResumeMovement`

#### A2.3. Adaptive assist

- After `assist_after_fails` fails (2 by default) on the same night, the next attempt applies these:
  - the Nanny runs at `assist_speed_mult` speed (0.9, clamped to 0.5–1) through `NannyStateManager.SpeedScale`;
  - the player gets **one free hint per night** (`AA_AssistHint_<n>`).
- See `GamePlayManager.ApplyAssistIfStuck`.

#### A5. Keep players in the session

- **Play goes straight into the next unplayed night** (`play_opens_next_night`). The main menu shows a caption "Night N: <mission>" above Play and a new **All Nights** button that opens Level Select. See `MainMenuManager.SetupPlayShortcut`.
- **The win panel can count down to the next night** (`auto_next_seconds`, off by default).

#### A6. Hygiene

- Removed the leading space from the IAP ID `com.babysterror.unlockalllevels` in `IAPProductCatalog.json` and `LevelSelection.unity`.
- Fixed an existing NullReferenceException loop in `NannyStateManager.PlayerHoldsTalisman`.

#### Verified in the editor

- **19 EditMode tests pass.** 14 of them are new, in `Assets/Scripts/Editor/Tests/RetentionTests.cs`. They cover:
  - remote-config defaults and partial JSON;
  - fail-count persistence and reset;
  - the assist threshold and speed clamp;
  - the Nanny `SpeedScale` in `Configure` and `Retune`.
- Play-mode checks:
  - Play opens the next night, and the caption and All Nights button show.
  - On death, the revive countdown runs with time frozen.
  - Timeout gives exactly one fail.
  - Accepting the revive, then closing the ad, gives full health with the Nanny knocked down.
  - Only one revive is allowed per night.
  - Assist applies 0.9 speed and a free hint.
  - Pause shows no ad.
  - Replay is instant with no ad.

### 3.3 Changed or dropped from the original plan

| Item | Decision | Why |
|---|---|---|
| Save migration v41 → v42 (`OpenLevels`) | **Dropped** | Old saves can't skip unplayed nights, and v41 and v42 installs can't be told apart on device. |
| "Continue: Night N" button | **Changed**: Play itself continues, plus an All Nights button | One clear main action |
| `days_since_install` user property | **Not added** | Firebase already has first-open cohorts. |
| `tutorial_overlay` key and Night 1 polish (A2.1/A2.2) | **Waiting on data** | See section 5.1. |

---

## 4. Before shipping v43

- [ ] Review unrelated local changes and keep them out of the Release A commit unless they're intended: `Assets/Scene/GamePlay.unity` (changed before this work), `Toon babies/.../eye2.mat`, `UserSettings/EditorUserSettings.asset`.
- [x] Commit the Release A scripts and `RetentionTests.cs`.
- [x] Raise `AndroidBundleVersionCode` from **42 → 43** in Player Settings.
- [ ] Check on a real Android device with Firebase DebugView (`adb shell setprop debug.firebase.analytics.app <package>`):
  - [ ] Each event appears once: `level_fail`/`level_complete`/`level_end` with the new parameters, `level_revive`, `assist_applied`, and `rewarded_offered`/`_accepted`/`_granted`.
  - [ ] Watching an interstitial or rewarded ad logs **no** `session_end`, and backgrounding the app logs exactly one.
  - [ ] The automatic `ad_impression` carries `value` and `currency`, which confirms AdMob is linked to Firebase.
  - [ ] Revive on device: the ad closes, health is full, and the Nanny is down.
- [ ] GameAnalytics live feed shows exactly **one Fail per death** and none on Replay.
- [ ] `game_settings` in the Firebase console still contains the live keys (`require_internet`, `show_update_on_start`, `rate_us_level`). Missing keys fall back to the in-app defaults, which are the new v43 behaviour.

### After v43 is live: A/B test Release A

The day-by-day checks, tests and decision rules after release are in [PostV43ChecksAndTests.md](PostV43ChecksAndTests.md).

| Setting | Value |
|---|---|
| Parameter | `game_settings` |
| Condition | App = baby terror android AND **Build number ≥ 43** AND First open after the v43 release date |
| Exposure | 100% |
| Primary goal | Retention (1 day). Also track Retention (4–7 days), revenue, and `level_complete`. |

- **Baseline (old v42 behaviour):** copy the live `game_settings` JSON and add
  `"replay_ad": true, "interstitial_on_pause": true, "revive_enabled": false, "assist_after_fails": 0, "play_opens_next_night": false`.
- **Variant A (v43 behaviour):** copy the live `game_settings` JSON and add
  `"replay_ad": false, "interstitial_on_pause": false, "revive_enabled": true, "assist_after_fails": 2, "play_opens_next_night": true`.

Each experiment value replaces the whole JSON string, so both variants must keep the live keys. Old builds ignore keys they don't know.

7–14 days after release, re-pull the **same** funnel (Night 1→10 completes), retention-by-cohort chart and Engagement report, and compare them with section 2.

---

## 5. Next work (not started)

### 5.1 Night 1 fix: first priority once the data is in

1. **Get the data.** From GameAnalytics, export design events `objective:completed:1:*` and `objective:stalled:1:*`. From Firebase, export `objective_completed` and `objective_stalled` filtered to level = 1, by `objective_index`. This shows which task loses the 30%: answering the door or finding the baby (task 1), or carrying the baby to the bedroom (task 2, which uses the ragdoll pick system this branch improves).
2. **Fix whatever the data points to.** Candidates:
   - a 3-step controls overlay (look / move / tap to pick up), shown once and saved with PrefKey `TutorialDone`, behind `game_settings.tutorial_overlay`;
   - a smoother ragdoll carry;
   - **an early scare beat** in the first 60 seconds (a Nanny `Glimpse` or a door slam using existing actions), so the horror promise lands immediately.
3. **Check it worked:** Night 1 completion goes from 70% to at least 85%.

### 5.2 Release B: reasons to come back daily (D7, DAU/MAU)

Start after the v43 numbers are in.

- **Stars per night:** one each for finishing, taking no hits and never being spotted. Show them on `LevelButton` and the win panel, so finished nights are worth replaying.
- **Nanny's Diary:** one hidden page per night (reuse `Collectible` / `WorldInteractable`), plus a Diary screen that tells the Nanny's backstory.
- **Soft currency:**
  - earned per night, star and diary page, with an optional x2 for a rewarded ad on the win panel;
  - spent on hints, revive tokens and cosmetics (flashlight colour, baby outfits);
  - stored in `GamePreference`/`PrefKeys`, not the unused `SaveData`.
- **7-day login calendar with a real streak**, using the saved but never-read `LastPlayTime`.
- **Honest notifications:** rewrite the `NotificationManager` messages around real hooks (reward ready, streak about to end, "Night N is waiting"), and add a settings toggle.

### 5.3 Release C: after the campaign (D30)

- **Daily Nightmare:** a date-seeded replay of one cleared night with one modifier:
  - Hunter Nanny;
  - Blackout via `PowerModule`;
  - a timer via `SurviveModule`;
  - no hints;
  - a fast Nanny via `Retune`.

  Built by cloning the `LevelDefinition` at runtime.
- **Nightmare Mode** after Night 20: every night with hard modifiers, with its own stars.
- **Story chapters:** batches of 5 new nights, with a remote-config countdown on the ending screen ("Chapter 2 in N days").

---

## 6. Reference

### Remote Config: `ads_settings` (`AdsRemoteSettings`)

| Key | Default | Meaning |
|---|---|---|
| `precache` | false | Preload ads at start |
| `app_open` | false | App-open ad on resume |
| `interstitial` / `rewarded` / `banner` | true | Master switches |
| `ad_load_timeout` | 8 | Seconds to wait for an ad to load |
| `interstitial_cooldown` | 0 | Minimum seconds since the last full-screen ad (interstitial, rewarded or app open) closed (0 = none) |
| `interstitial_max_per_session` | 0 | Cap per session (0 = unlimited) |
| `interstitial_start_level` | 0 | First night that can show interstitials |
| `interstitial_every_n` | 1 | Show on every Nth request that passes the other caps |
| `banner_main_menu` / `banner_level_select` / `banner_gameplay` | true | Banner per screen |

### Remote Config: `game_settings` (`GameRemoteSettings`)

| Key | Default | Meaning |
|---|---|---|
| `require_internet` | true | Block play without a connection |
| `show_update_on_start` | true | Show the in-app update prompt |
| `rate_us_level` | 1 | Rate Us shows after winning this night (0 = never) |
| `replay_ad` | **false** | Rewarded ad before Replay (old behaviour = true) |
| `interstitial_on_pause` | **false** | Interstitial when pausing (old = true) |
| `revive_enabled` | **true** | Offer revive for a rewarded ad (old = false) |
| `revives_per_night` | 1 | Revives allowed per attempt |
| `revive_countdown` | 5 | Seconds the revive offer stays up |
| `auto_hint_seconds` | **45** | v45. Seconds stuck on one task before its hint shows for free (0 = off, the old behaviour) |
| `auto_hint_until_night` | **1** | v45. The last night that gets the free hint |
| `assist_after_fails` | **2** | Fails on one night before assist kicks in (0 = off, the old behaviour) |
| `assist_speed_mult` | 0.9 | Nanny speed during assist, clamped to 0.5–1 |
| `auto_next_seconds` | 0 | Win-panel countdown to the next night (0 = off) |
| `play_opens_next_night` | **true** | Play goes straight into the next night (old = false) |

Both parameters are parsed with `JsonUtility.FromJsonOverwrite` onto the defaults, so a key left out of the console JSON keeps its in-app default, and unknown keys are ignored.

### Analytics added in v43

| Event / property | Parameters | Fired when |
|---|---|---|
| `level_fail`, `level_complete`, `level_end` | `level`, `level_name`, `level_design_version`, `time_in_level`, `objective_index`, `attempt`, `fail_count`, `hints_used`, `revived`, plus `fail_cause` on fails | A real night end (not on Replay) |
| `level_revive` | `level`, `objective_index`, `time_in_level` | Revive granted |
| `assist_applied` | `level`, `fail_count` | Assist given at night start |
| `rewarded_offered` / `_accepted` / `_granted` | `placement` | Each step of the rewarded funnel |
| GameAnalytics `level:fail_cause:<n>:<cause>`, `level:revive:<n>`, `level:assist:<n>`, `rewarded:<stage>:<placement>` | | Same moments, in GameAnalytics |
| User properties `max_night_reached`, `total_sessions`, `is_payer` | | Updated on each win |

Existing objective events, used for the Night 1 investigation:
- Firebase: `objective_completed`, `objective_stalled`, `level_abandon`
- GameAnalytics: `objective:completed:<n>:<i>`, `objective:stalled:<n>:<i>`

### Local save keys added

- `AA_FailCount_<n>`: fails on night *n* since its last win
- `AA_Attempts_<n>`: attempts on night *n*
- `AA_AssistHint_<n>`: the free assist hint has been given for night *n*

### Tests and tools

- EditMode tests: `Assets/Scripts/Editor/Tests/RetentionTests.cs`. Run them with `unity cmd test run --mode editor`. Results go to `~/Library/Application Support/Arcadia Adventure/Babys Terror_ Escape the Nanny/TestResults.xml`.
- Night playtests: `NightPlaytest.Play(n)` from `Loading.unity`.
