using System;
using System.Collections.Generic;
using Ommy.Audio;
using UnityEngine;

/// <summary>
/// Her voice has two layers on one source:
/// - a background loop (breathing, chase growl) that NannyStateManager requests every frame from her state;
/// - one-shots (attack, scream, death) that cut the loop and always play to the end.
/// The loop only comes back once the one-shot has finished, and only if her state still asks for it.
/// </summary>
public class NannyAudioController : MonoBehaviour
{
    [Serializable]
    public class AudioEntry
    {
        public NannySound sound;
        public AudioClip clip;
    }

    [Tooltip("Breathing, growls, screams and attacks. Keep this one spatial so the player can locate her.")]
    [SerializeField] private MyAudioSource voiceSource;
    [Tooltip("Looping footstep clip, played only while she is actually moving.")]
    [SerializeField] private MyAudioSource footStepSource;
    [SerializeField] private float[] footStepVolumeRange = { 0.8f, 1f };
    [SerializeField] private List<AudioEntry> audioEntries = new();
    [Tooltip("Played through the door she is pounding on. Empty falls back to the door-break SFX.")]
    [SerializeField] private AudioClip doorBangClip;

    public AudioClip DoorBangClip => doorBangClip;

    Dictionary<NannySound, AudioClip> _clipLookup;
    NannySound _playingLoop = NannySound.None;
    bool _oneShotPlaying;

    bool OneShotPlaying => _oneShotPlaying && voiceSource.isPlaying;

    private void Awake()
    {
        _clipLookup = new Dictionary<NannySound, AudioClip>();
        foreach (var entry in audioEntries)
            _clipLookup[entry.sound] = entry.clip;

        foreach (NannySound sound in Enum.GetValues(typeof(NannySound)))
        {
            if (sound != NannySound.None && (!_clipLookup.TryGetValue(sound, out var clip) || clip == null))
                Debug.LogError($"[NannyAudioController] No clip for {sound} in Audio Entries.", this);
        }
    }

    /// <summary>
    /// The background loop her state wants: Breathing, Chasing, or None for silence. Safe to call every frame.
    /// Waits for a running one-shot to finish rather than cutting it.
    /// </summary>
    public void SetLoop(NannySound loop)
    {
        if (OneShotPlaying)
            return;
        _oneShotPlaying = false;

        if (loop == NannySound.None)
        {
            if (_playingLoop != NannySound.None)
                Stop();
            return;
        }

        if (_playingLoop == loop && voiceSource.isPlaying)
            return;

        StartVoice(loop, true);
        _playingLoop = loop;
    }

    /// <summary>Cuts the loop (or an earlier one-shot) and plays this one through.</summary>
    public void PlayOneShot(NannySound sound)
    {
        StartVoice(sound, false);
        _playingLoop = NannySound.None;
        _oneShotPlaying = true;
    }

    public void Stop()
    {
        voiceSource.loop = false;
        voiceSource.Stop();
        _playingLoop = NannySound.None;
        _oneShotPlaying = false;
    }

    void StartVoice(NannySound sound, bool loop)
    {
        voiceSource.Stop();
        voiceSource.loop = loop;
        voiceSource.clip = _clipLookup[sound];
        voiceSource.Play();
    }

    public void SetFootstepsActive(bool active)
    {
        if (!active)
        {
            footStepSource.Stop();
            return;
        }

        if (footStepSource.isPlaying)
            return;

        footStepSource.volume = UnityEngine.Random.Range(footStepVolumeRange[0], footStepVolumeRange[1]);
        footStepSource.pitch = UnityEngine.Random.Range(0.8f, 1.1f);
        footStepSource.Play();
    }
}
