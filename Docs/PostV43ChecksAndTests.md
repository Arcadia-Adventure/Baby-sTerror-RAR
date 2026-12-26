# v43 Post-Release Checks & Tests

Last updated: **2026-12-26**. Related: [RetentionPlan.md](RetentionPlan.md) has the goals, the baseline data and the Release B/C roadmap.

v43 (version code 43, tag `26.12.23(43)`, commit `1ec47c16`) was submitted to Google Play on **2026-12-23**. It contains Release A:
- analytics fixes;
- revive for a rewarded ad;
- free Replay;
- no interstitial on Pause;
- adaptive assist;
- Play goes straight to the next night;
- the IAP ID fix;
- the ANR fixes.

This doc lists what to check after it goes live, which A/B tests run, and how to decide them.

**Day 0** is the day v43 goes live on Play. Dates in brackets assume Day 0 is about Dec 26.

---

## At a glance

| When | What | Section |
|---|---|---|
| Before Day 0 | Console checks, GA4 dimensions, draft the Release A test | [1](#1-before-v43-goes-live) |
| Day 0 | Device checks from the Play build, start the Release A test | [2](#2-day-0-device-checks) |
| Days 1–3 | Crash and ANR watch | [4](#4-days-13-stability) |
| Days 7–14 (Jan 2–9) | First data read, Night 1 breakdown | [5](#5-days-714-first-data-read) |
| **Jan 15, 2027** | Decide the ads test | [6](#6-jan-15-decide-the-ads-test) |
| Day 35 (Jan 30) | Decide the Release A test | [7](#7-day-35-decide-the-release-a-test) |
| After that | Next tests (Night 1 fix in v44, tuning) | [8](#8-next-tests-queue) |

## Experiments running

| Test | Remote Config parameter | Who | Variant A | Decide on |
|---|---|---|---|---|
| **Ads:** no interstitials on Nights 1–2 (live since 2026-12-11) | `ads_settings` | Android new users, first open after 12/11/2026 | `interstitial_start_level` 3, `interstitial_cooldown` 90 | Jan 15, 2027 |
| **Release A:** v43 behaviour vs v42 behaviour (starts Day 0) | `game_settings` | Build ≥ 43 and first open after Day 0 | the v43 defaults | Day 35 |

- **The two tests run at the same time.** They change different parameters, and Firebase assigns users to each test separately, so each test still compares across all of its users.
- **Ads test interim reading** (about 2026-12-22, 903 users):

  | Metric | Baseline (449) | Variant A (454) | Difference | p |
  |---|---|---|---|---|
  | D1 retention | 21.6% (97) | 22.2% (101) | +0.6 points (CI −3.9 to +5.2) | ~0.4 |
  | D4–7 retention | 4.7% (21) | 6.2% (28) | +1.5 points (CI −1.0 to +4.0) | 0.16 |

  - Enrollment is about **75 users a day**.
  - D1 is flat. D4–7 leans positive, but the whole gap is 7 users.
  - The experiment has **no revenue goal**, so per-variant revenue has to come from GA4 (section 1).

---

## 1. Before v43 goes live

- [ ] **Firebase → Remote Config → `game_settings`:** the live JSON still contains `require_internet`, `show_update_on_start` and `rate_us_level`. A key missing from the console JSON falls back to its in-app default.
- [ ] **Register the ads test's user property in GA4** (Admin → Data display → Custom definitions → Create custom dimension):
  - **Scope:** User.
  - **User property:** `firebase_exp_<N>`. N is the experiment number; confirm the exact name in DebugView (section 2).
  - **Values:** `0` = Baseline, `1` = Variant A.
  - **Do it now.** Custom dimensions only collect data from the day they are created.
- [ ] **Create the Release A experiment as a draft** (Remote Config → Add A/B test, parameter `game_settings`):
  - **Condition:** App = baby terror android AND Build number ≥ 43 AND First open after the Day 0 time.
  - **Exposure:** 100%.
  - **Primary goal:** Retention (1 day).
  - **Other goals:**
    - Retention (4–7 days);
    - **Estimated AdMob revenue**;
    - **Estimated total revenue**;
    - `level_complete`.

    Add the revenue goals at creation. The ads test was created without them.
  - **Values:** each one replaces the whole JSON string, so both must keep the three live keys with their current values.

    Baseline (v42 behaviour):

    ```json
    { "require_internet": LIVE, "show_update_on_start": LIVE, "rate_us_level": LIVE,
      "replay_ad": true, "interstitial_on_pause": true, "revive_enabled": false,
      "assist_after_fails": 0, "play_opens_next_night": false }
    ```

    Variant A (v43 behaviour):

    ```json
    { "require_internet": LIVE, "show_update_on_start": LIVE, "rate_us_level": LIVE,
      "replay_ad": false, "interstitial_on_pause": false, "revive_enabled": true,
      "assist_after_fails": 2, "play_opens_next_night": true }
    ```

    Replace each `LIVE` with the value from the live `game_settings`.

---

## 2. Day 0: device checks

Use the **Play Store build**, not an editor build.

### Setup

```sh
adb shell setprop debug.firebase.analytics.app com.OmmyGames.BabysTerror   # turn DebugView on
adb shell setprop debug.firebase.analytics.app .none.                      # turn it off afterwards
```

Then open Firebase → Analytics → DebugView and pick the device.

**Pick the right phone:**
- **Fresh install:** a new user, enrolled in both tests and given a random arm. Use it to check experiment assignment.
- **Phone updated from v42:** not in the Release A test, so it gets the v43 defaults (revive and assist on). Use it for the revive and assist checks.
- Release builds don't print the SDK's ad-cap logs (`enableLogs` is off in `ArcadiaSdkManager.prefab`). Check ads through `ad_impression` in DebugView instead.

### Checks

| # | Do | Expect |
|---|---|---|
| 1 | Fresh install, launch | `first_open` and `session_start`. The user properties `firebase_exp_<N>` (ads) and `firebase_exp_<M>` (Release A) appear. Write down the numbers and this phone's arms. |
| 2 | Main menu | A "Night N: <mission>" caption above Play, and an **All Nights** button that opens Level Select. *(Release A Variant A or a v42 updater only.)* |
| 3 | Win Night 1 | One `level_complete` and one `level_end`, carrying `time_in_level`, `objective_index`, `attempt`, `fail_count`, `hints_used` and `revived`. |
| 4 | Next after Night 1 and after Night 2 | Ads Variant A: **no** interstitial `ad_impression`. Ads Baseline: one interstitial. |
| 5 | Any full-screen ad | `ad_impression` carries `value` and `currency` (this confirms AdMob is linked). **No `session_end`** while the ad shows. |
| 6 | Pause | No interstitial (v43 default). |
| 7 | Die to the Nanny | The death camera, then a **Revive (5)** countdown with time frozen, and `rewarded_offered` (`placement` = `revive_rewarded`). |
| 8 | Accept the revive | `rewarded_accepted`, the ad, `rewarded_granted`, `level_revive`. Health is full, the Nanny is knocked down, and movement, crouch, sprint and the flashlight work. A second death that night: **no** offer. |
| 9 | Die and decline (or let the countdown run out) | **One** `level_fail` with `fail_cause` (`nanny_hit` / `pulled_from_hiding`). |
| 10 | Replay | Reloads at once with no ad. |
| 11 | Fail the same night twice, then start it again | `assist_applied` (`level`, `fail_count`). The Nanny is slower and there's one free hint. |
| 12 | Background the app, wait a minute, return | Exactly **one** `session_end` and **one** `app_foreground`. |
| 13 | Level Select → Unlock All Levels | The product shows a price (the IAP ID fix). No purchase is needed. |

**GameAnalytics live feed:**
- [ ] exactly one Fail per death and none on Replay;
- [ ] a `level:fail_cause:<night>:<cause>` design event on each fail.

**Then:**
- [ ] Start the Release A experiment.
- [ ] Register its `firebase_exp_<M>` in GA4, the same way as in section 1.

---

## 3. Switches (no new build needed)

| Problem | Change in `game_settings` |
|---|---|
| Revive broken or confusing | `revive_enabled: false` |
| Assist buggy or too easy | `assist_after_fails: 0` |
| Play → next night confuses players | `play_opens_next_night: false` |
| Revenue falls too far | `interstitial_on_pause: true` and/or `replay_ad: true` |
| Win panel needs a push | `auto_next_seconds: 5` (test it first) |

- **Players in a running experiment get the experiment's value, not the live one.** To change behaviour for them, stop the experiment first, then change the live value.
- **The ANR fixes and analytics changes have no switch.** If they cause trouble, halt the rollout: Play Console → Production → Halt rollout.

---

## 4. Days 1–3: stability

- [ ] **Crashlytics:** crash-free users for v43 are no worse than for v42.
- [ ] **Play Console → Android vitals:**
  - user-perceived crash rate under **1.09%**;
  - user-perceived ANR rate under **0.47%**.

  These are Play's "bad behaviour" thresholds.
- [ ] **ANR clusters:** compare them with v42. All were "Input dispatching timed out".

  | Cluster | v42 share |
  |---|---|
  | `nativePollOnce` | about 46% |
  | Firebase measurement "Slow Binder call" | 5.3% |
  | `art::ConditionVariable::WaitHoldingLocks` | 3.5% |
  | `__futex_wait_ex` | 3.5% |

  v43 fixed two causes: AdMob callbacks now run on the Unity thread, and `NotificationManager` no longer does work on `OnApplicationPause(true)`. The `nativePollOnce` share should fall.
- [ ] **If the Firebase binder cluster persists,** turn off `google_analytics_automatic_screen_reporting_enabled` in v44.
- [ ] **New in v43: `WebViewChromium.evaluateJavaScript`** (1 event, 1 user, seen 2026-12-25). The main thread was stuck running JavaScript in a WebView, most likely an ad's, on Chrome 101 from May 2022. Act only if it reaches several users or newer WebView versions. The full stack trace shows which SDK called it.

---

## 5. Days 7–14: first data read

### Read the data correctly

- **Some numbers fall because of the analytics fixes, not gameplay:**
  - GameAnalytics fails drop by about half, because fails were counted twice before;
  - `session_end` drops about 6×, because ads no longer log it.
- **Compare completions, retention and engagement time.** Don't compare fails or session counts across v42 and v43.
- **Treat before/after comparisons with care.** Christmas and New Year installs behave differently from the November baseline. Trust the A/B groups more.

### Pull and record

| Pull | Source | It answers |
|---|---|---|
| Night 1 drop by `objective_index` | Firebase `objective_completed` / `objective_stalled` / `level_abandon`, level = 1; GameAnalytics `objective:completed:1:*`, `objective:stalled:1:*` | Which Night 1 task loses the 30%. **This decides the v44 fix (section 8).** |
| Night 1→20 completions per starter | GameAnalytics progression | The funnel vs the baseline in RetentionPlan section 2 |
| `fail_cause` and `time_in_level` per night | `level_fail`; GameAnalytics `level:fail_cause` | Where the Nanny walls are now |
| Revive funnel | `rewarded_offered` → `_accepted` → `_granted` (`revive_rewarded`), `level_revive` | Take-up rate, and whether revived players finish the night |
| Assist | `assist_applied`, then `level_complete` on the same night | Whether assist gets stuck players through |
| D1 and engagement time per user | Firebase | vs ~22% and 13m 44s |
| ANR clusters | Play Console | vs v42 (section 4) |

Write the results into the [scorecard](#scorecard) and the [results log](#results-log).

---

## 6. Jan 15: decide the ads test

**Get revenue per variant.** In GA4 Explore → Free form:
- **rows:** the `firebase_exp_<N>` dimension;
- **metrics:** Total users, Total ad revenue, Publisher ad impressions;
- **interstitials per user:** filter by Ad format = Interstitial.

Revenue only covers the days since the dimension was registered (section 1). Take D1 and D4–7 from the experiment page.

**Decide:**
- **Roll out Variant A** (experiment page → Roll out) if revenue per user is down **no more than 5%** and D4–7 is no worse.
- **Keep Baseline** if revenue is down more than 5% with no retention gain. Then optionally test a milder version: `interstitial_start_level` 2, `interstitial_cooldown` 60.
- **Don't wait for D1 to become significant.** A 3-point change needs about 3,200 users per group, which at about 75 a day is early March. The interim result already rules out a D1 gain larger than about 5 points, so early ads aren't the main D1 problem.

---

## 7. Day 35: decide the Release A test

- **There will be about 1,300 users per group by then.** D1 can only show changes of 4–5 points or more.
- **Decide on all of these together:**

  | Measure | Roll out Variant A if |
  |---|---|
  | Revenue per user (experiment revenue goals) | No more than 5% lower. Revive rewarded ads should make up for fewer interstitials. |
  | Night 1 starters reaching Night 5 | Higher (target ≥ 40%) |
  | `level_complete` per user | Higher |
  | Engagement time per user | Higher |
  | D1 and D4–7 retention | No worse |

- **After rolling out, tune one key per test:**
  - `revives_per_night` 2;
  - `assist_after_fails` 1;
  - `auto_next_seconds` 5.

---

## v44: AdMob only

The Liftoff, Meta, Pangle and Unity Ads adapters and the unused LevelPlay SDK were removed from the project on 2026-12-26 (Android and iOS).

**Why:** AdMob mediation report, about 30 days:

| Source | Earned | Share | Note |
|---|---|---|---|
| AdMob Network | $13.35 | 80% | |
| Unity Ads | $1.82 | 11% | 6.1 s average load time, 38% of loaded ads shown |
| Pangle | $1.02 | 6% | |
| Liftoff | $0.45 | 3% | Won 7,465 auctions, showed 169 ads |
| Meta | no row | 0% | |

**Side effect:** the AdMob Android SDK goes from 25.5.0 to 25.4.0. Only the Pangle adapter asked for 25.5.0, and 25.4.0 is what the AdMob Unity plugin 11.5.0 declares.

**Side effect, fixed 2026-12-26:** the Unity Ads SDK carried the code-shrinking rule that kept Google's billing classes, so the first v44 build had no `BillingClient` and purchases could not work. The rule is now in `Assets/Plugins/Android/PlayCoreKeepRules.androidlib/proguard.txt`. That file was never applied before (v43 shipped without the in-app review and update classes), so `mainTemplate.gradle` now names it. Do not ship a v44 build made before this fix.

- [ ] **AdMob console:** remove the four partners from the mediation groups (this also covers v41–v43 players). Check for unpaid balances first.
- [ ] **AdMob console:** turn off house ads on interstitials unless they promote another game. They were 25% of impressions and earned $0. Keep them on rewarded ads.
- [ ] **v44 build (after the fix):** no Vungle, Meta, ironSource, Unity Ads or ByteDance entries, `AD_ID` still there, and `BillingClient` and `ReviewManagerFactory` present in the dex. The first build passed the partner and `AD_ID` checks at 235.8 MB (v43: 248.4 MB) but had no billing classes.
- [ ] **From internal testing, on a device:** both purchases (Remove Ads, Unlock All Levels) show a price and complete with a license tester account.
- [ ] **From internal testing, on a device:** the rating request runs without a `[StoreReviewManager]` warning in logcat. Google may choose not to show the popup.
- [ ] **On a device:** a banner, an interstitial and a rewarded ad (hint and revive) load, show and close, and the reward is granted.
- [ ] **1–2 weeks later:** ad revenue per daily user is no worse than $0.0027.

---

## v45: store page and Night 1

- **Remote Config was emptied on 2026-12-25** (Console, versions 7 to 11). The "Allow user play without internet" test was rolled out with its Baseline, then `game_settings` and `ads_settings` were deleted. Every player now gets the in-app defaults: internet required, no interstitial caps. **The ads test in section 6 can't be decided from new data unless it is set up again.**
- **Store page (2026-12-26):** new name "Baby Terror: Escape the Nanny" and new text in en-GB, es-419, pt-BR and id. The old text described playing as the baby, which is not the game. The old text and pictures are in `fastlane/previous-listing/`.
- **Night 1:** after 45 s on one task the hint shows for free (`auto_hint_seconds`, `auto_hint_until_night`). Events: Firebase `auto_hint`, GameAnalytics `objective:auto_hint:<night>:<task>`. The controls overlay still waits for the drop-off data in section 5.
- **Baby's eyes:** v44 shipped with red eyes on every night, because the possessed nights write to the shared material and never reset it. `BabyModule` now sets the colour every night.

- [ ] **Play Console:** redo the content rating questionnaire (it was Everyone / PEGI 3) and check the target age and Data safety form.
- [ ] **After that:** `fastlane pictures`, then the new icon with `fastlane icon`.
- [ ] **v45 build:** the launcher shows the new name, the baby's eyes are normal on Night 1, and the free hint appears.

---

## 8. Next tests (queue)

| Test | Build | Parameter | Starts |
|---|---|---|---|
| Night 1 fix (`tutorial_overlay` and the fix chosen from section 5) | v44 | `game_settings` **after** Release A is rolled out; otherwise a new parameter such as `onboarding_settings` | When v44 is live |
| Release A tuning (one key per test) | v43 | `game_settings` | After section 7 |
| Milder ads variant (only if Baseline wins on Jan 15) | v43 | `ads_settings` | After section 6 |

**The Night 1 fix depends on where players drop** (from section 5):

| Drop at | Fix |
|---|---|
| Task 1 (the door, finding the baby) | A 3-step controls overlay (look / move / tap), shown once (PrefKey `TutorialDone`), plus an early scare beat in the first 60 s (a Nanny Glimpse or a door slam) |
| Task 2 (carrying the baby to the bedroom) | The ragdoll carry polish from `BabyRagdoll-PickController-Improvement`, plus a pickup prompt or highlight |
| Long stalls with no fail | An automatic hint after N seconds stalled on an objective |

**Target:** Night 1 completion goes from 70% to at least 85%.

---

## Rules for every test

- **No more than two experiments at a time, each on its own Remote Config parameter.** A variant replaces the whole JSON string, so two tests on `game_settings` would overwrite each other.
- **One behaviour change per test.** The old behaviour must stay reachable through a key.
- **Add revenue goals when you create the experiment.** You may not be able to add them once it's running.
- **Register `firebase_exp_<N>` in GA4 on the day each test starts.**
- **Update this doc and the Status section of [RetentionPlan.md](RetentionPlan.md)** whenever a test starts or ends, or a build ships.

---

## Scorecard

| Metric | Baseline (v41/v42) | Day 14 | Day 35 | Target |
|---|---|---|---|---|
| Night 1 completion (of starters) | 70% | | | ≥ 85% |
| Night 1 starters reaching Night 5 | ~26% | | | ≥ 40% |
| D1 retention | ~22% | | | ≥ 28% |
| D4–7 retention (ads test, Baseline / Variant A) | 4.7% / 6.2% | | | |
| Engagement time per active user (30 days) | 13m 44s | | | ≥ 20m |
| Revive take-up (accepted ÷ offered) | n/a | | | |
| ARPDAU (ads) | $0.0027 (about 30 days to Dec 2026) | | | no worse than −5% |
| User-perceived crash rate | v42 | | | < 1.09% |
| User-perceived ANR rate | v42 | | | < 0.47% |

## Results log

| Date | What | Result | Decision |
|---|---|---|---|
| 2026-12-11 | Ads test started | n/a | n/a |
| 2026-12-22 | Ads test interim (903 users) | D1 flat (+0.6 points); D4–7 +1.5 points (p = 0.16) | Keep running |
| 2026-12-23 | v43 submitted to Google Play | n/a | n/a |
| 2026-12-26 | AdMob mediation report (about 30 days) | $16.64 in total, 80% from AdMob | Go AdMob only in v44 |
| | | | |
