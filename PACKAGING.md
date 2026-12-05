# XrmToolBox package

Build a local NuGet package from Windows with the .NET 10 SDK installed:

```powershell
.\package-xrmtoolbox.ps1
```

The package is written to `artifacts\DynamicTouch.PaFlowSearch.XrmToolBox.1.0.13.nupkg`.

For a local installation check, extract the `.nupkg` (it is a ZIP file) and copy the contents of `lib\net48\Plugins` to the `Plugins` directory of a separate XrmToolBox test installation. Keep the nested `DynamicTouch.PaFlowSearch.XrmToolBox` folder next to the plugin DLL; it contains the core library and private runtime dependencies. MSAL and IdentityModel.Abstractions are internalized in the plugin DLL during build; standalone authentication DLLs must not be in the package. Azure.Identity and Dataverse.Client are console-only. Restart XrmToolBox and verify that the plugin loads, that flow listing uses the active XrmToolBox connection, and that **Sign in to Power Automate** opens browser sign-in before enabling run search.

Select a cloud flow and enable both **From** and **To** to search by local run start time. Cloud flows load automatically from the active XrmToolBox connection.

Use **Flow type** to narrow the cloud flow list to automated, scheduled, or instant flows. When the run results appear, the **Filter by trigger output** panel automatically loads their fields. Use **Find a field**, select a field, choose **Contains** or **Equals**, and enter a value. Runs must match all added filters. The available fields can differ by flow and time range.

Before publishing, validate the package on a clean Windows XrmToolBox installation (including a host with MSAL 4.61.3 already loaded). Connect to Dataverse, sign in via the system browser, list flows, search runs, and repeat the search to check silent token acquisition. Check cancellation, sign-in again and switching environments. Do not publish until these checks pass. The repository and raw icon URL must be publicly reachable.
