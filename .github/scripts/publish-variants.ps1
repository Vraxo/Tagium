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

# Publish the GUI and CLI into the same folder. The CLI assembly is named tagium-cli, so
# its executable and deps.json do not collide with Tagium.exe on case-insensitive Windows,
# and shared native libraries are stored once.
Invoke-TagiumPublish -Project "src/Tagium.Photino.Blazor" -SelfContained $true -OutputPath $standalone
Invoke-TagiumPublish -Project "src/Tagium.Cli" -SelfContained $true -OutputPath $standalone
Invoke-TagiumPublish -Project "src/Tagium.Photino.Blazor" -SelfContained $false -OutputPath $frameworkDependent
Invoke-TagiumPublish -Project "src/Tagium.Cli" -SelfContained $false -OutputPath $frameworkDependent

$variants = @(
    [pscustomobject]@{ Name = "Self-contained"; Path = $standalone },
    [pscustomobject]@{ Name = "Framework-dependent"; Path = $frameworkDependent }
)
foreach ($variant in $variants) {
    foreach ($requiredPath in @("Tagium.exe", "wwwroot/index.html", "tagium-cli.exe")) {
        $path = Join-Path $variant.Path $requiredPath
        if (-not (Test-Path $path)) {
            throw "$($variant.Name) publish did not produce $requiredPath"
        }
    }
}

Get-ChildItem $OutputDirectory -Recurse | Select-Object FullName, Length | Format-Table
