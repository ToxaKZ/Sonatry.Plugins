using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Sonatry.Notes;

public sealed class MeetingAnalysisService : IMeetingNotes
{
    private readonly IMeetingArchive archive;
    private readonly IArtifactStore store;
    private readonly INotesStore notes;
    private readonly Func<IMeetingAnalyzer> analyzerFactory;
    private readonly string analysisKind;
    private readonly string scopeId;
    private readonly IMeetingAnalysisObserver[] observers;
    private readonly object proposalSync = new();
    private readonly Dictionary<Guid, IReadOnlyList<AnalysisWarning>> observerWarnings = [];
    public MeetingAnalysisService(IMeetingArchive archive, IArtifactStore store, IMeetingAnalyzer analyzer, string scopeId = "local")
        : this(archive, store, () => analyzer, analyzer.Id, scopeId: scopeId) { }
    public MeetingAnalysisService(IMeetingArchive archive, IArtifactStore store, Func<IMeetingAnalyzer> analyzerFactory,
        string analysisKind = "meeting-analysis", IEnumerable<IMeetingAnalysisObserver>? observers = null, string scopeId = "local",
        INotesStore? notesStore = null)
    {
        ValidateScope(scopeId);
        this.archive = archive;
        this.store = store;
        notes = notesStore ?? store as INotesStore ?? throw new SonatryException("notes_store_unavailable", "The selected artifact store does not provide atomic Notes storage.");
        this.analyzerFactory = analyzerFactory;
        this.analysisKind = analysisKind;
        this.scopeId = scopeId;
        this.observers = observers?.ToArray() ?? [];
    }
    public TextProviderDescriptor Provider => analyzerFactory().Provider;
    public async Task<DerivedArtifact> AnalyzeAsync(Guid sessionId, string scopeId, IReadOnlyList<string> goals,
        CancellationToken cancellationToken = default)
    {
        ValidateScope(scopeId);
        var analyzer = analyzerFactory();
        var document = archive.Get(sessionId);
        if (store is IArtifactSourceStore sources)
        {
            store.RegisterSession(document.Session);
            foreach (var segment in document.Segments) sources.RegisterSegmentSource(segment);
        }
        var content = await analyzer.AnalyzeAsync(new(document, goals), cancellationToken);
        DerivedArtifact artifact;
        lock (proposalSync)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var previous = store.GetLatestArtifact(sessionId, analyzer.Id, scopeId);
            if (previous is not null)
            {
                var edited = previous.Content.Deserialize<MeetingAnalysisContent>()!;
                content = content with
                {
                    FollowUp = edited.FollowUpUserEdited ? edited.FollowUp : content.FollowUp,
                    FollowUpUserEdited = edited.FollowUpUserEdited,
                    Goals = content.Goals.Select(g => edited.Goals.FirstOrDefault(old => old.Goal == g.Goal && old.UserEdited) ?? g).ToArray()
                };
            }
            artifact = new(Guid.NewGuid(), sessionId, scopeId, analyzer.Id, (previous?.Version ?? 0) + 1,
                SourceHash(document), document.Segments.Select(s => new SourceReference(s.SegmentId, s.Revision)).ToArray(),
                analyzer.Provider, DateTimeOffset.UtcNow, JsonSerializer.SerializeToElement(content));
            var proposals = TaskProposalChanges(sessionId, scopeId, content.Tasks);
            notes.CommitArtifact(artifact, previous?.Version ?? 0, proposals);
        }
        var warnings = new List<AnalysisWarning>();
        foreach (var observer in observers)
        {
            try { observer.AnalysisSaved(artifact); }
            catch (Exception)
            {
                var name = observer.GetType().Name;
                if (warnings.Count < 16) warnings.Add(new("analysis_observer_failed", name[..Math.Min(name.Length, 128)]));
            }
        }
        if (warnings.Count > 0)
            lock (proposalSync)
            {
                if (observerWarnings.Count >= 128) observerWarnings.Remove(observerWarnings.Keys.First());
                observerWarnings[artifact.Id] = warnings.ToArray();
            }
        return artifact;
    }

    private IReadOnlyList<ObligationWrite> TaskProposalChanges(Guid sessionId, string scopeId, IReadOnlyList<ProposedTask> tasks)
    {
        var changes = new List<ObligationWrite>();
        var existing = ReadTaskProposals(sessionId, scopeId).ToArray();
        var byProposal = existing.ToLookup(item => item.ReviewedProposalKey ?? ProposalKey(item.ProposedText, item.Owner, item.Due, item.Sources));
        var legacyEdits = existing.Where(item => item.UserEdited && item.ReviewedProposalKey is null).ToLookup(item => SourceKey(item.Sources));
        var proposals = tasks.DistinctBy(task => ProposalKey(task.Text, task.Owner, task.Due, task.Sources)).ToArray();
        var bySource = proposals.ToLookup(task => SourceKey(task.Sources));
        var retained = new HashSet<Guid>();
        foreach (var task in proposals)
        {
            var key = ProposalKey(task.Text, task.Owner, task.Due, task.Sources);
            var exact = byProposal[key].FirstOrDefault();
            if (exact is not null)
            {
                retained.Add(exact.Id);
                if (exact.Status == "superseded")
                    changes.Add(new(exact with { Status = "proposed", Revision = exact.Revision + 1 }, exact.Revision));
                continue;
            }

            // Preserve assignments edited through the existing obligations editor.
            var sourceKey = SourceKey(task.Sources);
            var sourceRevisions = task.Sources.ToHashSet();
            var edited = legacyEdits[sourceKey].Where(item => !retained.Contains(item.Id) && sourceRevisions.SetEquals(item.Sources)).ToArray();
            var match = edited.FirstOrDefault(item => Normalize(item.ProposedText) == Normalize(task.Text));
            if (match is null && edited.Length == 1 && bySource[sourceKey].Count() == 1) match = edited[0];
            if (match is not null)
            {
                retained.Add(match.Id);
                if (match.ProposedText != task.Text)
                    changes.Add(new(match with { ProposedText = task.Text, Revision = match.Revision + 1 }, match.Revision));
                continue;
            }

            var id = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"{scopeId}:{sessionId}:{key}")).AsSpan(0, 16));
            changes.Add(new(new(id, sessionId, scopeId, task.Text, task.Text, task.Sources, task.Owner, task.Due)));
        }
        foreach (var obsolete in existing.Where(o => !o.UserEdited && o.Status == "proposed" && !retained.Contains(o.Id)))
            changes.Add(new(obsolete with { Status = "superseded", Revision = obsolete.Revision + 1 }, obsolete.Revision));
        return changes;
    }

    public AnalysisResult Get(Guid sessionId, string? scopeId = null)
    {
        var selectedScope = scopeId ?? this.scopeId;
        ValidateScope(selectedScope);
        var artifact = store.GetLatestArtifact(sessionId, analysisKind, selectedScope) ?? throw new SonatryException("not_found", "Meeting has no analysis in this scope.");
        IReadOnlyList<AnalysisWarning> warnings;
        lock (proposalSync) warnings = observerWarnings.GetValueOrDefault(artifact.Id) ?? [];
        return new(artifact, artifact.SourceHash != SourceHash(archive.Get(sessionId))) { Warnings = warnings };
    }
    public IReadOnlyList<Obligation> Obligations(string scopeId, int offset = 0, int limit = 100)
    { ValidateScope(scopeId); return notes.ListObligations(scopeId, offset: offset, limit: limit); }

    public IReadOnlyList<Obligation> TaskProposals(Guid sessionId, string scopeId, int offset = 0, int limit = 100)
    {
        ValidateScope(scopeId);
        lock (proposalSync) return notes.ListObligations(scopeId, sessionId, offset, limit);
    }

    public Obligation ReviewTaskProposal(Guid sessionId, string scopeId, Guid id, int revision, string decision)
    {
        ValidateScope(scopeId);
        var status = decision switch
        {
            "accepted" => "confirmed",
            "rejected" => "rejected",
            _ => throw new SonatryException("invalid_task_decision", "Choose accepted or rejected.")
        };
        lock (proposalSync)
        {
            var current = ReadTaskProposals(sessionId, scopeId).FirstOrDefault(item => item.Id == id)
                ?? throw new SonatryException("not_found", "Task proposal not found.");
            if (current.ReviewedProposalKey is not null && current.Status == status && current.Revision - 1 == revision)
                return current;
            if (current.Revision != revision || current.Status != "proposed")
                throw new SonatryException("revision_conflict", "Предложение изменилось. Откройте его заново.");
            if (status == "confirmed") RequireCurrentSources(current);
            var reviewed = current with
            {
                Status = status,
                UserEdited = true,
                Revision = current.Revision + 1,
                ReviewedProposalKey = ProposalKey(current.ProposedText, current.Owner, current.Due, current.Sources)
            };
            notes.SaveObligation(reviewed, revision);
            return reviewed;
        }
    }

    private IEnumerable<Obligation> ReadTaskProposals(Guid sessionId, string scopeId)
    {
        const int pageSize = 100;
        for (var offset = 0; ; offset += pageSize)
        {
            var page = notes.ListObligations(scopeId, sessionId, offset, pageSize);
            foreach (var item in page) yield return item;
            if (page.Count < pageSize) yield break;
        }
    }

    public void EditObligation(string scopeId, Guid id, int revision, string text, string? owner, string? due, string status)
    {
        ValidateScope(scopeId);
        lock (proposalSync)
        {
            for (var offset = 0; offset < 10000; offset += 100)
            {
                var page = notes.ListObligations(scopeId, offset: offset, limit: 100);
                var current = page.FirstOrDefault(item => item.Id == id);
                if (current is not null)
                {
                    if (current.Revision != revision)
                        throw new SonatryException("revision_conflict", "Obligation changed; reload it first.");
                    EditObligation(current, text, owner, due, status);
                    return;
                }
                if (page.Count < 100) break;
            }
            throw new SonatryException("not_found", "Obligation not found.");
        }
    }

    public void EditObligation(Obligation current, string text, string? owner, string? due, string status)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 2048 || status is not ("proposed" or "confirmed" or "completed" or "canceled"))
            throw new SonatryException("invalid_obligation", "Provide a task text and valid status.");
        lock (proposalSync)
        {
            if (current.Status == "proposed" && status == "confirmed") RequireCurrentSources(current);
            notes.SaveObligation(current with { Text = text, Owner = owner, Due = due, Status = status, UserEdited = true, Revision = current.Revision + 1 }, current.Revision);
        }
    }

    private void RequireCurrentSources(Obligation proposal)
    {
        var available = archive.Get(proposal.SessionId).Segments.Where(segment => segment.IsFinal)
            .Select(segment => new SourceReference(segment.SegmentId, segment.Revision)).ToHashSet();
        if (proposal.Sources.Count == 0 || proposal.Sources.Any(source => !available.Contains(source)))
            throw new SonatryException("revision_conflict", "Исходные реплики изменились. Обновите итог встречи.");
    }
    public DerivedArtifact EditDraft(Guid sessionId, string followUp, int? expectedRevision = null)
    {
        if (followUp.Length > 10000) throw new SonatryException("invalid_draft", "Draft exceeds 10000 characters.");
        lock (proposalSync)
        {
            var previous = EditableAnalysis(sessionId, expectedRevision);
            var content = previous.Content.Deserialize<MeetingAnalysisContent>()! with { FollowUp = followUp, FollowUpUserEdited = true };
            var updated = previous with { Id = Guid.NewGuid(), Version = previous.Version + 1, CreatedAt = DateTimeOffset.UtcNow, Content = JsonSerializer.SerializeToElement(content) };
            store.SaveArtifact(updated, previous.Version);
            return updated;
        }
    }
    public DerivedArtifact EditGoal(Guid sessionId, string goal, string status, int? expectedRevision = null)
    {
        if (status is not ("unknown" or "discussed" or "addressed")) throw new SonatryException("invalid_goal_status", "Unknown goal status.");
        lock (proposalSync)
        {
            var previous = EditableAnalysis(sessionId, expectedRevision);
            var content = previous.Content.Deserialize<MeetingAnalysisContent>()!;
            if (!content.Goals.Any(g => g.Goal == goal)) throw new SonatryException("not_found", "Goal not found.");
            content = content with { Goals = content.Goals.Select(g => g.Goal == goal ? g with { Status = status, UserEdited = true } : g).ToArray() };
            var updated = previous with { Id = Guid.NewGuid(), Version = previous.Version + 1, CreatedAt = DateTimeOffset.UtcNow, Content = JsonSerializer.SerializeToElement(content) };
            store.SaveArtifact(updated, previous.Version);
            return updated;
        }
    }

    private DerivedArtifact EditableAnalysis(Guid sessionId, int? expectedRevision)
    {
        var previous = Get(sessionId).Artifact;
        if (expectedRevision.HasValue && previous.Version != expectedRevision)
            throw new SonatryException("revision_conflict", "Analysis changed; reload it before editing.");
        return previous;
    }
    public object Agenda(string scopeId)
    {
        ValidateScope(scopeId);
        return new { ScopeId = scopeId, Obligations = Obligations(scopeId).Where(o => o.Status is not ("completed" or "canceled" or "superseded" or "rejected")).ToArray(),
            OpenQuestions = store.ListArtifacts(scopeId, analysisKind).Where(a => a.SourceHash == SourceHash(archive.Get(a.SessionId)))
                .SelectMany(a => a.Content.Deserialize<MeetingAnalysisContent>()!.OpenQuestions).ToArray(),
            Window = "Up to 100 obligations and 50 latest meeting analyses; not a complete archive-wide query." };
    }
    public static string SourceHash(TranscriptDocument document)
        => Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(document.Segments.OrderBy(s => s.SegmentId))));
    private static string SourceKey(IReadOnlyList<SourceReference> sources) => string.Join(',', sources.Select(s => s.SegmentId).Distinct().Order());
    private static string Normalize(string text) => text.Trim().ToUpperInvariant();
    private static string ProposalKey(string text, string? owner, string? due, IReadOnlyList<SourceReference> sources)
    {
        var proposal = new ProposedTask(Normalize(text), sources.Distinct().OrderBy(source => source.SegmentId)
            .ThenBy(source => source.Revision).ToArray(), owner?.Trim(), due?.Trim());
        return Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(proposal)));
    }
    private static void ValidateScope(string scope)
    {
        if (string.IsNullOrWhiteSpace(scope) || scope.Length > 64) throw new SonatryException("invalid_scope", "Scope must contain 1–64 characters.");
    }
}
