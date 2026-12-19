using Microsoft.Extensions.DependencyInjection;
using Sonatry.Configuration;

namespace Sonatry.Analysis.Meetings;

public sealed class MeetingAnalysisPlugin : IHostPlugin
{
    public PluginDefinition Definition => MeetingAnalysisPluginDefinition.Definition;

    public void Register(IServiceCollection services, string instanceId, PluginInstance instance, PluginContext context)
        => services.AddKeyedTransient<IMeetingAnalyzer>(instanceId, (provider, _) =>
        {
            var providerId = instance.GetString("providerId", "llm-meeting");
            context.Require(providerId, "text-provider");
            return new MeetingAnalyzer(provider.GetRequiredKeyedService<ITextGenerationProvider>(providerId), instanceId,
                new MeetingAnalyzerOptions(instance.GetInt32("batchCharacters", 24000), instance.GetInt32("maxBatches", 64),
                    instance.GetInt32("maxProviderCalls", 128), instance.GetInt32("maxOutputTokens", 4096)));
        });
}
