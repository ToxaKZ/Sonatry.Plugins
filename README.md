# Sonatry.Plugins

[Sonatry](https://github.com/ToxaKZ/Sonatry#readme) / [Build from source](#build-from-source) · [Host](https://github.com/ToxaKZ/Sonatry.Net#optional-application-host) · [MIT](LICENSE)

[Server](https://github.com/ToxaKZ/Sonatry.Server) and [NoteTaker](https://github.com/ToxaKZ/Sonatry.NoteTaker)
use the same [plugin catalog](src/Sonatry.Composition/BuiltInPlugins.cs). It connects
text processing and Notes to the .NET host. The host runs audio through
[Sonatry.Core](https://github.com/ToxaKZ/Sonatry.Core) and stores meetings in
[Sonatry.Data](https://github.com/ToxaKZ/Sonatry.Data).

| Package | Purpose |
| --- | --- |
| `Sonatry.Providers.OpenAI` | OpenAI Platform provider and its settings schema |
| `Sonatry.Providers.OpenAICompatible` | Configurable OpenAI-compatible LLM endpoints |
| `Sonatry.Analysis.Meetings` | Whole-meeting analysis |
| `Sonatry.Text.Llm` | Per-segment translation and contextual processing |
| `Sonatry.Text.Rules` | Transcript rules and annotations |
| `Sonatry.Notes` | Meeting notes, analysis services and task proposals |
| `Sonatry.Automation` | Follow-up processing and automation |
| `Sonatry.Composition` | Standard plugin catalog, defaults and runtime factory |

Version `0.2.0-alpha.1` uses plugin API 3. Native processing and storage bridges belong to `Sonatry.Net`.

## Build from source

With .NET SDK 10.0.403 installed, clone [Sonatry.Net](https://github.com/ToxaKZ/Sonatry.Net) next to this repository. The two applications below are optional.

```text
Sources/
  Sonatry.Net/
  Sonatry.Plugins/
  Sonatry.Server/       # integration tests and standalone server
  Sonatry.NoteTaker/    # desktop application
```

`Sonatry.Net` is required to build this solution. Server and NoteTaker consume
these projects; they are not build dependencies of the plugin libraries.

```sh
dotnet restore Sonatry.Plugins.slnx --locked-mode
dotnet build Sonatry.Plugins.slnx --configuration Release --no-restore
```

Existing integration tests remain in `Sonatry.Server/tests`. Native execution
requires the Core/Data libraries and any models selected in the configuration;
see the setup instructions in the `Sonatry.Net` checkout.

## Embedded and server use

An embedded application references the packages it needs. `Sonatry.Composition`
provides the standard catalog and connects Notes to `Sonatry.Net.Host`:

```csharp
using Sonatry.Composition;
using Sonatry.Configuration;
using Sonatry.Net.Host;

var configurationPath = Path.GetFullPath("../.local/plugins/sonatry.json");
var settings = RuntimeComposition.Configuration(configurationPath);
if (!File.Exists(settings.Path))
    settings.Initialize(BuiltInPlugins.Defaults());

HostRuntime Create(HostConfiguration configuration)
    => RuntimeComposition.Create(configuration, settings.Path, settings.ReadCatalog());

await using var control = new HostControlService(Create(settings.Load()), settings, Create);
```

The application owns this runtime in its process. `Sonatry.Server` uses the same
composition and adds its server interfaces and transport authentication.
Configure models, enabled instances and credential references before starting
processing. Provider secrets are stored separately from the shared configuration. A remote provider can receive the text of a meeting. Use synthetic data to test a new provider.

The [standard plugin catalog](src/Sonatry.Composition/BuiltInPlugins.cs) shows how to register a module. [Text rules](src/Sonatry.Text.Rules) provide a local example that needs no provider key.

Build packages for a local NuGet feed:

```sh
dotnet pack Sonatry.Plugins.slnx --configuration Release --no-restore --output artifacts/packages
```

The feed must also contain the matching `Sonatry.Net` packages and native assets
for the target runtime. For a custom composition, register selected plugin
packages in your own `PluginCatalog`.

## License

MIT. See [LICENSE](LICENSE).
