using Microsoft.Identity.Client;

namespace DynamicTouch.PaFlowSearch.XrmToolBox;

/// <summary>Tenant-scoped Entra public-client session. Tokens stay in MSAL's memory cache.</summary>
internal sealed class PowerAutomateAuthentication
{
    // Same public developer-sign-in application used by Azure.Identity.
    // For production deployments, configure an organization-owned public client
    // with delegated Power Automate permissions and http://localhost redirect.
    private const string DeveloperClientId = "04b07795-8ddb-461a-bbee-02f9e1bf7b46";
    private static readonly string[] Scopes = [PowerAutomateClient.FlowScope];
    private readonly IPublicClientApplication _application;
    private IAccount? _account;

    internal PowerAutomateAuthentication(string tenantId)
    {
        var clientId = Environment.GetEnvironmentVariable("PAFLOWSEARCH_CLIENT_ID");
        _application = PublicClientApplicationBuilder
            .Create(string.IsNullOrWhiteSpace(clientId) ? DeveloperClientId : clientId)
            .WithAuthority("https://login.microsoftonline.com/" + tenantId)
            .WithRedirectUri("http://localhost")
            .Build();
    }

    internal async Task SignInAsync(CancellationToken cancellationToken)
    {
        var result = await _application.AcquireTokenInteractive(Scopes)
            .WithUseEmbeddedWebView(false)
            .WithPrompt(Prompt.SelectAccount)
            .ExecuteAsync(cancellationToken).ConfigureAwait(false);
        _account = result.Account;
    }

    internal async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        var account = _account ?? throw new InvalidOperationException("Sign in to Power Automate first.");
        try
        {
            var result = await _application.AcquireTokenSilent(Scopes, account)
                .ExecuteAsync(cancellationToken).ConfigureAwait(false);
            return result.AccessToken;
        }
        catch (MsalUiRequiredException ex)
        {
            throw new PowerAutomateReauthenticationRequiredException("Your Power Automate session requires interaction. Select Sign in again.", ex);
        }
    }
}

/// <summary>Indicates that Power Automate needs an interactive sign-in again.</summary>
internal sealed class PowerAutomateReauthenticationRequiredException : Exception
{
    internal PowerAutomateReauthenticationRequiredException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
