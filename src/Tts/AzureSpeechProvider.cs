using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Threading;

namespace TTSAPI.Tts;

/// <summary>
/// Azure AI Speech text-to-speech. Posts SSML to the regional endpoint and asks for a
/// 24 kHz 16-bit mono WAV (<c>riff-24khz-16bit-mono-pcm</c>).
/// </summary>
public sealed class AzureSpeechProvider : ITtsProvider
{
    public const string OutputFormat = "riff-24khz-16bit-mono-pcm";
    public const string DefaultVoice = "en-US-AriaNeural";
    public const string DefaultLanguage = "en-US";

    private static readonly HttpClient SharedHttp = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };

    private readonly TtsSettings _settings;
    private readonly HttpClient _http;

    public AzureSpeechProvider(TtsSettings settings, HttpClient httpClient = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _http = httpClient ?? SharedHttp;
    }

    public static string ResolveBaseUrl(TtsSettings settings)
    {
        string configured = (settings.BaseUrl ?? "").Trim().TrimEnd('/');
        if (configured.Length > 0 && !TtsEndpoints.IsLocalDefault(configured))
            return configured;

        string region = (settings.Region ?? "").Trim();
        if (region.Length == 0)
            throw new TtsProviderException("Azure Speech requires Region (for example 'westeurope') or an explicit BaseUrl (https://<region>.tts.speech.microsoft.com).");

        return $"https://{region}.tts.speech.microsoft.com";
    }

    public static string BuildUrl(TtsSettings settings)
    {
        string baseUrl = ResolveBaseUrl(settings);
        return baseUrl.EndsWith("/cognitiveservices/v1", StringComparison.OrdinalIgnoreCase)
            ? baseUrl
            : baseUrl + "/cognitiveservices/v1";
    }

    public static string BuildSsml(TtsSettings settings, string text, string voice)
    {
        string voiceName = string.IsNullOrWhiteSpace(voice) ? settings.Voice : voice;
        if (string.IsNullOrWhiteSpace(voiceName))
            voiceName = DefaultVoice;
        voiceName = voiceName.Trim();

        string language = string.IsNullOrWhiteSpace(settings.Language)
            ? TtsEndpoints.LanguageFromVoice(voiceName, DefaultLanguage)
            : settings.Language.Trim();

        string content = EscapeXml(text ?? "");
        if (settings.Speed > 0f && float.IsFinite(settings.Speed) && Math.Abs(settings.Speed - 1f) > 0.001f)
        {
            int percent = (int)Math.Round((settings.Speed - 1f) * 100f);
            string rate = percent >= 0 ? "+" + percent.ToString(CultureInfo.InvariantCulture) : percent.ToString(CultureInfo.InvariantCulture);
            content = $"<prosody rate='{rate}%'>{content}</prosody>";
        }

        return $"<speak version='1.0' xml:lang='{EscapeXml(language)}'><voice name='{EscapeXml(voiceName)}'>{content}</voice></speak>";
    }

    public byte[] Synthesize(string text, string voice, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_settings.ApiKey))
            throw new TtsProviderException("Azure Speech requires ApiKey in the mod config.");

        string url = BuildUrl(_settings);
        string ssml = BuildSsml(_settings, text, voice);

        var headers = new[]
        {
            new KeyValuePair<string, string>("Ocp-Apim-Subscription-Key", _settings.ApiKey.Trim()),
            new KeyValuePair<string, string>("X-Microsoft-OutputFormat", OutputFormat),
            new KeyValuePair<string, string>("User-Agent", "TTSAPI")
        };

        return TtsHttp.Post(
            _settings,
            _http,
            url,
            () => new StringContent(ssml, Encoding.UTF8, "application/ssml+xml"),
            headers,
            cancellationToken);
    }

    private static string EscapeXml(string value)
    {
        if (string.IsNullOrEmpty(value))
            return "";

        return value.Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;")
            .Replace("'", "&apos;");
    }
}
