using Microsoft.Extensions.DependencyInjection;
using Sonatry.Configuration;

namespace Sonatry.Text.Rules;

public sealed class NameMentionPlugin : IHostPlugin
{
    public PluginDefinition Definition => NameMentionPluginDefinition.Definition;

    public void Register(IServiceCollection services, string instanceId, PluginInstance instance, PluginContext context)
        => services.AddTransient<ITranscriptRule>(_ => new NameMentionRule(new(
            instance.GetString("variants", "Антон|Anton").Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries),
            TimeSpan.FromSeconds(instance.GetInt32("cooldownSeconds", 30)))));
}
