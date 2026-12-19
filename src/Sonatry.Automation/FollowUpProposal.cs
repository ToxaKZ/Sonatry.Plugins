namespace Sonatry.Automation;

public sealed record FollowUpProposal(Guid Id, Guid SessionId, Guid AnalysisId, int AnalysisVersion, string Body,
    int Revision, FollowUpState State, DateTimeOffset CreatedAt, DateTimeOffset? ReviewedAt = null);
