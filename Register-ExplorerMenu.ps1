<#
.SYNOPSIS
    Adds the Explorer menu of a built File Converter for the current user, without the installer or administrator rights.

.DESCRIPTION
    Registers FileConverterExtension.dll in HKEY_CURRENT_USER\Software\Classes. The menu of an installed File Converter is not
    affected. Explorer keeps the dll open once the menu has been shown: restart Explorer before building again.

.PARAMETER Configuration
    Debug or Release.

.PARAMETER Remove
    Remove the menu.

.EXAMPLE
    .\Register-ExplorerMenu.ps1

.EXAMPLE
    .\Register-ExplorerMenu.ps1 -Remove
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string] $Configuration = 'Debug',
    [switch] $Remove
)

$ErrorActionPreference = 'Stop'

$className = 'FileConverterExtension.FileConverterExtension'
$source = Get-Content (Join-Path $PSScriptRoot 'Application\FileConverterExtension\FileConverterExtension.cs') -Raw
$clsid = '{' + [regex]::Match($source, 'Guid\("([0-9A-F-]{36})"\)').Groups[1].Value + '}'

# The .NET registry classes are used because '*' is a wildcard for the PowerShell ones.
$classes = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey('Software\Classes')
$classPath = "CLSID\$clsid"
$handlerPath = '*\shellex\ContextMenuHandlers\FileConverter.AnyFormat'

if ($Remove) {
    $classes.DeleteSubKeyTree($classPath, $false)
    $classes.DeleteSubKeyTree($handlerPath, $false)
    $message = 'The Explorer menu is removed.'
}
else {
    $library = Join-Path $PSScriptRoot "Application\FileConverter\bin\x64\$Configuration\FileConverterExtension.dll"
    if (-not (Test-Path $library)) {
        throw "$library not found. Run Build.ps1 first."
    }

    $assemblyName = [Reflection.AssemblyName]::GetAssemblyName($library)

    $classKey = $classes.CreateSubKey($classPath)
    $classKey.SetValue('', $className)
    foreach ($path in 'InprocServer32', "InprocServer32\$($assemblyName.Version)") {
        $serverKey = $classKey.CreateSubKey($path)
        $serverKey.SetValue('Assembly', $assemblyName.FullName)
        $serverKey.SetValue('Class', $className)
        $serverKey.SetValue('RuntimeVersion', 'v4.0.30319')
        # .NET doesn't decode the escaped characters of this address: it must keep its spaces.
        $serverKey.SetValue('CodeBase', 'file:///' + $library.Replace('\', '/'))
    }

    $serverKey = $classKey.CreateSubKey('InprocServer32')
    $serverKey.SetValue('', 'mscoree.dll')
    $serverKey.SetValue('ThreadingModel', 'Both')

    $classes.CreateSubKey($handlerPath).SetValue('', $clsid)
    $message = "The Explorer menu is registered for $library."
}

# Tell Explorer that the file associations changed.
$shell = Add-Type -PassThru -Namespace FileConverter -Name Shell -MemberDefinition '[DllImport("shell32.dll")] public static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);'
$shell::SHChangeNotify(0x08000000, 0, [IntPtr]::Zero, [IntPtr]::Zero)

Write-Host $message
