using DevRadar.Core;

namespace DevRadar.Pipeline.Ai;

/// <summary>
/// JSON schemas sent as responseJsonSchema. They stay minimal (no maxItems, no numeric ranges): Gemini rejects schemas
/// whose constraints produce "too many states". AiOutputValidator enforces every limit in code.
/// </summary>
public static class ResponseSchemas
{
    private static string Enum(IEnumerable<string> values) => "[" + string.Join(",", values.Select(v => $"\"{v}\"")) + "]";

    public static string Classification(int maxItems) => $$"""
    {
      "type": "object",
      "properties": {
        "items": {
          "type": "array",
          "items": {
            "type": "object",
            "properties": {
              "id": { "type": "string" },
              "section": { "type": "string", "enum": {{Enum(Sections.All)}} },
              "tags": { "type": "array", "items": { "type": "string" } },
              "contentType": { "type": "string", "enum": {{Enum(ContentTypes.All)}} },
              "relevance": { "type": "integer" },
              "relevanceWhy": { "type": "string" },
              "impact": { "type": "integer" },
              "impactWhy": { "type": "string" },
              "actionability": { "type": "integer" },
              "actionabilityWhy": { "type": "string" }
            },
            "required": ["id","section","tags","contentType","relevance","relevanceWhy","impact","impactWhy","actionability","actionabilityWhy"]
          }
        }
      },
      "required": ["items"]
    }
    """;

    public static string Summary(int maxItems) => $$"""
    {
      "type": "object",
      "properties": {
        "items": {
          "type": "array",
          "items": {
            "type": "object",
            "properties": {
              "id": { "type": "string" },
              "title": { "type": "string" },
              "whatHappened": { "type": "string" },
              "plainAnalogy": { "type": ["string", "null"] },
              "glossary": {
                "type": "array",
                "items": { "type": "object", "properties": { "term": { "type": "string" }, "meaning": { "type": "string" } }, "required": ["term","meaning"] }
              },
              "whyItMatters": { "type": "string" },
              "action": {
                "type": "object",
                "properties": { "type": { "type": "string", "enum": {{Enum(ActionTypes.All)}} }, "text": { "type": "string" } },
                "required": ["type","text"]
              }
            },
            "required": ["id","title","whatHappened","plainAnalogy","glossary","whyItMatters","action"]
          }
        }
      },
      "required": ["items"]
    }
    """;

    public const string Brief = """
    {
      "type": "object",
      "properties": {
        "headline": { "type": "string" },
        "conclusion": { "type": "string" },
        "itemIds": { "type": "array", "items": { "type": "string" } }
      },
      "required": ["headline","conclusion","itemIds"]
    }
    """;

    private const string Claim = """{ "type": "object", "properties": { "text": { "type": "string" }, "itemIds": { "type": "array", "items": { "type": "string" } } }, "required": ["text","itemIds"] }""";
    private const string Advice = """{ "type": "object", "properties": { "what": { "type": "string" }, "why": { "type": "string" }, "itemIds": { "type": "array", "items": { "type": "string" } } }, "required": ["what","why","itemIds"] }""";

    public static readonly string Weekly = $$"""
    {
      "type": "object",
      "properties": {
        "summary": { "type": "array", "items": {{Claim}} },
        "topTopics": { "type": "array", "items": { "type": "object", "properties": { "title": { "type": "string" }, "text": { "type": "string" }, "itemIds": { "type": "array", "items": { "type": "string" } } }, "required": ["title","text","itemIds"] } },
        "trends": { "type": "array", "items": { "type": "object", "properties": { "topic": { "type": "string" }, "text": { "type": "string" }, "tags": { "type": "array", "items": { "type": "string" } }, "itemIds": { "type": "array", "items": { "type": "string" } } }, "required": ["topic","text","tags","itemIds"] } },
        "myArea": { "type": "array", "items": {{Claim}} },
        "aiWorld": { "type": "array", "items": {{Claim}} },
        "jobMarket": { "type": "array", "items": {{Claim}} },
        "others": { "type": "array", "items": { "type": "object", "properties": { "section": { "type": "string", "enum": ["architecture","freelance","experiences"] }, "text": { "type": "string" }, "itemIds": { "type": "array", "items": { "type": "string" } } }, "required": ["section","text","itemIds"] } },
        "conclusion": {
          "type": "object",
          "properties": {
            "learn": { "type": "array", "items": {{Advice}} },
            "try": {{Advice}},
            "ignore": { "type": "array", "items": {{Advice}} }
          },
          "required": ["learn","try","ignore"]
        }
      },
      "required": ["summary","topTopics","trends","myArea","aiWorld","jobMarket","others","conclusion"]
    }
    """;
}
