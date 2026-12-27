namespace ActionModule.Shared.Models;

/// <summary>Pages an ordered collection from a replayed aggregate without requiring a database provider.</summary>
public static class InMemoryPagination
{
    public static PagedResult<T> FromOrdered<T>(this PageRequest page, IEnumerable<T> ordered)
    {
        if (!page.IsValid)
            throw new ArgumentOutOfRangeException(nameof(page));
        var items = new List<T>();
        var count = 0;
        foreach (var item in ordered)
        {
            if (count >= page.Offset && items.Count < page.Size)
                items.Add(item);
            count++;
        }
        return new PagedResult<T>(items, page.Number, page.Size, count);
    }
}
