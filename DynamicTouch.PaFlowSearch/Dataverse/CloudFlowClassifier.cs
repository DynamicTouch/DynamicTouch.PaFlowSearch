using System.Text.Json;

public static class CloudFlowClassifier
{
    public static CloudFlowTriggerKind GetTriggerKind(string? clientData)
    {
        if (string.IsNullOrWhiteSpace(clientData))
        {
            return CloudFlowTriggerKind.Unknown;
        }

        try
        {
            using var document = JsonDocument.Parse(clientData!);
            var triggers = FindProperty(document.RootElement, "triggers");
            if (triggers is not { ValueKind: JsonValueKind.Object })
            {
                return CloudFlowTriggerKind.Unknown;
            }

            var result = CloudFlowTriggerKind.Unknown;
            foreach (var trigger in triggers.Value.EnumerateObject())
            {
                var type = FindProperty(trigger.Value, "type")?.ToString();
                var kind = FindProperty(trigger.Value, "kind")?.ToString();
                if (string.Equals(type, "Recurrence", StringComparison.OrdinalIgnoreCase))
                {
                    return CloudFlowTriggerKind.Scheduled;
                }

                if (string.Equals(type, "Manual", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(kind, "Button", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(kind, "PowerApp", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(kind, "PowerAppV2", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(kind, "ApiConnection", StringComparison.OrdinalIgnoreCase) ||
                    (string.Equals(trigger.Name, "manual", StringComparison.OrdinalIgnoreCase) &&
                     !string.Equals(kind, "Http", StringComparison.OrdinalIgnoreCase)))
                {
                    result = CloudFlowTriggerKind.Instant;
                }
                else if (result == CloudFlowTriggerKind.Unknown && !string.IsNullOrWhiteSpace(type))
                {
                    result = CloudFlowTriggerKind.Automated;
                }
            }

            return result;
        }
        catch (JsonException)
        {
            return CloudFlowTriggerKind.Unknown;
        }
    }

    public static CloudFlowClassification Classify(
        string? clientData)
    {
        if (string.IsNullOrWhiteSpace(clientData))
        {
            return new CloudFlowClassification(
                CloudFlowType.Unknown,
                false,
                false,
                "The flow definition has no client data.");
        }

        using var document = JsonDocument.Parse(clientData!);

        var triggers = FindProperty(
            document.RootElement,
            "triggers");

        if (triggers is null)
        {
            return new CloudFlowClassification(
                CloudFlowType.Unknown,
                false,
                false,
                "No triggers were found in the flow definition.");
        }

        var hasEntityName = ContainsProperty(
            triggers.Value,
            "entityname");

        var hasEntityId = ContainsProperty(
            triggers.Value,
            "entityid");

        var hasDataverseTrigger =
            ContainsText(
                triggers.Value,
                "OpenApiConnectionWebhook") ||
            ContainsText(
                triggers.Value,
                "CommonDataService") ||
            ContainsText(
                triggers.Value,
                "Dataverse");

        if (hasDataverseTrigger &&
            (hasEntityName || hasEntityId))
        {
            return new CloudFlowClassification(
                CloudFlowType.MainFlow,
                hasEntityName,
                hasEntityId,
                "The flow has a Dataverse trigger with an entity reference.");
        }

        var hasRequestTrigger =
            ContainsPropertyValue(
                triggers.Value,
                "type",
                "Request") ||
            ContainsPropertyValue(
                triggers.Value,
                "kind",
                "Button");

        if (hasRequestTrigger &&
            !hasDataverseTrigger)
        {
            return new CloudFlowClassification(
                CloudFlowType.ChildFlow,
                hasEntityName,
                hasEntityId,
                "The flow has a Request/Button trigger without a Dataverse entity.");
        }

        return new CloudFlowClassification(
            CloudFlowType.Unknown,
            hasEntityName,
            hasEntityId,
            "The trigger could not be classified as a main or child flow.");
    }

    public static bool HasDataverseCreateOrUpdateTrigger(
        string? clientData)
    {
        if (string.IsNullOrWhiteSpace(clientData))
        {
            return false;
        }

        using var document = JsonDocument.Parse(clientData!);

        var triggers = FindProperty(
            document.RootElement,
            "triggers");

        if (triggers is null ||
            triggers.Value.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        foreach (var trigger in triggers.Value.EnumerateObject())
        {
            // De triggernaam bevat vaak de werkelijke bewerking.
            var triggerText =
                $"{trigger.Name} {trigger.Value.GetRawText()}"
                    .ToLowerInvariant();

            var triggerElement = trigger.Value;

            var hasEntityName = ContainsProperty(
                triggerElement,
                "entityname",
                "subscriptionRequest/entityname");

            if (!hasEntityName)
            {
                continue;
            }

            var isDataverseTrigger =
                triggerText.Contains("commondataservice") ||
                triggerText.Contains("dynamicscrm") ||
                triggerText.Contains("subscriptionrequest/entityname") ||
                triggerText.Contains("openapiconnectionwebhook");

            if (!isDataverseTrigger)
            {
                continue;
            }

            // Expliciete Dataverse-messagecodes.
            var hasCreateOrUpdateMessage =
                ContainsMessageCode(triggerElement);

            // Sommige flowdefinities bevatten de bewerking alleen in
            // de triggernaam, bijvoorbeeld added_modified.
            var hasCreateOrUpdateName =
                triggerText.Contains("create") ||
                triggerText.Contains("add") ||
                triggerText.Contains("update") ||
                triggerText.Contains("modify");

            if (hasCreateOrUpdateMessage ||
                hasCreateOrUpdateName)
            {
                return true;
            }
        }

        return false;
    }

    private static JsonElement? FindProperty(JsonElement element, string propertyName)
    {
        foreach (var (name, value) in Walk(element))
        {
            if (string.Equals(name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }

        return null;
    }

    private static bool ContainsProperty(JsonElement element, params string[] propertyNames) =>
        Walk(element).Any(node =>
            propertyNames.Contains(node.Name, StringComparer.OrdinalIgnoreCase));

    private static bool ContainsPropertyValue(
        JsonElement element,
        string propertyName,
        string expectedValue) =>
        Walk(element).Any(node =>
            string.Equals(node.Name, propertyName, StringComparison.OrdinalIgnoreCase) &&
            node.Value.ValueKind == JsonValueKind.String &&
            string.Equals(node.Value.GetString(), expectedValue, StringComparison.OrdinalIgnoreCase));

    private static bool ContainsText(JsonElement element, string text) =>
        Walk(element).Any(node =>
            node.Value.ValueKind == JsonValueKind.String &&
            node.Value.GetString()?.Contains(text, StringComparison.OrdinalIgnoreCase) == true);

    private static bool ContainsMessageCode(JsonElement element) =>
        Walk(element).Any(node =>
        {
            var name = node.Name?.Replace("\\", string.Empty);
            return name is not null &&
                (name.Equals("message", StringComparison.OrdinalIgnoreCase) ||
                 name.EndsWith("/message", StringComparison.OrdinalIgnoreCase)) &&
                node.Value.ToString() is "1" or "2";
        });

    private static IEnumerable<(string? Name, JsonElement Value)> Walk(
        JsonElement value,
        string? name = null)
    {
        yield return (name, value);

        if (value.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in value.EnumerateObject())
            {
                foreach (var child in Walk(property.Value, property.Name))
                {
                    yield return child;
                }
            }
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray())
            {
                foreach (var child in Walk(item))
                {
                    yield return child;
                }
            }
        }
    }
}
