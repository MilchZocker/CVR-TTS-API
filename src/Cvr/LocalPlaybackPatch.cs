using System;
using System.Reflection;
using System.Threading;
using ABI_RC.Core;
using ABI_RC.Core.Savior;
using ABI_RC.Systems.Communications.Audio.TTS;
using HarmonyLib;
using MelonLoader;
using TTSAPI.Tts;
using UnityEngine;
using UnityEngine.Audio;

namespace TTSAPI;

/// <summary>
/// CVR 2026.5.1 split the old TTS volume into a received-TTS setting and a local-TTS setting
/// (<c>AudioLocalTTSLevel</c>). The local copy you hear is the TTS handler's AudioSource routed
/// through the Text-To-Speech mixer group, whose volume is the exposed <c>TTSAudio</c> parameter.
/// When the game (or another mod) leaves the mixer, the listener volume or the AudioSource in a
/// state that silences local playback, this postfix verifies them after every playback starts and
/// repairs them.
/// </summary>
[HarmonyPatch(typeof(Comms_TTSHandler), "PlayAudio")]
internal static class LocalPlaybackPatch
{
    private static readonly FieldInfo AudioSourceField = typeof(Comms_TTSHandler).GetField(
        "_audioSource", BindingFlags.Instance | BindingFlags.NonPublic);

    private static int _logged;
    private static int _warned;
    private static int _repairs;
    private static int _listenerRestored;

    [HarmonyPostfix]
    private static void Postfix(Comms_TTSHandler __instance)
    {
        if (!Enabled)
            return;

        try
        {
            EnsureAudible(__instance);
        }
        catch (Exception ex)
        {
            if (Interlocked.Exchange(ref _warned, 1) == 0)
                MelonLogger.Warning("[TTSAPI] Local playback check failed: " + ex.Message);
        }
    }

    /// <summary>
    /// Called every frame while TTS is playing. Another mod (for example the LLM-VR CVRBridge
    /// "cheap profile") can force AudioListener.volume to 0 every few seconds; keep the local
    /// TTS copy audible for the whole clip.
    /// </summary>
    internal static void Tick()
    {
        if (!Enabled)
            return;

        try
        {
            Comms_TTSHandler handler = Comms_TTSHandler.Instance;
            if (handler == null || !handler.IsPlaying)
                return;
            if (AudioListener.volume > 0.001f)
                return;
            if (ReadLocalTtsLevel() <= 0)
                return;

            AudioListener.volume = 1f;
            int restored = Interlocked.Increment(ref _listenerRestored);
            if (restored <= 3 || restored % 50 == 0)
            {
                MelonLogger.Msg(
                    $"[TTSAPI] Restored AudioListener.volume 0->1 while TTS was playing ({restored}); " +
                    "another mod or the game is muting all Unity audio.");
            }
        }
        catch (Exception ex)
        {
            if (Interlocked.Exchange(ref _warned, 1) == 0)
                MelonLogger.Warning("[TTSAPI] Local playback tick failed: " + ex.Message);
        }
    }

    private static bool Enabled => ModConfig.FixLocalPlayback == null || ModConfig.FixLocalPlayback.Value;

    private static void EnsureAudible(Comms_TTSHandler handler)
    {
        AudioSource source = AudioSourceField != null ? AudioSourceField.GetValue(handler) as AudioSource : null;
        if (source == null)
            return;

        int level = ReadLocalTtsLevel();
        float expectedDb = LocalTtsVolume.LevelToMixerDb(level);
        float listenerBefore = AudioListener.volume;

        AudioMixerGroup group = RootLogic.Instance != null ? RootLogic.Instance.ttsSfx : null;
        AudioMixer mixer = group != null ? group.audioMixer : null;
        bool hasParam = false;
        float currentDb = 0f;
        if (mixer != null)
            hasParam = mixer.GetFloat(LocalTtsVolume.MixerParameter, out currentDb);

        string action = "none";
        void Note(string part) => action = action == "none" ? part : action + "+" + part;

        if (mixer != null && hasParam)
        {
            if (Math.Abs(currentDb - expectedDb) > 0.5f)
            {
                mixer.SetFloat(LocalTtsVolume.MixerParameter, expectedDb);
                Note($"mixer {currentDb:0.##}->{expectedDb:0.##}dB");
            }
        }
        else if (group != null)
        {
            // The exposed parameter is missing in this game build; route the source around the
            // dedicated group so CVR's own AudioSource still reaches the master bus.
            source.outputAudioMixerGroup = null;
            Note("bypass mixer");
        }

        if (source.volume < 0.999f || source.volume > 1.001f)
        {
            source.volume = 1f;
            Note("volume");
        }

        if (source.mute)
        {
            source.mute = false;
            Note("unmute");
        }

        if (!source.ignoreListenerVolume)
        {
            source.ignoreListenerVolume = true;
            Note("ignoreListenerVolume");
        }

        if (!source.ignoreListenerPause)
            source.ignoreListenerPause = true;

        if (!source.enabled)
            source.enabled = true;

        if (listenerBefore <= 0.001f && level > 0)
        {
            AudioListener.volume = 1f;
            Note($"listenerVol {listenerBefore:0.##}->1");
        }

        if (!source.isPlaying && source.clip != null)
        {
            source.Play();
            Note("play");
        }

        string mixerName = mixer != null ? mixer.name : "null";
        string groupName = group != null ? group.name : "null";
        string outputGroup = source.outputAudioMixerGroup != null ? source.outputAudioMixerGroup.name : "null";
        float clipSeconds = source.clip != null ? source.clip.length : 0f;

        bool first = Interlocked.Exchange(ref _logged, 1) == 0;
        if (action != "none")
        {
            int repairs = Interlocked.Increment(ref _repairs);
            if (first || repairs <= 3 || repairs % 50 == 0)
            {
                MelonLogger.Msg(
                    $"[TTSAPI] Local TTS playback repaired ({repairs}): level={level} expected={expectedDb:0.##}dB " +
                    $"mixer={mixerName} group={groupName} outputGroup={outputGroup} " +
                    $"paramFound={hasParam} mixerDb={(hasParam ? currentDb.ToString("0.##") : "n/a")} " +
                    $"srcVol={source.volume:0.##} srcMute={source.mute} ignoreListenerVol={source.ignoreListenerVolume} " +
                    $"playing={source.isPlaying} clip={clipSeconds:0.##}s " +
                    $"listenerVol={listenerBefore:0.##}->{AudioListener.volume:0.##} listenerPause={AudioListener.pause} action={action}");
            }
        }
        else if (first)
        {
            MelonLogger.Msg(
                $"[TTSAPI] Local TTS playback: level={level} expected={expectedDb:0.##}dB " +
                $"mixer={mixerName} group={groupName} outputGroup={outputGroup} " +
                $"paramFound={hasParam} mixerDb={(hasParam ? currentDb.ToString("0.##") : "n/a")} " +
                $"srcVol={source.volume:0.##} srcMute={source.mute} ignoreListenerVol={source.ignoreListenerVolume} " +
                $"playing={source.isPlaying} clip={clipSeconds:0.##}s " +
                $"listenerVol={listenerBefore:0.##} listenerPause={AudioListener.pause}");
        }
    }

    private static int ReadLocalTtsLevel()
    {
        MetaPort meta = MetaPort.Instance;
        if (meta == null || meta.settings == null)
            return LocalTtsVolume.DefaultLevel;

        int level = meta.settings.GetSettingsInt(LocalTtsVolume.LevelSetting, -1);
        if (level >= 0)
            return level;

        level = meta.settings.GetSettingsInt(LocalTtsVolume.LegacySetting, -1);
        if (level >= 0)
            return level;

        // Pre-2026.5.1 builds had a single TTS volume (AudioTTSVolume) that drove the local copy.
        level = meta.settings.GetSettingsInt("AudioTTSVolume", -1);
        return level >= 0 ? level : LocalTtsVolume.DefaultLevel;
    }
}
