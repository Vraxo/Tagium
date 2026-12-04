param(
    [Parameter(Mandatory = $true)]
    [string]$Version,

    [Parameter(Mandatory = $true)]
    [string]$OutputDirectory
)

$ErrorActionPreference = "Stop"

function Invoke-TagiumPublish {
    param(
        [string]$Project,
        [bool]$SelfContained,
        [string]$OutputPath
    )

    $selfContainedArgument = $SelfContained.ToString().ToLowerInvariant()
    $mode = if ($SelfContained) { "self-contained" } else { "framework-dependent" }

    dotnet publish $Project -c Release -r win-x64 --self-contained $selfContainedArgument `
        -p:PublishSingleFile=true -p:DebugType=embedded "-p:Version=$Version" `
        -o $OutputPath
    if ($LASTEXITCODE -ne 0) {
        throw "$mode publish failed for $Project"
    }
}

$standalone = Join-Path $OutputDirectory "self-contained"
$frameworkDependent = Join-Path $OutputDirectory "framework-dependent"

# Keep the CLI in its own directory: Windows treats Tagium.exe and tagium.exe as
# the same filename, and Scoop's standalone shim must point to the CLI executable.
Invoke-TagiumPublish -Project "Tagium.Photino.Blazor" -SelfContained $true -OutputPath $standalone
Invoke-TagiumPublish -Project "Tagium.Cli" -SelfContained $true -OutputPath (Join-Path $standalone "cli")
Invoke-TagiumPublish -Project "Tagium.Photino.Blazor" -SelfContained $false -OutputPath $frameworkDependent
Invoke-TagiumPublish -Project "Tagium.Cli" -SelfContained $false -OutputPath (Join-Path $frameworkDependent "cli")

$variants = @(
    [pscustomobject]@{ Name = "Self-contained"; Path = $standalone },
    [pscustomobject]@{ Name = "Framework-dependent"; Path = $frameworkDependent }
)
foreach ($variant in $variants) {
    foreach ($requiredPath in @("Tagium.exe", "wwwroot/index.html", "cli/tagium.exe")) {
        $path = Join-Path $variant.Path $requiredPath
        if (-not (Test-Path $path)) {
            throw "$($variant.Name) publish did not produce $requiredPath"
        }
    }
}

Get-ChildItem $OutputDirectory -Recurse | Select-Object FullName, Length | Format-Table
