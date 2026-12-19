using Microsoft.Extensions.DependencyInjection;
using Sonatry.Configuration;

namespace Sonatry.Providers.OpenAI;

public sealed class OpenAIPlugin : IHostPlugin
{
    public PluginDefinition Definition => OpenAIPluginDefinition.Definition;

    public void Register(IServiceCollection services, string instanceId, PluginInstance instance, PluginContext context)
        => services.AddKeyedSingleton<ITextGenerationProvider>(instanceId, (provider, _) => new OpenAIProvider(
            provider.GetRequiredService<HttpClient>(), new OpenAIProviderOptions(
                Model: instance.GetString("model", "gpt-6.1-sol"), InstanceId: instanceId,
                BaseUrl: new Uri(instance.GetString("baseUrl", "https://api.openai.com/v1/")),
                AllowRemote: instance.GetBoolean("allowRemote"),
                CredentialName: instance.GetString("credentialName", "openai"),
                ApiKeyEnvironmentVariable: instance.GetString("apiKeyEnv", "OPENAI_API_KEY"),
                ReasoningEffort: instance.GetString("reasoningEffort", "medium"),
                Verbosity: instance.GetString("verbosity", "low"),
                MaxOutputTokens: instance.GetInt32("maxOutputTokens", 4096),
                TimeoutSeconds: instance.GetInt32("timeoutSeconds", 180),
                MaxInputCharacters: instance.GetInt32("maxInputCharacters", 24000),
                MaxResponseBytes: instance.GetInt32("maxResponseBytes", 1048576)),
            provider.GetRequiredService<ICredentialStore>()));
}
