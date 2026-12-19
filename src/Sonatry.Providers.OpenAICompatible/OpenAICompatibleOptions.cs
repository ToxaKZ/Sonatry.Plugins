namespace Sonatry.Providers.OpenAICompatible;

public sealed record OpenAICompatibleOptions(Uri BaseUrl, string Model, bool AllowRemote = false,
    string? ApiKeyEnvironmentVariable = null, int TimeoutSeconds = 60, int MaxInputCharacters = 6000,
    string InstanceId = "openai-compatible", string? ReasoningEffort = null, string? CredentialName = null);
