using Novolis.Workspaces.Ledger;
using TUnit.Core;

namespace Novolis.Workspaces.Unit.Ledger;

public sealed class WorkLedgerTests
{
    [Test]
    public async Task RoundTrip_CreateLoadAndActivePointer()
    {
        var root = CreateTempLedger();
        try
        {
            var ledger = WorkLedger.Open(root);
            var created = ledger.Create(
                "0001",
                "forest-ledger",
                "Forest work ledger",
                "Generic ledger over the whole checkout.");

            ledger.SetActive(created.Id);
            var loaded = ledger.Load("0001");
            var active = ledger.TryGetActive();

            await Assert.That(loaded.Title).IsEqualTo("Forest work ledger");
            await Assert.That(active).IsNotNull();
            await Assert.That(active!.Id).IsEqualTo("0001");
            await Assert.That(File.Exists(Path.Combine(root, "active.json"))).IsTrue();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public async Task SetActive_RejectsSecondOpenItem()
    {
        var root = CreateTempLedger();
        try
        {
            var ledger = WorkLedger.Open(root);
            ledger.Create("0001", "one", "One", "First");
            ledger.Create("0002", "two", "Two", "Second");
            ledger.SetActive("0001");

            await Assert.That(() => ledger.SetActive("0002"))
                .Throws<InvalidOperationException>();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public async Task AppendObservation_PersistsThroughReload()
    {
        var root = CreateTempLedger();
        try
        {
            var ledger = WorkLedger.Open(root);
            ledger.Create("0001", "note", "Note", "Append via API");
            ledger.AppendObservation("0001", "note", "Loop 1 landed.");

            var reloaded = WorkLedger.Open(root).Load("0001");
            await Assert.That(reloaded.Observations.Count).IsEqualTo(1);
            await Assert.That(reloaded.Observations[0].Text).IsEqualTo("Loop 1 landed.");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public async Task ComputeFootprint_DetectsShaDriftAndDirtyRepos()
    {
        var item = new WorkItemDocument
        {
            Id = "0002",
            Slug = "observe",
            Title = "Observe",
            Outcome = "Status",
            OpenedAt = DateTimeOffset.UtcNow,
            BaseShas =
            {
                ["alpha"] = "aaa",
                ["beta"] = "bbb",
            },
        };

        var footprint = WorkLedger.ComputeFootprint(
            item,
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["alpha"] = "aaa",
                ["beta"] = "ccc",
                ["gamma"] = "ggg",
            },
            dirtyRepos: ["alpha"]);

        await Assert.That(footprint.ChangedRepos).IsEquivalentTo(["alpha", "beta", "gamma"]);
    }

    [Test]
    public async Task ComputeImpact_WalksHandBuiltGraph()
    {
        var graph = new MemoryDependencyGraph()
            .AddEdge("Lib.A", "Lib.B")
            .AddEdge("Lib.B", "Host.App");
        var footprint = new WorkItemFootprint(["repo-a"]);
        var impact = WorkLedger.ComputeImpact(
            footprint,
            graph,
            repo => repo == "repo-a" ? ["Lib.A"] : Array.Empty<string>());

        await Assert.That(impact.Nodes).IsEquivalentTo(["Host.App", "Lib.A", "Lib.B"]);
    }

    [Test]
    public async Task IsImpactCovered_RequiresReceiptOrWaives()
    {
        var item = new WorkItemDocument
        {
            Id = "0004",
            Slug = "agent",
            Title = "Agent",
            Outcome = "Hooks",
            OpenedAt = DateTimeOffset.UtcNow,
        };
        var impact = new WorkItemImpact(["Host.App", "Lib.A"]);

        await Assert.That(WorkLedger.IsImpactCovered(item, impact)).IsFalse();

        item.Waives.Add(new WorkItemWaive
        {
            At = DateTimeOffset.UtcNow,
            Target = "Host.App",
            Reason = "manual",
        });
        item.Waives.Add(new WorkItemWaive
        {
            At = DateTimeOffset.UtcNow,
            Target = "Lib.A",
            Reason = "manual",
        });
        await Assert.That(WorkLedger.IsImpactCovered(item, impact)).IsTrue();

        item.Waives.Clear();
        item.Receipts.Add(new WorkItemReceipt
        {
            At = DateTimeOffset.UtcNow,
            Command = "dotnet test",
            ExitCode = 0,
        });
        await Assert.That(WorkLedger.IsImpactCovered(item, impact)).IsTrue();
    }

    static string CreateTempLedger()
    {
        var root = Path.Combine(Path.GetTempPath(), "novolis-ledger-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return root;
    }
}
