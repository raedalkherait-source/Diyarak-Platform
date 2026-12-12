namespace Diyarak.Api.Market;

internal static class PaginationParser
{
    public static bool TryParse(
        IQueryCollection query,
        int defaultPage,
        int defaultPageSize,
        int maximumPageSize,
        out int page,
        out int pageSize)
    {
        ArgumentNullException.ThrowIfNull(query);

        page = defaultPage;
        pageSize = defaultPageSize;

        if (query.TryGetValue("page", out var pageValues) &&
            (pageValues.Count != 1 ||
             !int.TryParse(pageValues[0], out page)))
        {
            return false;
        }

        if (query.TryGetValue("pageSize", out var pageSizeValues) &&
            (pageSizeValues.Count != 1 ||
             !int.TryParse(pageSizeValues[0], out pageSize)))
        {
            return false;
        }

        return page > 0 &&
            pageSize > 0 &&
            pageSize <= maximumPageSize;
    }
}
