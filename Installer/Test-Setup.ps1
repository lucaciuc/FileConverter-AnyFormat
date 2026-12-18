<#
.SYNOPSIS
    Installs the setup program, converts a few files, then uninstalls it.

.DESCRIPTION
    Run by the release workflow before a version is published. By default, it installs for the current user in a temporary
    folder, without administrator rights. Fails if the Explorer menu can't be loaded, if a conversion fails, or if something is left after the uninstallation.

.PARAMETER Setup
    The setup program. Defaults to the one that Build.ps1 -Installer creates.

.PARAMETER AllUsers
    Install in Program Files for all the users, like most people do. Needs administrator rights.

.EXAMPLE
    .\Installer\Test-Setup.ps1
#>
[CmdletBinding()]
param(
    [string] $Setup,
    [switch] $AllUsers
)

$ErrorActionPreference = 'Stop'

if (-not $Setup) {
    $Setup = Join-Path $PSScriptRoot 'bin\FileConverter-AnyFormat-setup.exe'
}

# GetFullPath replaces the short names (RUNNER~1) that the temporary folder can have.
$root = Join-Path ([IO.Path]::GetFullPath([IO.Path]::GetTempPath())) "fc-test-$PID"
if ($AllUsers) {
    $application = Join-Path $env:ProgramFiles 'File Converter Any Format'
    $registry = [Microsoft.Win32.Registry]::LocalMachine
    $options = '/ALLUSERS'
}
else {
    $application = Join-Path $root 'File Converter'
    $registry = [Microsoft.Win32.Registry]::CurrentUser
    $options = "/CURRENTUSER `"/DIR=$application`""
}

$samples = Join-Path $root 'samples'
$classKey = 'Software\Classes\CLSID\{FFB4211D-8736-49EF-8EA3-4333FA9FCA02}'
$script:failures = 0

function Write-Result([bool] $success, [string] $message) {
    if ($success) {
        Write-Host "ok    $message"
    }
    else {
        Write-Host "FAIL  $message" -ForegroundColor Red
        $script:failures++
    }
}

function New-Samples {
    New-Item -ItemType Directory -Force -Path $samples | Out-Null
    [IO.File]::WriteAllText("$samples\text.txt", "The weather is beautiful today.`r`nWe are going to the garden.`r`n")
    [IO.File]::WriteAllText("$samples\page.md", "# Title`n`nA *short* page.`n")
    [IO.File]::WriteAllText("$samples\table.csv", "Name,Price`nApple,3`nPear,4`n")
    [IO.File]::WriteAllText("$samples\drawing.svg", '<svg xmlns="http://www.w3.org/2000/svg" width="64" height="64"><circle cx="32" cy="32" r="30" fill="red"/></svg>')
    [IO.File]::WriteAllText("$samples\model.obj", "v 0 0 0`nv 1 0 0`nv 0 1 0`nv 0 0 1`nf 1 3 2`nf 1 2 4`nf 1 4 3`nf 2 3 4`n")
    [IO.File]::WriteAllBytes("$samples\unknown.bin", [byte[]](0..255))

    Add-Type -AssemblyName System.Drawing
    $picture = New-Object Drawing.Bitmap 900, 200
    $graphics = [Drawing.Graphics]::FromImage($picture)
    $graphics.Clear([Drawing.Color]::White)
    $graphics.DrawString('Hello from the garden', (New-Object Drawing.Font 'Arial', 48), [Drawing.Brushes]::Black, 40, 50)
    $graphics.Dispose()
    $picture.Save("$samples\picture.png")
    $picture.Dispose()
}

function Test-Conversion([string] $inputName, [string] $format, [string] $expectedText) {
    $output = Join-Path $samples "$([IO.Path]::GetFileNameWithoutExtension($inputName)).$format"
    $process = Start-Process -FilePath "$application\FileConverter.exe" -ArgumentList "--output-format $format `"$samples\$inputName`"" -PassThru
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $length = -1
    while ($timer.Elapsed.TotalSeconds -lt 180) {
        # The file is complete when its size no longer changes.
        Start-Sleep -Seconds 1
        $file = Get-Item -LiteralPath $output -ErrorAction SilentlyContinue
        if ($file -and $file.Length -gt 0 -and $file.Length -eq $length) {
            break
        }

        $length = if ($file) { $file.Length } else { -1 }
    }

    if (-not $process.HasExited) {
        Stop-Process -Id $process.Id -Force
        $process.WaitForExit()
    }

    $success = $length -gt 0
    if ($success -and $expectedText) {
        $success = (Get-Content -LiteralPath $output -Raw) -match $expectedText
    }

    Write-Result $success "$inputName -> $format ($length bytes, $([int]$timer.Elapsed.TotalSeconds) s)"
    if (-not $success) {
        Get-ChildItem (Join-Path $env:LOCALAPPDATA 'FileConverter.AnyFormat') -Directory -Filter 'Diagnostics-*' | Sort-Object LastWriteTime | Select-Object -Last 1 |
            Get-ChildItem -File | ForEach-Object { Get-Content $_.FullName -Tail 15 } | Write-Host
    }
}

if ($registry.OpenSubKey($classKey)) {
    throw 'An Explorer menu is already registered. Remove it first (Register-ExplorerMenu.ps1 -Remove, or uninstall the application).'
}

try {
    New-Samples

    $timer = [Diagnostics.Stopwatch]::StartNew()
    $process = Start-Process -FilePath $Setup -ArgumentList "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART $options `"/LOG=$root\setup.log`"" -PassThru -Wait
    Write-Result ($process.ExitCode -eq 0 -and (Test-Path "$application\FileConverter.exe")) "installation ($([int]$timer.Elapsed.TotalSeconds) s, exit code $($process.ExitCode))"

    # Load the menu like Explorer does, in another process that will release the files.
    $location = powershell -NoProfile -STA -Command "try { [Activator]::CreateInstance([Type]::GetTypeFromCLSID('{FFB4211D-8736-49EF-8EA3-4333FA9FCA02}')).GetType().Assembly.Location } catch { `$_.Exception.Message }"
    Write-Result ("$location" -eq "$application\FileConverterExtension.dll") "Explorer menu ($location)"

    Test-Conversion 'text.txt' 'docx'
    Test-Conversion 'text.txt' 'mp3'
    Copy-Item "$samples\text.mp3" "$samples\speech.mp3" -ErrorAction SilentlyContinue
    Test-Conversion 'speech.mp3' 'txt' 'garden'
    Test-Conversion 'picture.png' 'txt' 'garden'
    Test-Conversion 'picture.png' 'pdf'
    Test-Conversion 'page.md' 'epub'
    Test-Conversion 'table.csv' 'xlsx'
    Test-Conversion 'drawing.svg' 'png'
    Test-Conversion 'model.obj' 'png'
    Test-Conversion 'unknown.bin' 'mp4'
    Test-Conversion 'unknown.bin' 'zip'

    # A conversion that has just been interrupted can still use the files for a moment.
    $users = { @(Get-Process | Where-Object { $_.Path -like "$application\*" }) }
    $timer.Restart()
    while ((& $users).Count -gt 0 -and $timer.Elapsed.TotalSeconds -lt 20) {
        Start-Sleep -Seconds 1
    }

    $remaining = & $users
    Write-Result ($remaining.Count -eq 0) "no program left running ($(($remaining | ForEach-Object { $_.Name }) -join ', '))"
    $remaining | Stop-Process -Force -ErrorAction SilentlyContinue

    $process = Start-Process -FilePath "$application\unins000.exe" -ArgumentList '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -PassThru -Wait
    $timer.Restart()
    while ((Test-Path "$application\unins000.exe") -and $timer.Elapsed.TotalSeconds -lt 120) {
        Start-Sleep -Seconds 1
    }

    $files = @(Get-ChildItem $application -Recurse -File -ErrorAction SilentlyContinue)
    $isRegistered = $null -ne $registry.OpenSubKey($classKey)
    Write-Result ($files.Count -eq 0 -and -not $isRegistered) "uninstallation ($($files.Count) files left, menu registered: $isRegistered)"
    $files | Select-Object -First 50 | ForEach-Object { Write-Host "        $($_.FullName.Substring($application.Length + 1)) ($($_.Length) bytes, created $($_.CreationTime.ToString('HH:mm:ss')))" }
}
finally {
    if (Test-Path -LiteralPath $root) {
        Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
    }
}

if ($script:failures -gt 0) {
    throw "$($script:failures) test(s) failed."
}

Write-Host 'The setup program works.'
