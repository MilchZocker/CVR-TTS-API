using System;
using System.Net.Http;

namespace TTSAPI.Tts;

public static class TtsProviderFactory
{
    public static ITtsProvider Create(TtsSettings settings) => Create(settings, null);

    public static ITtsProvider Create(TtsSettings settings, HttpClient httpClient)
    {
        if (settings == null)
            throw new ArgumentNullException(nameof(settings));

        string provider = (settings.Provider ?? "").Trim().ToLowerInvariant();
        switch (provider)
        {
            case "":
            case "openai":
            case "openai-compatible":
            case "openai_compatible":
            case "audiocpp":
                return new OpenAiSpeechProvider(settings, httpClient);

            case "elevenlabs":
            case "eleven_labs":
                return new ElevenLabsSpeechProvider(settings, httpClient);

            case "azure":
            case "azure-speech":
            case "azure_speech":
                return new AzureSpeechProvider(settings, httpClient);

            case "google":
            case "google-cloud":
            case "google_cloud":
            case "google-tts":
                return new GoogleSpeechProvider(settings, httpClient);

            case "cartesia":
                return new CartesiaSpeechProvider(settings, httpClient);

            default:
                throw new TtsProviderException(
                    $"Unknown TTS provider '{settings.Provider}'. Use openai, elevenlabs, azure, google or cartesia.");
        }
    }

    public static bool IsKnown(string provider)
    {
        string value = (provider ?? "").Trim().ToLowerInvariant();
        switch (value)
        {
            case "":
            case "openai":
            case "openai-compatible":
            case "openai_compatible":
            case "audiocpp":
            case "elevenlabs":
            case "eleven_labs":
            case "azure":
            case "azure-speech":
            case "azure_speech":
            case "google":
            case "google-cloud":
            case "google_cloud":
            case "google-tts":
            case "cartesia":
                return true;
            default:
                return false;
        }
    }
}
