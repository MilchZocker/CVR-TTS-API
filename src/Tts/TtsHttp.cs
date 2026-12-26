using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;

namespace TTSAPI.Tts;

/// <summary>Shared POST + timeout + error mapping for the TTS providers.</summary>
internal static class TtsHttp
{
    public static byte[] Post(
        TtsSettings settings,
        HttpClient http,
        string url,
        Func<HttpContent> content,
        IEnumerable<KeyValuePair<string, string>> headers,
        CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri))
            throw new TtsProviderException($"Invalid URL '{url}'");

        int timeoutSeconds = Math.Clamp(settings.TimeoutSeconds, 1, 3600);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);

        using var request = new HttpRequestMessage(HttpMethod.Post, uri);
        request.Content = content();

        if (headers != null)
        {
            foreach (var header in headers)
                request.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        foreach (var header in settings.ParseExtraHeaders())
            request.Headers.TryAddWithoutValidation(header.Key, header.Value);

        try
        {
            using HttpResponseMessage response = http.SendAsync(request, linked.Token).GetAwaiter().GetResult();
            byte[] bytes = response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();

            if (!response.IsSuccessStatusCode)
            {
                string snippet = bytes.Length == 0
                    ? "(empty body)"
                    : Encoding.UTF8.GetString(bytes, 0, Math.Min(bytes.Length, 1000));
                throw new TtsProviderException(
                    $"Speech request failed ({(int)response.StatusCode} {response.StatusCode}) from {uri}: {snippet}");
            }

            if (bytes.Length == 0)
                throw new TtsProviderException($"Speech request returned an empty body from {uri}");

            return bytes;
        }
        catch (TtsProviderException)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            if (cancellationToken.IsCancellationRequested)
                throw new TtsProviderException($"Speech request was cancelled ({uri})");

            throw new TtsProviderException($"Speech request timed out after {timeoutSeconds}s ({uri})");
        }
        catch (HttpRequestException ex)
        {
            throw new TtsProviderException($"Cannot reach the speech server at {uri}: {ex.Message}");
        }
        catch (IOException ex)
        {
            throw new TtsProviderException($"Speech response could not be read from {uri}: {ex.Message}");
        }
    }

    public static HttpContent Json(string body) => new StringContent(body, Encoding.UTF8, "application/json");
}
