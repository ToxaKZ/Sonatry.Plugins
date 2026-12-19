namespace Sonatry.Analysis.Meetings;

public sealed record MeetingAnalyzerOptions(
    int MaxBatchCharacters = 24000,
    int MaxBatches = 64,
    int MaxProviderCalls = 128,
    int MaxOutputTokens = 4096);
