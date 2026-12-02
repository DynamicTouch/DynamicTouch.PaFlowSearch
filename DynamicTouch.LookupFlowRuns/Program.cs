using Azure.Identity;

var tenantId = GetOptionalArgument(args, "--tenant-id") ?? "organizations";
var environmentIdArgument = GetOptionalArgument(args, "--environment-id");
var dataverseUrlArgument = GetOptionalArgument(args, "--dataverse-url");

var credential = new InteractiveBrowserCredential(
    new InteractiveBrowserCredentialOptions { TenantId = tenantId });

using var powerAutomateHttpClient = new HttpClient();

var powerAutomateClient = new PowerAutomateClient(
    new Uri("https://api.flow.microsoft.com/"),
    credential,
    powerAutomateHttpClient);

Console.WriteLine("Sign in with your Microsoft work account.");
var environment = await ConsoleFlowRunApp.SelectEnvironmentAsync(
    powerAutomateClient,
    environmentIdArgument,
    dataverseUrlArgument);
var dataverseUrl = dataverseUrlArgument ?? environment.DataverseUrl;
while (dataverseUrl is null)
{
    Console.Write("Enter the Dataverse URL for the selected environment: ");
    dataverseUrl = Console.ReadLine();
    if (dataverseUrl is null)
    {
        return;
    }

    if (!Uri.TryCreate(dataverseUrl, UriKind.Absolute, out var url) ||
        url.Scheme != Uri.UriSchemeHttps)
    {
        Console.WriteLine("Enter a full HTTPS URL.");
        dataverseUrl = null;
    }
}

var dataverseClient = new DataverseWorkflowClient(
    new Uri(dataverseUrl),
    credential);

using var worker = new FlowRunWorker(
    dataverseClient,
    powerAutomateClient);

var consoleApp = new ConsoleFlowRunApp(worker);
await consoleApp.RunAsync(
    environment.Id,
    onRunFound: run =>
    {
        Console.WriteLine(
            $"Flow run: {run.RunId} | " +
            $"Status: {run.Status} | " +
            $"Start: {run.StartTime:O}");
    });

static string? GetOptionalArgument(
    string[] arguments,
    string argumentName)
{
    var argumentIndex = Array.FindIndex(
        arguments,
        argument => string.Equals(
            argument,
            argumentName,
            StringComparison.OrdinalIgnoreCase));

    if (argumentIndex < 0 ||
        argumentIndex + 1 >= arguments.Length)
    {
        return null;
    }

    var value = arguments[argumentIndex + 1];

    return string.IsNullOrWhiteSpace(value) ||
           value.StartsWith("--", StringComparison.Ordinal)
        ? null
        : value;
}
