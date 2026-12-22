using System.Text;
using System.Text.Json;

using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using Shouldly;

using Umbraco.AI.Agent.Core.FileStore;
using Umbraco.Cms.Core.IO;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

using Xunit;

namespace Umbraco.AI.Agent.Tests.Unit.FileStore;

/// <summary>
/// A registered <see cref="IAIFileThreadAccessProvider"/> replaces the uploader-only rule for the threads it
/// claims, and leaves every other thread as it was.
/// </summary>
public class AIFileStoreThreadAccessTests
{
    private static readonly Guid Uploader = Guid.NewGuid();
    private static readonly Guid Other = Guid.NewGuid();

    private static async Task<bool> OpensAsync(
        Guid userKey,
        AIFileThreadAccess? providerAnswer,
        string threadId = "thread-1",
        string fileId = "file-1")
    {
        var fileSystem = new Mock<IFileSystem>();
        fileSystem.Setup(x => x.FileExists(It.IsAny<string>())).Returns(true);
        fileSystem.Setup(x => x.OpenFile(It.Is<string>(p => p.EndsWith(".json"))))
            .Returns(() => new MemoryStream(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { OwnerKey = Uploader }))));
        fileSystem.Setup(x => x.OpenFile(It.Is<string>(p => p.EndsWith(".bin")))).Returns(() => new MemoryStream([1]));

        var security = new Mock<IBackOfficeSecurity>();
        security.Setup(x => x.CurrentUser).Returns(Mock.Of<IUser>(u => u.Key == userKey));

        var providers = new List<IAIFileThreadAccessProvider>();
        if (providerAnswer is { } answer)
        {
            var provider = new Mock<IAIFileThreadAccessProvider>();
            provider
                .Setup(x => x.GetAccessAsync(threadId, fileId, userKey, It.IsAny<CancellationToken>()))
                .ReturnsAsync(answer);
            providers.Add(provider.Object);
        }

        var store = new AIFileStore(
            fileSystem.Object,
            NullLogger<AIFileStore>.Instance,
            Mock.Of<IBackOfficeSecurityAccessor>(a => a.BackOfficeSecurity == security.Object),
            lifecycleProviders: null,
            accessProviders: new AIFileThreadAccessProviderCollection(() => providers));

        return await store.ResolveAsync(threadId, fileId) is not null;
    }

    [Fact]
    public async Task AnAllowedUserOpensAFileSomeoneElseUploaded()
        => (await OpensAsync(Other, AIFileThreadAccess.Allowed)).ShouldBeTrue();

    [Fact]
    public async Task ADeniedUploaderDoesNotOpenTheirOwnFile()
        => (await OpensAsync(Uploader, AIFileThreadAccess.Denied)).ShouldBeFalse();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AnUnclaimedThreadStaysUploaderOnly(bool uploader)
        => (await OpensAsync(uploader ? Uploader : Other, AIFileThreadAccess.Unclaimed)).ShouldBe(uploader);

    // Each names a directory other than the one whose access is checked.
    [Theory]
    [InlineData("thread-1", "../thread-2/file-1")]
    [InlineData("thread-1", "..\\thread-2\\file-1")]
    [InlineData("thread-1/../thread-2", "file-1")]
    [InlineData("thread-1.", "file-1")]
    [InlineData("thread-1 ", "file-1")]
    [InlineData("thread-1::$INDEX_ALLOCATION", "file-1")]
    [InlineData("THREAD~1", "file-1")]
    [InlineData("..", "file-1")]
    public async Task AnIdThatIsNotAPlainNameOpensNothing(string threadId, string fileId)
        => (await OpensAsync(Uploader, AIFileThreadAccess.Allowed, threadId, fileId)).ShouldBeFalse();

    // Unusual, but each still names only its own directory, so a client that uses one keeps working.
    [Theory]
    [InlineData("chat:1")]
    [InlineData("chat~draft")]
    [InlineData("chat..1")]
    public async Task AnUnusualButPlainThreadIdStillOpens(string threadId)
        => (await OpensAsync(Uploader, providerAnswer: null, threadId)).ShouldBeTrue();

    [Theory]
    [InlineData("../thread-2")]
    [InlineData("thread-1.")]
    public async Task NothingIsStoredUnderAThreadIdThatCouldNotBeRead(string threadId)
    {
        var store = new AIFileStore(Mock.Of<IFileSystem>(), NullLogger<AIFileStore>.Instance);

        await Should.ThrowAsync<ArgumentException>(() => store.StoreAsync(threadId, [1], "text/plain", null));
    }
}
