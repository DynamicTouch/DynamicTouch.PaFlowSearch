# Power Automate Run History

Find runs of a Power Automate cloud flow in a time range, then use trigger output to find the runs you care about. For example, find runs that processed a particular Dataverse record by filtering a trigger field on its GUID.

The project includes an XrmToolBox plugin and a command-line app for Windows.

## Install the XrmToolBox plugin

Use XrmToolBox 1.2025.10.74 or newer and a Microsoft work account with access to the Dataverse environment and the Power Automate flows you want to inspect.

- **Tool Library** — Once the package is listed, search for **Power Automate Run History** in the XrmToolBox Tool Library and install it.
- **Local package** — Extract the `.nupkg` as a ZIP file. Copy everything under `lib/net48/Plugins` into the `Plugins` folder of your XrmToolBox storage location. Keep the dependency folder beside the plugin DLL, then restart XrmToolBox. See [Packaging and local testing](PACKAGING.md).

## Find a flow run

1. Open **Power Automate Run History** and connect XrmToolBox to the target Dataverse environment. Cloud flows load automatically from the active connection.
2. Select a **Cloud flow**. Use **Flow type** to narrow the list to **Automated**, **Scheduled**, or **Instant** flows.
3. Review **From** and **To** in **Search criteria**, then select **Search runs** in the toolbar. By default, the range starts yesterday at midnight and ends at the current time. Both bounds are inclusive and apply to the run's start time in your local time zone.
4. Double-click a result to open the run in Power Automate.

XrmToolBox uses its Dataverse connection to list flows. Run history requires a separate Power Automate token. Select **Sign in to Power Automate** and sign in in your browser with a work account that has access to the selected environment.

### Configure Power Automate sign-in

The plugin defaults to the Azure PowerShell public client ID for interactive MSAL sign-in. Your tenant's consent and Conditional Access policies apply. To use an authorized Microsoft Entra desktop app instead, set `PAFLOWSEARCH_CLIENT_ID` to its application client ID and restart XrmToolBox. The desktop app needs a `http://localhost` redirect URI and delegated Power Automate access. The plugin keeps the MSAL session in memory.

### Filter by trigger output

The left-hand **Filter by trigger output** panel appears after the plugin loads filterable fields from the returned runs.

1. Use **Find a field** to locate a trigger field by label or path.
2. Select the field and choose a **Match rule**. **Contains** searches part of a value. **Equals** matches the full value. Both ignore case.
3. Enter a **Search value** and select **Add filter**. For a record GUID, choose the field that holds the ID and use **Equals**.
4. Add more conditions as needed. A run must match every condition. Use **Remove selected** or **Clear all** to broaden the results again.

Fields depend on the trigger and the outputs available for the selected runs. If none are available, the results still show the run history for the selected time range.

## Use the command-line app

Install the .NET 10 SDK and run this command from the repository root.

```powershell
dotnet run --project .\DynamicTouch.PaFlowSearch -f net10.0
```

Sign in in your browser, then choose an environment and cloud flow. Enter the Dataverse record GUID and both local start-time bounds, such as `2026-01-01 00:00` and `2026-01-31 23:59`. The app searches for the GUID in the trigger output and lets you open a matching run in your browser.

Use `--tenant-id` after `--` to target a specific Microsoft Entra tenant. Supply both `--environment-id` and `--dataverse-url` to skip environment selection.

## Build and package

From the repository root on Windows with the .NET 10 SDK installed, run:

```powershell
dotnet build .\DynamicTouch.PaFlowSearch.slnx --configuration Release
.\package-xrmtoolbox.ps1
```

The packaging script writes `artifacts/DynamicTouch.PaFlowSearch.XrmToolBox.1.0.14.nupkg`. The plugin targets .NET Framework 4.8 and the command-line app targets .NET 10. For package layout and deployment checks, see [PACKAGING.md](PACKAGING.md).

## License

[MIT](LICENSE)
