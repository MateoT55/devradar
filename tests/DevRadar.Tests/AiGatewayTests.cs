using DevRadar.Core.Abstractions;
using DevRadar.Core.Ai;
using DevRadar.Core.Config;
using DevRadar.Core.Models;
using DevRadar.Pipeline.Ai;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace DevRadar.Tests;

public class AiGatewayTests
{
    private sealed class ScriptedClient(params Func<AiModel, AiResponse>[] steps) : IAiClient
    {
        public List<string> Calls { get; } = [];
        public Task<AiResponse> GenerateAsync(AiModel model, AiRequest request, CancellationToken ct)
        {
            var step = steps[Math.Min(Calls.Count, steps.Length - 1)];
            Calls.Add(model.Id);
            return Task.FromResult(step(model));
        }
    }

    private static readonly AiModel Flash = new() { Id = "flash", MaxCallsPerQuotaDay = 2 };
    private static readonly AiModel Lite = new() { Id = "lite" };
    private static readonly AiRequest Request = new("prueba", "s", "u", "{}", 0.2);

    private static AiResponse Ok(AiModel m) => new("""{"headline":"h","conclusion":"c","itemIds":[]}""", m.Id);
    private static AiResponse Overloaded(AiModel m) => throw new AiUnavailableException("503", transient: true);

    private static (AiGateway Gateway, FakeTimeProvider Time) Build(IAiClient client, AiUsageState? usage = null)
    {
        var time = new FakeTimeProvider(TestData.Now);
        var settings = new AiSettings { Models = [Flash, Lite], MinSecondsBetweenCalls = 0, MaxRetryWaitSeconds = 0 };
        var budget = new AiBudget(20, 60, "2026-12-08", usage ?? new AiUsageState());
        return (new AiGateway(client, settings, budget, time, NullLogger.Instance), time);
    }

    [Fact]
    public async Task Overloaded_model_is_retried_once_before_switching()
    {
        var client = new ScriptedClient(Overloaded, Ok);
        var (gateway, _) = Build(client);
        var dto = await gateway.AskAsync<BriefDto>(Request, default);
        Assert.NotNull(dto);
        Assert.Equal(["flash", "flash"], client.Calls);
    }

    [Fact]
    public async Task Model_over_its_daily_cap_is_skipped()
    {
        var usage = new AiUsageState { Days = [new AiUsageDay("2026-12-08", 2, new Dictionary<string, int> { ["flash"] = 2 }, 0)] };
        var client = new ScriptedClient(Ok);
        var (gateway, _) = Build(client, usage);
        await gateway.AskAsync<BriefDto>(Request, default);
        Assert.Equal(["lite"], client.Calls);
    }

    [Fact]
    public async Task One_failed_question_is_transient_two_in_a_row_turn_the_ai_off()
    {
        var client = new ScriptedClient(Overloaded);
        var (gateway, _) = Build(client);
        var first = await Assert.ThrowsAsync<AiUnavailableException>(() => gateway.AskAsync<BriefDto>(Request, default));
        Assert.True(first.Transient);
        Assert.False(gateway.Unavailable);
        await Assert.ThrowsAsync<AiUnavailableException>(() => gateway.AskAsync<BriefDto>(Request, default));
        Assert.True(gateway.Unavailable);
    }

    [Fact]
    public async Task Classification_can_use_its_own_model_order()
    {
        var client = new ScriptedClient(Ok);
        var (gateway, _) = Build(client);
        await gateway.AskAsync<BriefDto>(Request, default, [Lite, Flash]);
        Assert.Equal(["lite"], client.Calls);
    }
}
