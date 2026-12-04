using Novolis.Work;
using TUnit.Core;

namespace Novolis.Workspaces.Unit.Work;

public sealed class WorkAbstractionsTests
{
    [Test]
    public async Task ProjectIssueAndTemplate_RoundTripInMemory()
    {
        var store = new MemoryWorkStore();
        store.AddTemplate(new IssueTemplate(
            "bug",
            "Bug",
            title: "Bug: ",
            body: "## Steps\n",
            defaultLabels: ["bug"]));

        IWorkProjectStore projects = store;
        IWorkIssueStore issues = store;
        IIssueTemplateCatalog templates = store;

        var project = await projects.CreateAsync("Sample", "Desc", ["sample"]);
        var created = await issues.CreateAsync(new CreateWorkIssueRequest(
            project.Id,
            "Bug: crash",
            body: null,
            templateId: "bug",
            labels: ["urgent"]));

        await Assert.That(created.Labels).Contains("sample");
        await Assert.That(created.Labels).Contains("bug");
        await Assert.That(created.Labels).Contains("urgent");
        await Assert.That(created.Body).IsEqualTo("## Steps\n");

        var closed = await issues.SetStateAsync(created.Id, WorkIssueState.Closed);
        await Assert.That(closed.State).IsEqualTo(WorkIssueState.Closed);

        await issues.AddCommentAsync(created.Id, "fixed");
        var comments = await issues.ListCommentsAsync(created.Id);
        await Assert.That(comments.Count).IsEqualTo(1);

        var listed = await issues.ListByProjectAsync(project.Id, WorkIssueState.Closed);
        await Assert.That(listed.Count).IsEqualTo(1);
        await Assert.That((await templates.ListAsync()).Count).IsEqualTo(1);
    }

    [Test]
    public async Task LabelEnsure_IsIdempotent()
    {
        IWorkLabelStore labels = new MemoryWorkStore();
        var first = await labels.EnsureAsync("alpha", color: "ff0000");
        var second = await labels.EnsureAsync("alpha", color: "00ff00");
        await Assert.That(first.Name).IsEqualTo("alpha");
        await Assert.That(second.Name).IsEqualTo("alpha");
        await Assert.That(second.Color).IsEqualTo("ff0000");
        await Assert.That((await labels.ListAsync()).Count).IsEqualTo(1);
    }
}
