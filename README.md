# Power Automate Flow Run Search

Power Automate Flow Run Search helps you find the run of a cloud flow that processed a particular Dataverse record. It includes an XrmToolBox plugin and an interactive command-line application.

## Features

- List cloud flows from the Dataverse environment you are connected to.
- Search a flow's run history within a local start-time range.
- In the command-line app, find runs whose trigger output contains a Dataverse record ID.
- In the XrmToolBox plugin, narrow runs by values in their trigger output. Add one or more field filters using **Contains** or **Equals**; all filters must match.
- Filter the flow list by flow type in the XrmToolBox plugin.
- Open a selected run in Power Automate in your browser.
- Show a progress indicator while the plugin searches.

## Requirements

- Windows
- .NET 10 SDK
- Access to the relevant Dataverse environment and Power Automate flows
- A Microsoft work account that can authenticate to the Power Automate API

The XrmToolBox plugin targets .NET Framework 4.8 and runs inside XrmToolBox. The command-line application targets .NET 10.

## XrmToolBox plugin

The plugin uses the active XrmToolBox connection to list cloud flows and identify the Power Platform environment. It uses `DefaultAzureCredential` to authenticate to Power Automate; the interactive browser credential is enabled as a sign-in option.

### Build the NuGet package

From a Windows PowerShell terminal with the .NET 10 SDK installed, run:

```powershell
.\package-xrmtoolbox.ps1
```

The package is written to:

```text
artifacts/DynamicTouch.LookupFlowRuns.XrmToolBox.1.0.9.nupkg
```

For local testing, extract the package and copy its `lib/net48/Plugins` contents into the `Plugins` folder of a separate XrmToolBox installation. Keep the nested `DynamicTouch.LookupFlowRuns.XrmToolBox` dependency folder beside the plugin DLL. Restart XrmToolBox and connect to Dataverse.

In the plugin:

1. Select a flow type and cloud flow.
2. Set both **From** and **To**. These bounds use your local time and apply to the run start time.
3. Select **Search flow runs**.
4. Optionally add trigger-output field filters. Choose a field, select **Contains** or **Equals**, and enter a value.
5. Double-click a run to open it in Power Automate.

The trigger fields available for filtering depend on the selected flow and the returned runs. Some runs may not expose trigger output.

See [PACKAGING.md](PACKAGING.md) for additional package testing notes.

## Command-line application

The command-line app uses an interactive browser sign-in. It asks you to select an environment, a cloud flow, a record ID, and a run start-time range. Matching runs are listed; selecting one opens it in your browser.

Run it from the repository root:

```powershell
dotnet run --project DynamicTouch.LookupFlowRuns
```

You can supply the environment ID and Dataverse URL to skip the environment selection and URL prompts:

```powershell
dotnet run --project DynamicTouch.LookupFlowRuns -- --tenant-id <tenant-id> --environment-id <environment-id> --dataverse-url https://<organization>.crm.dynamics.com
```

The record ID is a GUID. Enter the start and end bounds in your local time, for example `2026-01-01 00:00` and `2026-01-31 23:59`.

## Build from source

Build the projects from the repository root:

```powershell
dotnet build DynamicTouch.LookupFlowRuns.slnx --configuration Release
```

## Repository layout

- `DynamicTouch.LookupFlowRuns/` — shared search logic and command-line app.
- `DynamicTouch.LookupFlowRuns.XrmToolBox/` — XrmToolBox plugin.
- `package-xrmtoolbox.ps1` — builds and packages the plugin.
- `PACKAGING.md` — local package installation and testing notes.

## License

This project is distributed under the GNU General Public License v2.0. See [LICENSE](LICENSE).
