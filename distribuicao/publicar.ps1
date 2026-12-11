[CmdletBinding()]
param(
    [string]$Versao,
    [string]$Saida,
    [switch]$Lancar
)

$ErrorActionPreference = 'Stop'

$raiz = Split-Path -Parent $PSScriptRoot
$projeto = Join-Path $raiz 'src\AuxiliarDesenvolvimento.App\AuxiliarDesenvolvimento.App.csproj'
$enderecoDasVersoes = 'https://github.com/guiper43/FADDA'

function Invoke-Comando([string]$descricao, [scriptblock]$comando) {
    & $comando
    if ($LASTEXITCODE -ne 0) {
        throw "$descricao terminou com o código $LASTEXITCODE."
    }
}

function Publish-Aplicativo([string]$pasta) {
    Invoke-Comando 'O dotnet publish' { dotnet publish $projeto -c Release -r win-x64 --self-contained true -o $pasta }

    foreach ($obrigatorio in @('FADDA.exe', 'depurador\depurador-java.jar', 'scripts\build-copilot-context.ps1')) {
        if (-not (Test-Path -LiteralPath (Join-Path $pasta $obrigatorio) -PathType Leaf)) {
            throw "A publicação não contém $obrigatorio."
        }
    }

    if (Test-Path -LiteralPath (Join-Path $pasta 'dados')) {
        throw 'A publicação não pode conter a pasta dados.'
    }
}

function Get-VersaoDoLancamento {
    $descricao = (& git -C $raiz describe --tags --long --match 'v[0-9]*.[0-9]*.[0-9]*').Trim()
    if ($LASTEXITCODE -ne 0 -or $descricao -notmatch '^v(\d+)\.(\d+)\.(\d+)-(\d+)-g[0-9a-f]+$') {
        throw 'Não foi possível calcular a versão pela última tag vX.Y.Z.'
    }

    return "$($Matches[1]).$($Matches[2]).$([int]$Matches[3] + [int]$Matches[4])"
}

function Publish-Lancamento {
    $pendentes = @(& git -C $raiz status --porcelain --untracked-files=normal)
    if ($LASTEXITCODE -ne 0) {
        throw 'Não foi possível conferir o estado do Git.'
    }

    $bloqueiam = $pendentes | Where-Object { $_ -notmatch '^\?\? ' -or $_ -match '^\?\? "?(src/|distribuicao/|dotnet-tools\.json|Directory\.Build\.props)' }
    if ($bloqueiam) {
        throw "Há alterações sem commit, ou arquivos novos que entrariam no build. Faça o commit antes de lançar uma versão:`n$($bloqueiam -join "`n")"
    }

    $versaoDoLancamento = if ($Versao) { $Versao } else { Get-VersaoDoLancamento }
    $token = "$(& gh auth token)".Trim()
    if ($LASTEXITCODE -ne 0 -or -not $token) {
        throw 'O gh não está autenticado. Rode gh auth login.'
    }

    $temporaria = Join-Path ([IO.Path]::GetTempPath()) "fadda-lancamento-$([Guid]::NewGuid().ToString('N'))"
    $publicacao = Join-Path $temporaria 'publicacao'
    $versoes = Join-Path $temporaria 'versoes'
    $env:VPK_TOKEN = $token
    try {
        Invoke-Comando 'A restauração das ferramentas' { dotnet tool restore --tool-manifest (Join-Path $raiz 'dotnet-tools.json') }
        Publish-Aplicativo $publicacao
        Push-Location $raiz
        try {
            & dotnet vpk download github --repoUrl $enderecoDasVersoes --outputDir $versoes
            if ($LASTEXITCODE -ne 0) {
                Write-Warning 'Não foi possível baixar a versão anterior. O lançamento segue sem pacote de diferenças.'
            }

            Invoke-Comando 'O vpk pack' {
                dotnet vpk pack --packId FADDA --packVersion $versaoDoLancamento --packDir $publicacao --mainExe FADDA.exe `
                    --packTitle FADDA --packAuthors guiper43 --outputDir $versoes
            }
            Invoke-Comando 'O vpk upload' {
                dotnet vpk upload github --outputDir $versoes --repoUrl $enderecoDasVersoes --publish `
                    --releaseName "FADDA $versaoDoLancamento" --tag "v$versaoDoLancamento"
            }
        }
        finally {
            Pop-Location
        }

        Write-Output "Versão $versaoDoLancamento lançada em $enderecoDasVersoes/releases."
    }
    finally {
        Remove-Item Env:\VPK_TOKEN -ErrorAction SilentlyContinue
        if (Test-Path -LiteralPath $temporaria) {
            Remove-Item -LiteralPath $temporaria -Recurse -Force
        }
    }
}

function Publish-Portatil {
    $versaoPortatil = $Versao
    if (-not $versaoPortatil) {
        $versaoPortatil = (& git -C $raiz describe --always --dirty).Trim()
        if ($LASTEXITCODE -ne 0 -or -not $versaoPortatil) {
            throw 'Não foi possível obter a versão pelo Git. Informe -Versao.'
        }
    }

    if ($versaoPortatil -notmatch '^[\w.\-]+$') {
        throw "A versão $versaoPortatil só pode ter letras, números, ponto, hífen e sublinhado."
    }

    $destino = if ($Saida) { $Saida } else { Join-Path $raiz 'artefatos' }
    $destino = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($destino)
    $nome = "FADDA-$versaoPortatil"
    $pasta = Join-Path $destino $nome
    $pacote = Join-Path $destino "$nome.zip"
    $pacoteEmConstrucao = "$pacote.tmp"

    if (Test-Path -LiteralPath $pasta) {
        throw "A pasta $pasta já existe e não foi alterada, porque pode estar em uso. Apague-a ou publique com outra -Versao ou -Saida."
    }

    if (Test-Path -LiteralPath $pacoteEmConstrucao) {
        Remove-Item -LiteralPath $pacoteEmConstrucao -Force
    }

    Publish-Aplicativo $pasta
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'LEIA-ME.txt') -Destination $pasta
    $utf8 = New-Object System.Text.UTF8Encoding $false
    [IO.File]::WriteAllText((Join-Path $pasta 'versao.txt'), $versaoPortatil + "`r`n", $utf8)

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($pasta, $pacoteEmConstrucao, [IO.Compression.CompressionLevel]::Optimal, $true)
    Move-Item -LiteralPath $pacoteEmConstrucao -Destination $pacote -Force

    Write-Output "Versão $versaoPortatil publicada em $pasta."
    Write-Output "Pacote portátil: $pacote."
}

if ($Lancar) {
    Publish-Lancamento
}
else {
    Publish-Portatil
}
