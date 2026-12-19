using Microsoft.Extensions.DependencyInjection;
using Sonatry.Configuration;
using Sonatry.Notes;
using Sonatry.Presentation;

namespace Sonatry.Automation;

public sealed class FollowUpPlugin : IHostPlugin
{
    public PluginDefinition Definition => FollowUpPluginDefinition.Definition;

    public void Register(IServiceCollection services, string instanceId, PluginInstance instance, PluginContext context)
    {
        services.AddKeyedSingleton<FollowUpWorkflow>(instanceId, (provider, _) => new(instanceId,
            context.Configuration.ScopeId, context.Configuration.AnalysisId,
            provider.GetRequiredService<IMeetingArchive>(), provider.GetRequiredService<IArtifactStore>()));
        services.AddSingleton<IPanelProvider>(provider => new FollowUpPanel(instanceId, () => provider.GetRequiredKeyedService<FollowUpWorkflow>(instanceId)));
        if (instance.GetBoolean("autoPrepare"))
            services.AddSingleton<IMeetingAnalysisObserver>(provider => provider.GetRequiredKeyedService<FollowUpWorkflow>(instanceId));
    }
}
