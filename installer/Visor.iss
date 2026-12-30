[Setup]
AppId={{8C5A2E4B-5D4A-4A7E-9A1B-731973VISOR01}
AppName=Visor by ruansilva1973
AppVersion=1.0.0
AppPublisher=ruansilva1973
DefaultDirName={autopf}\VisorByRuansilva1973
DefaultGroupName=Visor by ruansilva1973
OutputDir=C:\Projetos\Visor-by-ruansilva1973\installer\output
OutputBaseFilename=Visor by ruansilva1973
SetupIconFile=..\src\Visor.Studio\assets\Logo-Jungle-Leopard.ico
Compression=lzma2
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
UninstallDisplayIcon={app}\Visor.Studio.exe
DisableProgramGroupPage=yes
DisableDirPage=no
ShowLanguageDialog=yes
CloseApplications=yes
CloseApplicationsFilter=Visor.Studio.exe

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Files]
Source: "C:\Projetos\Visor-by-ruansilva1973\dist_unico\Visor.Studio.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Visor by ruansilva1973"; Filename: "{app}\Visor.Studio.exe"
Name: "{autodesktop}\Visor by ruansilva1973"; Filename: "{app}\Visor.Studio.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Visor.Studio.exe"; Description: "{cm:LaunchProgram,Visor by ruansilva1973}"; Flags: nowait postinstall skipifsilent runascurrentuser

[Tasks]
Name: "desktopicon"; Description: "Criar atalho na Área de Trabalho"; GroupDescription: "Atalhos adicionais:"; Flags: unchecked

[Code]
var
  AlreadyInstalled: Boolean;
  UserChoseCustomDir: Boolean;

function InitializeSetup(): Boolean;
var
  UninstallKey: String;
  PrevDir: String;
  Msg: String;
begin
  Result := True;
  AlreadyInstalled := False;
  UserChoseCustomDir := False;
  UninstallKey := 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{8C5A2E4B-5D4A-4A7E-9A1B-731973VISOR01}_is1';

  if RegQueryStringValue(HKLM, UninstallKey, 'InstallLocation', PrevDir) or
     RegQueryStringValue(HKLM32, UninstallKey, 'InstallLocation', PrevDir) then
  begin
    AlreadyInstalled := True;
    if ActiveLanguage = 'brazilianportuguese' then
      Msg := 'Visor by ruansilva1973 já está instalado em:' + #13#10 + PrevDir + #13#10#13#10 +
             'Deseja REINSTALAR nessa mesma pasta?' + #13#10 +
             '(Clique em "Não" para escolher outra pasta.)'
    else
      Msg := 'Visor by ruansilva1973 is already installed at:' + #13#10 + PrevDir + #13#10#13#10 +
             'Do you want to REINSTALL into this same folder?' + #13#10 +
             '(Click "No" to choose a different folder.)';

    if MsgBox(Msg, mbConfirmation, MB_YESNO) = IDNO then
      UserChoseCustomDir := True;
  end;
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  if (PageID = wpSelectDir) and AlreadyInstalled and (not UserChoseCustomDir) then
    Result := True
  else
    Result := False;
end;
