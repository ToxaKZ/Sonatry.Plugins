using Sonatry.Configuration;

namespace Sonatry.Providers.OpenAI;

public static class OpenAIPluginDefinition
{
    public static PluginDefinition Definition { get; } = new("openai", "text-provider", "Generate structured text through the OpenAI Responses API, with explicit remote opt-in.",
    [
        new("baseUrl", "API base URL", "https://api.openai.com/v1/",
            Help: "Absolute API base URL ending in '/'. Non-loopback endpoints require HTTPS."),
        new("model", "Model ID", "gpt-6.1-sol",
            Help: "OpenAI model ID for this provider instance. The selected model must support the configured reasoning and verbosity options."),
        new("allowRemote", "Allow remote text transfer", "false", "boolean",
            Help: "Allow meeting text to leave this computer. OpenAI requests may incur charges. When false, remote requests stop before the key is read."),
        new("credentialName", "Stored credential name", "openai", "credential",
            Help: "Name of the key entered through CLI or TUI. This field stores a reference and never the key value."),
        new("apiKeyEnv", "API key environment variable", "OPENAI_API_KEY", "env",
            Help: "Environment variable name used when the stored credential is absent. Leave empty to use only the credential store."),
        new("reasoningEffort", "Reasoning effort", "medium",
            Help: "Use a model-supported value: none, minimal, low, medium, high, xhigh or max."),
        new("verbosity", "Response verbosity", "low",
            Help: "Preferred amount of detail in the response; the selected model must support this option.", Choices: ["low", "medium", "high"]),
        new("maxOutputTokens", "Maximum output tokens", "4096", "integer",
            Help: "Upper token budget sent with each Responses API request.", Minimum: 32, Maximum: 128000),
        new("timeoutSeconds", "Request timeout (seconds)", "180", "integer",
            Help: "Maximum time allowed for one provider request. The adapter does not retry paid requests automatically.", Minimum: 1, Maximum: 600),
        new("maxInputCharacters", "Input character budget", "24000", "integer",
            Help: "Maximum user-prompt length accepted by this provider instance.", Minimum: 1000, Maximum: 1000000),
        new("maxResponseBytes", "Maximum response bytes", "1048576", "integer",
            Help: "Stop reading a provider response after this size to bound memory use.", Minimum: 1024, Maximum: 8388608)
    ]);
}
