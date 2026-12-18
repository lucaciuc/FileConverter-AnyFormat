<#
.SYNOPSIS
    Builds File Converter without Visual Studio, with a portable .NET SDK.

.DESCRIPTION
    Uses the MSBuild of any .NET SDK folder (nothing to install: an extracted SDK zip works), the .NET Framework 4.8
    reference assemblies from nuget.org, and Build.Portable.targets for the parts of Visual Studio's MSBuild that the
    .NET SDK leaves out. NuGet packages and SDK caches go to %TEMP%\fc-tools\build-env: nothing is written to the user
    profile.

    Run Middleware\Fetch-Tools.ps1 once before: the build copies the bundled programs next to FileConverter.exe.

.PARAMETER DotnetPath
    dotnet.exe of a .NET SDK. Defaults to $env:FC_DOTNET, then to dotnet on the PATH.

.PARAMETER Configuration
    Debug or Release.

.PARAMETER Installer
    Also build the setup program (Installer\bin\FileConverter-AnyFormat-setup.exe and .bin) with Inno Setup, which is
    downloaded from nuget.org the first time.

.EXAMPLE
    .\Build.ps1 -DotnetPath C:\Tools\dotnet\dotnet.exe

.EXAMPLE
    .\Build.ps1 -Configuration Release -Installer
#>
[CmdletBinding()]
param(
    [string] $DotnetPath = $env:FC_DOTNET,
    [ValidateSet('Debug', 'Release')]
    [string] $Configuration = 'Debug',
    [switch] $Installer
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
Add-Type -AssemblyName System.IO.Compression.FileSystem

if (-not $DotnetPath) {
    $command = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($command) {
        $DotnetPath = $command.Source
    }
}

if (-not $DotnetPath -or -not (Test-Path $DotnetPath)) {
    throw 'No .NET SDK found. Pass -DotnetPath <path to dotnet.exe> or set FC_DOTNET.'
}

$dotnetRoot = Split-Path (Resolve-Path $DotnetPath).Path -Parent
$repository = $PSScriptRoot

if (-not (Test-Path (Join-Path $repository 'Middleware\Tools\ffmpeg\bin\ffmpeg.exe'))) {
    throw 'The bundled programs are missing. Run Middleware\Fetch-Tools.ps1 first.'
}

$work = Join-Path ([IO.Path]::GetTempPath()) 'fc-tools'
$buildEnvironment = Join-Path $work 'build-env'

# Some bundled programs (LibreOffice) have folder trees deep enough to exceed the Windows path length limit when the
# repository is in a deep folder: build through a short junction to it.
$source = $repository
if ($repository.Length -gt 80) {
    $source = Join-Path $work 'src'
    $current = Get-Item $source -ErrorAction SilentlyContinue
    if ($current -and ($current.Target -join '') -ne $repository) {
        cmd /c rmdir "$source" | Out-Null
        $current = $null
    }

    if (-not $current) {
        New-Item -ItemType Directory -Force -Path $work | Out-Null
        cmd /c mklink /J "$source" "$repository" | Out-Null
    }

    Write-Host "Building through $source (short path to $repository)."
}

# The SDK and NuGet work in private folders, for this process only.
$env:DOTNET_ROOT = $dotnetRoot
$env:DOTNET_CLI_HOME = Join-Path $buildEnvironment 'home'
$env:DOTNET_MULTILEVEL_LOOKUP = '0'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:MSBUILDDISABLENODEREUSE = '1'
$env:UseSharedCompilation = 'false'
$env:NUGET_PACKAGES = Join-Path $buildEnvironment 'nuget\packages'
$env:NUGET_HTTP_CACHE_PATH = Join-Path $buildEnvironment 'nuget\http-cache'

# .NET Framework 4.8 reference assemblies (what Visual Studio's targeting pack provides).
$referencesPackage = 'microsoft.netframework.referenceassemblies.net48.1.0.3.nupkg'
$referencesSha512 = 'XWKgyeNadNcTQaIVvQB8BrdCNrEar6fo/de1OdQRZ9HFy0jcBSaM8IV5q64ZampsSnC8AlTsACaGZUuoFw41RA=='
$referencesRoot = Join-Path $buildEnvironment 'refs\net48'
if (-not (Test-Path (Join-Path $referencesRoot 'build\.NETFramework\v4.8\mscorlib.dll'))) {
    New-Item -ItemType Directory -Force -Path $referencesRoot | Out-Null
    $package = Join-Path $buildEnvironment "refs\$referencesPackage"
    Write-Host 'Downloading the .NET Framework 4.8 reference assemblies.'
    (New-Object Net.WebClient).DownloadFile("https://api.nuget.org/v3-flatcontainer/microsoft.netframework.referenceassemblies.net48/1.0.3/$referencesPackage", $package)
    $sha512 = [Convert]::ToBase64String([Security.Cryptography.SHA512]::Create().ComputeHash([IO.File]::ReadAllBytes($package)))
    if ($sha512 -ne $referencesSha512) {
        Remove-Item $package
        throw "The reference assemblies package does not match its nuget.org hash."
    }

    [IO.Compression.ZipFile]::ExtractToDirectory($package, $referencesRoot)
}

$references = Join-Path $referencesRoot 'build'

$project = Join-Path $source 'Application\FileConverter\FileConverter.csproj'

$arguments = @(
    'msbuild', $project, '-restore', '-nologo', '-verbosity:minimal',
    "-property:Configuration=$Configuration",
    '-property:Platform=x64',
    "-property:SolutionDir=$source\",
    "-property:TargetFrameworkRootPath=$references\",
    "-property:FrameworkPathOverride=$references\.NETFramework\v4.8\",
    "-property:CustomAfterMicrosoftCommonTargets=$source\Build.Portable.targets"
)

& $DotnetPath @arguments
if ($LASTEXITCODE -ne 0) {
    throw "Build failed (exit code $LASTEXITCODE)."
}

Write-Host ''
Write-Host "Application: $(Join-Path $repository "Application\FileConverter\bin\x64\$Configuration\FileConverter.exe")"

if ($Installer) {
    $innoSetupVersion = '6.7.3'
    $innoSetupSha512 = 'rdSE25v0Im6KKD2sH275qceul818uExubvAWG4BbHHuEAwnknapphEuwqOV77F3JunurFXF9vSfZJp7wkuBUxA=='
    $innoSetupRoot = Join-Path $buildEnvironment "innosetup-$innoSetupVersion"
    $compiler = Join-Path $innoSetupRoot 'tools\ISCC.exe'
    if (-not (Test-Path $compiler)) {
        $package = Join-Path $buildEnvironment "tools.innosetup.$innoSetupVersion.nupkg"
        Write-Host "Downloading Inno Setup $innoSetupVersion."
        (New-Object Net.WebClient).DownloadFile("https://api.nuget.org/v3-flatcontainer/tools.innosetup/$innoSetupVersion/tools.innosetup.$innoSetupVersion.nupkg", $package)
        $sha512 = [Convert]::ToBase64String([Security.Cryptography.SHA512]::Create().ComputeHash([IO.File]::ReadAllBytes($package)))
        if ($sha512 -ne $innoSetupSha512) {
            Remove-Item $package
            throw 'The Inno Setup package does not match its recorded hash.'
        }

        [IO.Compression.ZipFile]::ExtractToDirectory($package, $innoSetupRoot)
    }

    Write-Host 'Compressing the setup program. This takes several minutes.'
    & $compiler /Qp "/DBinDirectory=$source\Application\FileConverter\bin\x64\$Configuration" (Join-Path $source 'Installer\Setup.iss')
    if ($LASTEXITCODE -ne 0) {
        throw "Inno Setup failed (exit code $LASTEXITCODE)."
    }

    Write-Host "Installer:   $(Join-Path $repository 'Installer\bin\FileConverter-AnyFormat-setup.exe') (keep the .bin file next to it)"
}
