param(
    [Parameter(Mandatory = $true)]
    [string]$Version,

    [Parameter(Mandatory = $true)]
    [string]$PublishDirectory,

    [Parameter(Mandatory = $true)]
    [string]$ArtifactDirectory
)

$ErrorActionPreference = "Stop"
if ($Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.\-]+)?$') {
    throw "Not a semver version: $Version"
}

$standaloneName = "tagium-$Version-win-x64"
$frameworkDependentName = "$standaloneName-framework-dependent"
$standaloneDirectory = Join-Path $PublishDirectory "self-contained"
$frameworkDependentDirectory = Join-Path $PublishDirectory "framework-dependent"
New-Item -ItemType Directory -Force -Path $ArtifactDirectory | Out-Null

$archives = @(
    [pscustomobject]@{
        Name = $standaloneName
        PublishDirectory = $standaloneDirectory
    },
    [pscustomobject]@{
        Name = $frameworkDependentName
        PublishDirectory = $frameworkDependentDirectory
    }
)

foreach ($archive in $archives) {
    if (-not (Test-Path $archive.PublishDirectory)) {
        throw "Publish output not found: $($archive.PublishDirectory)"
    }

    $zipPath = Join-Path $ArtifactDirectory "$($archive.Name).zip"
    Compress-Archive -Path (Join-Path $archive.PublishDirectory "*") -DestinationPath $zipPath -Force
    $hash = (Get-FileHash $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -Path "${zipPath}.sha256" -Value $hash -NoNewline
}

Get-ChildItem $ArtifactDirectory -Filter "tagium-$Version-win-x64*.zip" |
    Select-Object Name, Length | Format-Table

if ($env:GITHUB_OUTPUT) {
    "name=$standaloneName" >> $env:GITHUB_OUTPUT
    "fdd_name=$frameworkDependentName" >> $env:GITHUB_OUTPUT
}
