using System.Globalization;

public sealed class ConsoleFlowRunApp
{
    private readonly FlowRunWorker _worker;

    public ConsoleFlowRunApp(FlowRunWorker worker)
    {
        _worker = worker;
    }

    public async Task RunAsync(
        Guid environmentId,
        Action<PowerAutomateFlowRun>? onRunFound = null)
    {
        var onlyFlowsWithDataverseCreateOrUpdateTrigger =
            AskOnlyFlowsWithDataverseCreateOrUpdateTrigger();

        var cloudFlows = await _worker.GetCloudFlowsAsync(
            onlyFlowsWithDataverseCreateOrUpdateTrigger);

        Console.WriteLine();
        Console.WriteLine(
            $"Available cloud flows: {cloudFlows.Count}");

        var selectedFlow = SelectCloudFlow(cloudFlows);
        var classification = _worker.ClassifyFlow(selectedFlow);

        Console.WriteLine();
        Console.WriteLine($"Selected cloud flow: {selectedFlow.Name}");
        Console.WriteLine($"WorkflowId / FlowId: {selectedFlow.WorkflowId}");
        Console.WriteLine($"Flow type: {classification.Type}");
        Console.WriteLine($"Details: {classification.Explanation}");

        var recordId = AskForRecordId();
        var (from, to) = AskForDateRange();

        var flowRuns = await _worker.GetFlowRunsAsync(
            environmentId,
            selectedFlow,
            recordId,
            from,
            to,
            onRunFound: onRunFound);

        if (flowRuns.Count == 0)
        {
            Console.WriteLine();
            Console.WriteLine(
                "No runs contain this record ID in their trigger output within the selected time range.");
            return;
        }
        while (SelectFlowRun(flowRuns) is { } selectedRun)
        {

            Console.WriteLine();
            Console.WriteLine($"Selected run: {selectedRun.RunId}");
            Console.WriteLine($"Status: {selectedRun.Status}");
            Console.WriteLine($"Start time: {selectedRun.StartTime}");
            Console.WriteLine($"Duration: {selectedRun.Duration}");

            _worker.OpenFlowRun(environmentId, selectedFlow, selectedRun);
        }
    }

    private static bool AskOnlyFlowsWithDataverseCreateOrUpdateTrigger()
    {
        while (true)
        {
            Console.WriteLine();
            Console.Write(
                "Show only flows with a Dataverse Create/Update trigger? (Y/N): ");

            var input = Console.ReadLine();

            if (string.Equals(input, "Y", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (string.Equals(input, "N", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            Console.WriteLine("Invalid choice. Enter Y or N.");
        }
    }

    private DataverseCloudFlow SelectCloudFlow(
        IReadOnlyList<DataverseCloudFlow> cloudFlows)
    {
        if (cloudFlows.Count == 0)
        {
            throw new InvalidOperationException(
                "No cloud flows match the selected filter.");
        }

        Console.WriteLine();
        Console.WriteLine("Available cloud flows:");

        for (var index = 0; index < cloudFlows.Count; index++)
        {
            var flow = cloudFlows[index];
            Console.WriteLine(
                $"{index + 1}. {flow.Name} ({flow.WorkflowId})");
        }

        while (true)
        {
            Console.WriteLine();
            Console.Write(
                $"Select a cloud flow (1-{cloudFlows.Count}): ");

            if (int.TryParse(Console.ReadLine(), out var selectedIndex) &&
                selectedIndex >= 1 &&
                selectedIndex <= cloudFlows.Count)
            {
                return cloudFlows[selectedIndex - 1];
            }

            Console.WriteLine(
                "Invalid choice. Select a number from the list.");
        }
    }

    public static async Task<PowerAutomateEnvironment> SelectEnvironmentAsync(
        PowerAutomateClient client,
        string? environmentIdArgument,
        string? dataverseUrlArgument)
    {
        if (environmentIdArgument is not null &&
            !Guid.TryParse(environmentIdArgument, out _))
        {
            throw new ArgumentException(
                $"Invalid environment ID: '{environmentIdArgument}'.");
        }

        if (Guid.TryParse(environmentIdArgument, out var id) && dataverseUrlArgument is not null)
        {
            return new PowerAutomateEnvironment(id, id.ToString());
        }

        var environments = await client.GetEnvironmentsAsync();
        if (environmentIdArgument is not null)
        {
            return environments.FirstOrDefault(environment => environment.Id == id)
                ?? throw new InvalidOperationException(
                    $"Environment '{id}' was not found for this account.");
        }

        if (environments.Count == 0)
        {
            throw new InvalidOperationException(
                "No Power Platform environments were found.");
        }

        Console.WriteLine("Available environments:");
        for (var index = 0; index < environments.Count; index++)
        {
            var environment = environments[index];
            Console.WriteLine($"{index + 1}. {environment.DisplayName} ({environment.Id})");
        }

        while (true)
        {
            Console.Write($"Select an environment (1-{environments.Count}): ");
            var input = Console.ReadLine() ??
                throw new EndOfStreamException("No environment selected.");

            if (int.TryParse(input, out var index) && index >= 1 && index <= environments.Count)
            {
                return environments[index - 1];
            }

            Console.WriteLine("Invalid choice. Select a number from the list.");
        }
    }

    private static Guid AskForRecordId()
    {
        while (true)
        {
            Console.WriteLine();
            Console.Write(
                "Enter the Dataverse record ID (GUID) to find in the trigger output: ");

            if (Guid.TryParse(Console.ReadLine(), out var recordId) && recordId != Guid.Empty)
            {
                return recordId;
            }

            Console.WriteLine(
                "Invalid record ID. Enter a GUID.");
        }
    }

    private static (DateTimeOffset From, DateTimeOffset To)
    AskForDateRange()
    {
        while (true)
        {
            Console.WriteLine();
            Console.WriteLine(
                "Enter both run start time bounds in local time.");

            Console.Write("From (e.g. 2026-01-01 00:00): ");
            var fromInput = Console.ReadLine() ?? throw new EndOfStreamException("From is required.");

            Console.Write("To (e.g. 2026-01-31 23:59): ");
            var toInput = Console.ReadLine() ?? throw new EndOfStreamException("To is required.");

            var from = ParseDateTime(fromInput);
            var to = ParseDateTime(toInput);

            if (from is null || to is null)
            {
                Console.WriteLine(
                    "Both dates and times are required. Use a format such as " +
                    "2026-01-31 23:59.");
                continue;
            }

            if (from.Value > to.Value)
            {
                Console.WriteLine(
                    "From must be on or before To.");
                continue;
            }

            return (from.Value, to.Value);
        }
    }

    private static DateTimeOffset? ParseDateTime(
        string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        return DateTimeOffset.TryParse(
            input,
            CultureInfo.CurrentCulture,
            DateTimeStyles.AssumeLocal,
            out var result)
            ? result.ToUniversalTime()
            : null;
    }

    private static PowerAutomateFlowRun? SelectFlowRun(
        IReadOnlyList<PowerAutomateFlowRun> flowRuns)
    {
        Console.WriteLine();
        Console.WriteLine("Available flow runs:");

        for (var index = 0; index < flowRuns.Count; index++)
        {
            var flowRun = flowRuns[index];
            var startTime = flowRun.StartTime?.ToLocalTime().ToString(
                "yyyy-MM-dd HH:mm:ss") ?? "-";
            var duration = flowRun.Duration?.ToString() ?? "-";

            Console.WriteLine(
                $"{index + 1}. Start: {startTime}, " +
                $"Duration: {duration}, Status: {flowRun.Status}, " +
                $"RunId: {flowRun.RunId}");
        }

        while (true)
        {
            Console.WriteLine();
            Console.Write(
                $"Select a flow run (1-{flowRuns.Count}, or Enter to exit): ");

            var input = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(input))
            {
                return null;
            }

            if (int.TryParse(input, out var selectedIndex) &&
                selectedIndex >= 1 &&
                selectedIndex <= flowRuns.Count)
            {
                return flowRuns[selectedIndex - 1];
            }

            Console.WriteLine(
                "Invalid choice. Select a number from the list.");
        }
    }
}
