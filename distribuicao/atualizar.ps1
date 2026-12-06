[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [string]$Destino,

    [switch]$AceitarCadastroMaisNovo
)

$ErrorActionPreference = 'Stop'

$nomeDoExecutavel = 'FADDA.exe'
$nomeDoExecutavelAnterior = 'AuxiliarDesenvolvimento.App.exe'
$arquivosDoNomeAnterior = @($nomeDoExecutavelAnterior, 'AuxiliarDesenvolvimento.App.dll', 'AuxiliarDesenvolvimento.App.pdb', 'AuxiliarDesenvolvimento.App.deps.json', 'AuxiliarDesenvolvimento.App.runtimeconfig.json')
$nomeDoManifesto = 'manifesto.txt'
$nomeDaVersao = 'versao.txt'
$formatoDoCadastro = 2
$caminhoDoCadastro = 'dados\repositorios.json'
$caminhoDaCopiaDoFormato1 = 'dados\repositorios.v1.json'
$caminhoDoScript = 'scripts\build-copilot-context.ps1'
$caminhoDoScriptAnterior = 'scripts\build-copilot-context.anterior.ps1'
$caminhoDoScriptDoPacote = 'scripts\build-copilot-context.pacote.ps1'
$caminhoDoDepurador = 'depurador\depurador-java.jar'
$arquivosObrigatorios = @($nomeDoExecutavel, $caminhoDoDepurador, $caminhoDoScript)
$arquivosDoScript = @($caminhoDoScript, $caminhoDoScriptAnterior, $caminhoDoScriptDoPacote)

if ($ExecutionContext.SessionState.LanguageMode -ne 'FullLanguage') {
    Write-Output 'A política deste computador executa o PowerShell em modo restrito, e a atualização não pode continuar. Peça ao suporte para liberar o atualizar.ps1 ou copie a nova versão manualmente sem substituir as pastas dados e scripts. Enquanto essa política estiver ativa, mantenha o script de sincronização instalado e peça ao suporte a troca, se necessária. Nada foi alterado.'
    exit 1
}

$semDiferenciarMaiusculas = [StringComparison]::OrdinalIgnoreCase

Add-Type -Namespace AuxiliarDesenvolvimento -Name CaminhosDoWindows -MemberDefinition @'
[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
public static extern uint GetLongPathName(string caminhoCurto, System.Text.StringBuilder caminhoLongo, uint tamanho);
'@

function Stop-Atualizacao([string]$mensagem) {
    [Console]::Error.WriteLine($mensagem)
    exit 1
}

function Test-PastaContida([string]$pasta, [string]$outra) {
    $base = $pasta.TrimEnd('\')
    $candidata = $outra.TrimEnd('\')
    return $candidata.Equals($base, $semDiferenciarMaiusculas) -or $candidata.StartsWith($base + '\', $semDiferenciarMaiusculas)
}

function Test-EntradaDoManifesto([string]$entrada) {
    if ([IO.Path]::IsPathRooted($entrada) -or $entrada.Contains(':')) {
        return $false
    }

    $partes = $entrada -split '[\\/]'
    foreach ($parte in $partes) {
        if ($parte -eq '' -or $parte.EndsWith('.') -or $parte.EndsWith(' ')) {
            return $false
        }
    }

    return $partes[0] -ne 'dados'
}

function Read-Manifesto([string]$pasta) {
    $arquivo = Join-Path $pasta $nomeDoManifesto
    if (-not (Test-Path -LiteralPath $arquivo -PathType Leaf)) {
        return
    }

    foreach ($linha in Get-Content -LiteralPath $arquivo -Encoding UTF8) {
        $entrada = $linha.Trim().Replace('/', '\')
        if ($entrada -eq '') {
            continue
        }

        if (-not (Test-EntradaDoManifesto $entrada)) {
            Stop-Atualizacao "O manifesto $arquivo tem uma entrada inválida: $entrada. Nada foi alterado."
        }

        $entrada
    }
}

function Read-VersaoDoPacote([string]$pasta) {
    $arquivo = Join-Path $pasta $nomeDaVersao
    if (Test-Path -LiteralPath $arquivo -PathType Leaf) {
        return (Get-Content -LiteralPath $arquivo -Encoding UTF8 -TotalCount 1).Trim()
    }

    return 'não identificada'
}

function Read-FormatoDoCadastro([string]$pasta) {
    $arquivo = Join-Path $pasta $caminhoDoCadastro
    if (-not (Test-Path -LiteralPath $arquivo -PathType Leaf)) {
        return $null
    }

    try {
        $versao = ([IO.File]::ReadAllText($arquivo) | ConvertFrom-Json).versao
    }
    catch {
        return $null
    }

    if ($versao -is [int] -or $versao -is [long]) {
        return [long]$versao
    }

    return $null
}

function Confirm-CadastroMaisNovo([long]$formatoInstalado) {
    $aviso = "O cadastro em $(Join-Path $Destino $caminhoDoCadastro) usa a versão $formatoInstalado do formato, e esta versão da FADDA só lê até a versão $formatoDoCadastro. Depois da atualização, a FADDA não vai abrir esse cadastro. Para voltar ao cadastro do formato 1, restaure $caminhoDaCopiaDoFormato1, perdendo as configurações novas."
    if ($AceitarCadastroMaisNovo) {
        Write-Output "$aviso A atualização continua porque foi executada com -AceitarCadastroMaisNovo."
        return
    }

    Write-Output $aviso
    try {
        $resposta = Read-Host 'Digite S e pressione Enter para atualizar mesmo assim, ou só Enter para cancelar'
    }
    catch {
        Stop-Atualizacao 'Atualização cancelada porque não foi possível pedir a confirmação. Para continuar mesmo assim, execute com -AceitarCadastroMaisNovo. Nada foi alterado.'
    }

    if ($resposta -notmatch '^\s*[sS]\s*$') {
        Stop-Atualizacao 'Atualização cancelada. Nada foi alterado.'
    }
}

function Get-VersaoDoGerador([string]$arquivo) {
    $encontrada = Select-String -LiteralPath $arquivo -Pattern '\$generatorVersion\s*=\s*[''"]([^''"]+)[''"]' | Select-Object -First 1
    if ($null -eq $encontrada) {
        return $null
    }

    return $encontrada.Matches[0].Groups[1].Value
}

function ConvertTo-VersaoComparavel([string]$versao) {
    $comparavel = $null
    if ($versao -match '^\s*v?(\d+(\.\d+){1,3})' -and [Version]::TryParse($Matches[1], [ref]$comparavel)) {
        return $comparavel
    }

    return $null
}

function Resolve-CaminhoLongo([string]$caminho) {
    $buffer = New-Object System.Text.StringBuilder 32768
    $tamanho = [AuxiliarDesenvolvimento.CaminhosDoWindows]::GetLongPathName($caminho, $buffer, [uint32]$buffer.Capacity)
    if ($tamanho -eq 0 -or $tamanho -ge $buffer.Capacity) {
        return $caminho
    }

    return $buffer.ToString()
}

function Test-ArquivoBloqueado([string]$caminho) {
    if (-not (Test-Path -LiteralPath $caminho -PathType Leaf)) {
        return $false
    }

    try {
        $arquivo = [IO.File]::Open($caminho, [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
        $arquivo.Dispose()
        return $false
    }
    catch [IO.IOException] {
        return $true
    }
    catch [UnauthorizedAccessException] {
        return $false
    }
}

function Test-AplicativoEmExecucao([string]$pasta) {
    return (Test-ArquivoBloqueado (Join-Path $pasta $nomeDoExecutavel)) -or
        (Test-ArquivoBloqueado (Join-Path $pasta $nomeDoExecutavelAnterior)) -or
        (Test-ArquivoBloqueado (Join-Path $pasta $caminhoDoDepurador))
}

function Find-ConflitoNoCaminho([string]$raiz, [string]$relativo) {
    $partes = $relativo -split '[\\/]'
    $atual = $raiz
    for ($indice = 0; $indice -lt $partes.Length; $indice++) {
        $atual = Join-Path $atual $partes[$indice]
        if (-not (Test-Path -LiteralPath $atual)) {
            return $null
        }

        $item = Get-Item -LiteralPath $atual -Force
        if ($item.LinkType -eq 'Junction' -or $item.LinkType -eq 'SymbolicLink') {
            return "$atual é uma junção ou um link simbólico"
        }

        $ultimo = $indice -eq $partes.Length - 1
        if ($ultimo -and $item.PSIsContainer) {
            return "$atual é uma pasta, mas deveria ser um arquivo"
        }

        if (-not $ultimo -and -not $item.PSIsContainer) {
            return "$atual é um arquivo, mas deveria ser uma pasta"
        }
    }

    return $null
}

function Copy-ArquivoDoPacote([string]$origem, [string]$destino) {
    $pastaDeDestino = Split-Path -Parent $destino
    if (-not (Test-Path -LiteralPath $pastaDeDestino -PathType Container)) {
        New-Item -ItemType Directory -Path $pastaDeDestino | Out-Null
    }

    Copy-Item -LiteralPath $origem -Destination $destino -Force
}

function Install-ScriptDoPacote([string]$scriptDoPacote, [string]$scriptInstalado, [string]$scriptAnterior) {
    $temporario = Join-Path (Split-Path -Parent $scriptInstalado) ".atualizacao-$([Guid]::NewGuid().ToString('N')).ps1"
    try {
        Copy-Item -LiteralPath $scriptDoPacote -Destination $temporario
        [IO.File]::Replace($temporario, $scriptInstalado, $scriptAnterior)
    }
    catch {
        if (-not (Test-Path -LiteralPath $scriptInstalado) -and (Test-Path -LiteralPath $scriptAnterior)) {
            Copy-Item -LiteralPath $scriptAnterior -Destination $scriptInstalado
        }

        throw
    }
    finally {
        if (Test-Path -LiteralPath $temporario) {
            Remove-Item -LiteralPath $temporario -Force
        }
    }
}

function Update-ScriptDeSincronizacao([string]$origem, [string]$destino) {
    $scriptDoPacote = Join-Path $origem $caminhoDoScript
    $scriptInstalado = Join-Path $destino $caminhoDoScript
    $scriptAnterior = Join-Path $destino $caminhoDoScriptAnterior
    $scriptNaoAdotado = Join-Path $destino $caminhoDoScriptDoPacote
    $versaoDoPacote = Get-VersaoDoGerador $scriptDoPacote
    $comparavelDoPacote = ConvertTo-VersaoComparavel $versaoDoPacote
    if (-not $versaoDoPacote) {
        $versaoDoPacote = 'não identificada'
    }

    if (-not (Test-Path -LiteralPath $scriptInstalado -PathType Leaf)) {
        Copy-ArquivoDoPacote $scriptDoPacote $scriptInstalado
        return "Script de sincronização instalado na versão $versaoDoPacote."
    }

    if ((Get-FileHash -LiteralPath $scriptDoPacote).Hash -eq (Get-FileHash -LiteralPath $scriptInstalado).Hash) {
        return "Script de sincronização mantido na versão $versaoDoPacote."
    }

    $versaoInstalada = Get-VersaoDoGerador $scriptInstalado
    $comparavelInstalada = ConvertTo-VersaoComparavel $versaoInstalada
    if (-not $versaoInstalada) {
        $versaoInstalada = 'não identificada'
    }

    if ($comparavelInstalada -and $comparavelDoPacote -and $comparavelDoPacote -gt $comparavelInstalada) {
        Install-ScriptDoPacote $scriptDoPacote $scriptInstalado $scriptAnterior
        return "Script de sincronização atualizado da versão $versaoInstalada para a versão $versaoDoPacote. A anterior foi guardada em $scriptAnterior."
    }

    Copy-ArquivoDoPacote $scriptDoPacote $scriptNaoAdotado
    if ($comparavelInstalada -and $comparavelDoPacote) {
        return "Script de sincronização mantido na versão $versaoInstalada, porque a versão $versaoDoPacote do pacote não é mais nova. A do pacote foi guardada em $scriptNaoAdotado."
    }

    return "Script de sincronização mantido na versão $versaoInstalada, porque não foi possível compará-la com a versão $versaoDoPacote do pacote. A do pacote foi guardada em $scriptNaoAdotado. Para usá-la, escolha esse arquivo em Instalar nova versão do script."
}

$localAppData = "$env:LOCALAPPDATA".Replace('/', '\')
$pastaPadrao = if ($localAppData -match '^([A-Za-z]:\\|\\\\(?![?.]\\)[^\\]+\\[^\\]+)') { $localAppData.TrimEnd('\') + '\Programs\FADDA' } else { $null }
$alternativaDaPastaPadrao = if ($pastaPadrao) { ', ou pressione só Enter para usar a pasta padrão' } else { '' }
$destinoPerguntado = -not $PSBoundParameters.ContainsKey('Destino')
if ($destinoPerguntado) {
    $pergunta = if ($pastaPadrao) { "Informe a pasta onde está a FADDA em uso, ou só pressione Enter para usar a pasta padrão $pastaPadrao" } else { 'Informe a pasta onde está a FADDA em uso' }
    $Destino = Read-Host $pergunta
    if ($null -eq $Destino) {
        Stop-Atualizacao "Nenhuma resposta foi lida. Abra o atualizar.cmd de novo e informe a pasta da FADDA em uso$alternativaDaPastaPadrao. Nada foi alterado."
    }
}

$usaPastaPadrao = $destinoPerguntado -and $Destino.Length -eq 0
$Destino = "$Destino".Trim().Trim('"').Trim()
if (-not $Destino -and -not $usaPastaPadrao) {
    if ($destinoPerguntado) {
        Stop-Atualizacao "A resposta não informou uma pasta. Abra o atualizar.cmd de novo e digite a pasta da FADDA em uso$alternativaDaPastaPadrao. Nada foi alterado."
    }

    $alternativaSemDestino = if ($pastaPadrao) { ', ou execute sem -Destino e pressione Enter na pergunta para usar a pasta padrão' } else { '' }
    Stop-Atualizacao "O parâmetro -Destino foi informado vazio. Informe a pasta da FADDA em uso$alternativaSemDestino. Nada foi alterado."
}

if ($usaPastaPadrao) {
    if (-not $env:LOCALAPPDATA) {
        Stop-Atualizacao 'Nenhuma pasta foi informada, e a pasta padrão não pôde ser identificada porque a variável LOCALAPPDATA não está definida. Nada foi alterado.'
    }

    if (-not $pastaPadrao) {
        Stop-Atualizacao "Nenhuma pasta foi informada, e a pasta padrão não pôde ser identificada porque a variável LOCALAPPDATA não contém um caminho completo: $env:LOCALAPPDATA. Abra o atualizar.cmd de novo e digite a pasta da FADDA em uso. Nada foi alterado."
    }

    $Destino = $pastaPadrao
    Write-Output "Usando a pasta padrão $pastaPadrao."
}

$orientacaoDaPastaPadrao = if ($usaPastaPadrao) { ' Na primeira vez, copie para a pasta padrão a pasta da FADDA em uso, como explica o LEIA-ME, ou informe a pasta em uso ao executar a atualização.' } else { '' }
try {
    $Destino = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destino)
}
catch {
    Stop-Atualizacao "A pasta $Destino não está disponível ou não é um caminho válido: $($_.Exception.Message)$orientacaoDaPastaPadrao Nada foi alterado."
}
$origem = Resolve-CaminhoLongo $PSScriptRoot

if (-not (Test-Path -LiteralPath (Join-Path $origem $nomeDoManifesto) -PathType Leaf)) {
    Stop-Atualizacao "Execute a atualização a partir da pasta extraída da nova versão. Falta o $nomeDoManifesto em $origem."
}

if (-not (Test-Path -LiteralPath $Destino -PathType Container)) {
    Stop-Atualizacao "A pasta $Destino não existe.$orientacaoDaPastaPadrao Nada foi alterado."
}

$Destino = Resolve-CaminhoLongo $Destino

if ((Test-PastaContida $origem $Destino) -or (Test-PastaContida $Destino $origem)) {
    Stop-Atualizacao 'A pasta da nova versão e a pasta em uso precisam ser diferentes, e uma não pode estar dentro da outra. Nada foi alterado.'
}

$temONomeAnterior = Test-Path -LiteralPath (Join-Path $Destino $nomeDoExecutavelAnterior) -PathType Leaf
if (-not $temONomeAnterior -and -not (Test-Path -LiteralPath (Join-Path $Destino $nomeDoExecutavel) -PathType Leaf)) {
    Stop-Atualizacao "A pasta $Destino não contém o $nomeDoExecutavel nem o $nomeDoExecutavelAnterior das versões anteriores. Informe a pasta da FADDA em uso.$orientacaoDaPastaPadrao Nada foi alterado."
}

if (Test-AplicativoEmExecucao $Destino) {
    Stop-Atualizacao "A FADDA ou o depurador está aberto a partir de $Destino. Feche a FADDA e execute a atualização de novo. Nada foi alterado."
}

try {
    $bloqueio = New-Object IO.FileStream((Join-Path $Destino '.atualizacao.lock'), [IO.FileMode]::OpenOrCreate, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None, 1, [IO.FileOptions]::DeleteOnClose)
}
catch {
    Stop-Atualizacao "Outra atualização está em andamento em $Destino. Aguarde ela terminar e execute a atualização de novo. Nada foi alterado."
}

$manifestoNovo = @(Read-Manifesto $origem)
$manifestoAnterior = @(Read-Manifesto $Destino)
$entradasNovas = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
foreach ($entrada in $manifestoNovo) {
    [void]$entradasNovas.Add($entrada)
}

foreach ($obrigatorio in $arquivosObrigatorios) {
    if (-not $entradasNovas.Contains($obrigatorio)) {
        Stop-Atualizacao "O pacote da nova versão está incompleto: o manifesto não lista $obrigatorio. Baixe o pacote de novo. Nada foi alterado."
    }
}

foreach ($entrada in $manifestoNovo) {
    if (-not (Test-Path -LiteralPath (Join-Path $origem $entrada) -PathType Leaf)) {
        Stop-Atualizacao "O pacote da nova versão está incompleto: falta $entrada em $origem. Extraia o pacote de novo. Nada foi alterado."
    }
}

$prefixoDaOrigem = $origem.TrimEnd('\') + '\'
foreach ($arquivo in Get-ChildItem -LiteralPath $origem -Recurse -File -Force) {
    $entrada = $arquivo.FullName.Substring($prefixoDaOrigem.Length)
    if ($entrada -ne $nomeDoManifesto -and -not $entradasNovas.Contains($entrada)) {
        Stop-Atualizacao "O pacote da nova versão está incompleto: o manifesto não lista $entrada. Baixe o pacote de novo. Nada foi alterado."
    }
}

$obsoletos = @(@($manifestoAnterior) + $arquivosDoNomeAnterior | Where-Object { -not $entradasNovas.Contains($_) -and $arquivosDoScript -notcontains $_ } | Sort-Object -Unique)
$obsoletos = @($obsoletos | Where-Object { $_ -ne $nomeDoExecutavelAnterior }) + @($obsoletos | Where-Object { $_ -eq $nomeDoExecutavelAnterior })
foreach ($entrada in @($manifestoNovo) + $obsoletos + $arquivosDoScript + @($nomeDoManifesto)) {
    $conflito = Find-ConflitoNoCaminho $Destino $entrada
    if ($conflito) {
        Stop-Atualizacao "Não é possível atualizar porque $conflito. Corrija o caminho e execute a atualização de novo. Nada foi alterado."
    }
}

$formatoInstalado = Read-FormatoDoCadastro $Destino
if ($null -ne $formatoInstalado -and $formatoInstalado -gt $formatoDoCadastro) {
    Confirm-CadastroMaisNovo $formatoInstalado
}

$versaoAnterior = Read-VersaoDoPacote $Destino
$versaoNova = Read-VersaoDoPacote $origem
$avisoDosAtalhos = if ($temONomeAnterior -or $manifestoAnterior -contains $nomeDoExecutavelAnterior) { " O executável agora se chama $nomeDoExecutavel. Atalhos para o $nomeDoExecutavelAnterior precisam ser refeitos." } else { '' }

try {
    $copiados = 0
    foreach ($entrada in $manifestoNovo) {
        if ($arquivosDoScript -contains $entrada) {
            continue
        }

        Copy-ArquivoDoPacote (Join-Path $origem $entrada) (Join-Path $Destino $entrada)
        $copiados++
    }

    $situacaoDoScript = Update-ScriptDeSincronizacao $origem $Destino

    $removidos = 0
    foreach ($entrada in $obsoletos) {
        $obsoleto = Join-Path $Destino $entrada
        if (Test-Path -LiteralPath $obsoleto -PathType Leaf) {
            Remove-Item -LiteralPath $obsoleto -Force
            $removidos++
        }
    }

    Copy-Item -LiteralPath (Join-Path $origem $nomeDoManifesto) -Destination (Join-Path $Destino $nomeDoManifesto) -Force
    $bloqueio.Dispose()
}
catch {
    $avisoDaInterrupcao = if (-not (Test-Path -LiteralPath (Join-Path $Destino $nomeDoExecutavelAnterior))) { $avisoDosAtalhos } else { '' }
    Stop-Atualizacao "A atualização foi interrompida: $($_.Exception.Message) A pasta dados não foi alterada. Corrija o problema e execute a atualização de novo para concluir.$avisoDaInterrupcao"
}

Write-Output "FADDA atualizada da versão $versaoAnterior para a versão $versaoNova em $Destino."
Write-Output "$copiados arquivos copiados e $removidos arquivos obsoletos removidos. A pasta dados foi preservada."
Write-Output $situacaoDoScript
if ($avisoDosAtalhos) {
    Write-Output $avisoDosAtalhos.Trim()
}
