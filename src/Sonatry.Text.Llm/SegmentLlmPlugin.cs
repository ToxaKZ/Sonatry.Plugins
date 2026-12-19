using Microsoft.Extensions.DependencyInjection;
using Sonatry.Configuration;
using Sonatry.Presentation;

namespace Sonatry.Text.Llm;

public sealed class SegmentLlmPlugin : IHostPlugin
{
    public PluginDefinition Definition => SegmentLlmPluginDefinition.Definition;

    public void Register(IServiceCollection services, string instanceId, PluginInstance instance, PluginContext context)
    {
        services.AddKeyedTransient<ISegmentPostprocessor>(instanceId, (provider, _) =>
        {
            var providerId = instance.GetString("providerId", "llm-fast");
            context.Require(providerId, "text-provider");
            return new LlmSegmentPostprocessor(provider.GetRequiredKeyedService<ITextGenerationProvider>(providerId),
                new(instanceId, instance.GetString("operation", "translation"), instance.GetString("targetLanguage", "ru"),
                    instance.GetInt32("maxOutputTokens", 384)));
        });
        services.AddSingleton<IPanelProvider>(provider => new SegmentResultsPanel(instanceId,
            () => provider.GetRequiredService<IArtifactStore>(), context.Configuration.ScopeId));
    }
}
