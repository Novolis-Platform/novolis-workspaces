using Novolis.Workspaces.Ledger;
using Novolis.Workspaces.Ledger.DotNet;
using TUnit.Core;

namespace Novolis.Workspaces.Unit.Ledger;

public sealed class DotNetForestImpactTests
{
    [Test]
    public async Task Compute_FromWorkspacesFootprint_IncludesRepoNode()
    {
        var checkout = Novolis.IO.Paths.CheckoutRoot.Resolve();
        var footprint = new WorkItemFootprint(["novolis-workspaces"]);
        var impact = DotNetForestImpact.Compute(footprint, checkout);

        await Assert.That(impact.Nodes).Contains("novolis-workspaces");
    }

    [Test]
    public async Task PackageToProjectMapReader_ReadsGeneratedMap()
    {
        var checkout = Novolis.IO.Paths.CheckoutRoot.Resolve();
        var map = Path.Combine(checkout, "novolis-governance", "build", "generated", "Novolis.PackageToProject.props");
        if (!File.Exists(map))
            return;

        var entries = PackageToProjectMapReader.Read(map, checkout);
        await Assert.That(entries.Count).IsGreaterThan(0);
        await Assert.That(entries.Any(e => e.PackageId == "Novolis.Workspaces.Ledger")).IsTrue();
    }
}
