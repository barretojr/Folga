; Instalador do Folga (Inno Setup 6). Chamado pelo publicar.ps1, que informa Versao, Origem e Saida.
#ifndef Versao
  #error Use o publicar.ps1
#endif

[Setup]
AppId={{7C1B2C55-3B7A-4E6E-9C0E-5F0A1D9B6A41}
AppName=Folga
AppPublisher=barretojr
AppPublisherURL=https://github.com/barretojr
AppSupportURL=https://github.com/barretojr/Folga
AppVersion={#Versao}
AppVerName=Folga {#Versao}
; O Folga instalado roda como administrador: só pode ficar onde um programa comum não grava.
DefaultDirName={autopf}\Folga
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
LicenseFile=..\LICENSE
InfoBeforeFile=..\docs\privacidade.txt
SetupIconFile=..\src\Folga\folga.ico
UninstallDisplayIcon={app}\Folga.exe
AppMutex=Local\Folga.Instancia
OutputDir={#Saida}
OutputBaseFilename=Folga-{#Versao}-instalador
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "areadetrabalho"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked
; Marcado por padrão: sem ele não há temperatura da CPU nem ventoinhas.
Name: "pawnio"; Description: "Instalar o driver PawnIO, de namazso.eu (sensores da CPU e ventoinhas; precisa de internet)"

[InstallDelete]
; Cada versão traz o seu conjunto de arquivos: sem isto, o que saiu de uma versão para outra ficaria na pasta.
; Só na pasta padrão, onde nada além do Folga grava. As preferências, em %AppData%\Folga, não são tocadas.
Type: filesandordirs; Name: "{app}\*"; Check: InstalacaoAnterior

[Files]
Source: "{#Origem}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LEIA-ME.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Folga"; Filename: "{app}\Folga.exe"
Name: "{autodesktop}\Folga"; Filename: "{app}\Folga.exe"; Tasks: areadetrabalho

[Registry]
; Link folga://, que o site usa para abrir o Folga já conectado. O app pergunta antes de entrar.
Root: HKLM; Subkey: "Software\Classes\folga"; ValueType: string; ValueData: "URL:Folga"; Flags: uninsdeletekey
Root: HKLM; Subkey: "Software\Classes\folga"; ValueType: string; ValueName: "URL Protocol"; ValueData: ""
Root: HKLM; Subkey: "Software\Classes\folga\shell\open\command"; ValueType: string; ValueData: """{app}\Folga.exe"" ""%1"""

[Run]
; Antes de abrir o app, também nas atualizações silenciosas. Se o driver já existe, não faz nada.
Filename: "{app}\Folga.exe"; Parameters: "--instalar-pawnio"; StatusMsg: "Instalando o driver dos sensores (PawnIO)..."; Flags: waituntilterminated runascurrentuser; Tasks: pawnio
; runascurrentuser: aproveita a permissão que o instalador já tem, sem perguntar de novo.
Filename: "{app}\Folga.exe"; Description: "{cm:LaunchProgram,Folga}"; Flags: nowait postinstall skipifsilent runascurrentuser

; Atualização feita pelo próprio Folga (instalação silenciosa): reabre como estava.
Filename: "{app}\Folga.exe"; Flags: nowait runascurrentuser; Check: Pedido('/REABRIR')
Filename: "{app}\Folga.exe"; Parameters: "--tray"; Flags: nowait runascurrentuser; Check: Pedido('/REABRIRNABANDEJA')

[UninstallDelete]
Type: filesandordirs; Name: "{app}\atualizacao"

[Code]
function InstalacaoAnterior: Boolean;
begin
  Result := (CompareText(ExpandConstant('{app}'), ExpandConstant('{autopf}\Folga')) = 0) and
            FileExists(ExpandConstant('{app}\Folga.exe'));
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var Codigo: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM Folga.Mcp.exe', '', SW_HIDE, ewWaitUntilTerminated, Codigo);
  Result := '';
end;

function Pedido(Opcao: String): Boolean;
var I: Integer;
begin
  Result := False;
  if WizardSilent then
    for I := 1 to ParamCount do
      if CompareText(ParamStr(I), Opcao) = 0 then Result := True;
end;

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM Folga.Mcp.exe"; Flags: runhidden; RunOnceId: "ServidorParaIas"
; Remove a tarefa de "abrir com o Windows", se tiver sido criada. As preferências em %AppData%\Folga ficam.
Filename: "{sys}\schtasks.exe"; Parameters: "/Delete /TN ""Folga"" /F"; Flags: runhidden; RunOnceId: "TarefaDeInicio"
