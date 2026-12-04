[CmdletBinding()]
param(
    [string]$Versao,
    [string]$Saida
)

$ErrorActionPreference = 'Stop'

$raiz = Split-Path -Parent $PSScriptRoot
if (-not $Saida) {
    $Saida = Join-Path $raiz 'artefatos'
}

if (-not $Versao) {
    $Versao = (& git -C $raiz describe --always --dirty).Trim()
    if ($LASTEXITCODE -ne 0 -or -not $Versao) {
        throw 'Não foi possível obter a versão pelo Git. Informe -Versao.'
    }
}

if ($Versao -notmatch '^[\w.\-]+$') {
    throw "A versão $Versao só pode ter letras, números, ponto, hífen e sublinhado."
}

$nome = "AuxiliarDesenvolvimento-$Versao"
$Saida = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Saida)
$pasta = Join-Path $Saida $nome
$pacote = Join-Path $Saida "$nome.zip"

$pacoteEmConstrucao = "$pacote.tmp"

if (Test-Path -LiteralPath $pasta) {
    throw "A pasta $pasta já existe e não foi alterada, porque pode estar em uso como instalação. Apague-a ou publique com outra -Versao ou -Saida."
}

if (Test-Path -LiteralPath $pacoteEmConstrucao) {
    Remove-Item -LiteralPath $pacoteEmConstrucao -Force
}

& dotnet publish (Join-Path $raiz 'src\AuxiliarDesenvolvimento.App\AuxiliarDesenvolvimento.App.csproj') `
    -c Release -r win-x64 --self-contained true -o $pasta
if ($LASTEXITCODE -ne 0) {
    throw "O dotnet publish terminou com o código $LASTEXITCODE."
}

foreach ($obrigatorio in @('AuxiliarDesenvolvimento.App.exe', 'depurador\depurador-java.jar', 'scripts\build-copilot-context.ps1')) {
    if (-not (Test-Path -LiteralPath (Join-Path $pasta $obrigatorio) -PathType Leaf)) {
        throw "A publicação não contém $obrigatorio."
    }
}

if (Test-Path -LiteralPath (Join-Path $pasta 'dados')) {
    throw 'A publicação não pode conter a pasta dados.'
}

foreach ($arquivo in @('atualizar.ps1', 'atualizar.cmd', 'LEIA-ME.txt')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $arquivo) -Destination $pasta
}

$utf8 = New-Object System.Text.UTF8Encoding $false
[IO.File]::WriteAllText((Join-Path $pasta 'versao.txt'), $Versao + "`r`n", $utf8)

$prefixo = $pasta.TrimEnd('\') + '\'
$entradas = Get-ChildItem -LiteralPath $pasta -Recurse -File |
    ForEach-Object { $_.FullName.Substring($prefixo.Length) } |
    Sort-Object
[IO.File]::WriteAllLines((Join-Path $pasta 'manifesto.txt'), [string[]]$entradas, $utf8)

Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($pasta, $pacoteEmConstrucao, [IO.Compression.CompressionLevel]::Optimal, $true)
Move-Item -LiteralPath $pacoteEmConstrucao -Destination $pacote -Force

Write-Output "Versão $Versao publicada em $pasta."
Write-Output "Pacote para distribuição: $pacote."
