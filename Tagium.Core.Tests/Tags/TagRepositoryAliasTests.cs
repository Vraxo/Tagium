using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Tagium.Core;
using Tagium.Core.Tags;

namespace Tagium.Core.Tests.Tags;

public class TagRepositoryAliasTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "tagium-alias-tests-" + Guid.NewGuid().ToString("N"));
    private readonly DatabaseManager _db;
    private readonly TagRepository _repo;

    public TagRepositoryAliasTests()
    {
        _db = new DatabaseManager(NullLogger<DatabaseManager>.Instance, _directory);
        _repo = new TagRepository(_db);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void AddAlias_TrimsAndLowercasesAlias()
    {
        Guid tag = AddTag("beach");

        bool added = _repo.AddAlias(tag, "  SeAsIde  ");

        added.Should().BeTrue();
        _repo.GetAliases(tag).Should().Equal("seaside");
    }

    [Fact]
    public void AddAlias_WhitespaceOnlyAlias_ReturnsFalse()
    {
        Guid tag = AddTag("beach");

        bool added = _repo.AddAlias(tag, "   ");

        added.Should().BeFalse();
        _repo.GetAliases(tag).Should().BeEmpty();
    }

    [Fact]
    public void AddAlias_AliasTakenByAnotherTag_ReturnsFalse()
    {
        Guid first = AddTag("beach");
        Guid second = AddTag("seashore");

        _repo.AddAlias(first, "coast").Should().BeTrue();

        _repo.AddAlias(second, " COAST ").Should().BeFalse();
        _repo.GetAliases(second).Should().BeEmpty();
    }

    [Fact]
    public void AddAlias_MatchingExistingTagName_ReturnsFalse()
    {
        Guid tag = AddTag("beach");
        AddTag("forest");

        _repo.AddAlias(tag, " forest ").Should().BeFalse();
        _repo.GetAliases(tag).Should().BeEmpty();
    }

    [Fact]
    public void AddAlias_SameAliasTwice_ReturnsFalseOnSecondCall()
    {
        Guid tag = AddTag("beach");

        _repo.AddAlias(tag, "seaside").Should().BeTrue();
        _repo.AddAlias(tag, "seaside").Should().BeFalse();
        _repo.GetAliases(tag).Should().Equal("seaside");
    }

    [Fact]
    public void RemoveAlias_RemovesTrimmedAliasIgnoringCase()
    {
        Guid tag = AddTag("beach");
        _repo.AddAlias(tag, "seaside");

        _repo.RemoveAlias(tag, "  SEASIDE ");

        _repo.GetAliases(tag).Should().BeEmpty();
    }

    [Fact]
    public void ResolveTagId_FindsAliasDespiteSurroundingWhitespaceAndCase()
    {
        Guid tag = AddTag("beach");
        _repo.AddAlias(tag, "seaside");

        _repo.ResolveTagId("  SeaSide ").Should().Be(tag);
        _repo.ResolveTagId("SEASIDE").Should().Be(tag);
    }

    [Fact]
    public void ResolveTagId_PrefersTagNameOverAlias()
    {
        Guid beach = AddTag("beach");
        _repo.AddAlias(beach, "seaside");
        Guid seaside = AddTag("seaside");

        _repo.ResolveTagId("seaside").Should().Be(seaside);
    }

    [Fact]
    public void ResolveTagId_EmptyAndWhitespaceInput_ReturnsNull()
    {
        AddTag("beach");

        _repo.ResolveTagId("").Should().BeNull();
        _repo.ResolveTagId("   ").Should().BeNull();
    }

    [Fact]
    public void GetAliasesByTagIds_GroupsAliasesPerTagCaseInsensitively()
    {
        Guid beach = AddTag("beach");
        Guid forest = AddTag("forest");
        _repo.AddAlias(beach, "shore");
        _repo.AddAlias(beach, "cove");
        _repo.AddAlias(forest, "woods");

        Dictionary<Guid, List<string>> aliases = _repo.GetAliasesByTagIds([beach, forest]);

        aliases[beach].Should().Equal("cove", "shore");
        aliases[forest].Should().Equal("woods");
    }

    [Fact]
    public void GetAliasesByTagIds_EmptyInput_ReturnsEmptyMap()
    {
        Dictionary<Guid, List<string>> aliases = _repo.GetAliasesByTagIds([]);

        aliases.Should().BeEmpty();
    }

    [Fact]
    public void DeleteTag_RemovesItsAliases()
    {
        Guid tag = AddTag("beach");
        _repo.AddAlias(tag, "seaside");

        _repo.Delete(tag);

        _repo.GetAliases(tag).Should().BeEmpty();
        _repo.GetAliasesByTagIds([tag]).Should().BeEmpty();
    }

    private Guid AddTag(string name)
    {
        Guid? id = _repo.Add(name, "#757575", null);
        id.Should().NotBeNull($"tag '{name}' should be created");
        return id!.Value;
    }
}
