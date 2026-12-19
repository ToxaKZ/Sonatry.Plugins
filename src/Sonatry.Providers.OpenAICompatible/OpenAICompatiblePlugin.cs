using Microsoft.Extensions.DependencyInjection;
using Sonatry.Configuration;

namespace Sonatry.Providers.OpenAICompatible;

public sealed class OpenAICompatiblePlugin : IHostPlugin
{
    public PluginDefinition Definition => OpenAICompatiblePluginDefinition.Definition;

    public void Register(IServiceCollection services, string instanceId, PluginInstance instance, PluginContext context)
        => services.AddKeyedSingleton<ITextGenerationProvider>(instanceId, (provider, _) => new OpenAICompatibleProvider(
            provider.GetRequiredService<HttpClient>(),
            new(new Uri(instance.GetString("baseUrl", "http://127.0.0.1:8766/v1/")),
                instance.GetString("model", "sonatry-fast"), instance.GetBoolean("allowRemote"),
                instance.GetString("apiKeyEnv"), instance.GetInt32("timeoutSeconds", 60),
                instance.GetInt32("maxInputCharacters", 6000), instanceId, instance.GetString("reasoningEffort"),
                instance.GetString("credentialName")),
            provider.GetRequiredService<ICredentialStore>()));
}
