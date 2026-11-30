namespace Tagium.Core.Tags;

public static class TagOrdering
{
    public static List<Tag> ByName(IEnumerable<Tag> tags)
    {
        return tags
            .OrderBy(tag => tag.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(tag => tag.Name, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Orders tags shortest name first, breaking ties case-insensitively then ordinally.
    /// Search-as-you-type UIs use this so the closest match ranks above longer names that
    /// happen to sort earlier alphabetically (e.g. "trees" before "pine_trees").
    /// </summary>
    public static List<Tag> ByShortestName(IEnumerable<Tag> tags)
    {
        return tags
            .OrderBy(tag => tag.Name.Length)
            .ThenBy(tag => tag.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(tag => tag.Name, StringComparer.Ordinal)
            .ToList();
    }
}
