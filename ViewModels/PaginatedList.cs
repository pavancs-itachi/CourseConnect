using Microsoft.EntityFrameworkCore;

namespace CourseConnect.ViewModels;

public class PaginatedList<T> : List<T>
{
    public int PageIndex { get; }
    public int PageSize { get; }
    public int TotalPages { get; }
    public int TotalCount { get; }

    public PaginatedList(List<T> items, int count, int pageIndex, int pageSize)
    {
        TotalCount = count;
        PageIndex = pageIndex;
        PageSize = pageSize;
        TotalPages = (int)Math.Ceiling(count / (double)pageSize);
        AddRange(items);
    }

    public static async Task<PaginatedList<T>> CreateAsync(IQueryable<T> source, int pageIndex, int pageSize)
    {
        pageIndex = Math.Max(1, pageIndex);
        var count = await source.CountAsync();
        var items = await source.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PaginatedList<T>(items, count, pageIndex, pageSize);
    }
}

/// <summary>Model for the shared _Pager partial.</summary>
public class PagerViewModel
{
    public int PageIndex { get; set; }
    public int TotalPages { get; set; }
    public string Action { get; set; }
    public string Controller { get; set; }
    public IDictionary<string, object> Query { get; set; } = new Dictionary<string, object>();

    public PagerViewModel(int pageIndex, int totalPages, string action, string controller, IDictionary<string, object> query = null)
    {
        PageIndex = pageIndex;
        TotalPages = totalPages;
        Action = action;
        Controller = controller;
        if (query != null) Query = query;
    }
}

public class ErrorViewModel
{
    public string RequestId { get; set; }
    public int Code { get; set; }
    public string Title { get; set; }
    public string Message { get; set; }
    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
}

public class ChartData
{
    public List<string> Labels { get; set; } = new();
    public List<decimal> Values { get; set; } = new();
}
