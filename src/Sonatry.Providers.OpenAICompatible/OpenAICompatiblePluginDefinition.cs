using Sonatry.Configuration;

namespace Sonatry.Providers.OpenAICompatible;

public static class OpenAICompatiblePluginDefinition
{
    public static PluginDefinition Definition { get; } = new("openai-compatible", "text-provider", "Generate structured text through a local or explicitly enabled remote OpenAI-compatible endpoint.",
    [
        new("baseUrl", "API base URL", "http://127.0.0.1:8766/v1/",
            Help: "Absolute HTTP or HTTPS base URL ending in '/'. Remote endpoints require HTTPS and allowRemote=true."),
        new("model", "Model ID", "sonatry-fast",
            Help: "Use the model name exposed by the selected endpoint. This adapter does not download models."),
        new("allowRemote", "Allow remote text transfer", "false", "boolean",
            Help: "Allow meeting text to leave this computer for a non-loopback HTTPS endpoint. The configured provider may charge for requests."),
        new("apiKeyEnv", "API key environment variable", "", "env",
            Help: "Environment variable name, never the key itself. Used when the stored credential is absent; leave empty for an endpoint that needs no key."),
        new("credentialName", "Stored credential name", "", "credential",
            Help: "Name of a credential entered through CLI or TUI. Its value is read at request time, with the environment variable as a fallback."),
        new("timeoutSeconds", "Request timeout (seconds)", "60", "integer",
            Help: "Maximum time allowed for one provider request.", Minimum: 1, Maximum: 600),
        new("maxInputCharacters", "Input character budget", "6000", "integer",
            Help: "Maximum user-prompt length accepted by this provider instance.", Minimum: 1000, Maximum: 100000),
        new("reasoningEffort", "Reasoning effort", "",
            Help: "Optional reasoning_effort value forwarded to the endpoint. Leave empty if the chosen model or endpoint does not support it.")
    ]);
}
