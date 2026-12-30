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
ShowLanguageDialog=yes

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Files]
Source: "C:\Projetos\Visor-by-ruansilva1973\dist_unico\Visor.Studio.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Visor by ruansilva1973"; Filename: "{app}\Visor.Studio.exe"
Name: "{autodesktop}\Visor by ruansilva1973"; Filename: "{app}\Visor.Studio.exe"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Criar atalho na Área de Trabalho"; GroupDescription: "Atalhos adicionais:"; Flags: unchecked
