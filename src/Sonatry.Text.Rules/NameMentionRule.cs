using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Sonatry.Text.Rules;

public sealed class NameMentionRule : ITranscriptRule
{
    private readonly Regex pattern;
    private readonly TimeSpan cooldown;
    private readonly HashSet<(Guid Session, Guid Segment)> alerted = [];
    private readonly Dictionary<Guid, TimeSpan> lastAlert = [];
    private readonly object sync = new();

    public NameMentionRule(NameMentionOptions options)
    {
        if (options.Variants.Count is < 1 or > 32 || options.Variants.Any(v => string.IsNullOrWhiteSpace(v) || v.Length > 64) ||
            options.Cooldown < TimeSpan.Zero || options.Cooldown > TimeSpan.FromHours(1))
            throw new SonatryException("invalid_name_rule", "Provide 1–32 name variants and a cooldown between zero and one hour.");
        cooldown = options.Cooldown;
        pattern = new Regex(@"(?<!\p{L})(?:" + string.Join('|', options.Variants.Select(v => Regex.Escape(v.Trim()))) + @")(?!\p{L})",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50));
    }

    public IReadOnlyList<TranscriptNotice> Evaluate(TranscriptSegment segment)
    {
        if (!segment.IsFinal) return [];
        var match = pattern.Match(segment.Text);
        if (!match.Success) return [];
        lock (sync)
        {
            if (alerted.Contains((segment.SessionId, segment.SegmentId)) ||
                lastAlert.TryGetValue(segment.SessionId, out var last) && segment.Start - last < cooldown) return [];
            alerted.Add((segment.SessionId, segment.SegmentId));
            lastAlert[segment.SessionId] = segment.Start;
            var digest = SHA256.HashData(Encoding.UTF8.GetBytes($"name-mention:{segment.SessionId}:{segment.SegmentId}"));
            var offset = Math.Max(0, match.Index - 100);
            var context = segment.Text.Substring(offset, Math.Min(280, segment.Text.Length - offset));
            return [new(new Guid(digest.AsSpan(0, 16)), segment.SessionId, segment.SegmentId, "name-mention", segment.Start, context)];
        }
    }
}
