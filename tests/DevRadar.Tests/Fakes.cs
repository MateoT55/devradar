using System.Text.Json;
using System.Text.RegularExpressions;
using DevRadar.Core.Abstractions;
using DevRadar.Core.Config;
using DevRadar.Core.Models;

namespace DevRadar.Tests;

/// <summary>A source that returns fixed items or fails.</summary>
internal sealed class FakeSource(string type, Func<SourceDefinition, SourceResult> produce) : INewsSource
{
    public string Type => type;
    public int Calls { get; private set; }

    public Task<SourceResult> CollectAsync(SourceDefinition source, CollectionContext context, CancellationToken cancellationToken)
    {
        Calls++;
        return Task.FromResult(produce(source));
    }
}

/// <summary>Answers like Gemini would, built from the ids found in the prompt. Behaviour can be tweaked per test.</summary>
internal sealed partial class FakeAiClient : IAiClient
{
    public int Calls { get; private set; }
    public bool AlwaysFail { get; set; }
    public bool RateLimitFirstModel { get; set; }
    public Func<string, string, string?>? Override { get; set; }
    public List<string> Purposes { get; } = [];
    public List<string> Models { get; } = [];

    public Task<AiResponse> GenerateAsync(AiModel model, AiRequest request, CancellationToken cancellationToken)
    {
        Calls++;
        Purposes.Add(request.Purpose);
        Models.Add(model.Id);
        if (AlwaysFail) throw new AiUnavailableException("HTTP 503");
        if (RateLimitFirstModel && model.Id == "primary") throw new AiRateLimitedException("429", TimeSpan.Zero);
        var ids = IdRegex().Matches(request.UserContent).Select(m => m.Groups[1].Value).Distinct().ToList();
        var custom = Override?.Invoke(request.Purpose, request.UserContent);
        if (custom is not null) return Task.FromResult(new AiResponse(custom, model.Id));
        object payload = request.Purpose switch
        {
            "clasificar" => new
            {
                items = ids.Select(id => new
                {
                    id, section = "dotnet", tags = new[] { "efcore" }, contentType = "news",
                    relevance = 5, relevanceWhy = "Usa EF Core", impact = 4, impactWhy = "Mucha gente", actionability = 4, actionabilityWhy = "Se puede probar",
                }),
            },
            "resumir" => new
            {
                items = ids.Select(id => new
                {
                    id,
                    title = "Una novedad que conviene mirar",
                    whatHappened = "Pasó algo concreto en el ecosistema que usás todos los días. Te lo contamos sin vueltas y con lo que dice la fuente.",
                    plainAnalogy = (string?)null,
                    glossary = Array.Empty<object>(),
                    whyItMatters = "Te toca de cerca porque trabajás con estas herramientas.",
                    action = new { type = "read", text = "Leé el original cuando tengas un rato." },
                }),
            },
            "conclusión del día" => new { headline = "Un día tranquilo con algo para mirar", conclusion = "Hoy hubo novedades chicas. Mirá primero la más alta.", itemIds = ids.Take(1) },
            _ => new { },
        };
        return Task.FromResult(new AiResponse(JsonSerializer.Serialize(payload), model.Id));
    }

    [GeneratedRegex(@"^id: ([0-9a-f]{12})", RegexOptions.Multiline)]
    private static partial Regex IdRegex();
}
