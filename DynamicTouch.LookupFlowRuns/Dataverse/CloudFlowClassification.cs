public sealed record CloudFlowClassification(
    CloudFlowType Type,
    bool HasEntityName,
    bool HasEntityId,
    string Explanation);
