using System.Text.Json;
using DevRadar.Core.Abstractions;
using DevRadar.Core.Ai;
using DevRadar.Core.Config;
using DevRadar.Pipeline.Infrastructure;
using Microsoft.Extensions.Logging;

namespace DevRadar.Pipeline.Ai;

/// <summary>
/// The only way the pipeline talks to the model: enforces the call budget, the minimum spacing,
/// 429 handling and the switch to the backup model.
/// </summary>
public sealed class AiGateway(IAiClient client, AiSettings settings, AiBudget budget, TimeProvider time, ILogger logger)
{
    private readonly HashSet<string> _rateLimited = new(StringComparer.Ordinal);
    private DateTimeOffset? _lastCall;

    public AiBudget Budget => budget;
    public string? LastModel { get; private set; }
    public bool Unavailable { get; private set; }
    public string? LastError { get; private set; }

    /// <summary>Returns the parsed answer, or null when the answer was not valid JSON. Throws <see cref="AiUnavailableException"/> when no model can answer.</summary>
    public async Task<T?> AskAsync<T>(AiRequest request, CancellationToken ct) where T : class
    {
        if (Unavailable) throw new AiUnavailableException(LastError ?? "IA no disponible.");
        foreach (var model in settings.Models.Where(m => !_rateLimited.Contains(m.Id)))
        {
            if (!budget.CanCall) return Fail<T>("Se alcanzó el tope de llamadas a la IA.");
            await WaitForSpacingAsync(ct);
            _lastCall = time.GetUtcNow();
            try
            {
                logger.LogInformation("IA: {Purpose} con {Model} (llamada {N})", request.Purpose, model.Id, budget.CallsThisRun + 1);
                var response = await client.GenerateAsync(model, request, ct);
                budget.Record(model.Id, rateLimited: false);
                LastModel = response.Model;
                try { return JsonFiles.Deserialize<T>(response.Json); }
                catch (JsonException)
                {
                    logger.LogWarning("IA: {Purpose} devolvió JSON inválido", request.Purpose);
                    return null;
                }
            }
            catch (AiRateLimitedException ex)
            {
                budget.Record(model.Id, rateLimited: true);
                _rateLimited.Add(model.Id);
                LastError = ex.Message;
                var wait = ex.RetryAfter ?? TimeSpan.FromSeconds(settings.MinSecondsBetweenCalls);
                logger.LogWarning("IA: 429 en {Model}; espera indicada {Seconds}s, sigo con el modelo de respaldo", model.Id, (int)wait.TotalSeconds);
                if (wait <= TimeSpan.FromSeconds(settings.MaxRetryWaitSeconds)) await Task.Delay(wait, time, ct);
            }
            catch (AiUnavailableException ex)
            {
                budget.Record(model.Id, rateLimited: false);
                LastError = ex.Message;
                logger.LogWarning("IA: {Model} no respondió: {Error}", model.Id, ex.Message);
            }
        }
        return Fail<T>(LastError ?? "Ningún modelo pudo responder.");
    }

    private T? Fail<T>(string reason)
    {
        Unavailable = true;
        LastError = reason;
        throw new AiUnavailableException(reason);
    }

    private async Task WaitForSpacingAsync(CancellationToken ct)
    {
        if (_lastCall is null) return;
        var next = _lastCall.Value.AddSeconds(settings.MinSecondsBetweenCalls);
        var wait = next - time.GetUtcNow();
        if (wait > TimeSpan.Zero) await Task.Delay(wait, time, ct);
    }
}
