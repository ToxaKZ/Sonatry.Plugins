namespace Sonatry.Automation;

public sealed record FollowUpOverview(FollowUpProposal? Proposal, bool IsCurrent, string? UnavailableReason, bool AutomaticPreparationFailed);
