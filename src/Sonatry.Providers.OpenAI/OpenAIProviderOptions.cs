namespace Sonatry.Providers.OpenAI;

public sealed record OpenAIProviderOptions(
    string Model = "gpt-6.1-sol",
    string InstanceId = "openai",
    Uri? BaseUrl = null,
    bool AllowRemote = false,
    string? CredentialName = "openai",
    string? ApiKeyEnvironmentVariable = "OPENAI_API_KEY",
    string ReasoningEffort = "medium",
    string Verbosity = "low",
    int MaxOutputTokens = 4096,
    int TimeoutSeconds = 180,
    int MaxInputCharacters = 24000,
    int MaxResponseBytes = 1048576);
