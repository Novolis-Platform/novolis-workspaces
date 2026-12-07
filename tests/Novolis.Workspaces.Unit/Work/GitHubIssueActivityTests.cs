using Novolis.Work.GitHub;
using TUnit.Core;

namespace Novolis.Workspaces.Unit.Work;

public sealed class GitHubIssueActivityTests
{
    [Test]
    public async Task Read_keeps_referencing_workflow_runs_and_matching_releases()
    {
        const string json = """
            {
              "data": {
                "repository": {
                  "issue": {
                    "timelineItems": {
                      "nodes": [
                        {
                          "__typename": "ReferencedEvent",
                          "commit": {
                            "oid": "abc123",
                            "checkSuites": {
                              "nodes": [
                                {
                                  "status": "COMPLETED",
                                  "conclusion": "SUCCESS",
                                  "workflowRun": {
                                    "url": "https://github.com/frankhaugen/books/actions/runs/1",
                                    "workflow": { "name": "Publish" }
                                  }
                                },
                                {
                                  "status": "COMPLETED",
                                  "conclusion": "FAILURE",
                                  "workflowRun": {
                                    "url": "https://github.com/frankhaugen/books/actions/runs/2",
                                    "workflow": { "name": "Publish" }
                                  }
                                }
                              ]
                            }
                          }
                        }
                      ]
                    }
                  },
                  "releases": {
                    "nodes": [
                      {
                        "name": "Calypso 1",
                        "tagName": "v1",
                        "url": "https://github.com/frankhaugen/books/releases/tag/v1",
                        "description": "Includes #14",
                        "isDraft": false,
                        "tagCommit": { "oid": "abc123" }
                      },
                      {
                        "name": "Shipped",
                        "tagName": "v0",
                        "url": "https://github.com/frankhaugen/books/releases/tag/v0",
                        "description": "",
                        "isDraft": false,
                        "tagCommit": { "oid": "abc123" }
                      },
                      {
                        "name": "Other",
                        "tagName": "v9",
                        "url": "https://github.com/frankhaugen/books/releases/tag/v9",
                        "description": "Fixes #15",
                        "isDraft": false,
                        "tagCommit": { "oid": "zzz" }
                      },
                      {
                        "name": "Draft",
                        "tagName": "v2",
                        "url": "https://github.com/frankhaugen/books/releases/tag/v2",
                        "description": "#14",
                        "isDraft": true,
                        "tagCommit": { "oid": "abc123" }
                      }
                    ]
                  }
                }
              }
            }
            """;

        var activity = GitHubIssueActivity.Read(json, 14, "frankhaugen", "books");
        await Assert.That(activity.Checks.Count).IsEqualTo(1);
        await Assert.That(activity.Checks[0].Name).IsEqualTo("Publish");
        await Assert.That(activity.Checks[0].Conclusion).IsEqualTo("succeeded");
        await Assert.That(activity.Releases.Count).IsEqualTo(2);
        await Assert.That(activity.Releases[0].Title).IsEqualTo("Calypso 1");
        await Assert.That(activity.Releases[1].Title).IsEqualTo("Shipped");
    }

    [Test]
    public async Task Membership_matches_book_labels_legacy_novel_labels_and_title_prefixes()
    {
        await Assert.That(GitHubIssueMembership.Belongs(
            "Let Ixa get to know James",
            ["Book 1: Calypso"],
            "calypso",
            "Calypso",
            ["novel:calypso"])).IsTrue();
        await Assert.That(GitHubIssueMembership.Belongs(
            "Calypso: Let Ixa get to know James",
            ["status:old"],
            "calypso",
            "Calypso",
            ["novel:other"])).IsTrue();
        await Assert.That(GitHubIssueMembership.Belongs(
            "Harbor notes",
            ["novel:harbor"],
            "harbor",
            "Harbor",
            [])).IsTrue();
        await Assert.That(GitHubIssueMembership.Belongs(
            "Somewhere else",
            ["Book 2: Headland"],
            "calypso",
            "Calypso",
            ["novel:calypso"])).IsFalse();
    }
}
