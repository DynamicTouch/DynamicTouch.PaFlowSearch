using Azure.Core;
using Microsoft.Identity.Client;

namespace DynamicTouch.PaFlowSearch.XrmToolBox;

internal sealed class MsalPowerAutomateCredential : TokenCredential
{
    internal static readonly Guid AzurePowerShellClientId = new("1950a258-227b-4e31-a9cf-717495945fc2");

    private readonly IPublicClientApplication _application;
    private readonly IAccount _account;

    private MsalPowerAutomateCredential(IPublicClientApplication application, IAccount account)
    {
        _application = application;
        _account = account;
    }

    public static async Task<MsalPowerAutomateCredential> SignInAsync(
        Guid clientId, string tenantId, CancellationToken cancellationToken)
    {
        var application = PublicClientApplicationBuilder.Create(clientId.ToString())
            .WithAuthority("https://login.microsoftonline.com/" + tenantId)
            .WithRedirectUri("http://localhost")
            .Build();

        var result = await application.AcquireTokenInteractive([PowerAutomateClient.FlowScope])
            .WithUseEmbeddedWebView(false)
            .WithPrompt(Prompt.SelectAccount)
            .ExecuteAsync(cancellationToken)
            .ConfigureAwait(false);
        return new MsalPowerAutomateCredential(application, result.Account);
    }

    public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
        GetTokenAsync(requestContext, cancellationToken).AsTask().GetAwaiter().GetResult();

    public override async ValueTask<AccessToken> GetTokenAsync(
        TokenRequestContext requestContext, CancellationToken cancellationToken)
    {
        var result = await _application.AcquireTokenSilent(requestContext.Scopes, _account)
            .ExecuteAsync(cancellationToken)
            .ConfigureAwait(false);
        return new AccessToken(result.AccessToken, result.ExpiresOn);
    }
}
