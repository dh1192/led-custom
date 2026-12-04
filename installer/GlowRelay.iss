[Setup]
AppId=GlowRelay.Desktop.Setup
AppName=GlowRelay
AppVersion=1.5.0
AppPublisher=GlowRelay
DefaultDirName={localappdata}\Programs\GlowRelay Desktop
DisableDirPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=..
OutputBaseFilename=GlowRelay-Setup
SetupIconFile=..\assets\GlowRelay.ico
UninstallDisplayIcon={app}\GlowRelay.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
DisableProgramGroupPage=yes

[Files]
Source: "..\GlowRelay.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\assets\GlowRelay.png"; DestDir: "{app}\assets"; Flags: ignoreversion
Source: "..\build\GlowRelay.SetupIdentity.msix"; DestDir: "{app}"; DestName: "GlowRelay.Identity.msix"; Flags: ignoreversion
Source: "..\build\GlowRelay.Identity.cer"; DestDir: "{app}"; Flags: ignoreversion
Source: "Register-Lighting.ps1"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\GlowRelay Desktop"; Filename: "{app}\GlowRelay.exe"
Name: "{autodesktop}\GlowRelay"; Filename: "{app}\GlowRelay.exe"; WorkingDir: "{app}"

[Run]
Filename: "{app}\GlowRelay.exe"; Description: "Open GlowRelay"; Flags: postinstall nowait skipifsilent

[UninstallRun]
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File ""{app}\Register-Lighting.ps1"" -Uninstall"; Flags: runhidden waituntilterminated; Check: SupportsAmbientLighting; RunOnceId: UnregisterLighting
Filename: "{app}\GlowRelay.exe"; Parameters: "--unregister-startup"; Flags: runhidden waituntilterminated; RunOnceId: UnregisterStartup

[Code]
var RegistrationFailed: Boolean;

function SupportsAmbientLighting(): Boolean;
var Version: TWindowsVersion;
begin
  GetWindowsVersionEx(Version);
  Result := Version.Build >= 22621;
end;

function GetCustomSetupExitCode: Integer;
begin
  if RegistrationFailed then Result := 1 else Result := 0;
end;

function OpenEvent(Access: LongWord; Inherit: Boolean; Name: String): THandle;
  external 'OpenEventW@kernel32.dll stdcall';
function CloseHandle(Handle: THandle): Boolean;
  external 'CloseHandle@kernel32.dll stdcall';

function PrepareToInstall(var NeedsRestart: Boolean): String;
var H: THandle;
begin
  H := OpenEvent($00100000, False, 'Local\GlowRelay.ShowWindow');
  if H <> 0 then begin
    CloseHandle(H);
    Result := 'Chọn Thoát GlowRelay trong khay hệ thống rồi nhấn để tiếp tục cài đặt.';
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var Code: Integer;
begin
  if (CurStep <> ssPostInstall) or not SupportsAmbientLighting() then Exit;
  if not ExecAndLogOutput(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
    '-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "' + ExpandConstant('{app}\Register-Lighting.ps1') + '"',
    '', SW_HIDE, ewWaitUntilTerminated, Code, nil) or (Code <> 0) then begin
    RegistrationFailed := True;
    SuppressibleMsgBox('Windows chưa đăng ký được quyền LED nền cho GlowRelay. Mã lỗi ' + IntToStr(Code), mbError, MB_OK, IDOK);
    Abort;
  end;
end;

procedure VerifyFile(Name, Expected: String);
begin
  ExtractTemporaryFile(Name);
  if CompareText(GetSHA256OfFile(ExpandConstant('{tmp}\') + Name), Expected) <> 0 then
    RaiseException('Payload mismatch: ' + Name);
end;

function VerifyRequested(): Boolean;
var I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), '/VERIFYPAYLOAD') = 0 then Result := True;
end;

function InitializeSetup(): Boolean;
begin
  Result := True;
  if VerifyRequested() then begin
    VerifyFile('GlowRelay.exe', '{#GetSHA256OfFile("..\GlowRelay.exe")}');
    VerifyFile('GlowRelay.png', '{#GetSHA256OfFile("..\assets\GlowRelay.png")}');
    VerifyFile('GlowRelay.Identity.msix', '{#GetSHA256OfFile("..\build\GlowRelay.SetupIdentity.msix")}');
    VerifyFile('GlowRelay.Identity.cer', '{#GetSHA256OfFile("..\build\GlowRelay.Identity.cer")}');
    VerifyFile('Register-Lighting.ps1', '{#GetSHA256OfFile("Register-Lighting.ps1")}');
    Log('GlowRelay payload verified');
    Result := False;
  end;
end;
