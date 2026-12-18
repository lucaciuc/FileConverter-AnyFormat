<#
.SYNOPSIS
    Downloads the third-party programs bundled with File Converter.

.DESCRIPTION
    Reads Tools.xml (next to this script), then for each tool:
      1. downloads it (downloads are cached and reused on later runs),
      2. checks its SHA-256 against Tools.xml,
      3. unpacks it in a temporary folder, without running any installer,
      4. copies the files to keep into Middleware\Tools\<Id>.
    Tools that are already up to date are skipped.
    Finally writes Middleware\Tools\THIRD-PARTY-NOTICES.md.

    The tools are not committed to git: several are larger than GitHub's 100 MB file limit.

.PARAMETER Only
    Ids of the tools to fetch (see Tools.xml). Defaults to every tool.

.PARAMETER Force
    Unpack the tools again even if they are up to date.

.PARAMETER Pin
    Record the SHA-256 of downloads that have none yet in Tools.xml (trust on first use).

.PARAMETER CacheDir
    Where downloads are kept between runs. Defaults to %TEMP%\fc-tools\cache.

.EXAMPLE
    .\Middleware\Fetch-Tools.ps1

.EXAMPLE
    .\Middleware\Fetch-Tools.ps1 -Only ffmpeg,pandoc -Force
#>
[CmdletBinding()]
param(
    [string[]] $Only,
    [switch] $Force,
    [switch] $Pin,
    [string] $CacheDir = (Join-Path ([IO.Path]::GetTempPath()) 'fc-tools\cache')
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$manifestPath = Join-Path $PSScriptRoot 'Tools.xml'
$toolsRoot = Join-Path $PSScriptRoot 'Tools'

# Tools are unpacked in a short path first: msiexec does not support long paths, and some tools (LibreOffice, calibre)
# have deep folder trees. robocopy, which supports long paths, then copies them into the repository.
$stagingRoot = Join-Path ([IO.Path]::GetTempPath()) 'fc-tools\staging'

$manifest = New-Object System.Xml.XmlDocument
$manifest.PreserveWhitespace = $true
$manifest.Load($manifestPath)
$script:manifestChanged = $false

function Get-Paths([System.Xml.XmlElement] $tool, [string] $elementName) {
    return @($tool.SelectNodes($elementName) | ForEach-Object { $_.GetAttribute('Path') })
}

function Get-Sha256([string] $path) {
    return (Get-FileHash -Path $path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Get-SevenZip {
    $sevenZip = Get-ChildItem -Path (Join-Path $toolsRoot '7zip') -Filter 7z.exe -Recurse -File -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $sevenZip) {
        throw '7-Zip is needed to unpack this tool. Fetch the 7zip tool first.'
    }

    return $sevenZip.FullName
}

function Save-Download([string] $id, [System.Xml.XmlElement] $download) {
    $url = $download.GetAttribute('Url')
    $expected = $download.GetAttribute('Sha256').ToLowerInvariant()
    if (-not $expected -and -not $Pin) {
        throw "No SHA-256 recorded for $url. Run again with -Pin to record it (only if you trust the source)."
    }

    $fileName = $download.GetAttribute('SaveAs')
    if (-not $fileName) {
        $fileName = [Uri]::UnescapeDataString([IO.Path]::GetFileName((New-Object Uri $url).AbsolutePath))
    }

    $folder = Join-Path $CacheDir $id
    New-Item -ItemType Directory -Force -Path $folder | Out-Null
    $path = Join-Path $folder $fileName

    if ($expected -and (Test-Path $path) -and (Get-Sha256 $path) -eq $expected) {
        return $path
    }

    Write-Host "    download $url"
    $partial = "$path.part"
    for ($attempt = 1; ; $attempt++) {
        $client = New-Object System.Net.WebClient
        $client.Headers.Add('User-Agent', 'FileConverter-Fetch-Tools')
        try {
            $client.DownloadFile($url, $partial)
            break
        }
        catch {
            if ($attempt -ge 3) {
                throw
            }

            Write-Host "    failed, try again: $($_.Exception.Message)"
            Start-Sleep -Seconds (10 * $attempt)
        }
        finally {
            $client.Dispose()
        }
    }

    $actual = Get-Sha256 $partial
    if (-not $expected) {
        $download.SetAttribute('Sha256', $actual)
        $script:manifestChanged = $true
        Write-Host "    recorded sha256 $actual"
    }
    elseif ($actual -ne $expected) {
        Remove-Item $partial
        throw "SHA-256 mismatch for $url (expected $expected, got $actual)."
    }

    Move-Item -Force $partial $path
    return $path
}

function Expand-Download([string] $file, [string] $type, [string] $destination) {
    New-Item -ItemType Directory -Force -Path $destination | Out-Null

    switch ($type) {
        # .NET cannot read every zip compression method (libjxl's zip uses one it does not support): 7-Zip unpacks zips too.
        { $_ -in 'zip', '7z', 'nsis' } {
            & (Get-SevenZip) x $file "-o$destination" -y -bso0 -bsp0
            if ($LASTEXITCODE -ne 0) {
                throw "7-Zip failed to unpack $file (exit code $LASTEXITCODE)."
            }
        }

        'msi' {
            $log = "$destination.msiexec.log"
            $arguments = @('/a', "`"$file`"", '/qn', "TARGETDIR=`"$destination`"", '/l*', "`"$log`"")
            $process = Start-Process -FilePath msiexec.exe -ArgumentList $arguments -Wait -PassThru
            if ($process.ExitCode -ne 0) {
                throw "msiexec failed to unpack $file (exit code $($process.ExitCode), see $log)."
            }

            # An administrative install leaves a copy of the package next to the files.
            Get-ChildItem -Path $destination -Filter *.msi -File | Remove-Item
        }

        'file' {
            Copy-Item -Path $file -Destination (Join-Path $destination ([IO.Path]::GetFileName($file)))
        }

        default {
            throw "Unknown download type '$type'."
        }
    }
}

function Install-Tool([System.Xml.XmlElement] $tool) {
    $id = $tool.GetAttribute('Id')
    $version = $tool.GetAttribute('Version')
    $destination = Join-Path $toolsRoot $id
    $stamp = Join-Path $CacheDir "$id.stamp"

    if (-not $Force -and (Test-Path $destination) -and (Test-Path $stamp) -and (Get-Content -Path $stamp -Raw -Encoding UTF8) -eq $tool.OuterXml) {
        Write-Host "[$id] $version is up to date."
        return
    }

    Write-Host "[$id] $version"

    $staging = Join-Path $stagingRoot $id
    if (Test-Path $staging) {
        Remove-Item -Recurse -Force $staging
    }

    # Unpack the main download and find the tool folder inside it.
    $downloads = @($tool.SelectNodes('Download'))
    $main = $downloads[0]
    $unpacked = Join-Path $staging 'unpacked'
    Expand-Download (Save-Download $id $main) $main.GetAttribute('Type') $unpacked

    $root = $unpacked
    $rootPattern = $main.GetAttribute('Root')
    if ($rootPattern) {
        $found = @(Get-Item -Path (Join-Path $unpacked $rootPattern) -Force -ErrorAction SilentlyContinue)
        if ($found.Count -ne 1) {
            throw "Root '$rootPattern' matched $($found.Count) folders instead of one."
        }

        $root = $found[0].FullName
    }

    # Keep only the wanted files.
    $result = $root
    $keepPaths = Get-Paths $tool 'Keep'
    if ($keepPaths.Count -gt 0) {
        $result = Join-Path $staging 'kept'
        foreach ($keepPath in $keepPaths) {
            $items = @(Get-Item -Path (Join-Path $root $keepPath) -Force -ErrorAction SilentlyContinue)
            if ($items.Count -eq 0) {
                throw "Keep path '$keepPath' matched nothing."
            }

            foreach ($item in $items) {
                $target = Join-Path $result $item.FullName.Substring($root.Length).TrimStart('\')
                New-Item -ItemType Directory -Force -Path (Split-Path $target -Parent) | Out-Null
                Move-Item -Path $item.FullName -Destination $target
            }
        }
    }

    foreach ($removePath in (Get-Paths $tool 'Remove')) {
        Get-Item -Path (Join-Path $result $removePath) -Force -ErrorAction SilentlyContinue | Remove-Item -Recurse -Force
    }

    # The other downloads (license files for example) go into the tool folder.
    for ($index = 1; $index -lt $downloads.Count; $index++) {
        Expand-Download (Save-Download $id $downloads[$index]) $downloads[$index].GetAttribute('Type') $result
    }

    foreach ($licensePath in (Get-Paths $tool 'License')) {
        if (-not (Test-Path -Path (Join-Path $result $licensePath))) {
            throw "License file '$licensePath' not found."
        }
    }

    $files = @(Get-ChildItem -Path $result -Recurse -File -Force)
    $size = ($files | Measure-Object -Property Length -Sum).Sum

    robocopy $result $destination /MIR /NFL /NDL /NJH /NJS /NC /NS /NP /R:2 /W:1 | Out-Null
    if ($LASTEXITCODE -ge 8) {
        throw "robocopy failed to copy the tool to $destination (exit code $LASTEXITCODE)."
    }

    Remove-Item -Recurse -Force $staging
    Set-Content -Path $stamp -Value $tool.OuterXml -NoNewline -Encoding UTF8
    Write-Host ("    {0:N0} files, {1:N0} MB" -f $files.Count, ($size / 1MB))
}

function Write-Notices {
    $lines = New-Object System.Collections.Generic.List[string]
    $lines.Add('# Third-party programs')
    $lines.Add('')
    $lines.Add('File Converter runs the programs below. Each one is distributed under its own license; the license files are in the program''s folder next to this file.')
    $lines.Add('')
    $lines.Add('| Program | Version | License | License files | Source code |')
    $lines.Add('|---|---|---|---|---|')

    foreach ($tool in $manifest.DocumentElement.SelectNodes('Tool')) {
        $id = $tool.GetAttribute('Id')
        $licenseFiles = (Get-Paths $tool 'License' | ForEach-Object { "$id/" + $_.Replace('\', '/') }) -join ', '
        $lines.Add(('| [{0}]({1}) | {2} | {3} | {4} | {5} |' -f $tool.GetAttribute('Name'), $tool.GetAttribute('Homepage'), $tool.GetAttribute('Version'), $tool.GetAttribute('License'), $licenseFiles, $tool.GetAttribute('Source')))
    }

    New-Item -ItemType Directory -Force -Path $toolsRoot | Out-Null
    Set-Content -Path (Join-Path $toolsRoot 'THIRD-PARTY-NOTICES.md') -Value $lines -Encoding UTF8
}

$tools = @($manifest.DocumentElement.SelectNodes('Tool'))
if ($Only) {
    # 'powershell -File' passes '-Only a,b' as a single string.
    $Only = @($Only | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })

    $knownIds = $tools | ForEach-Object { $_.GetAttribute('Id') }
    $unknownIds = @($Only | Where-Object { $knownIds -notcontains $_ })
    if ($unknownIds.Count -gt 0) {
        throw "Unknown tool id: $($unknownIds -join ', '). Known ids: $($knownIds -join ', ')."
    }

    $tools = @($tools | Where-Object { $Only -contains $_.GetAttribute('Id') })
}

$failedIds = @()
foreach ($tool in $tools) {
    try {
        Install-Tool $tool
    }
    catch {
        $failedIds += $tool.GetAttribute('Id')
        Write-Host "    FAILED: $($_.Exception.Message)" -ForegroundColor Red
    }
}

if ($script:manifestChanged) {
    $manifest.Save($manifestPath)
    Write-Host "Recorded new SHA-256 values in $manifestPath."
}

Write-Notices

if ($failedIds.Count -gt 0) {
    Write-Host "Failed: $($failedIds -join ', ')" -ForegroundColor Red
    exit 1
}
