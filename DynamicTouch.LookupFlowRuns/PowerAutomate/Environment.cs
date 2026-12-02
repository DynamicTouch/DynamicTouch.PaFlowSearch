public sealed class EnvironmentProperties
{
    public string? DisplayName { get; set; }
    public LinkedEnvironmentMetadata? LinkedEnvironmentMetadata { get; set; }
}

public sealed class LinkedEnvironmentMetadata
{
    public string? InstanceUrl { get; set; }
}

public sealed class EnvironmentResponse
{
    public string? Name { get; set; }

    public EnvironmentProperties? Properties { get; set; }
}
