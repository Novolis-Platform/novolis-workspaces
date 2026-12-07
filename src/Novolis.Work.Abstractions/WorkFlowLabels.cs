namespace Novolis.Work;

/// <summary>Obsolete name — use <see cref="WorkFlowStates"/>.</summary>
[Obsolete("Use WorkFlowStates / WorkFlowState. Workflow is issue state, not label admin.")]
public static class WorkFlowLabels
{
    public const string Backlog = WorkFlowStates.BacklogLabel;
    public const string Todo = WorkFlowStates.TodoLabel;
    public const string InProgress = WorkFlowStates.WorkingLabel;

    public static bool HasLabel(WorkIssue issue, string label) =>
        issue.Labels.Any(entry => string.Equals(entry, label, StringComparison.OrdinalIgnoreCase));

    public static bool IsInProgress(WorkIssue issue) => WorkFlowStates.IsWorking(issue);

    public static bool IsTodo(WorkIssue issue) =>
        issue.State == WorkIssueState.Open && WorkFlowStates.Of(issue) == WorkFlowState.Todo;

    public static bool IsBacklog(WorkIssue issue) =>
        issue.State == WorkIssueState.Open && WorkFlowStates.Of(issue) == WorkFlowState.Backlog;

    public static bool HasWorkflowLabel(WorkIssue issue) =>
        WorkFlowStates.Of(issue) != WorkFlowState.Inbox;
}