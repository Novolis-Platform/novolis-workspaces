using Novolis.Workspaces.Ledger;
using Novolis.Workspaces.Ledger.DotNet;
using TUnit.Core;

namespace Novolis.Workspaces.Unit.Ledger;

public sealed class DotNetForestImpactTests
{
    [Test]
    public async Task Compute_FromWorkspacesFootprint_IncludesToolsConsumers()
    {
        var checkout = Novolis.IO.Paths.CheckoutRoot.Resolve();
        var map = Path.Combine(checkout, "novolis-governance", "build", "generated", "Novolis.PackageToProject.props");
        if (!File.Exists(map))
            return; // Forest map is only present in a multi-repo checkout.

        var footprint = new WorkItemFootprint(["novolis-workspaces"]);
        var impact = DotNetForestImpact.Compute(footprint, checkout, map);

        await Assert.That(impact.Nodes).Contains("novolis-workspaces");
        await Assert.That(impact.Nodes.Any(n => n.StartsWith("Novolis.Workspaces.Ledger", StringComparison.OrdinalIgnoreCase))).IsTrue();
        // Downstream repo edges need sibling checkouts (package graph is built from on-disk csproj).
        if (Directory.Exists(Path.Combine(checkout, "novolis-tools")))
            await Assert.That(impact.Nodes).Contains("novolis-tools");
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
