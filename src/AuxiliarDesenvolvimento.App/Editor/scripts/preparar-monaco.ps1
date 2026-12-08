$ErrorActionPreference = 'Stop'

$raizPrototipo = Split-Path -Parent $PSScriptRoot
$origemVs = Join-Path $raizPrototipo 'node_modules\monaco-editor\min\vs'
$origemLicenca = Join-Path $raizPrototipo 'node_modules\monaco-editor\LICENSE'
$destinoBase = Join-Path $raizPrototipo 'wwwroot\monaco'
$destinoVs = Join-Path $destinoBase 'vs'

if (-not (Test-Path $origemVs)) {
    throw "Pasta do Monaco nao encontrada em '$origemVs'. Execute npm install --no-audit --no-fund em '$raizPrototipo'."
}

if (Test-Path $destinoBase) {
    Remove-Item -Path $destinoBase -Recurse -Force
}

New-Item -ItemType Directory -Path $destinoBase -Force | Out-Null
Copy-Item -Path $origemVs -Destination $destinoVs -Recurse -Force

if (Test-Path $origemLicenca) {
    Copy-Item -Path $origemLicenca -Destination (Join-Path $destinoBase 'LICENSE') -Force
}

$loader = Join-Path $destinoVs 'loader.js'
if (-not (Test-Path $loader)) {
    throw "Arquivo obrigatorio nao encontrado apos copia: '$loader'."
}

$totalBytes = (Get-ChildItem -Path $destinoBase -Recurse -File | Measure-Object -Property Length -Sum).Sum
$totalMb = [Math]::Round($totalBytes / 1MB, 2)
Write-Output "Monaco copiado localmente para '$destinoBase' ($totalMb MiB, $totalBytes bytes)."

$origemWts = Join-Path $raizPrototipo 'node_modules\web-tree-sitter'
$origemTsj = Join-Path $raizPrototipo 'node_modules\tree-sitter-java'
if ((Test-Path $origemWts) -and (Test-Path $origemTsj)) {
    $destinoTreeSitter = Join-Path $raizPrototipo 'wwwroot\tree-sitter'
    New-Item -ItemType Directory -Path $destinoTreeSitter -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $origemWts 'web-tree-sitter.js') -Destination (Join-Path $destinoTreeSitter 'web-tree-sitter.js') -Force
    Copy-Item -LiteralPath (Join-Path $origemWts 'web-tree-sitter.wasm') -Destination (Join-Path $destinoTreeSitter 'web-tree-sitter.wasm') -Force
    Copy-Item -LiteralPath (Join-Path $origemWts 'LICENSE') -Destination (Join-Path $destinoTreeSitter 'LICENSE-web-tree-sitter') -Force
    Copy-Item -LiteralPath (Join-Path $origemTsj 'tree-sitter-java.wasm') -Destination (Join-Path $destinoTreeSitter 'tree-sitter-java.wasm') -Force
    Copy-Item -LiteralPath (Join-Path $origemTsj 'LICENSE') -Destination (Join-Path $destinoTreeSitter 'LICENSE-tree-sitter-java') -Force
    Write-Output "Tree-sitter WASM copiado localmente para '$destinoTreeSitter'."
}
