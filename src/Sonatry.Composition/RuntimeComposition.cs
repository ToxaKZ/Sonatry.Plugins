using Sonatry.Configuration;
using Sonatry.Net.Host;
using Sonatry.Notes;

namespace Sonatry.Composition;

public static class RuntimeComposition
{
    public static ConfigurationService Configuration(string path, params System.Reflection.Assembly[] sharedContracts)
    {
        var directory = new PluginDirectory(path, BuiltInPlugins.Catalog,
            sharedContracts: [typeof(IMeetingAnalysisObserver).Assembly, ..sharedContracts]);
        return new(path, () => File.Exists(path)
            ? NativeProcessingCatalog.Include(directory.Read(), ConfigurationStore.Load(path), path) : directory.Read());
    }

    public static HostRuntime Create(HostConfiguration configuration, string path, PluginCatalog catalog)
        => HostRuntime.Create(configuration, path, catalog,
            (services, snapshot) => services.AddSonatryNotes(snapshot));
}
