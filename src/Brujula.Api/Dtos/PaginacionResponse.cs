namespace Brujula.Api.Dtos;

public class PaginacionResponse<T>
{
    public List<T> Items { get; set; } = new();
    public int PageSize { get; set; }
    public int? NextCursor { get; set; }
    public bool HasMore { get; set; }
}