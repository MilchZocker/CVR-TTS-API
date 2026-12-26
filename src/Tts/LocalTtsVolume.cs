using System;

namespace TTSAPI.Tts;

/// <summary>
/// Mirrors CVR 2026.5.1's local text-to-speech volume handling so the mod can verify and
/// repair the Text-To-Speech mixer group. CVR computes gain = (level / 100)^2 and converts it
/// to decibels with 20 * log10(gain), which is 40 * log10(level / 100).
/// </summary>
public static class LocalTtsVolume
{
    public const string LevelSetting = "AudioLocalTTSLevel";
    public const string LegacySetting = "AudioLocalTTSVolume";
    public const string MixerParameter = "TTSAudio";
    public const float MinDb = -80f;
    public const int DefaultLevel = 100;

    public static float LevelToMixerDb(int level)
    {
        float normalized = Math.Clamp(level / 100f, 0f, 1.5f);
        float gain = normalized * normalized;
        if (gain <= 0f)
            return MinDb;

        float db = 20f * (float)Math.Log10(gain);
        return db < MinDb ? MinDb : db;
    }

    public static bool IsSilent(float db) => db <= -60f;
}
