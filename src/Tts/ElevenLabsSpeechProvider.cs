using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading;

namespace TTSAPI.Tts;

/// <summary>
/// ElevenLabs text-to-speech. Requests raw 16-bit mono PCM (<c>pcm_44100</c>) so no MP3
/// decoder is needed, then wraps it as WAV for the synthesis service.
/// </summary>
public sealed class ElevenLabsSpeechProvider : ITtsProvider
{
    public const string DefaultBaseUrl = "https://api.elevenlabs.io";
    public const string DefaultModel = "eleven_multilingual_v2";
    public const string OutputFormat = "pcm_44100";
    public const int SampleRate = 44100;

    private static readonly HttpClient SharedHttp = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };

    private readonly TtsSettings _settings;
    private readonly HttpClient _http;

    public ElevenLabsSpeechProvider(TtsSettings settings, HttpClient httpClient = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _http = httpClient ?? SharedHttp;
    }

    public static string BuildUrl(TtsSettings settings, string voice)
    {
        string baseUrl = TtsEndpoints.ResolveBaseUrl(settings.BaseUrl, DefaultBaseUrl);
        string voiceId = ResolveVoice(settings, voice);
        if (voiceId.Length == 0)
            throw new TtsProviderException("ElevenLabs requires a voice id; set Voice or Voices in the mod config.");

        return $"{baseUrl}/v1/text-to-speech/{Uri.EscapeDataString(voiceId)}?output_format={OutputFormat}";
    }

    public static string BuildRequestBody(TtsSettings settings, string text)
    {
        string model = string.IsNullOrWhiteSpace(settings.Model) ? DefaultModel : settings.Model.Trim();
        var sb = new StringBuilder(160);
        sb.Append("{\"text\":").Append(JsonText.Quote(text ?? ""));
        sb.Append(",\"model_id\":").Append(JsonText.Quote(model));

        if (settings.Speed > 0f && float.IsFinite(settings.Speed))
        {
            float speed = Math.Clamp(settings.Speed, 0.7f, 1.2f);
            sb.Append(",\"voice_settings\":{\"speed\":").Append(JsonText.Number(speed)).Append('}');
        }

        sb.Append('}');
        return sb.ToString();
    }

    public byte[] Synthesize(string text, string voice, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_settings.ApiKey))
            throw new TtsProviderException("ElevenLabs requires ApiKey in the mod config.");

        string url = BuildUrl(_settings, voice);
        string body = BuildRequestBody(_settings, text);

        var headers = new[]
        {
            new KeyValuePair<string, string>("xi-api-key", _settings.ApiKey.Trim()),
            new KeyValuePair<string, string>("Accept", "audio/pcm")
        };

        byte[] pcm = TtsHttp.Post(_settings, _http, url, () => TtsHttp.Json(body), headers, cancellationToken);
        return WavWriter.WrapPcm16(pcm, SampleRate, 1);
    }

    private static string ResolveVoice(TtsSettings settings, string voice)
    {
        if (!string.IsNullOrWhiteSpace(voice))
            return voice.Trim();
        return string.IsNullOrWhiteSpace(settings.Voice) ? "" : settings.Voice.Trim();
    }
}
