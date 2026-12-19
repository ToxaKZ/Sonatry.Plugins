using Sonatry.Configuration;

namespace Sonatry.Text.Rules;

public static class NameMentionPluginDefinition
{
    public static PluginDefinition Definition { get; } = new("name-mention", "transcript-rule", "Create a notice when a recognized segment mentions a configured name.",
    [
        new("variants", "Name variants", "Антон|Anton",
            Help: "Separate spellings with '|', such as Антон|Anton. Use 1–32 variants of up to 64 characters each; matching ignores case."),
        new("cooldownSeconds", "Notice cooldown (seconds)", "30", "integer",
            Help: "Minimum interval between notices within one session.", Minimum: 0, Maximum: 3600)
    ]);
}
