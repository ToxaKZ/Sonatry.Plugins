namespace Sonatry.Text.Llm;

public sealed record LlmSegmentOptions(string Id, string Operation = "translation", string TargetLanguage = "ru", int MaxOutputTokens = 384);
