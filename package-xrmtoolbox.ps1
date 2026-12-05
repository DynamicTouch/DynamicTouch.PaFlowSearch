[CmdletBinding()]
param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$repoRoot = $PSScriptRoot
$pluginProject = Join-Path $repoRoot "DynamicTouch.PaFlowSearch.XrmToolBox\DynamicTouch.PaFlowSearch.XrmToolBox.csproj"
$nuspecPath = Join-Path $repoRoot "DynamicTouch.PaFlowSearch.XrmToolBox.nuspec"
$buildOutput = Join-Path $repoRoot "DynamicTouch.PaFlowSearch.XrmToolBox\bin\$Configuration\net48"
$artifactDirectory = Join-Path $repoRoot "artifacts"
$stageDirectory = Join-Path $artifactDirectory "xrmtoolbox-package"
$pluginDirectory = Join-Path $stageDirectory "Plugins"
$dependencyDirectory = Join-Path $pluginDirectory "DynamicTouch.PaFlowSearch.XrmToolBox"

dotnet restore $pluginProject
if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed." }

dotnet build $pluginProject --configuration $Configuration --framework net48 --no-restore
if ($LASTEXITCODE -ne 0) { throw "The XrmToolBox project did not build." }

$pluginAssembly = Join-Path $buildOutput "DynamicTouch.PaFlowSearch.XrmToolBox.dll"
if (-not (Test-Path $pluginAssembly)) {
    throw "Plugin assembly not found: $pluginAssembly"
}

if (Test-Path $stageDirectory) {
    Remove-Item $stageDirectory -Recurse -Force
}
New-Item $dependencyDirectory -ItemType Directory -Force | Out-Null
Copy-Item $pluginAssembly $pluginDirectory

# The plugin must carry its own internalized MSAL types, never a competing standalone MSAL DLL.
# Inspect references without invoking plugin code.
$mergedAssembly = [System.Reflection.Assembly]::Load([System.IO.File]::ReadAllBytes($pluginAssembly))
$unisolatedReferences = $mergedAssembly.GetReferencedAssemblies() | Where-Object {
    $_.Name -in @("Microsoft.Identity.Client", "Microsoft.IdentityModel.Abstractions", "Azure.Identity", "Microsoft.PowerPlatform.Dataverse.Client")
}
if ($unisolatedReferences) {
    throw "Plugin still has unisolated authentication references: $($unisolatedReferences.Name -join ', ')"
}

# XrmToolBox supplies its own Dataverse SDK and host assemblies.
$hostProvidedAssemblies = @(
    "mscorlib", "netstandard", "System", "System.Core", "System.Data",
    "System.Drawing", "System.Net", "System.Net.Http", "System.Runtime",
    "System.Windows.Forms", "System.Xml", "System.Xml.Linq",
    "System.Configuration", "System.Security", "System.Management",
    "Microsoft.Xrm.Sdk", "Microsoft.Crm.Sdk.Proxy",
    "Microsoft.Identity.Client", "Microsoft.IdentityModel.Abstractions",
    "Azure.Identity", "Azure.Core", "Microsoft.PowerPlatform.Dataverse.Client"
)
$hostAssemblyPrefixes = @(
    "Microsoft.Identity.Client.", "Microsoft.PowerPlatform.Dataverse.Client.",
    "Microsoft.Xrm.Sdk.", "Microsoft.Crm.Sdk.", "Microsoft.CrmSdk.", "Microsoft.Xrm.Tooling.",
    "XrmToolBox.", "McTools."
)
Get-ChildItem $buildOutput -Filter "*.dll" |
    Where-Object {
        $candidateName = $_.BaseName
        $isHostAssembly = $hostProvidedAssemblies -contains $candidateName
        foreach ($prefix in $hostAssemblyPrefixes) {
            if ($candidateName.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
                $isHostAssembly = $true
                break
            }
        }
        $_.Name -ne "DynamicTouch.PaFlowSearch.XrmToolBox.dll" -and
        -not $isHostAssembly
    } |
    Copy-Item -Destination $dependencyDirectory -Force

$iconSource = Join-Path $repoRoot "assets\pa-flow-search.png"
if (-not (Test-Path $iconSource)) {
    throw "Package icon not found: $iconSource"
}
Copy-Item $iconSource (Join-Path $stageDirectory "icon.png")

$licenseSource = Join-Path $repoRoot "LICENSE"
if (-not (Test-Path $licenseSource)) {
    throw "Package license not found: $licenseSource"
}
Copy-Item $licenseSource (Join-Path $stageDirectory "LICENSE")

Copy-Item -LiteralPath (Join-Path $repoRoot "README.md") -Destination $stageDirectory

New-Item $artifactDirectory -ItemType Directory -Force | Out-Null
dotnet pack $pluginProject --configuration $Configuration --no-build --output $artifactDirectory `
    "-p:NuspecFile=$nuspecPath" "-p:NuspecBasePath=$stageDirectory"
if ($LASTEXITCODE -ne 0) { throw "NuGet package creation failed." }

Write-Host "Package created in $artifactDirectory"
