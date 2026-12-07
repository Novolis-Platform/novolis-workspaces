namespace Novolis.Work;

/// <summary>
/// Writer workflow for an open issue. Orthogonal to <see cref="WorkIssueState"/> (open/closed).
/// On GitHub this is encoded with exclusive <c>status:*</c> labels; product UX treats it as state, not label admin.
/// </summary>
public enum WorkFlowState
{
    /// <summary>Open, no workflow state yet — needs triage.</summary>
    Inbox = 0,

    /// <summary>Parked for later.</summary>
    Backlog = 1,

    /// <summary>Queued next.</summary>
    Todo = 2,

    /// <summary>Actively writing toward this (editor strip).</summary>
    Working = 3,
}

/// <summary>Maps <see cref="WorkFlowState"/> to/from the GitHub <c>status:*</c> encoding.</summary>
public static class WorkFlowStates
{
    public const string BacklogLabel = "status: backlog";
    public const string TodoLabel = "status: todo";
    public const string WorkingLabel = "status: in progress";

    public static WorkFlowState Of(WorkIssue issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        if (issue.State == WorkIssueState.Closed)
            return WorkFlowState.Inbox;
        if (Has(issue, WorkingLabel))
            return WorkFlowState.Working;
        if (Has(issue, TodoLabel))
            return WorkFlowState.Todo;
        if (Has(issue, BacklogLabel))
            return WorkFlowState.Backlog;
        return WorkFlowState.Inbox;
    }

    public static bool IsWorking(WorkIssue issue) =>
        issue.State == WorkIssueState.Open && Of(issue) == WorkFlowState.Working;

    public static string? LabelFor(WorkFlowState state) =>
        state switch
        {
            WorkFlowState.Backlog => BacklogLabel,
            WorkFlowState.Todo => TodoLabel,
            WorkFlowState.Working => WorkingLabel,
            _ => null,
        };

    public static IReadOnlyList<string> WithoutWorkflowLabels(IEnumerable<string> labels) =>
        labels
            .Where(label => !label.StartsWith("status:", StringComparison.OrdinalIgnoreCase))
            .ToArray();

    public static IReadOnlyList<string> WithWorkflow(IEnumerable<string> labels, WorkFlowState state)
    {
        var list = WithoutWorkflowLabels(labels).ToList();
        if (LabelFor(state) is { } label)
            list.Add(label);
        return list;
    }

    static bool Has(WorkIssue issue, string label) =>
        issue.Labels.Any(entry => string.Equals(entry, label, StringComparison.OrdinalIgnoreCase));
}