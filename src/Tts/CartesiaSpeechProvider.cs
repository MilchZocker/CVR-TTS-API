using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading;

namespace TTSAPI.Tts;

/// <summary>
/// Cartesia Sonic text-to-speech. Requests raw 16-bit mono PCM and wraps it as WAV.
/// </summary>
public sealed class CartesiaSpeechProvider : ITtsProvider
{
    public const string DefaultBaseUrl = "https://api.cartesia.ai";
    public const string DefaultModel = "sonic-2";
    public const string ApiVersion = "2024-06-10";
    public const int SampleRate = 44100;

    private static readonly HttpClient SharedHttp = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };

    private readonly TtsSettings _settings;
    private readonly HttpClient _http;

    public CartesiaSpeechProvider(TtsSettings settings, HttpClient httpClient = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _http = httpClient ?? SharedHttp;
    }

    public static string BuildUrl(TtsSettings settings)
    {
        string baseUrl = TtsEndpoints.ResolveBaseUrl(settings.BaseUrl, DefaultBaseUrl);
        return $"{baseUrl}/tts/bytes";
    }

    public static string BuildRequestBody(TtsSettings settings, string text, string voice)
    {
        string voiceId = string.IsNullOrWhiteSpace(voice) ? (settings.Voice ?? "").Trim() : voice.Trim();
        if (voiceId.Length == 0)
            throw new TtsProviderException("Cartesia requires a voice id; set Voice or Voices in the mod config.");

        string model = string.IsNullOrWhiteSpace(settings.Model) ? DefaultModel : settings.Model.Trim();
        string language = TtsEndpoints.PrimaryLanguage(settings.Language, "en");

        var sb = new StringBuilder(256);
        sb.Append("{\"model_id\":").Append(JsonText.Quote(model));
        sb.Append(",\"transcript\":").Append(JsonText.Quote(text ?? ""));
        sb.Append(",\"voice\":{\"mode\":\"id\",\"id\":").Append(JsonText.Quote(voiceId)).Append('}');
        sb.Append(",\"output_format\":{\"container\":\"raw\",\"encoding\":\"pcm_s16le\",\"sample_rate\":").Append(SampleRate).Append('}');
        sb.Append(",\"language\":").Append(JsonText.Quote(language));
        sb.Append('}');
        return sb.ToString();
    }

    public byte[] Synthesize(string text, string voice, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_settings.ApiKey))
            throw new TtsProviderException("Cartesia requires ApiKey in the mod config.");

        string url = BuildUrl(_settings);
        string body = BuildRequestBody(_settings, text, voice);
        var headers = new[]
        {
            new KeyValuePair<string, string>("X-API-Key", _settings.ApiKey.Trim()),
            new KeyValuePair<string, string>("Cartesia-Version", ApiVersion),
            new KeyValuePair<string, string>("Accept", "audio/pcm")
        };

        byte[] pcm = TtsHttp.Post(_settings, _http, url, () => TtsHttp.Json(body), headers, cancellationToken);
        return WavWriter.WrapPcm16(pcm, SampleRate, 1);
    }
}
