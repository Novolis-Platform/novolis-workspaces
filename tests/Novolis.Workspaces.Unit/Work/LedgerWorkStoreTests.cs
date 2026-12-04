using Novolis.Work;
using Novolis.Work.Ledger;
using Novolis.Workspaces.Ledger;
using TUnit.Core;

namespace Novolis.Workspaces.Unit.Work;

public sealed class LedgerWorkStoreTests
{
    [Test]
    public async Task LedgerAdapter_MapsDocumentsToIssues()
    {
        var root = Path.Combine(Path.GetTempPath(), "novolis-work-ledger-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var ledger = WorkLedger.Open(root);
            var projects = new LedgerWorkProjectStore(ledger);
            var issues = new LedgerWorkIssueStore(ledger);

            var project = (await projects.ListAsync()).Single();
            await Assert.That(project.Id).IsEqualTo(LedgerWorkConstants.ProjectId);

            var created = await issues.CreateAsync(new CreateWorkIssueRequest(
                project.Id,
                "Ship ledger adapter",
                "Prove IWorkIssueStore over WorkLedger."));
            await issues.AddCommentAsync(created.Id, "note one");
            var closed = await issues.SetStateAsync(created.Id, WorkIssueState.Closed);

            await Assert.That(closed.State).IsEqualTo(WorkIssueState.Closed);
            await Assert.That((await issues.ListCommentsAsync(created.Id)).Count).IsEqualTo(1);
            await Assert.That((await issues.ListByProjectAsync(project.Id, WorkIssueState.Closed)).Count).IsEqualTo(1);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
