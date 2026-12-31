#ifdef TestRoot
  #define VstPath TestRoot + "\VST3\GuitarToolkit"
#else
  #define VstPath "{commoncf64}\VST3\GuitarToolkit"
#endif

[Setup]
AppName=Guitar-Toolkit
AppVersion={#ProductVersion}
AppPublisher=SaLiePi
AppPublisherURL=https://github.com/SaLiePi/Guitar-Toolkit
AppSupportURL=https://github.com/SaLiePi/Guitar-Toolkit/issues
AppUpdatesURL=https://github.com/SaLiePi/Guitar-Toolkit/releases
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
#ifdef TestRoot
AppId=GuitarToolkit-InstallerTest
PrivilegesRequired=lowest
DefaultDirName={#TestRoot}\Desktop
CreateUninstallRegKey=no
UsePreviousAppDir=no
#else
AppId={{39B97247-EB4A-4768-B8B0-A8EA43219B22}
PrivilegesRequired=admin
DefaultDirName={autopf}\GuitarToolkit
#endif
DisableDirPage=no
DisableProgramGroupPage=yes
DisableWelcomePage=no
WizardStyle=modern dynamic
SetupIconFile=..\..\GuitarToolkit.Desktop\Assets\GuitarToolkit.ico
UninstallDisplayIcon={app}\GuitarToolkit.ico
WizardImageFile={#Package}\side.png
WizardSmallImageFile={#Package}\badge.png
Compression=lzma2/fast
SolidCompression=yes
OutputDir={#Output}
#ifdef TestRoot
OutputBaseFilename=GuitarToolkit-InstallerTest
#else
OutputBaseFilename=Guitar-Toolkit-Setup-{#ProductVersion}-x64
#endif
VersionInfoVersion={#ProductVersion}
VersionInfoDescription=Guitar-Toolkit Desktop + VST3
CloseApplications=yes
RestartApplications=no
ShowLanguageDialog=auto

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"

[CustomMessages]
ru.Both=Программа и плагин VST3
en.Both=Desktop and VST3
ru.Player=Только программа
en.Player=Desktop only
ru.Plugin=Только плагин VST3
en.Plugin=VST3 only
ru.Custom=Выборочная установка
en.Custom=Custom installation
ru.Desktop=Guitar-Toolkit Desktop — для занятий без DAW
en.Desktop=Guitar-Toolkit Desktop — standalone app
ru.VST=Guitar-Toolkit VST3 — для работы в DAW
en.VST=Guitar-Toolkit VST3 — plugin for a DAW
ru.Hint=Выберите программу для самостоятельных занятий, плагин VST3 или оба компонента.%n%nЗакройте программу и DAW. Чтобы обновить оба компонента, оставьте обе галочки.%n%nПри необходимости мастер установит .NET 10 Desktop Runtime x64. Подключение к интернету не требуется.
en.Hint=Choose the standalone app, the VST3 plugin or both.%n%nClose Guitar-Toolkit and your DAW. Keep both components selected to update both.%n%nSetup includes .NET 10 Desktop Runtime x64 and installs it if needed. No internet connection is required.
ru.Keep=Останется без обновления
en.Keep=Will stay at its current version
ru.Newer=Уже установлена более новая версия Guitar-Toolkit. Выберите установщик той же или более новой версии.
en.Newer=A newer Guitar-Toolkit version is installed. Use a matching or newer installer.
ru.RunApp=Запустить Guitar-Toolkit
en.RunApp=Launch Guitar-Toolkit
ru.RuntimeError=Не удалось установить .NET 10 Desktop Runtime x64. Код %1. Установите среду с сайта Microsoft и повторите попытку.
en.RuntimeError=Could not install .NET 10 Desktop Runtime x64 (code %1). Install the runtime from Microsoft and try again.
ru.SelectOne=Выберите хотя бы один компонент.
en.SelectOne=Select at least one component.
ru.Rescan=При следующем запуске DAW обновите список плагинов. VST3 установлен в папку
en.Rescan=Rescan plugins the next time you open your DAW. VST3 was installed in
ru.VstDir=Папка VST3
en.VstDir=VST3 location

[Types]
Name: "full"; Description: "{cm:Both}"
Name: "desktop"; Description: "{cm:Player}"
Name: "vst"; Description: "{cm:Plugin}"
Name: "custom"; Description: "{cm:Custom}"; Flags: iscustom

[Components]
Name: "desktop"; Description: "{cm:Desktop}"; Types: full desktop
Name: "vst3"; Description: "{cm:VST}"; Types: full vst

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Components: desktop; Flags: unchecked

[Files]
Source: "{#RuntimeFile}"; DestName: "desktop-runtime.exe"; Flags: dontcopy
Source: "..\..\GuitarToolkit.Desktop\Assets\GuitarToolkit.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Package}\desktop\*"; DestDir: "{app}"; Components: desktop; Flags: ignoreversion recursesubdirs
Source: "{#Package}\vst3\*"; DestDir: "{#VstPath}"; Components: vst3; Flags: ignoreversion recursesubdirs

#ifndef TestRoot
[InstallDelete]
Type: files; Name: "{app}\GuitarToolkit.Desktop.exe"; Components: desktop
Type: files; Name: "{autoprograms}\GuitarToolkit.lnk"; Components: desktop
Type: files; Name: "{autodesktop}\GuitarToolkit.lnk"; Components: desktop
[Icons]
Name: "{autoprograms}\Guitar-Toolkit"; Filename: "{app}\Guitar-Toolkit.exe"; Components: desktop
Name: "{autodesktop}\Guitar-Toolkit"; Filename: "{app}\Guitar-Toolkit.exe"; Components: desktop; Tasks: desktopicon

[Run]
Filename: "{app}\Guitar-Toolkit.exe"; Description: "{cm:RunApp}"; Components: desktop; Flags: nowait postinstall skipifsilent runasoriginaluser
#endif

[Code]
function DesktopDll: String;
begin
  Result := ExpandConstant('{app}\GuitarToolkit.Desktop.dll');
end;

function PluginDll: String;
begin
  Result := ExpandConstant('{#VstPath}\GuitarToolkit.Plugin.dll');
end;

function IsNewer(Path: String): Boolean;
var
  Installed, Incoming: Int64;
begin
  Result := GetPackedVersion(Path, Installed) and StrToVersion('{#ProductVersion}.0', Incoming)
    and (ComparePackedVersion(Installed, Incoming) > 0);
end;

procedure InitializeWizard;
begin
  WizardForm.WelcomeLabel2.Caption := CustomMessage('Hint');
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = wpSelectComponents) and not WizardIsComponentSelected('desktop or vst3') then begin
    MsgBox(CustomMessage('SelectOne'), mbInformation, MB_OK);
    Result := False;
  end;
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo,
  MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
begin
  Result := MemoComponentsInfo + NewLine + NewLine + MemoDirInfo;
  if WizardIsComponentSelected('vst3') then
    Result := Result + NewLine + NewLine + CustomMessage('VstDir') + NewLine + Space + ExpandConstant('{#VstPath}');
  if not WizardIsComponentSelected('vst3') and FileExists(PluginDll) then
    Result := Result + NewLine + NewLine + CustomMessage('Keep') + ' — VST3';
  if not WizardIsComponentSelected('desktop') and FileExists(DesktopDll) then
    Result := Result + NewLine + NewLine + CustomMessage('Keep') + ' — Desktop';
  if MemoTasksInfo <> '' then Result := Result + NewLine + NewLine + MemoTasksInfo;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID = wpFinished) and WizardIsComponentSelected('vst3') then
    WizardForm.FinishedLabel.Caption := CustomMessage('Rescan') + ' ' + ExpandConstant('{#VstPath}');
end;

function RuntimePresent: Boolean;
var
  Dir: String;
  Info: TFindRec;
begin
  Result := False;
  Dir := ExpandConstant('{commonpf64}\dotnet\shared\');
  if FindFirst(Dir + 'Microsoft.WindowsDesktop.App\10.0.*', Info) then try
    repeat
      if (StrToIntDef(Copy(Info.Name, 6, Length(Info.Name)), -1) >= {#RuntimePatch}) and
         FileExists(Dir + 'Microsoft.WindowsDesktop.App\' + Info.Name + '\PresentationFramework.dll') and
         FileExists(Dir + 'Microsoft.NETCore.App\' + Info.Name + '\coreclr.dll') then begin
        Result := True;
        Exit;
      end;
    until not FindNext(Info);
  finally
    FindClose(Info);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
begin
  Result := '';
  if not WizardIsComponentSelected('desktop or vst3') then begin
    Result := CustomMessage('SelectOne');
    Exit;
  end;
  if IsNewer(DesktopDll) or IsNewer(PluginDll) then begin
    Result := CustomMessage('Newer');
    Exit;
  end;
  if RuntimePresent then Exit;
#ifdef TestRoot
  Result := 'Missing runtime in test environment';
#else
  ExtractTemporaryFile('desktop-runtime.exe');
  if not Exec(ExpandConstant('{tmp}\desktop-runtime.exe'), '/install /quiet /norestart',
      '', SW_HIDE, ewWaitUntilTerminated, Code) then
    Result := SysErrorMessage(Code)
  else if (Code <> 0) and (Code <> 3010) then
    Result := FmtMessage(CustomMessage('RuntimeError'), [IntToStr(Code)])
  else begin
    NeedsRestart := Code = 3010;
    if not RuntimePresent then
      Result := FmtMessage(CustomMessage('RuntimeError'), [IntToStr(Code)]);
  end;
#endif
end;
