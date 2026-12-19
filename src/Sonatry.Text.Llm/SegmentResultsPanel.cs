using System.Text.Json;
using Sonatry.Presentation;

namespace Sonatry.Text.Llm;

public sealed class SegmentResultsPanel(string id, Func<IArtifactStore> store, string scopeId = "local") : IPanelProvider
{
    public PanelDefinition Definition => new(id + ".results", id, Order: 20);
    public ValueTask<PanelContent> ReadAsync(PanelContext context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!context.SessionId.HasValue) return ValueTask.FromResult(new PanelContent([new("text", "Выберите сессию.")]));
        if (context.Session is not null && context.Session.Profile.Postprocessors?.Contains(id) != true)
            return ValueTask.FromResult(new PanelContent([new("text", "Модуль не выбран в профиле этой сессии.")]));
        var results = store().ListSessionArtifacts(context.SessionId.Value, id, limit: 5, scopeId: scopeId)
            .Select(a => a.Content.Deserialize<SegmentProcessingResult>()!).OrderBy(r => r.Start).ToArray();
        if (results.Length == 0) return ValueTask.FromResult(new PanelContent([new("text", "Ожидание результатов постобработки.")]));
        IReadOnlyList<IReadOnlyList<string>> rows = results.Select(r => (IReadOnlyList<string>)new[] { r.Start.ToString(@"hh\:mm\:ss"), r.Language ?? "?", r.Text }).ToArray();
        return ValueTask.FromResult(new PanelContent([
            new("text", "LLM-черновик: проверьте по исходному сегменту."),
            new("table", "Последние сегменты", ["Время", "Язык", "Текст"], rows)]));
    }
}
