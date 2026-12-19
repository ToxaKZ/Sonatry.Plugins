namespace Sonatry.Text.Rules;

public sealed record NameMentionOptions(IReadOnlyList<string> Variants, TimeSpan Cooldown);
