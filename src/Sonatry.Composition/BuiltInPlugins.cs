using Sonatry.Analysis.Meetings;
using Sonatry.Asr.Whisper;
using Sonatry.Asr.Parakeet;
using Sonatry.Asr.Qwen3;
using Sonatry.Asr.NemoStreaming;
using Sonatry.Asr.WhisperTransformers;
using Sonatry.Audio.MacOS;
using Sonatry.Audio.Meter;
using Sonatry.Audio.Segmentation;
using Sonatry.Audio.Silero;
using Sonatry.Audio.Wav;
using Sonatry.Automation;
using Sonatry.Configuration;
using Sonatry.Providers.OpenAI;
using Sonatry.Providers.OpenAICompatible;
using Sonatry.Storage.Sqlite;
using Sonatry.Text.Llm;
using Sonatry.Text.Rules;

namespace Sonatry.Composition;

public static class BuiltInPlugins
{
    public static PluginCatalog Catalog { get; } = new([
        new WavPlugin(),
        new MacOSMicrophonePlugin(),
        new MacOSSystemPlugin(),
        new AudioMeterPlugin(),
        new FixedDurationPlugin(),
        new EnergyVadPlugin(),
        new SileroVadPlugin(),
        new WhisperPlugin(),
        new ParakeetPlugin(),
        new Qwen3Plugin(),
        new NemoStreamingPlugin(),
        new WhisperTransformersPlugin(),
        new SqlitePlugin(),
        new OpenAICompatiblePlugin(),
        new OpenAIPlugin(),
        new MeetingAnalysisPlugin(),
        new SegmentLlmPlugin(),
        new FollowUpPlugin(),
        new NameMentionPlugin()
    ]);

    public static HostConfiguration Defaults()
    {
        PluginInstance Instance(string type, bool enabled, params (string Key, string Value)[] values)
        {
            var settings = Catalog.Types[type].Definition.Parameters.ToDictionary(p => p.Key, p => p.Default);
            foreach (var (key, value) in values) settings[key] = value;
            return new(type, enabled, settings);
        }
        return new(1, new()
        {
            ["wav"] = Instance("wav", true), ["metered-wav"] = Instance("audio-meter", true), ["fixed"] = Instance("fixed", true), ["energy-vad"] = Instance("energy-vad", true),
            ["macos-microphone"] = Instance("macos-microphone", true), ["macos-system"] = Instance("macos-system", true),
            ["whisper"] = Instance("whisper", true), ["sqlite"] = Instance("sqlite", true),
            ["llm-meeting"] = Instance("openai", true),
            ["llm-fast"] = Instance("openai-compatible", true),
            ["meeting-analysis"] = Instance("meeting-analysis", true),
            ["follow-up"] = Instance("follow-up", true),
            ["segment-translation"] = Instance("segment-llm", false),
            ["segment-context"] = Instance("segment-llm", false, ("operation", "context")),
            ["name-mention"] = Instance("name-mention", false)
        }, new()
        {
            ["local"] = new(), ["local-vad"] = new("local-vad", SegmenterId: "energy-vad"),
            ["capture"] = new("capture", ChunkSeconds: 5)
        }, FileSourceId: "metered-wav") { Interfaces = new() };
    }
}
