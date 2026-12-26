using System;

namespace TTSAPI.Tts;

/// <summary>Endpoint defaults and BaseUrl resolution shared by the hosted providers.</summary>
public static class TtsEndpoints
{
    public const string LocalDefaultBaseUrl = "http://127.0.0.1:8080";

    /// <summary>
    /// Hosted providers ignore the mod's default localhost BaseUrl and use their own cloud
    /// endpoint unless the user configured a different BaseUrl.
    /// </summary>
    public static string ResolveBaseUrl(string configured, string providerDefault)
    {
        string value = (configured ?? "").Trim().TrimEnd('/');
        if (value.Length == 0 || IsLocalDefault(value))
            return providerDefault.TrimEnd('/');

        return value;
    }

    public static bool IsLocalDefault(string url)
    {
        string value = (url ?? "").Trim().TrimEnd('/');
        return string.Equals(value, "http://127.0.0.1:8080", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(value, "http://localhost:8080", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Returns the primary language subtag ("en-US" -> "en"), or the fallback.</summary>
    public static string PrimaryLanguage(string language, string fallback)
    {
        string value = (language ?? "").Trim();
        if (value.Length == 0)
            return fallback;
        int dash = value.IndexOf('-');
        return dash > 0 ? value.Substring(0, dash) : value;
    }

    /// <summary>Derives "en-US" from a voice id like "en-US-AriaNeural", or returns the fallback.</summary>
    public static string LanguageFromVoice(string voice, string fallback)
    {
        string value = (voice ?? "").Trim();
        string[] parts = value.Split('-');
        if (parts.Length >= 2 && parts[0].Length == 2 && parts[1].Length == 2)
            return parts[0] + "-" + parts[1];
        return fallback;
    }
}
