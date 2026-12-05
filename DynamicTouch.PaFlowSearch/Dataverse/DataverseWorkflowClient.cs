#if NET10_0
using Azure.Core;
using Microsoft.PowerPlatform.Dataverse.Client;
#endif
using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

public sealed class DataverseWorkflowClient : IDisposable
{
    private readonly IOrganizationService _organizationService;
    private readonly IDisposable? _ownedServiceClient;

#if NET10_0

    public DataverseWorkflowClient(
        Uri dataverseUrl,
        TokenCredential credential)
    {
        var scope = dataverseUrl.AbsoluteUri.TrimEnd('/') + "/.default";
        var serviceClient = new ServiceClient(
            dataverseUrl,
            async _ =>
            {
                var token = await credential.GetTokenAsync(
                    new TokenRequestContext([scope]),
                    CancellationToken.None);

                return token.Token;
            },
            useUniqueInstance: true);

        if (!serviceClient.IsReady)
        {
            serviceClient.Dispose();
            throw new InvalidOperationException(
                $"Dataverse connection failed: {serviceClient.LastError}");
        }

        _ownedServiceClient = serviceClient;
        _organizationService = serviceClient;
    }

#endif

    public DataverseWorkflowClient(
        IOrganizationService organizationService)
    {
        _organizationService = organizationService ??
            throw new ArgumentNullException(nameof(organizationService));
    }

    public (string? EnvironmentId, string? TenantId) GetCurrentOrganizationIds()
    {
        var response = (RetrieveCurrentOrganizationResponse)_organizationService.Execute(
            new RetrieveCurrentOrganizationRequest());
        return (response.Detail?.EnvironmentId, response.Detail?.TenantId);
    }

    public Task<IReadOnlyList<DataverseCloudFlow>>
        GetCloudFlowsAsync(
            CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var query = new QueryExpression("workflow")
        {
            ColumnSet = new ColumnSet(
                "workflowid",
                "name",
                "clientdata")
        };

        query.Criteria.AddCondition(
            "category",
            ConditionOperator.Equal,
            5);

        query.AddOrder("name", OrderType.Ascending);

        var results = _organizationService.RetrieveMultiple(query);
        var cloudFlows = results.Entities
            .Select(entity => new DataverseCloudFlow(
                entity.GetAttributeValue<Guid>("workflowid"),
                entity.GetAttributeValue<string>("name") ?? "",
                entity.GetAttributeValue<string>("clientdata")))
            .Where(flow =>
                flow.WorkflowId != Guid.Empty &&
                !string.IsNullOrWhiteSpace(flow.Name))
            .ToList();

        return Task.FromResult<IReadOnlyList<DataverseCloudFlow>>(
            cloudFlows);
    }

    public void Dispose() => _ownedServiceClient?.Dispose();
}
