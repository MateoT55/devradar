namespace DevRadar.Core.Ai;

// Shapes the model must return. Properties are nullable on purpose: validation decides, not deserialization.

public sealed class ClassificationBatchDto
{
    public List<ClassificationDto>? Items { get; set; }
}

public sealed class ClassificationDto
{
    public string? Id { get; set; }
    public string? Section { get; set; }
    public List<string>? Tags { get; set; }
    public string? ContentType { get; set; }
    public int? Relevance { get; set; }
    public string? RelevanceWhy { get; set; }
    public int? Impact { get; set; }
    public string? ImpactWhy { get; set; }
    public int? Actionability { get; set; }
    public string? ActionabilityWhy { get; set; }
}

public sealed class SummaryBatchDto
{
    public List<SummaryDto>? Items { get; set; }
}

public sealed class SummaryDto
{
    public string? Id { get; set; }
    public string? Title { get; set; }
    public string? WhatHappened { get; set; }
    public string? PlainAnalogy { get; set; }
    public List<GlossaryDto>? Glossary { get; set; }
    public string? WhyItMatters { get; set; }
    public ActionDto? Action { get; set; }
}

public sealed class GlossaryDto
{
    public string? Term { get; set; }
    public string? Meaning { get; set; }
}

public sealed class ActionDto
{
    public string? Type { get; set; }
    public string? Text { get; set; }
}

public sealed class BriefDto
{
    public string? Headline { get; set; }
    public string? Conclusion { get; set; }
    public List<string>? ItemIds { get; set; }
}

public sealed class WeeklyDto
{
    public List<ClaimDto>? Summary { get; set; }
    public List<TopicDto>? TopTopics { get; set; }
    public List<TrendDto>? Trends { get; set; }
    public List<ClaimDto>? MyArea { get; set; }
    public List<ClaimDto>? AiWorld { get; set; }
    public List<ClaimDto>? JobMarket { get; set; }
    public List<SectionClaimDto>? Others { get; set; }
    public ConclusionDto? Conclusion { get; set; }
}

public sealed class ClaimDto
{
    public string? Text { get; set; }
    public List<string>? ItemIds { get; set; }
}

public sealed class SectionClaimDto
{
    public string? Section { get; set; }
    public string? Text { get; set; }
    public List<string>? ItemIds { get; set; }
}

public sealed class TopicDto
{
    public string? Title { get; set; }
    public string? Text { get; set; }
    public List<string>? ItemIds { get; set; }
}

public sealed class TrendDto
{
    public string? Topic { get; set; }
    public string? Text { get; set; }
    public List<string>? Tags { get; set; }
    public List<string>? ItemIds { get; set; }
}

public sealed class ConclusionDto
{
    public List<AdviceDto>? Learn { get; set; }
    public AdviceDto? Try { get; set; }
    public List<AdviceDto>? Ignore { get; set; }
}

public sealed class AdviceDto
{
    public string? What { get; set; }
    public string? Why { get; set; }
    public List<string>? ItemIds { get; set; }
}
