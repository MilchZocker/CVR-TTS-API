using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading;

namespace TTSAPI.Tts;

/// <summary>
/// Google Cloud Text-to-Speech (v1 text:synthesize). Requests LINEAR16 (WAV) and decodes the
/// base64 <c>audioContent</c> field from the JSON response.
/// </summary>
public sealed class GoogleSpeechProvider : ITtsProvider
{
    public const string DefaultBaseUrl = "https://texttospeech.googleapis.com";
    public const string DefaultLanguage = "en-US";

    private static readonly HttpClient SharedHttp = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };

    private readonly TtsSettings _settings;
    private readonly HttpClient _http;

    public GoogleSpeechProvider(TtsSettings settings, HttpClient httpClient = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _http = httpClient ?? SharedHttp;
    }

    public static string BuildUrl(TtsSettings settings)
    {
        string baseUrl = TtsEndpoints.ResolveBaseUrl(settings.BaseUrl, DefaultBaseUrl);
        return $"{baseUrl}/v1/text:synthesize?key={Uri.EscapeDataString((settings.ApiKey ?? "").Trim())}";
    }

    public static string BuildRequestBody(TtsSettings settings, string text, string voice)
    {
        string voiceName = string.IsNullOrWhiteSpace(voice) ? (settings.Voice ?? "").Trim() : voice.Trim();
        string language = string.IsNullOrWhiteSpace(settings.Language)
            ? TtsEndpoints.LanguageFromVoice(voiceName, DefaultLanguage)
            : settings.Language.Trim();

        var sb = new StringBuilder(256);
        sb.Append("{\"input\":{\"text\":").Append(JsonText.Quote(text ?? ""));
        sb.Append("},\"voice\":{\"languageCode\":").Append(JsonText.Quote(language));
        if (voiceName.Length > 0)
            sb.Append(",\"name\":").Append(JsonText.Quote(voiceName));
        sb.Append("},\"audioConfig\":{\"audioEncoding\":\"LINEAR16\"");

        if (settings.Speed > 0f && float.IsFinite(settings.Speed))
            sb.Append(",\"speakingRate\":").Append(JsonText.Number(settings.Speed));

        sb.Append("}}");
        return sb.ToString();
    }

    public byte[] Synthesize(string text, string voice, CancellationToken cancellationToken)
    {
        string url = BuildUrl(_settings);
        string body = BuildRequestBody(_settings, text, voice);
        var headers = new[]
        {
            new KeyValuePair<string, string>("Accept", "application/json")
        };

        byte[] response = TtsHttp.Post(_settings, _http, url, () => TtsHttp.Json(body), headers, cancellationToken);
        string json = Encoding.UTF8.GetString(response);
        string audioContent = JsonText.ExtractString(json, "audioContent");
        if (string.IsNullOrWhiteSpace(audioContent))
        {
            string preview = json.Length > 200 ? json.Substring(0, 200) : json;
            throw new TtsProviderException($"Google TTS response did not contain audioContent: {preview}");
        }

        try
        {
            return Convert.FromBase64String(audioContent);
        }
        catch (FormatException ex)
        {
            throw new TtsProviderException("Google TTS returned invalid base64 audioContent: " + ex.Message);
        }
    }
}
