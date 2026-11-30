using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Tagium.Core;
using Tagium.Core.Files;

namespace Tagium.Core.Tests.Files;

public class FileRepositoryGetByPathTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "tagium-bypath-tests-" + Guid.NewGuid().ToString("N"));
    private readonly DatabaseManager _db;
    private readonly FileRepository _repo;

    public FileRepositoryGetByPathTests()
    {
        _db = new DatabaseManager(NullLogger<DatabaseManager>.Instance, _directory);
        _repo = new FileRepository(_db);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void ExactPath_ReturnsTheCatalogEntry()
    {
        string path = Path.Combine(_directory, "photos", "a.jpg");
        FileEntry added = _repo.Add(path, "hash-a", 100, 12345)!;

        FileEntry? found = _repo.GetByPath(path);

        found.Should().NotBeNull();
        found!.Id.Should().Be(added.Id);
        found.Path.Should().Be(path);
    }

    [Fact]
    public void DifferentCase_StillReturnsTheEntry()
    {
        string path = Path.Combine(_directory, "photos", "b.jpg");
        FileEntry added = _repo.Add(path, "hash-b", 100, 12345)!;

        FileEntry? found = _repo.GetByPath(path.ToUpperInvariant());

        found.Should().NotBeNull();
        found!.Id.Should().Be(added.Id);
    }

    [Fact]
    public void UnknownPath_ReturnsNull()
    {
        FileEntry? found = _repo.GetByPath(Path.Combine(_directory, "photos", "nope.jpg"));

        found.Should().BeNull();
    }
}
