using Sonatry.Notes;
using System.Text.Json;

namespace Sonatry.Automation;

public sealed class FollowUpWorkflow(string instanceId, string scopeId, string analysisKind,
    IMeetingArchive archive, IArtifactStore store) : IMeetingAnalysisObserver
{
    private readonly object sync = new();
    private readonly string kind = $"follow-up:{scopeId}:{instanceId}";
    private Guid? failedPreparation;

    public FollowUpOverview Get(Guid sessionId)
    {
        lock (sync)
        {
            var (analysis, draft, reason) = ReadDraft(sessionId);
            var stored = store.GetLatestArtifact(sessionId, kind, scopeId);
            var proposal = stored is null ? null : ReadProposal(stored);
            return new(proposal, IsCurrent(stored, proposal, analysis, draft), reason, failedPreparation == sessionId);
        }
    }

    public FollowUpProposal Prepare(Guid sessionId)
    {
        lock (sync)
        {
            var (analysis, draft, reason) = ReadDraft(sessionId);
            if (analysis is null || draft is null)
                throw new SonatryException("follow_up_unavailable", reason!);
            return SaveProposal(analysis, draft);
        }
    }

    public FollowUpProposal Review(Guid sessionId, Guid proposalId, int revision, FollowUpState decision)
    {
        if (decision is not (FollowUpState.Accepted or FollowUpState.Rejected))
            throw new ArgumentOutOfRangeException(nameof(decision));

        lock (sync)
        {
            var stored = store.GetLatestArtifact(sessionId, kind, scopeId)
                ?? throw new SonatryException("not_found", "Сначала подготовьте предложение.");
            var current = ReadProposal(stored);
            var (analysis, draft, _) = ReadDraft(sessionId);
            if (current.Id != proposalId || current.Revision != revision || current.State != FollowUpState.PendingReview ||
                !IsCurrent(stored, current, analysis, draft))
                throw new SonatryException("revision_conflict", "Предложение изменилось. Откройте его снова.");

            var reviewed = current with { State = decision, Revision = current.Revision + 1, ReviewedAt = DateTimeOffset.UtcNow };
            store.SaveArtifact(stored with
            {
                Id = Guid.NewGuid(),
                Version = stored.Version + 1,
                Content = JsonSerializer.SerializeToElement(reviewed),
                NeedsReview = false
            }, stored.Version);
            return reviewed;
        }
    }

    public void AnalysisSaved(DerivedArtifact artifact)
    {
        if (artifact.ScopeId != scopeId || artifact.Kind != analysisKind) return;
        lock (sync)
        {
            try
            {
                var (analysis, draft, _) = ReadDraft(artifact.SessionId);
                if (analysis?.Id == artifact.Id && draft is not null) SaveProposal(analysis, draft);
            }
            catch (Exception)
            {
                // Analysis is already durable. The panel reports this step separately and allows a manual retry.
                failedPreparation = artifact.SessionId;
            }
        }
    }

    private FollowUpProposal SaveProposal(DerivedArtifact analysis, string draft)
    {
        var stored = store.GetLatestArtifact(analysis.SessionId, kind, scopeId);
        var previous = stored is null ? null : ReadProposal(stored);
        if (!IsCurrent(stored, previous, analysis, draft))
        {
            previous = new FollowUpProposal(Guid.NewGuid(), analysis.SessionId, analysis.Id, analysis.Version, draft,
                1, FollowUpState.PendingReview, DateTimeOffset.UtcNow);
            store.SaveArtifact(new(Guid.NewGuid(), analysis.SessionId, scopeId, kind, (stored?.Version ?? 0) + 1,
                analysis.SourceHash, analysis.Sources, analysis.Provider, previous.CreatedAt, JsonSerializer.SerializeToElement(previous)), stored?.Version ?? 0);
        }
        if (failedPreparation == analysis.SessionId) failedPreparation = null;
        return previous!;
    }

    private (DerivedArtifact? Analysis, string? Draft, string? Reason) ReadDraft(Guid sessionId)
    {
        var document = archive.Get(sessionId);
        if (document.Session.State != SessionState.Completed) return (null, null, "Сначала завершите запись.");

        var analysis = store.GetLatestArtifact(sessionId, analysisKind, scopeId);
        if (analysis is null || analysis.ScopeId != scopeId) return (null, null, "Подведите итог встречи.");
        if (analysis.SourceHash != MeetingAnalysisService.SourceHash(document))
            return (null, null, "Транскрипт изменился. Обновите итог встречи.");

        var draft = analysis.Content.Deserialize<MeetingAnalysisContent>()?.FollowUp;
        if (string.IsNullOrWhiteSpace(draft)) return (null, null, "В итоге встречи нет черновика письма.");
        if (draft.Length > 10000) return (null, null, "Черновик длиннее 10 000 символов.");
        return (analysis, draft, null);
    }

    private static bool IsCurrent(DerivedArtifact? stored, FollowUpProposal? proposal, DerivedArtifact? analysis, string? draft)
        => proposal is not null && analysis is not null && stored?.SourceHash == analysis.SourceHash && proposal.Body == draft;

    private static FollowUpProposal ReadProposal(DerivedArtifact artifact) =>
        artifact.Content.Deserialize<FollowUpProposal>()
        ?? throw new SonatryException("archive_corrupt", "Не удалось прочитать сохранённое предложение.");
}
