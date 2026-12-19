using System.Globalization;
using Sonatry.Presentation;

namespace Sonatry.Automation;

public sealed class FollowUpPanel(string instanceId, Func<FollowUpWorkflow> workflow) : IPanelProvider
{
    public PanelDefinition Definition { get; } = new(instanceId, "Follow-up встречи", "follow-up");

    public ValueTask<PanelContent> ReadAsync(PanelContext context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (context.SessionId is not { } sessionId)
            return ValueTask.FromResult(new PanelContent([new("text", "Выберите встречу.")]));

        var overview = workflow().Get(sessionId);
        var blocks = new List<PanelBlock>();
        var actions = new List<PanelAction>();
        if (overview.Proposal is { } proposal)
        {
            var state = !overview.IsCurrent ? "Предложение устарело." : proposal.State switch
            {
                FollowUpState.Accepted => "Текст принят.",
                FollowUpState.Rejected => "Предложение отклонено.",
                _ => "Ожидает проверки."
            };
            blocks.Add(new("status", state + $" Итог версии {proposal.AnalysisVersion}."));
            blocks.Add(new("text", proposal.Body));
            if (overview.IsCurrent && proposal.State == FollowUpState.PendingReview)
            {
                var version = FormattableString.Invariant($"{proposal.Id:N}:{proposal.Revision}");
                actions.Add(new($"accept:{version}", "Принять текст", RequiresConfirmation: true));
                actions.Add(new($"reject:{version}", "Отклонить предложение", RequiresConfirmation: true));
            }
        }

        if (overview.UnavailableReason is not null)
            blocks.Add(new("text", overview.UnavailableReason));
        else
            actions.Add(new("prepare", overview.IsCurrent ? "Сверить с черновиком" : "Подготовить предложение"));

        if (overview.AutomaticPreparationFailed)
            blocks.Add(new("status", "Автоподготовка не завершилась. Попробуйте вручную."));
        if (blocks.Count == 0) blocks.Add(new("text", "Подготовьте предложение из черновика встречи."));
        return ValueTask.FromResult(new PanelContent(blocks, actions));
    }

    public Task InvokeAsync(PanelContext context, string actionId, IReadOnlyDictionary<string, string> input, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var sessionId = context.SessionId ?? throw new ArgumentException("Выберите встречу.");
        if (actionId == "prepare") workflow().Prepare(sessionId);
        else
        {
            var parts = actionId.Split(':');
            if (parts.Length != 3 || parts[0] is not ("accept" or "reject") || !Guid.TryParseExact(parts[1], "N", out var id) ||
                !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var revision))
                throw new ArgumentException("Неизвестное действие follow-up.");
            workflow().Review(sessionId, id, revision, parts[0] == "accept" ? FollowUpState.Accepted : FollowUpState.Rejected);
        }
        return Task.CompletedTask;
    }
}
