using Athathi.Models.ViewModels.Shared;
using Microsoft.EntityFrameworkCore;

namespace Athathi.Helpers;

// One page of results plus the numbers needed to draw the paging links.
public class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; init; } = Array.Empty<T>();
    public PaginationViewModel Pagination { get; init; } = new();
}

public static class PaginationHelper
{
    // Usage: var page = await query.ToPagedAsync(pageNumber, 12);
    // Only the requested page is loaded from the database (Skip/Take), plus one COUNT query.
    public static async Task<PagedResult<T>> ToPagedAsync<T>(this IQueryable<T> query, int page, int pageSize)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var total = await query.CountAsync();
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        return new PagedResult<T>
        {
            Items = items,
            Pagination = new PaginationViewModel { Page = page, PageSize = pageSize, TotalCount = total }
        };
    }
}
