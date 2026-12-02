using System.Text.Json;

public sealed class FlowRun
{
    public string Name { get; set; } = "";

    public FlowRunProperties Properties { get; set; } = new();
}

public sealed class FlowRunProperties
{
    public string Status { get; set; } = "Unknown";

    public DateTimeOffset? StartTime { get; set; }

    public DateTimeOffset? EndTime { get; set; }

    public FlowRunTrigger? Trigger { get; set; }
}

public sealed class FlowRunTrigger
{
    public string? Name { get; set; }
    public string? Status { get; set; }
    public string? Code { get; set; }
    public string? TrackingId { get; set; }
    public DateTimeOffset? ScheduledTime { get; set; }
    public DateTimeOffset? StartTime { get; set; }
    public DateTimeOffset? EndTime { get; set; }
    public FlowRunCorrelation? Correlation { get; set; }
    public JsonElement Error { get; set; }
    public JsonElement Inputs { get; set; }
    public FlowRunContentLink? InputsLink { get; set; }
    public FlowRunTriggerOutput? Outputs { get; set; }
    public FlowRunContentLink? OutputsLink { get; set; }
    public JsonElement TrackedProperties { get; set; }
}

public sealed class FlowRunTriggerOutput
{
    public JsonElement Body { get; set; }
    public JsonElement Headers { get; set; }
}

public sealed class FlowRunContentLink
{
    public Uri? Uri { get; set; }
    public long? ContentSize { get; set; }
    public string? ContentVersion { get; set; }
    public FlowRunContentHash? ContentHash { get; set; }
    public JsonElement Metadata { get; set; }
}

public sealed class FlowRunContentHash
{
    public string? Algorithm { get; set; }
    public string? Value { get; set; }
}

public sealed class FlowRunCorrelation
{
    public string? ClientTrackingId { get; set; }
}

public sealed record PowerAutomateFlowRun(
    string RunId,
    DateTimeOffset? StartTime,
    DateTimeOffset? EndTime,
    TimeSpan? Duration,
    string Status)
{
    internal FlowRunTrigger? Trigger { get; init; }
}
