using System;

[Serializable]
public class AdsRemoteSettings
{
    public bool precache = false;
    public bool app_open = false;
    public bool interstitial = true;
    public bool rewarded = true;
    public bool banner = true;
    public int ad_load_timeout = 8;

    // Seconds since the last full-screen ad (interstitial, rewarded or app open) closed.
    public int interstitial_cooldown = 0;
    // 0 = unlimited.
    public int interstitial_max_per_session = 0;
    public int interstitial_start_level = 0;
    // Shows on every Nth request that passes the other caps.
    public int interstitial_every_n = 1;

    public bool banner_main_menu = true;
    public bool banner_level_select = true;
    public bool banner_gameplay = true;
}

[Serializable]
public class GameRemoteSettings
{
    public bool require_internet = true;
    public bool show_update_on_start = true;
    public int rate_us_level = 1;

    // Retention (v43). Each one can be A/B tested from the Firebase console.

    // Show a rewarded ad before every Replay. Off: Replay reloads straight away.
    public bool replay_ad = false;
    // Show an interstitial when the Pause button is pressed.
    public bool interstitial_on_pause = false;

    // On death, offer to revive for a rewarded ad before the level fails.
    public bool revive_enabled = true;
    public int revives_per_night = 1;
    // Seconds the revive offer waits before it counts as declined.
    public int revive_countdown = 5;

    // After this many fails on the same night, slow the Nanny and give a free hint. 0 = off.
    public int assist_after_fails = 2;
    public float assist_speed_mult = 0.9f;

    // Stuck this many seconds on one task, on the first auto_hint_until_night nights: show its hint
    // for free. 0 = off.
    public int auto_hint_seconds = 45;
    public int auto_hint_until_night = 1;

    // Win screen counts down this many seconds, then starts the next night. 0 = off.
    public int auto_next_seconds = 0;
    // Main menu Play goes straight into the next unplayed night instead of level select.
    public bool play_opens_next_night = true;
}
