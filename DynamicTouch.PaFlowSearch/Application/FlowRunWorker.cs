public sealed class FlowRunWorker : IDisposable
{
    private readonly DataverseWorkflowClient _dataverse;
    private readonly PowerAutomateClient _powerAutomate;

    public FlowRunWorker(
        DataverseWorkflowClient dataverse,
        PowerAutomateClient powerAutomate)
    {
        _dataverse = dataverse;
        _powerAutomate = powerAutomate;
    }

    public Task<IReadOnlyList<PowerAutomateEnvironment>>
        GetEnvironmentsAsync(
            CancellationToken cancellationToken = default) =>
        _powerAutomate.GetEnvironmentsAsync(cancellationToken);

    public async Task<IReadOnlyList<DataverseCloudFlow>>
        GetCloudFlowsAsync(
            bool onlyDataverseCreateOrUpdateTriggers = false,
            CancellationToken cancellationToken = default)
    {
        var flows = await _dataverse.GetCloudFlowsAsync(
            cancellationToken);

        if (!onlyDataverseCreateOrUpdateTriggers)
        {
            return flows;
        }

        return flows
            .Where(flow =>
                CloudFlowClassifier.HasDataverseCreateOrUpdateTrigger(
                    flow.ClientData))
            .ToList();
    }

    public CloudFlowClassification ClassifyFlow(
        DataverseCloudFlow flow) =>
        CloudFlowClassifier.Classify(flow.ClientData);

    public Task<IReadOnlyList<PowerAutomateFlowRun>>
        GetFlowRunsAsync(
            Guid environmentId,
            DataverseCloudFlow flow,
            Guid? recordId,
            DateTimeOffset? from = null,
            DateTimeOffset? to = null,
            CancellationToken cancellationToken = default,
            Action<PowerAutomateFlowRun>? onRunFound = null,
            string? entityLogicalName = null) =>
        _powerAutomate.GetFlowRunsAsync(
            environmentId,
            flow.WorkflowId,
            recordId,
            from,
            to,
            cancellationToken,
            onRunFound,
            entityLogicalName);

    public void OpenFlowRun(
        Guid environmentId,
        DataverseCloudFlow flow,
        PowerAutomateFlowRun run) =>
        _powerAutomate.OpenFlowRunInBrowser(
            environmentId,
            flow.WorkflowId,
            run.RunId);

    public void Dispose() => _dataverse.Dispose();
}
