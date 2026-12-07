using Novolis.Work;
using TUnit.Core;

namespace Novolis.Workspaces.Unit.Work;

public sealed class WorkTrackerTests
{
    [Test]
    public async Task Start_selects_the_new_issue_and_refresh_keeps_it()
    {
        var store = new MemoryWorkStore();
        var project = await store.CreateAsync("Harbor");
        var tracker = new WorkTracker(store);
        var created = await tracker.StartAsync(project.Id, "  Draft the quay  ");
        await Assert.That(tracker.Active).IsEqualTo(created);
        await Assert.That(created.Title).IsEqualTo("Draft the quay");
        await Assert.That(tracker.ProjectId).IsEqualTo(project.Id);

        var open = await tracker.RefreshAsync(project.Id);
        await Assert.That(open.Count).IsEqualTo(1);
        await Assert.That(tracker.Active!.Id).IsEqualTo(created.Id);
        await Assert.That(tracker.CloseAfterPush).IsFalse();
    }

    [Test]
    public async Task Refresh_keeps_the_active_item_after_someone_else_closes_it()
    {
        var store = new MemoryWorkStore();
        var project = await store.CreateAsync("Harbor");
        var tracker = new WorkTracker(store);
        var created = await tracker.StartAsync(project.Id, "Draft");
        tracker.CloseAfterPush = true;
        await store.SetStateAsync(created.Id, WorkIssueState.Closed);

        var open = await tracker.RefreshAsync(project.Id);
        await Assert.That(open.Count).IsEqualTo(0);
        await Assert.That(tracker.Active!.Id).IsEqualTo(created.Id);
        await Assert.That(tracker.CloseAfterPush).IsTrue();
    }

    [Test]
    public async Task Refresh_drops_the_active_item_when_the_project_changes()
    {
        var store = new MemoryWorkStore();
        var first = await store.CreateAsync("Harbor");
        var second = await store.CreateAsync("Headland");
        var tracker = new WorkTracker(store);
        await tracker.StartAsync(first.Id, "Draft");
        tracker.CloseAfterPush = true;

        await tracker.RefreshAsync(second.Id);
        await Assert.That(tracker.Active).IsNull();
        await Assert.That(tracker.CloseAfterPush).IsFalse();
        await Assert.That(tracker.ProjectId).IsEqualTo(second.Id);
    }

    [Test]
    public async Task Select_rejects_an_issue_from_another_project()
    {
        var store = new MemoryWorkStore();
        var first = await store.CreateAsync("Harbor");
        var second = await store.CreateAsync("Headland");
        var tracker = new WorkTracker(store);
        var kept = await tracker.StartAsync(first.Id, "Draft");
        var other = new WorkIssue(new WorkIssueId("9"), second.Id, "Elsewhere");

        var thrown = false;
        try
        {
            tracker.Select(other);
        }
        catch (InvalidOperationException)
        {
            thrown = true;
        }

        await Assert.That(thrown).IsTrue();
        await Assert.That(tracker.Active!.Id).IsEqualTo(kept.Id);
    }

    [Test]
    public async Task PrepareCommit_ignores_a_missing_or_foreign_item()
    {
        var store = new MemoryWorkStore();
        var project = await store.CreateAsync("Harbor");
        var other = await store.CreateAsync("Headland");
        var tracker = new WorkTracker(store);
        var calls = 0;
        string Link(string text, WorkIssueId id, bool close)
        {
            calls++;
            return text + ":" + id.Value + ":" + close;
        }

        await Assert.That(tracker.PrepareCommit("  Chapter  ", project.Id, Link)).IsEqualTo("Chapter");
        await tracker.StartAsync(project.Id, "Draft");
        await Assert.That(tracker.PrepareCommit("Chapter", other.Id, Link)).IsEqualTo("Chapter");
        await Assert.That(calls).IsEqualTo(0);

        tracker.CloseAfterPush = true;
        await Assert.That(tracker.PrepareCommit("Chapter", project.Id, Link)).IsEqualTo("Chapter:" + tracker.Active!.Id.Value + ":True");
        await Assert.That(calls).IsEqualTo(1);
    }

    [Test]
    public async Task CompletePush_closes_only_after_the_writer_opts_in()
    {
        var store = new MemoryWorkStore();
        var project = await store.CreateAsync("Harbor");
        var other = await store.CreateAsync("Headland");
        var tracker = new WorkTracker(store);
        var created = await tracker.StartAsync(project.Id, "Draft");

        await Assert.That(await tracker.CompletePushAsync(project.Id)).IsFalse();
        await Assert.That((await store.GetAsync(created.Id))!.State).IsEqualTo(WorkIssueState.Open);

        tracker.CloseAfterPush = true;
        await Assert.That(await tracker.CompletePushAsync(other.Id)).IsFalse();
        await Assert.That((await store.GetAsync(created.Id))!.State).IsEqualTo(WorkIssueState.Open);
        await Assert.That(tracker.CloseAfterPush).IsTrue();

        await Assert.That(await tracker.CompletePushAsync(project.Id)).IsTrue();
        await Assert.That(tracker.Active!.State).IsEqualTo(WorkIssueState.Closed);
        await Assert.That(tracker.CloseAfterPush).IsFalse();
        await Assert.That(await tracker.CompletePushAsync(project.Id)).IsFalse();
    }

    [Test]
    public async Task CompletePush_leaves_the_item_open_when_the_store_fails()
    {
        var store = new MemoryWorkStore();
        var project = await store.CreateAsync("Harbor");
        var tracker = new WorkTracker(store);
        var created = await tracker.StartAsync(project.Id, "Draft");
        tracker.CloseAfterPush = true;
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();

        var thrown = false;
        try
        {
            await tracker.CompletePushAsync(project.Id, canceled.Token);
        }
        catch (OperationCanceledException)
        {
            thrown = true;
        }

        await Assert.That(thrown).IsTrue();
        await Assert.That(tracker.Active!.Id).IsEqualTo(created.Id);
        await Assert.That(tracker.Active.State).IsEqualTo(WorkIssueState.Open);
        await Assert.That(tracker.CloseAfterPush).IsTrue();
        await Assert.That((await store.GetAsync(created.Id))!.State).IsEqualTo(WorkIssueState.Open);
    }

    [Test]
    public async Task Attach_drops_the_active_item_only_when_the_store_changes()
    {
        var first = new MemoryWorkStore();
        var project = await first.CreateAsync("Harbor");
        var tracker = new WorkTracker(first);
        await tracker.StartAsync(project.Id, "Draft");
        tracker.CloseAfterPush = true;
        tracker.Attach(first);
        await Assert.That(tracker.Active).IsNotNull();
        await Assert.That(tracker.CloseAfterPush).IsTrue();

        tracker.Attach(new MemoryWorkStore());
        await Assert.That(tracker.Active).IsNull();
        await Assert.That(tracker.CloseAfterPush).IsFalse();
        await Assert.That(tracker.ProjectId).IsNull();
    }

    [Test]
    public async Task Constructor_rejects_a_missing_store()
    {
        var thrown = false;
        try
        {
            _ = new WorkTracker(null!);
        }
        catch (ArgumentNullException)
        {
            thrown = true;
        }

        await Assert.That(thrown).IsTrue();
    }

    [Test]
    public async Task Refresh_adopts_each_books_in_progress_issue_and_stop_keeps_commits_unlinked()
    {
        var store = new MemoryWorkStore();
        var harbor = await store.CreateAsync("Harbor");
        var headland = await store.CreateAsync("Headland");
        store.Seed(Issue(harbor.Id, "14", "Coffee", hoursAgo: 0));
        store.Seed(Issue(harbor.Id, "9", "Older", hoursAgo: 3));
        store.Seed(Issue(headland.Id, "3", "Jetty", hoursAgo: 0));
        var tracker = new WorkTracker(store);

        await tracker.RefreshAsync(harbor.Id);
        await Assert.That(tracker.Active!.Id.Value).IsEqualTo("14");
        tracker.Select(store.Seeded("9"));
        await tracker.RefreshAsync(harbor.Id);
        await Assert.That(tracker.Active!.Id.Value).IsEqualTo("9");

        await tracker.RefreshAsync(headland.Id);
        await Assert.That(tracker.Active!.Id.Value).IsEqualTo("3");
        await tracker.RefreshAsync(harbor.Id);
        await Assert.That(tracker.Active!.Id.Value).IsEqualTo("9");

        tracker.Clear();
        string Link(string text, WorkIssueId id, bool close) => text + ":" + id.Value;
        await Assert.That(tracker.PrepareCommit("Chapter", harbor.Id, Link)).IsEqualTo("Chapter");
        await tracker.RefreshAsync(harbor.Id);
        await Assert.That(tracker.Active).IsNull();
        await tracker.RefreshAsync(headland.Id);
        await Assert.That(tracker.Active!.Id.Value).IsEqualTo("3");
    }

    static WorkIssue Issue(WorkProjectId project, string id, string title, int hoursAgo) =>
        new(
            new WorkIssueId(id),
            project,
            title,
            updatedAt: DateTimeOffset.UtcNow.AddHours(-hoursAgo),
            status: new WorkIssueStatus("S", "In progress", "started", keepsOpen: true));
}
