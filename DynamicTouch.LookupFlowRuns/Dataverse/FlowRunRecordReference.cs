public sealed record FlowRunRecordReference(
    Guid RecordId,
    Uri OrganizationUrl,
    string? EntityLogicalName = null);
