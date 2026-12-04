using Novolis.Workspaces.Ledger;
using Novolis.Workspaces.Ledger.Git;
using TUnit.Core;

namespace Novolis.Workspaces.Unit.Ledger;

public sealed class GitForestSnapshotTests
{
    [Test]
    public async Task Capture_ReadsCheckoutRootForest()
    {
        var snapshot = GitForestSnapshot.Capture();
        await Assert.That(snapshot.Matrix.Repos.Count).IsGreaterThan(0);
        await Assert.That(snapshot.CurrentShas.Count).IsGreaterThan(0);
        await Assert.That(Directory.Exists(Path.Combine(snapshot.CheckoutRoot, "novolis-governance"))).IsTrue();
    }

    [Test]
    public async Task Footprint_IncludesDirtyReposEvenWhenShaMatches()
    {
        var snapshot = GitForestSnapshot.Capture();
        var item = new WorkItemDocument
        {
            Id = "0002",
            Slug = "observe",
            Title = "Observe",
            Outcome = "Status",
            OpenedAt = DateTimeOffset.UtcNow,
            BaseShas = new Dictionary<string, string>(snapshot.CurrentShas, StringComparer.OrdinalIgnoreCase),
        };

        var footprint = snapshot.Footprint(item);
        foreach (var dirty in snapshot.DirtyRepos)
            await Assert.That(footprint.ChangedRepos).Contains(dirty);
    }
}
