using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DevRadar.Core.Abstractions;
using DevRadar.Core.Config;
using DevRadar.Pipeline.Http;

namespace DevRadar.Pipeline.Ai;

/// <summary>Gemini generateContent over REST. The key travels only in the x-goog-api-key header.</summary>
public sealed partial class GeminiClient(IHttpClientFactory factory, AiSettings settings, string? apiKey) : IAiClient
{
    public bool HasKey => !string.IsNullOrWhiteSpace(apiKey);

    public async Task<AiResponse> GenerateAsync(AiModel model, AiRequest request, CancellationToken ct)
    {
        if (!HasKey) throw new AiUnavailableException("No hay GEMINI_API_KEY configurada.");
        var generationConfig = new JsonObject
        {
            ["temperature"] = request.Temperature,
            ["responseMimeType"] = "application/json",
            ["responseJsonSchema"] = JsonNode.Parse(request.JsonSchema),
        };
        if (!string.IsNullOrWhiteSpace(model.ThinkingLevel))
            generationConfig["thinkingConfig"] = new JsonObject { ["thinkingLevel"] = model.ThinkingLevel };
        var body = new JsonObject
        {
            ["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = request.SystemPrompt }) },
            ["contents"] = new JsonArray(new JsonObject
            {
                ["role"] = "user",
                ["parts"] = new JsonArray(new JsonObject { ["text"] = request.UserContent }),
            }),
            ["generationConfig"] = generationConfig,
        };

        var url = $"{settings.Endpoint.TrimEnd('/')}/models/{Uri.EscapeDataString(model.Id)}:generateContent";
        using var message = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        message.Headers.Add("x-goog-api-key", apiKey);

        HttpResponseMessage response;
        try { response = await factory.CreateClient(HttpNames.Gemini).SendAsync(message, ct); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            throw new AiUnavailableException($"Error de red con Gemini ({ex.GetType().Name}).", transient: true);
        }
        using (response)
        {
            var text = await response.Content.ReadAsStringAsync(ct);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                throw new AiRateLimitedException($"Gemini respondió 429 para {model.Id}.", RetryDelay(response, text));
            if (!response.IsSuccessStatusCode)
                throw new AiUnavailableException($"Gemini respondió HTTP {(int)response.StatusCode} para {model.Id}: {ErrorMessage(text)}",
                    transient: (int)response.StatusCode >= 500);
            return new AiResponse(ExtractText(text), model.Id);
        }
    }

    internal static string ExtractText(string responseJson)
    {
        using var doc = JsonDocument.Parse(responseJson);
        if (!doc.RootElement.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
            throw new AiUnavailableException("Gemini no devolvió candidatos (posible bloqueo de seguridad).");
        var first = candidates[0];
        var finish = first.TryGetProperty("finishReason", out var f) ? f.GetString() : null;
        if (finish is "SAFETY" or "RECITATION" or "PROHIBITED_CONTENT" or "BLOCKLIST")
            throw new AiUnavailableException($"Gemini cortó la respuesta: {finish}.");
        var sb = new StringBuilder();
        if (first.TryGetProperty("content", out var content) && content.TryGetProperty("parts", out var parts))
        {
            foreach (var part in parts.EnumerateArray())
            {
                if (part.TryGetProperty("thought", out var thought) && thought.ValueKind == JsonValueKind.True) continue;
                if (part.TryGetProperty("text", out var t)) sb.Append(t.GetString());
            }
        }
        if (sb.Length == 0) throw new AiUnavailableException($"Gemini devolvió una respuesta vacía ({finish}).");
        return sb.ToString();
    }

    /// <summary>Retry-After header first, then RetryInfo.retryDelay ("30s") in the error body if present.</summary>
    internal static TimeSpan? RetryDelay(HttpResponseMessage response, string body)
    {
        if (response.Headers.RetryAfter?.Delta is { } delta) return delta;
        var m = RetryDelayRegex().Match(body);
        return m.Success && double.TryParse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture, out var seconds)
            ? TimeSpan.FromSeconds(seconds)
            : null;
    }

    private static string ErrorMessage(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            var msg = doc.RootElement.GetProperty("error").GetProperty("message").GetString() ?? "";
            return Core.Text.TextTools.Truncate(msg, 200);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return "sin detalle";
        }
    }

    [GeneratedRegex(@"""retryDelay""\s*:\s*""(\d+(?:\.\d+)?)s""")]
    private static partial Regex RetryDelayRegex();
}
