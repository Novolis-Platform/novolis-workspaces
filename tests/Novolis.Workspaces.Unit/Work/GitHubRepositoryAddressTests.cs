using Novolis.Work.GitHub;
using TUnit.Core;

namespace Novolis.Workspaces.Unit.Work;

public sealed class GitHubRepositoryAddressTests
{
    [Test]
    public async Task TryParse_reads_github_origins()
    {
        foreach (var remote in new[]
                 {
                     "https://github.com/Novolis-Platform/novolis-apps.git",
                     "https://github.com/Novolis-Platform/novolis-apps",
                     "https://github.com/Novolis-Platform/novolis-apps/",
                     "https://github.com/Novolis-Platform/novolis-apps/issues/4",
                     "https://www.github.com/Novolis-Platform/novolis-apps.git",
                     "http://github.com/Novolis-Platform/novolis-apps",
                     "git@github.com:Novolis-Platform/novolis-apps.git",
                     "ssh://git@github.com/Novolis-Platform/novolis-apps.git",
                     "git://github.com/Novolis-Platform/novolis-apps.git",
                     "  https://github.com/Novolis-Platform/novolis-apps.git  ",
                 })
        {
            var parsed = GitHubRepositoryAddress.TryParse(remote, out var owner, out var name);
            await Assert.That(parsed).IsTrue();
            await Assert.That(owner).IsEqualTo("Novolis-Platform");
            await Assert.That(name).IsEqualTo("novolis-apps");
        }
    }

    [Test]
    public async Task TryParse_keeps_a_dotted_repository_name()
    {
        var parsed = GitHubRepositoryAddress.TryParse("https://github.com/Ada/books.writer", out var owner, out var name);
        await Assert.That(parsed).IsTrue();
        await Assert.That(owner).IsEqualTo("Ada");
        await Assert.That(name).IsEqualTo("books.writer");
    }

    [Test]
    public async Task TryParse_rejects_anything_that_is_not_a_repository_url()
    {
        foreach (var remote in new[]
                 {
                     null,
                     "",
                     "   ",
                     "No remote",
                     "https://gitlab.com/Ada/Harbor.git",
                     "https://github.com/Ada",
                     "https://github.com/Ada/",
                     "git@github.com:Ada",
                     "D:\\books",
                     "Ada/Harbor",
                 })
        {
            await Assert.That(GitHubRepositoryAddress.TryParse(remote, out _, out _)).IsFalse();
        }
    }
}
