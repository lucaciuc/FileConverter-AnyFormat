; Inno Setup script, compiled by Build.ps1 -Installer.
;
; The files are in a .bin file next to the setup program: Windows checks the whole program before it asks for administrator
; rights, which takes time when it weighs more than a gigabyte.

#ifndef BinDirectory
  #define BinDirectory "..\Application\FileConverter\bin\x64\Release"
#endif

#define Name "File Converter (any format)"
#define Executable "FileConverter.exe"
#define ExtensionVersion GetVersionNumbersString(BinDirectory + "\FileConverterExtension.dll")
#define ExtensionAssembly "FileConverterExtension, Version=" + ExtensionVersion + ", Culture=neutral, PublicKeyToken=15400b1c4b948c8a"
#define ExtensionClass "FileConverterExtension.FileConverterExtension"
; The Guid attribute of FileConverterExtension.cs.
#define ExtensionGuid "{FFB4211D-8736-49EF-8EA3-4333FA9FCA02}"
#define ExtensionKey "Software\Classes\CLSID\" + ExtensionGuid
; The same for the sections of the script, where { is escaped.
#define ExtensionSubkey "Software\Classes\CLSID\{" + ExtensionGuid
#define MenuKey "Software\Classes\*\shellex\ContextMenuHandlers\FileConverter.AnyFormat"
#define MsiUpgradeCode "{00851412-624D-4A5F-9967-3A69453CD30F}"

[Setup]
; A separate product, which can be installed next to the original File Converter.
AppId={{6A0B7C52-0E0B-4B7E-9C55-5B6C2F1D8E47}
AppName={#Name}
AppVersion={#GetVersionNumbersString(BinDirectory + "\" + Executable)}
AppPublisher=Based on File Converter by Adrien Allard
; Not the folder of the MSI versions: Windows may delete some of their files at the next restart.
DefaultDirName={autopf}\File Converter Any Format
DefaultGroupName={#Name}
DisableProgramGroupPage=yes
LicenseFile=License.rtf
SetupIconFile=..\Resources\Icons\ApplicationIcon.ico
UninstallDisplayIcon={app}\{#Executable}
WizardStyle=modern

ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
; /CURRENTUSER installs for the current user only, without administrator rights.
PrivilegesRequiredOverridesAllowed=commandline
ChangesAssociations=yes
; The files that Explorer uses are renamed instead (see the code).
CloseApplications=no

OutputDir=bin
OutputBaseFilename=FileConverter-AnyFormat-setup
DiskSpanning=yes
DiskSliceSize=max
Compression=lzma2/max
LZMAUseSeparateProcess=yes
LZMANumBlockThreads=6
SolidCompression=yes

[InstallDelete]
Type: files; Name: "{app}\*.old"
; The programs can have other files in this version.
Type: filesandordirs; Name: "{app}\Tools"

[UninstallDelete]
; The programs can write files in their folder.
Type: filesandordirs; Name: "{app}\Tools"

[Files]
Source: "{#BinDirectory}\*"; DestDir: "{app}"; Excludes: "\*.pdb,\Magick.Native-Q16-arm64.dll,\Magick.Native-Q16-x86.dll"; Flags: recursesubdirs ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#Name}"; Filename: "{app}\{#Executable}"; Comment: "Convert and compress everything in 2 clicks!"
Name: "{group}\{#Name} Settings"; Filename: "{app}\{#Executable}"; Parameters: "--settings"; Comment: "Configure the conversion and compression presets"

[Registry]
; The Explorer menu: a .NET class, registered like RegAsm does.
Root: HKA; Subkey: "{#ExtensionSubkey}"; ValueType: string; ValueData: "{#ExtensionClass}"; Flags: uninsdeletekey
#sub RegisterClass
Root: HKA; Subkey: "{#ExtensionSubkey}\{#Path}"; ValueType: string; ValueName: "Assembly"; ValueData: "{#ExtensionAssembly}"
Root: HKA; Subkey: "{#ExtensionSubkey}\{#Path}"; ValueType: string; ValueName: "Class"; ValueData: "{#ExtensionClass}"
Root: HKA; Subkey: "{#ExtensionSubkey}\{#Path}"; ValueType: string; ValueName: "RuntimeVersion"; ValueData: "v4.0.30319"
Root: HKA; Subkey: "{#ExtensionSubkey}\{#Path}"; ValueType: string; ValueName: "CodeBase"; ValueData: "{code:GetExtensionUrl}"
#endsub
#define Path "InprocServer32"
#expr RegisterClass
#define Path "InprocServer32\" + ExtensionVersion
#expr RegisterClass
Root: HKA; Subkey: "{#ExtensionSubkey}\InprocServer32"; ValueType: string; ValueData: "mscoree.dll"
Root: HKA; Subkey: "{#ExtensionSubkey}\InprocServer32"; ValueType: string; ValueName: "ThreadingModel"; ValueData: "Both"
Root: HKA; Subkey: "{#MenuKey}"; ValueType: string; ValueData: "{{#ExtensionGuid}"; Flags: uninsdeletekey

[Run]
Filename: "{app}\{#Executable}"; Parameters: "--settings"; Description: "Open the settings"; Flags: postinstall nowait skipifsilent unchecked

[Code]
const
  ExtensionFiles = 'FileConverterExtension.dll|SharpShell.dll';

function MsiEnumRelatedProducts(UpgradeCode: String; Reserved, Index: DWORD; ProductCode: String): UINT;
  external 'MsiEnumRelatedProductsW@msi.dll stdcall delayload setuponly';

function GetExtensionUrl(Param: String): String;
begin
  Result := ExpandConstant('{app}\FileConverterExtension.dll');
  // .NET doesn't decode the escaped characters of this address: it must keep its spaces.
  StringChangeEx(Result, '\', '/', True);
  Result := 'file:///' + Result;
end;

function InitializeSetup(): Boolean;
var
  IsInstalled: Cardinal;
begin
  Result := False;
  if not IsDotNetInstalled(net48, 0) then
    SuppressibleMsgBox('This application requires .NET Framework 4.8. Please install it then run this setup again.', mbError, MB_OK, IDOK)
  // Ghostscript, LibreOffice, Poppler and Assimp need it.
  else if not RegQueryDWordValue(HKLM64, 'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64', 'Installed', IsInstalled) or (IsInstalled = 0) then
    SuppressibleMsgBox('This application requires the Microsoft Visual C++ Redistributable (x64). Please install it from https://aka.ms/vs/17/release/vc_redist.x64.exe then run this setup again.', mbError, MB_OK, IDOK)
  else
    Result := True;
end;

// Explorer keeps the files of the menu open until it restarts. They can't be replaced or deleted, but they can be renamed.
procedure MoveExtensionFiles(const DestinationPrefix: String);
var
  Files: TStringList;
  Path: String;
  I: Integer;
begin
  Files := TStringList.Create;
  try
    Files.Delimiter := '|';
    Files.DelimitedText := ExtensionFiles;
    for I := 0 to Files.Count - 1 do
    begin
      Path := ExpandConstant('{app}\') + Files[I];
      if FileExists(Path) and not DeleteFile(Path) then
        if not RenameFile(Path, DestinationPrefix + Files[I] + GetDateTimeString('.yyyymmddhhnnss', #0, #0) + '.old') then
          Log('Can''t rename ' + Path);
    end;
  finally
    Files.Free;
  end;
end;

function RemoveMsiVersion(): String;
var
  ProductCode: String;
  ResultCode: Integer;
begin
  Result := '';
  SetLength(ProductCode, 39);
  while (Result = '') and (MsiEnumRelatedProducts('{#MsiUpgradeCode}', 0, 0, ProductCode) = 0) do
  begin
    ProductCode := Copy(ProductCode, 1, 38);
    Log('Uninstall ' + ProductCode);
    if not Exec(ExpandConstant('{sys}\msiexec.exe'), '/x ' + ProductCode + ' /qn /norestart', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) or ((ResultCode <> 0) and (ResultCode <> 3010)) then
      Result := 'The previous version can''t be uninstalled (error ' + IntToStr(ResultCode) + '). Please uninstall it from the Windows settings then run this setup again.';
    SetLength(ProductCode, 39);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if IsAdminInstallMode then
  begin
    WizardForm.PreparingLabel.Caption := 'Removing the previous version. This can take a few minutes...';
    WizardForm.PreparingLabel.Visible := True;
    WizardForm.Refresh;
    Result := RemoveMsiVersion();
  end;

  if Result = '' then
    MoveExtensionFiles(ExpandConstant('{app}\'));
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
begin
  if CurStep <> ssPostInstall then
    Exit;

  // The menu registered for the user by Register-ExplorerMenu.ps1 would hide the installed one.
  if IsAdminInstallMode then
  begin
    ExecAsOriginalUser(ExpandConstant('{sys}\reg.exe'), 'delete "HKCU\{#ExtensionKey}" /f', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    ExecAsOriginalUser(ExpandConstant('{sys}\reg.exe'), 'delete "HKCU\{#MenuKey}" /f', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  end;

  // Add the new default presets to the settings of the user.
  if not ExecAsOriginalUser(ExpandConstant('{app}\{#Executable}'), '--post-install-init', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) or (ResultCode <> 0) then
    Log('Can''t initialize the settings: ' + IntToStr(ResultCode));
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  FoundFile: TFindRec;
begin
  if CurUninstallStep <> usUninstall then
    Exit;

  MoveExtensionFiles(ExpandConstant('{%TEMP}\'));

  // The files that previous updates renamed.
  if FindFirst(ExpandConstant('{app}\*.old'), FoundFile) then
  try
    repeat
      if not DeleteFile(ExpandConstant('{app}\') + FoundFile.Name) then
        RenameFile(ExpandConstant('{app}\') + FoundFile.Name, ExpandConstant('{%TEMP}\') + FoundFile.Name);
    until not FindNext(FoundFile);
  finally
    FindClose(FoundFile);
  end;
end;
