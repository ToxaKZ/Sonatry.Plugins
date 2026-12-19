using Sonatry.Configuration;

namespace Sonatry.Analysis.Meetings;

public static class MeetingAnalysisPluginDefinition
{
    public static PluginDefinition Definition { get; } = new("meeting-analysis", "meeting-analyzer", "Analyze a saved meeting for a summary, decisions, tasks, goals and a follow-up draft.",
    [
        new("providerId", "Text provider instance", "llm-meeting", "plugin:text-provider",
            Help: "Choose the provider for this whole-meeting analyzer. Segment processors select their own provider instances."),
        new("batchCharacters", "Input characters per batch", "24000", "integer",
            Help: "Character budget for each complete batch prompt, further limited by the selected provider. Longer meetings are split into cited batches.", Minimum: 1000, Maximum: 500000),
        new("maxBatches", "Maximum source batches", "64", "integer",
            Help: "Reject meetings that need more source batches instead of making additional provider calls.", Minimum: 1, Maximum: 128),
        new("maxProviderCalls", "Maximum total provider calls", "128", "integer",
            Help: "Total limit for source-batch and summary-reduction calls. Must be at least maxBatches; the analyzer checks this relationship.", Maximum: 256),
        new("maxOutputTokens", "Output tokens per call", "4096", "integer",
            Help: "Upper output budget for each analysis or reduction call.", Minimum: 256, Maximum: 8192)
    ]);
}
