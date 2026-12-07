using Novolis.Work.GitHub;
using TUnit.Core;

namespace Novolis.Workspaces.Unit.Work;

public sealed class GitHubIssueStatusTests
{
    const string Payload = """
        {
          "data": {
            "repository": {
              "planningStatuses": {
                "nodes": [
                  { "id": "S1", "name": "Backlog", "category": { "key": "backlog", "state": "OPEN" } },
                  { "id": "S2", "name": "In progress", "category": { "key": "started", "state": "OPEN" } },
                  { "id": "S3", "name": "Done", "category": { "key": "completed", "state": "CLOSED" } }
                ]
              },
              "issue14": {
                "number": 14,
                "id": "I_14",
                "status": { "id": "S2", "name": "In progress", "category": { "key": "started", "state": "OPEN" } }
              }
            }
          }
        }
        """;

    [Test]
    public async Task Read_maps_issue_status_without_inventing_labels()
    {
        await Assert.That(GitHubIssueStatuses.TryRead(Payload, out var options, out var byNumber)).IsTrue();
        await Assert.That(options.Count).IsEqualTo(3);
        await Assert.That(options[1].Name).IsEqualTo("In progress");
        await Assert.That(options[1].KeepsOpen).IsTrue();
        await Assert.That(options[2].KeepsOpen).IsFalse();
        await Assert.That(byNumber[14].Id).IsEqualTo("S2");
        await Assert.That(GitHubIssueStatuses.TryRead(
            """{"data":{"repository":{"planningStatuses":null}}}""",
            out _,
            out _)).IsFalse();
    }

    [Test]
    public async Task Read_update_returns_the_status_that_was_set()
    {
        const string updated = """
            {"data":{"setIssueStatus":{"issue":{"number":14,"state":"OPEN","status":{"id":"S1","name":"Backlog","category":{"key":"backlog","state":"OPEN"}}}}}}
            """;
        await Assert.That(GitHubIssueStatuses.TryReadUpdate(updated, out var status)).IsTrue();
        await Assert.That(status!.Name).IsEqualTo("Backlog");
        await Assert.That(status.KeepsOpen).IsTrue();
    }
}
