#if NET10_0
using Azure.Core;
#endif
using System.Diagnostics;
using System.Globalization;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

public sealed class PowerAutomateClient
{
    public const string FlowScope =
        "https://service.flow.microsoft.com/.default";

    private const string ApiVersion = "2016-11-01";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly Uri _apiBaseUrl;
    private readonly Func<CancellationToken, Task<string>> _getAccessToken;
    private readonly HttpClient _httpClient;

    public PowerAutomateClient(
        Uri apiBaseUrl,
        Func<CancellationToken, Task<string>> getAccessToken,
        HttpClient httpClient)
    {
        _apiBaseUrl = apiBaseUrl;
        _getAccessToken = getAccessToken ?? throw new ArgumentNullException(nameof(getAccessToken));
        _httpClient = httpClient;
    }

#if NET10_0
    public PowerAutomateClient(
        Uri apiBaseUrl,
        TokenCredential credential,
        HttpClient httpClient)
        : this(apiBaseUrl, async cancellationToken =>
            (await credential.GetTokenAsync(
                new TokenRequestContext([FlowScope]), cancellationToken)).Token,
            httpClient)
    {
    }
#endif

    public async Task<IReadOnlyList<PowerAutomateEnvironment>>
        GetEnvironmentsAsync(
            CancellationToken cancellationToken = default)
    {
        var path =
            $"providers/Microsoft.ProcessSimple/environments" +
            $"?api-version={ApiVersion}";

        var response = await GetAsync<ApiResponse<EnvironmentResponse>>(
            path,
            cancellationToken);

        return response.Value
            .Select(ToEnvironment)
            .Where(environment => environment is not null)
            .Cast<PowerAutomateEnvironment>()
            .ToList();
    }

    public Task<IReadOnlyList<PowerAutomateFlowRun>>
        GetFlowRunsAsync(
            Guid environmentId,
            Guid flowId,
            Guid? recordId = null,
            DateTimeOffset? from = null,
            DateTimeOffset? to = null,
            CancellationToken cancellationToken = default,
            Action<PowerAutomateFlowRun>? onRunFound = null,
            string? entityLogicalName = null) =>
        GetFlowRunsAsync(environmentId.ToString(), flowId, recordId, from, to,
            cancellationToken, onRunFound, entityLogicalName);

    public async Task<IReadOnlyList<PowerAutomateFlowRun>>
        GetFlowRunsAsync(
            string environmentId,
            Guid flowId,
            Guid? recordId = null,
            DateTimeOffset? from = null,
            DateTimeOffset? to = null,
            CancellationToken cancellationToken = default,
            Action<PowerAutomateFlowRun>? onRunFound = null,
            string? entityLogicalName = null)
    {
        from = from?.ToUniversalTime();
        to = to?.ToUniversalTime();
        entityLogicalName = entityLogicalName?.Trim();
        var filterByTrigger = recordId.HasValue || !string.IsNullOrEmpty(entityLogicalName);

        var path =
            $"providers/Microsoft.ProcessSimple/environments/" +
            $"{Uri.EscapeDataString(environmentId)}/flows/{flowId}/runs" +
            $"?api-version={ApiVersion}";

        var startTimeConditions = new List<string>(2);
        if (from is { } fromTime)
        {
            startTimeConditions.Add(
                "StartTime ge " + fromTime.UtcDateTime.ToString("O", CultureInfo.InvariantCulture));
        }

        if (to is { } toTime)
        {
            startTimeConditions.Add(
                "StartTime le " + toTime.UtcDateTime.ToString("O", CultureInfo.InvariantCulture));
        }

        if (startTimeConditions.Count > 0)
        {
            path += "&$filter=" + Uri.EscapeDataString(string.Join(" and ", startTimeConditions));
        }

        var runs = new List<PowerAutomateFlowRun>();
        var nextLink = path;
        var visitedLinks = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);

        while (!string.IsNullOrWhiteSpace(nextLink) &&
               visitedLinks.Add(nextLink)) 
        {
            var page = await GetAsync<ApiResponse<FlowRun>>(
                nextLink,
                cancellationToken);

            foreach (var run in page.Value)
            {
                var flowRun = ToFlowRun(run);
                onRunFound?.Invoke(flowRun);

                if (string.IsNullOrWhiteSpace(run.Name) ||
                    !IsWithinDateRange(run, from, to) ||
                    (filterByTrigger && !await TriggerOutputMatchesAsync(
                        run.Properties?.Trigger, recordId, entityLogicalName, cancellationToken)))
                {
                    continue;
                }                
                runs.Add(flowRun);
                
            }

            if (from.HasValue &&
                page.Value.Any(run =>
                    run.Properties.StartTime.HasValue &&
                    run.Properties.StartTime.Value > from.Value))
            {
                break;
            }

            nextLink = page.NextLink;
        }

        return runs;
    }

    public void OpenFlowRunInBrowser(
        Guid environmentId,
        Guid flowId,
        string runId)
    {
        var runUrl =
            $"{_apiBaseUrl.Scheme}://make.powerautomate.com/" +
            $"environments/{environmentId}/flows/{flowId}/runs/{runId}";

        Process.Start(new ProcessStartInfo(runUrl)
        {
            UseShellExecute = true
        });
    }

    private async Task<T> GetAsync<T>(
        string requestPath,
        CancellationToken cancellationToken)
    {
        var token = await _getAccessToken(cancellationToken);

        var requestUri = Uri.TryCreate(
            requestPath,
            UriKind.Absolute,
            out var absoluteUri)
            ? absoluteUri
            : new Uri(_apiBaseUrl, requestPath);

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            requestUri);

        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        using var response = await _httpClient.SendAsync(
            request,
            cancellationToken);

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<T>(
                   JsonOptions,
                   cancellationToken)
               ?? throw new JsonException(
                   "The Power Automate API returned an empty response.");
    }

    private static PowerAutomateEnvironment? ToEnvironment(
        EnvironmentResponse environment)
    {
        if (!Guid.TryParse(environment.Name, out var id))
        {
            return null;
        }

        return new PowerAutomateEnvironment(
            id,
            environment.Properties?.DisplayName ??
            environment.Name ??
            id.ToString(),
            environment.Properties?.LinkedEnvironmentMetadata?.InstanceUrl);
    }

    private static PowerAutomateFlowRun ToFlowRun(FlowRun run)
    {
        var properties = run.Properties;
        var startTime = properties?.StartTime;
        var endTime = properties?.EndTime;

        return new PowerAutomateFlowRun(
            run.Name ?? string.Empty,
            startTime?.ToLocalTime(),
            endTime?.ToLocalTime(),
            startTime.HasValue && endTime.HasValue
                ? endTime.Value - startTime.Value
                : null,
            properties?.Status ?? "Unknown")
        {
            Trigger = properties?.Trigger
        };
    }

    private static bool IsWithinDateRange(
        FlowRun run,
        DateTimeOffset? from,
        DateTimeOffset? to)
    {
        if (from is null && to is null)
        {
            return true;
        }

        var startTime = run.Properties.StartTime;

        return startTime.HasValue &&
       (!from.HasValue || startTime.Value.ToUniversalTime() >= from.Value) &&
       (!to.HasValue || startTime.Value.ToUniversalTime() <= to.Value);
    }

    private async Task<bool> TriggerOutputMatchesAsync(
        FlowRunTrigger? trigger,
        Guid? recordId,
        string? entityLogicalName,
        CancellationToken cancellationToken)
    {
        if (trigger is null)
        {
            return false;
        }

        if (OutputMatches(trigger.Outputs, recordId, entityLogicalName))
        {
            return true;
        }

        var outputs = await GetLinkedTriggerOutputAsync(
            trigger.OutputsLink?.Uri, _httpClient, cancellationToken);
        return OutputMatches(outputs, recordId, entityLogicalName);
    }

    public static async Task<FlowRunTriggerOutput?> GetTriggerOutputAsync(
        PowerAutomateFlowRun run,
        HttpClient httpClient,
        CancellationToken cancellationToken = default)
    {
        if (run.Trigger?.Outputs is { } output &&
            output.Body.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null))
        {
            return output;
        }

        return await GetLinkedTriggerOutputAsync(
            run.Trigger?.OutputsLink?.Uri, httpClient, cancellationToken) ?? run.Trigger?.Outputs;
    }

    private static async Task<FlowRunTriggerOutput?> GetLinkedTriggerOutputAsync(
        Uri? uri,
        HttpClient httpClient,
        CancellationToken cancellationToken)
    {
        if (uri is null || !uri.IsAbsoluteUri || uri.Scheme != Uri.UriSchemeHttps)
        {
            return null;
        }

        // The signed output link carries its own credentials.
        using var response = await httpClient.GetAsync(uri, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<FlowRunTriggerOutput>(
            JsonOptions, cancellationToken);
    }

    private static bool OutputMatches(
        FlowRunTriggerOutput? output,
        Guid? recordId,
        string? entityLogicalName) =>
        output is not null &&
        (!recordId.HasValue || ContainsValue(output.Body, value =>
            value.ValueKind == JsonValueKind.String &&
            ContainsGuidText(Uri.UnescapeDataString(value.GetString()!), recordId.Value))) &&
        (string.IsNullOrEmpty(entityLogicalName) || ContainsEntity(output.Body, entityLogicalName!));

    private static bool ContainsValue(JsonElement element, Func<JsonElement, bool> matches) =>
        element.ValueKind switch
        {
            JsonValueKind.Object => element.EnumerateObject().Any(property =>
                ContainsValue(property.Value, matches)),
            JsonValueKind.Array => element.EnumerateArray().Any(item => ContainsValue(item, matches)),
            JsonValueKind.String or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False =>
                matches(element),
            _ => false
        };

    private static bool ContainsEntity(JsonElement element, string logicalName)
    {
        const StringComparison comparison = StringComparison.OrdinalIgnoreCase;
        return element.ValueKind switch
        {
            JsonValueKind.Object => element.EnumerateObject().Any(property =>
                (property.Value.ValueKind == JsonValueKind.String &&
                    ((property.Name.Equals("@odata.type", comparison) &&
                        string.Equals(property.Value.GetString(), $"#Microsoft.Dynamics.CRM.{logicalName}", comparison)) ||
                     ((property.Name.Equals("entityName", comparison) ||
                       property.Name.Equals("logicalName", comparison) ||
                       property.Name.Equals("entityLogicalName", comparison)) &&
                        string.Equals(property.Value.GetString(), logicalName, comparison)))) ||
                ContainsEntity(property.Value, logicalName)),
            JsonValueKind.Array => element.EnumerateArray().Any(item => ContainsEntity(item, logicalName)),
            _ => false
        };
    }

    private static bool ContainsGuidText(
        string value,
        Guid recordId)
    {
        if (Guid.TryParse(value, out var parsedGuid) &&
            parsedGuid == recordId)
        {
            return true;
        }

        var guidFormats = new[]
        {
            recordId.ToString("D"),
            recordId.ToString("N"),
            recordId.ToString("B"),
            recordId.ToString("P"),
            recordId.ToString("X")
        };

        return guidFormats.Any(format =>
            value.Contains(
                format,
                StringComparison.OrdinalIgnoreCase));
    }


}
