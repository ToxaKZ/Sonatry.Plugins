using Microsoft.Extensions.DependencyInjection;
using Sonatry.Configuration;

namespace Sonatry.Notes;

public static class NotesServices
{
    public static IServiceCollection AddSonatryNotes(this IServiceCollection services, HostConfiguration configuration)
    {
        services.AddSingleton<MeetingAnalysisService>(provider => new(
            provider.GetRequiredService<IMeetingArchive>(), provider.GetRequiredService<IArtifactStore>(),
            () => provider.GetRequiredKeyedService<IMeetingAnalyzer>(configuration.AnalysisId), configuration.AnalysisId,
            provider.GetServices<IMeetingAnalysisObserver>(), configuration.ScopeId,
            provider.GetKeyedService<INotesStore>(configuration.SelectedArtifactStoreId)));
        services.AddSingleton<IMeetingNotes>(provider => provider.GetRequiredService<MeetingAnalysisService>());
        return services;
    }
}
