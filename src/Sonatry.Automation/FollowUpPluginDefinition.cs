using Sonatry.Configuration;

namespace Sonatry.Automation;

public static class FollowUpPluginDefinition
{
    public static PluginDefinition Definition { get; } = new("follow-up", "automation", "Сохраняет черновик письма на проверку.",
    [
        new("autoPrepare", "Подготовить после анализа", "false", "boolean",
            Help: "Создаёт предложение из сохранённого черновика после анализа завершённой встречи.")
    ]) { Capabilities = ["automation", "panel", "meeting-analysis-observer"] };
}
