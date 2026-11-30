# Gera em release\ a versão portátil (um .exe, sem administrador), o instalador (com administrador),
# o código-fonte e um zip para amigos. Precisa do .NET 10 SDK e do Inno Setup 6.
param(
    [string]$Saida = (Join-Path $PSScriptRoot 'release'),
    [string]$Versao,
    [string]$FiltroDeTestes
)
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$raiz = $PSScriptRoot
Set-Location $raiz

if (-not $Versao) { $Versao = ([xml](Get-Content "$raiz\src\Folga\Folga.csproj")).SelectSingleNode('//Version').InnerText }
if ($Versao -notmatch '^\d+\.\d+\.\d+$') { throw "Versão inválida: $Versao (use 1.2.3)" }

$iscc = @($env:ISCC, "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
          "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 não encontrado. Instale com: winget install JRSoftware.InnoSetup' }

$testes = @('test', 'Folga.sln')
if ($FiltroDeTestes) { $testes += '--filter', $FiltroDeTestes }
# No GitHub o registro completo pede login: o motivo da falha vai também para o resumo da execução.
function Mostrar-NoGitHub($saida) {
    if (-not $env:GITHUB_ACTIONS) { return }
    $saida | Select-String '\[FAIL\]|: error |Error Message|Mensagem de Erro' -Context 0, 4 | Select-Object -First 8 | ForEach-Object {
        '::error::' + ((@($_.Line) + $_.Context.PostContext) -join ' | ').Replace('%', '%25')
    }
}

dotnet @testes | Tee-Object -Variable saidaDosTestes
if ($LASTEXITCODE) { Mostrar-NoGitHub $saidaDosTestes; throw 'Os testes falharam: nada foi publicado.' }

# Apaga só o que este script gera (nunca a pasta inteira, que pode ter outras coisas).
New-Item -ItemType Directory -Force $Saida | Out-Null
$Saida = (Resolve-Path $Saida).Path
Get-ChildItem $Saida -File | Where-Object { $_.Name -like 'Folga-*' -or $_.Name -eq 'SHA256SUMS.txt' } | Remove-Item -Force
$montagem = Join-Path $Saida '.montagem'
if (Test-Path $montagem) { Remove-Item $montagem -Recurse -Force }

function Publicar-Variante([string]$instalavel, [string]$destino, [string[]]$extras) {
    # Começa do zero: o manifesto muda entre as variantes e a compilação incremental poderia reaproveitar o errado.
    foreach ($d in 'src\Folga\bin\Release', 'src\Folga\obj\Release') {
        if (Test-Path "$raiz\$d") { Remove-Item "$raiz\$d" -Recurse -Force }
    }
    dotnet publish src\Folga\Folga.csproj -c Release -r win-x64 --self-contained "-p:Version=$Versao" `
        "-p:Instalavel=$instalavel" -p:DebugType=none -p:DebugSymbols=false @extras -o $destino | Tee-Object -Variable saidaDaCompilacao
    if ($LASTEXITCODE) { Mostrar-NoGitHub $saidaDaCompilacao; throw 'A publicação falhou.' }
}

function Confirmar-Nivel([string]$exe, [bool]$admin) {
    $texto = [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($exe))
    $pedeAdmin = $texto.Contains('requestedExecutionLevel level="requireAdministrator"')
    if ($pedeAdmin -ne $admin) { throw "$exe saiu com o nível de permissão errado." }
}

# Portátil: um arquivo só.
Publicar-Variante 'false' "$montagem\portatil" @('-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true')
$portatil = "$Saida\Folga-$Versao-portatil.exe"
Move-Item "$montagem\portatil\Folga.exe" $portatil
Confirmar-Nivel $portatil $false

# Instalável: arquivos soltos. Como roda como administrador, nada pode ser extraído para a pasta temporária.
# O servidor para as IAs vai primeiro: onde os dois trazem o mesmo arquivo, vale o do app.
dotnet publish src\Folga.Mcp\Folga.Mcp.csproj -c Release -r win-x64 --self-contained "-p:Version=$Versao" `
    -p:DebugType=none -p:DebugSymbols=false -o "$montagem\instalavel" | Tee-Object -Variable saidaDoMcp
if ($LASTEXITCODE) { Mostrar-NoGitHub $saidaDoMcp; throw 'A publicação do servidor para IAs falhou.' }
Publicar-Variante 'true' "$montagem\instalavel" @()
Confirmar-Nivel "$montagem\instalavel\Folga.exe" $true
& $iscc /Qp "/DVersao=$Versao" "/DOrigem=$montagem\instalavel" "/DSaida=$Saida" "$raiz\instalador\folga.iss"
if ($LASTEXITCODE) { throw 'O Inno Setup falhou.' }

# Código-fonte: tudo menos o que é gerado.
$fonte = "$montagem\fonte"
# "(\\|$)": numa cópia de trabalho (git worktree) o .git é um arquivo, não uma pasta.
$ignorar = '\\(bin|obj|dist|release|\.vs|\.git)(\\|$)'
Get-ChildItem $raiz -Recurse -File -Force | Where-Object { $_.FullName.Substring($raiz.Length) -notmatch $ignorar } | ForEach-Object {
    $destino = Join-Path $fonte $_.FullName.Substring($raiz.Length + 1)
    New-Item -ItemType Directory -Force (Split-Path $destino) | Out-Null
    Copy-Item $_.FullName $destino
}
$zipFonte = "$Saida\Folga-$Versao-codigo-fonte.zip"
Compress-Archive -Path (Get-ChildItem $fonte -Force).FullName -DestinationPath $zipFonte

Compress-Archive -DestinationPath "$Saida\Folga-$Versao-para-amigos.zip" -Path $portatil,
    "$Saida\Folga-$Versao-instalador.exe", $zipFonte, "$raiz\LEIA-ME.txt", "$raiz\LICENSE"
Remove-Item $montagem -Recurse -Force

Get-ChildItem $Saida -File -Filter 'Folga-*' | ForEach-Object { "$((Get-FileHash $_.FullName).Hash.ToLower())  $($_.Name)" } |
    Set-Content "$Saida\SHA256SUMS.txt" -Encoding ascii
Get-ChildItem $Saida -File | ForEach-Object { '{0}  {1:N1} MB' -f $_.Name, ($_.Length / 1MB) }
