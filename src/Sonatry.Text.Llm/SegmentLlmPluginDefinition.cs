using Sonatry.Configuration;

namespace Sonatry.Text.Llm;

public static class SegmentLlmPluginDefinition
{
    public static PluginDefinition Definition { get; } = new("segment-llm", "segment-postprocessor", "Translate each recognized segment or provide live context using an independently selected LLM.",
    [
        new("providerId", "Text provider instance", "llm-fast", "plugin:text-provider",
            Help: "Choose the provider for this segment processor. Whole-meeting analysis can use a different instance."),
        new("operation", "Operation", "translation",
            Help: "Translate the segment or describe its immediate context; the original transcript is preserved.", Choices: ["translation", "context"]),
        new("targetLanguage", "Output language", "ru",
            Help: "Language name or code understood by the selected model, such as ru. Required for both operations, up to 32 characters."),
        new("maxOutputTokens", "Output tokens per segment", "384", "integer",
            Help: "Upper output budget for processing one recognized segment.", Minimum: 32, Maximum: 2048)
    ]) { Capabilities = ["segment-postprocessor", "panel"] };
}
