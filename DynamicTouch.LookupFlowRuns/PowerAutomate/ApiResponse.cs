public sealed class ApiResponse<T>
{
    public List<T> Value { get; set; } = [];

    public string? NextLink { get; set; }
}
