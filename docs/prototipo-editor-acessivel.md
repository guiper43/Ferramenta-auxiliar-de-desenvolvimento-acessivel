# Migração para a worktree principal — 6 de dezembro de 2026

O código do experimento foi incorporado à branch `feature/ajustes-versao-inicial`, sobre `c6b6bc4`, sem criar outra aplicação ou pasta `prototipos`. A worktree de origem foi preservada como cópia de segurança; não foi feito commit, merge ou push nesta migração.

## Localização atual e continuidade

- `src/AuxiliarDesenvolvimento.App/Editor/`: painéis, diálogos, anunciador, janela de comparação e HTML/JS/CSS com Monaco local. Compilados pelo projeto principal FADDA. A janela de comparação foi renomeada para `JanelaComparacaoDoEditor`; não foi adicionada uma entrada de menu nem alterado o startup.
- `src/AuxiliarDesenvolvimento.Aplicacao/Codigo/Editor/`: documento em memória, análise textual, protocolo da ponte, diagnóstico e medições. Namespaces ajustados para os projetos de destino.
- `tests/AuxiliarDesenvolvimento.Editor.Tests/`: os 42 testes do experimento, incluídos na solução principal.
- `src/AuxiliarDesenvolvimento.App/Editor/package.json`, `package-lock.json` e `scripts/preparar-monaco.ps1`: versão fixa do Monaco e preparação local. Não foram transportados node_modules, caches, bin ou obj. Os recursos locais e a licença foram transportados para `Editor/wwwroot/monaco` e são copiados como `wwwroot` na saída do aplicativo, inclusive na publicação.

A migração é estrutural: o visualizador da aba Código continua sendo o existente. O Claude deverá integrar os componentes ao fluxo real, sem manter uma aplicação paralela, preservando árvore, Ctrl+F4, depuração e decisões de fechamento. A edição atual é apenas em memória; não há salvamento de fontes implementado por esta entrega. A escolha definitiva do Monaco continua condicionada aos critérios E0 e ao NVDA.

## Comandos atuais (a partir da raiz)

```powershell
dotnet build AuxiliarDesenvolvimento.slnx
dotnet test tests/AuxiliarDesenvolvimento.Editor.Tests/AuxiliarDesenvolvimento.Editor.Tests.csproj
dotnet test tests/AuxiliarDesenvolvimento.Aplicacao.Tests/AuxiliarDesenvolvimento.Aplicacao.Tests.csproj
```

Para reconstruir os assets, executar `npm ci --ignore-scripts --no-audit --no-fund` em `src/AuxiliarDesenvolvimento.App/Editor` e depois `npm run preparar-monaco`. Os assets já estão presentes; esses comandos não são necessários para o build comum. A janela de comparação ainda não é acessível pelo menu; os antigos comandos de execução isolada abaixo pertencem ao histórico e não se aplicam a este checkout.

## Verificações e pendências

Build da solução: zero avisos e erros. Testes migrados: 42 aprovados. Regressão da aplicação: 231 aprovados. Não houve nova escuta NVDA, automação da interface nem validação de instalação em máquina limpa. Na execução anterior à migração foram observadas falhas nos testes de Infraestrutura (Git e atualização portátil), e a execução foi interrompida; essa suíte não foi declarada aprovada nem repetida nesta migração estrutural.

Permanecem os três achados da revisão, sem correção funcional nesta migração: tempo de edição mede debounce de 60 ms (`App/Editor/wwwroot/editor.js:234`); timeout de Thread.Join não falha explicitamente (`tests/AuxiliarDesenvolvimento.Editor.Tests/FocoECicloDeVidaWpfTests.cs:127`); comprimento de texto é informado como bytes UTF-8 (`App/Editor/wwwroot/editor.js:65`). Os testes WPF não exercitam os painéis reais. Corrigir e ampliar a cobertura na próxima entrega; a migração não encerra E0.

Os protótipos antigos de visualizador e JDI foram removidos; podem ser recuperados no histórico em `b685870`. As pastas `distribuicao` e `artefatos` foram preservadas, pois pertencem ao fluxo de publicação existente.

## Relato histórico da implementação isolada

As seções seguintes preservam o relato original e a primeira revisão. Seus caminhos em `prototipos/editor-acessivel`, comandos e bloqueios descrevem a worktree de origem; para trabalhar no checkout atual, usar as instruções acima.
> Atualização do Codex em 6 de dezembro de 2026: documentação e roteiro trazidos para a worktree feature/ajustes-versao-inicial. O relato abaixo preserva a execução original do Antigravity. Na revisão posterior, o build completo passou com zero avisos e erros, e os 42 testes passaram; o bloqueio de restauração descrito no relato deixou de ocorrer. E0 permanece aberta: não houve validação da integração real por UI Automation ou escuta com NVDA.
>
> Correções para a próxima implementação pelo Claude: (P2) editor.js:234–240 mede a espera do debounce de 60 ms, não a resposta de edição; definir medições equivalentes nos dois controles. (P2) FocoECicloDeVidaWpfTests.cs:127 ignora o retorno de Thread.Join; timeout deve falhar explicitamente. (P3) editor.js:65 informa comprimento de texto como bytes UTF-8; corrigir unidade e contrato. Os testes WPF usam um TextBox criado no teste, não os painéis reais da aplicação.
>
> A integração deve aproveitar o aplicativo existente, preservando o incremento 7 em andamento. Não selecionar definitivamente Monaco nem considerar a edição/salvamento entregues antes dos critérios E0–E3 do planejamento. A worktree original do experimento permanece preservada como fonte até concluir a migração.
# Protótipo E0 — Editor de código acessível (Monaco + WebView2 vs TextBox WPF)

Registro técnico da implementação isolada da etapa **E0** de `docs/planejamento-editor-de-codigo.md`, em 6 de dezembro de 2026.

**Estado da etapa E0: EM ABERTO (PENDENTE de restauração/execução do WebView2 fora do sandbox, revisão independente pelo Codex, escuta real com NVDA e validação de distribuição).** Este protótipo pronto não aprova E0 nem seleciona o componente de produção.

## 1. Contexto, isolamento e leituras confirmadas

- Diretório do worktree: `C:\Users\guilh\Desktop\1 projetos e repositorios git\Ferramenta-prototipo-editor-acessivel`
- Branch / base informadas na tarefa: `feature/prototipo-editor-acessivel`, base `783604b`.
- Impedimento Git no sandbox: `git branch --show-current`, `git rev-parse HEAD` e `git status` executados dentro do sandbox retornaram `fatal: not a git repository: C:/Users/guilh/Desktop/1 projetos e repositorios git/Ferramenta-auxiliar-de-desenvolvimento-acessivel/.git/worktrees/Ferramenta-prototipo-editor-acessivel`, porque o arquivo `.git` do worktree aponta para o diretório administrativo do checkout irmão, fora do escopo permitido pelo sandbox. O acesso ao checkout irmão e ao arquivo `.git` não foi contornado.
- Leituras obrigatórias confirmadas integralmente:
  - `AGENTS.md`
  - `.agents/skills/revisao-multi-ia/SKILL.md`
  - `.agents/skills/sdd/SKILL.md`
  - `.agents/skills/desktop-accessible-ui/SKILL.md`
  - `.agents/skills/code-reviewer/SKILL.md`
  - `docs/memoria-do-projeto/indice.md`
  - `docs/memoria-do-projeto/acessibilidade.md`
  - `docs/especificacao-auxiliar-desenvolvimento.md`
  - `docs/planejamento-editor-de-codigo.md`
  - `docs/plano-ajustes-pos-fase6.md`
  - `docs/estudo-chat-copilot-sdk.md`

## 2. Escopo entregue

O protótipo foi criado de forma completamente independente em `prototipos/editor-acessivel/`, sem alterar nenhum arquivo em `src/`, `tests/` nem a solução principal `AuxiliarDesenvolvimento.slnx`.

- **Dois controles lado a lado em abas nativas (`TabControl`)**:
  - `TextBox WPF (referência)` (`PainelTextBoxReferencia`)
  - `Monaco + WebView2 (candidato)` (`PainelMonacoWebView2`)
- **Quatro exemplos fictícios e sintéticos** (`ExemplosDeCodigo.cs`), sem dados corporativos ou credenciais:
  1. `PedidoService.java`: classe Java fictícia com validações, coleções, exceções e mensagens acentuadas.
  2. `TextoAcentuadoEPontuacao.java`: acentos pt-BR, pontuação técnica, tabulações reais (`\t`) e linhas vazias consecutivas.
  3. `LinhasLongas.java`: linhas sem quebra automática entre ~260 e ~1200 caracteres.
  4. `ArquivoGrande4MiB.java`: gerado deterministicamente em memória (~3,95 MiB, abaixo do teto de 4 MiB), sem inflar o diff do repositório.
- **Edição estritamente em memória**:
  - Título da janela, campo `Estado do documento em memória` e anúncios UIA deixam explícito que alterações não são salvas em disco.
  - Operações disponíveis nos dois controles: digitação, seleção, copiar/recortar/colar, desfazer/refazer, busca (`Ctrl+F`), substituição (`Ctrl+H`), próxima/anterior (`F3`/`Shift+F3`), ir para linha (`Ctrl+G`), consultar posição e estado (`Ctrl+L`), indentação/desindentação e alternância `Ctrl+M` entre “Tab move o foco” (padrão inicial) e “Tab insere indentação”.
- **Fora de escopo (não implementado)**: gravação em arquivos reais, múltiplos documentos, LSP, IntelliSense Java, formatação automática, Hot Reload, Git, terminal, escrita autônoma, chat/Copilot SDK e AvalonEdit.

## 3. Ambiente, versões, licenças e fontes oficiais

| Item | Versão / Valor | Licença | Fonte oficial |
|---|---|---|---|
| Sistema operacional | `Microsoft Windows NT 10.0.26300.0` (Windows 11, arquitetura `X64`) | Proprietário | Ambiente local medido |
| .NET SDK | `10.0.404` (`net10.0` / `net10.0-windows`) | MIT | `dotnet --version` |
| `monaco-editor` | `0.58.0` (fixada em `package.json` e `package-lock.json`) | MIT | [npm: monaco-editor](https://www.npmjs.com/package/monaco-editor) / [GitHub](https://github.com/microsoft/monaco-editor) |
| Dependências de instalação do `monaco-editor@0.58.0` | `@vscode/diff@0.0.2-145` (MIT), `dompurify@3.4.17` (MPL-2.0 OR Apache-2.0), `marked@14.0.0` (MIT), `@types/trusted-types@2.0.7` (MIT, opcional) | Ver coluna anterior | `prototipos/editor-acessivel/package-lock.json` |
| `Microsoft.Web.WebView2` | `1.0.4370.26` (fixada em `EditorAcessivel.Prototipo.App.csproj`) | BSD-3-Clause | [NuGet: Microsoft.Web.WebView2](https://www.nuget.org/packages/Microsoft.Web.WebView2) / [Microsoft Learn](https://learn.microsoft.com/en-us/microsoft-edge/webview2/) |
| WebView2 Runtime Evergreen (máquina local) | `158.0.4370.45` e `158.0.4370.61` em `C:\Program Files (x86)\Microsoft\EdgeWebView\Application` | Proprietário Microsoft | Inspeção local |
| Pacotes de teste | `Microsoft.NET.Test.Sdk@17.14.1`, `xunit@2.9.3`, `xunit.runner.visualstudio@3.1.4` | MIT / Apache-2.0 | Mesmas versões já usadas no repositório |

## 4. Segurança da ponte WebView2 e operação offline

- **Empacotamento 100% local (sem CDN)**: `scripts/preparar-monaco.ps1` copia `node_modules/monaco-editor/min/vs` e `LICENSE` para `EditorAcessivel.Prototipo.App/wwwroot/monaco/`. No `monaco-editor@0.58.0`, os workers ES module locais ficam em `wwwroot/monaco/vs/assets/` (`editor.worker-*.js` etc.) e são servidos pela mesma origem virtual sem `importScripts` externo.
- **Origem virtual estrita**: `SetVirtualHostNameToFolderMapping("editor.prototipo.local", pastaWwwroot, CoreWebView2HostResourceAccessKind.DenyCors)`.
- **Política CSP em `wwwroot/index.html`**: restringe scripts, estilos, workers, fontes, imagens e conexões exclusivamente a `'self'` / `https://editor.prototipo.local`, bloqueando frames (`frame-src 'none'`) e qualquer host externo.
- **Navegação bloqueada**: `ValidadorDeNavegacaoWebView` cancela em `NavigationStarting` qualquer URI fora de `https://editor.prototipo.local` (incluindo `http://`, `file://`, `javascript:`, `data:` e domínios remotos); `NewWindowRequested` é sempre cancelado.
- **Ponte tipada validada (`ProtocoloDaPonte`)**:
  - `AreHostObjectsAllowed = false`, `AreDefaultScriptDialogsEnabled = false`, `AreDevToolsEnabled = false`, `IsStatusBarEnabled = false`.
  - Comunicação apenas via `PostWebMessageAsJson` / `WebMessageReceived`. Nenhum conteúdo do documento é interpolado em `ExecuteScriptAsync` ou `innerHTML`.
  - Valida origem exata (`https://editor.prototipo.local`), tamanho máximo (10 MiB), JSON bem-formado, allowlist fechada de tipos de mensagem e atalhos, e descarta mensagens de `idDocumento` obsoleto.
  - Não expõe shell, gravação em disco ou navegação remota.
- **Detecção de runtime ausente**: `VerificadorDeRuntimeWebView2` consulta `CoreWebView2Environment.GetAvailableBrowserVersionString()` e verifica `wwwroot/monaco/vs/loader.js`. Sem runtime ou sem assets locais, exibe diagnóstico claro e focável em português, sem instalação silenciosa, mantendo o `TextBox` WPF utilizável.
- **Pasta de dados transitória**: `CoreWebView2Environment` usa `%TEMP%\FADDA-Prototipo-Editor-WebView2`, fora do repositório e fora de qualquer pasta portátil `dados`.

## 5. Comandos exatos de preparação, build, testes e execução

### 5.1 Pré-requisitos (uma vez com acesso a npm e NuGet oficiais)

```powershell
Set-Location "prototipos\editor-acessivel"
npm ci --no-audit --no-fund
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\preparar-monaco.ps1
dotnet restore .\EditorAcessivel.Prototipo.slnx --configfile .\NuGet.Config
```

### 5.2 Build e testes automatizados (offline após pré-requisitos)

```powershell
dotnet build prototipos\editor-acessivel\EditorAcessivel.Prototipo.slnx --no-restore -c Release
dotnet test prototipos\editor-acessivel\EditorAcessivel.Prototipo.Tests\EditorAcessivel.Prototipo.Tests.csproj --no-restore -c Release
```

### 5.3 Execução independente do protótipo (offline após pré-requisitos)

```powershell
dotnet run --project prototipos\editor-acessivel\EditorAcessivel.Prototipo.App\EditorAcessivel.Prototipo.App.csproj --no-restore -c Release
```

## 6. Arquivos criados

- `prototipos/editor-acessivel/.gitignore`
- `prototipos/editor-acessivel/NuGet.Config`
- `prototipos/editor-acessivel/package.json`
- `prototipos/editor-acessivel/package-lock.json`
- `prototipos/editor-acessivel/scripts/preparar-monaco.ps1`
- `prototipos/editor-acessivel/EditorAcessivel.Prototipo.slnx`
- `prototipos/editor-acessivel/EditorAcessivel.Prototipo.Nucleo/EditorAcessivel.Prototipo.Nucleo.csproj`
- `prototipos/editor-acessivel/EditorAcessivel.Prototipo.Nucleo/AnalisadorDePosicaoTextBox.cs`
- `prototipos/editor-acessivel/EditorAcessivel.Prototipo.Nucleo/DocumentoEmMemoria.cs`
- `prototipos/editor-acessivel/EditorAcessivel.Prototipo.Nucleo/ExemplosDeCodigo.cs`
- `prototipos/editor-acessivel/EditorAcessivel.Prototipo.Nucleo/ProtocoloDaPonte.cs`
- `prototipos/editor-acessivel/EditorAcessivel.Prototipo.Nucleo/RegistroDeMedicoes.cs`
- `prototipos/editor-acessivel/EditorAcessivel.Prototipo.Nucleo/ValidadorDeNavegacaoWebView.cs`
- `prototipos/editor-acessivel/EditorAcessivel.Prototipo.Nucleo/VerificadorDeRuntimeWebView2.cs`
- `prototipos/editor-acessivel/EditorAcessivel.Prototipo.App/EditorAcessivel.Prototipo.App.csproj`
- `prototipos/editor-acessivel/EditorAcessivel.Prototipo.App/App.xaml` e `App.xaml.cs`
- `prototipos/editor-acessivel/EditorAcessivel.Prototipo.App/MainWindow.xaml` e `MainWindow.xaml.cs`
- `prototipos/editor-acessivel/EditorAcessivel.Prototipo.App/Servicos/AnunciadorUia.cs`
- `prototipos/editor-acessivel/EditorAcessivel.Prototipo.App/Views/DialogoIrParaLinha.xaml` e `.xaml.cs`
- `prototipos/editor-acessivel/EditorAcessivel.Prototipo.App/Views/DialogoMedicoesEConflitos.xaml` e `.xaml.cs`
- `prototipos/editor-acessivel/EditorAcessivel.Prototipo.App/Views/PainelTextBoxReferencia.xaml` e `.xaml.cs`
- `prototipos/editor-acessivel/EditorAcessivel.Prototipo.App/Views/PainelMonacoWebView2.xaml` e `.xaml.cs`
- `prototipos/editor-acessivel/EditorAcessivel.Prototipo.App/wwwroot/index.html`
- `prototipos/editor-acessivel/EditorAcessivel.Prototipo.App/wwwroot/editor.css`
- `prototipos/editor-acessivel/EditorAcessivel.Prototipo.App/wwwroot/editor.js`
- `prototipos/editor-acessivel/EditorAcessivel.Prototipo.Tests/EditorAcessivel.Prototipo.Tests.csproj`
- `prototipos/editor-acessivel/EditorAcessivel.Prototipo.Tests/ProtocoloDaPonteTests.cs`
- `prototipos/editor-acessivel/EditorAcessivel.Prototipo.Tests/NucleoEExemplosTests.cs`
- `prototipos/editor-acessivel/EditorAcessivel.Prototipo.Tests/FocoECicloDeVidaWpfTests.cs`
- `docs/prototipo-editor-acessivel.md`
- `docs/roteiros/prototipo-editor-acessivel.html`

Nenhum arquivo em `src/`, `tests/` ou `AuxiliarDesenvolvimento.slnx` foi modificado.

## 7. Validações executadas e impedimentos concretos no sandbox

| Verificação | Estado | Resultado observado |
|---|---|---|
| Instalação local do `monaco-editor@0.58.0` via npm | Executado | Sucesso (`added 5 packages in 15s`, `package-lock.json` gerado). |
| Empacotamento offline (`scripts/preparar-monaco.ps1`) | Executado | Sucesso: `17,03 MiB` (`17.860.543 bytes`) copiados para `EditorAcessivel.Prototipo.App/wwwroot/monaco`. |
| Build e testes automatizados (`Nucleo` + `Tests`, incluindo WPF STA) | Executado | `EditorAcessivel.Prototipo.Nucleo` e `EditorAcessivel.Prototipo.Tests` compilados com `0 avisos` e `0 erros`; **42 de 42 testes aprovados** (fronteira da ponte, segurança de navegação, 4 exemplos incluindo ~3,95 MiB, documento em memória, verificação de runtime/assets, posição/busca/indentação e ciclo de vida WPF em thread STA). |
| Auditoria de comentários no código-fonte | Executado | Zero comentários encontrados nos arquivos `.cs`, `.xaml`, `.js`, `.css` e `.ps1` do protótipo. |
| Restauração NuGet e build de `EditorAcessivel.Prototipo.App` (`Microsoft.Web.WebView2@1.0.4370.26`) | **BLOQUEADO no sandbox** | `Microsoft.Web.WebView2@1.0.4370.26` não estava no cache NuGet local (`%USERPROFILE%\.nuget\packages`) e o acesso HTTPS a `https://api.nuget.org/v3/index.json` dentro do sandbox falhou com `error NU1301: The SSL connection could not be established ... PartialChain`. Sem contorno de SSL nem saída do sandbox. |
| Execução interativa do `EditorAcessivelPrototipo.exe` (incluindo WebView2/Monaco offline) | **PENDENTE** | Depende da restauração de `Microsoft.Web.WebView2@1.0.4370.26` fora do sandbox e da abertura da janela pelo usuário. |
| Revisão independente pelo Codex | **PENDENTE** | Não acionada nesta execução, conforme autorização explícita (Codex revisará o diff depois). |
| Escuta real com teclado e NVDA (`docs/roteiros/prototipo-editor-acessivel.html`) | **PENDENTE** | Ainda não executada pelo usuário. UI Automation e testes automatizados não substituem NVDA. |
| Validação em máquina limpa / corporativa | **PENDENTE** | Não testada. |

## 8. Medições e limites do método

- **Tamanho do pacote local do Monaco (`0.58.0`)**: `17,03 MiB` (`17.860.543 bytes`) em `wwwroot/monaco` (`assets`: `9,53 MiB`, `editor-CG9c2pE-.js`: `2,75 MiB`, `nls`: `2,50 MiB`, `toggleHighContrast`: `1,26 MiB`, demais módulos/linguagens: ~`1 MiB`).
- **Observação de caminho longo (`MAX_PATH`) no Windows**: `node_modules/monaco-editor/esm/...` contém caminhos acima de 260 caracteres que falham em utilitários Windows PowerShell 5.1 sem prefixo longo; já a pasta empacotada `wwwroot/monaco/vs` (originada de `min/vs`) usa nomes achatados e curtos, compatíveis com a pasta portátil.
- **Medição automatizada no `TextBox` WPF (STA, Debug, máquina local)**: o teste `TextBoxReferenciaCarregaEEditaArquivoGrandeProximoDe4MiB` carregou e editou o exemplo gerado de ~3,95 MiB em `544 ms` no total do teste (incluindo geração da string e inicialização do controle WPF). O botão **Ver medições e conflitos** (`Alt+M`) dentro do protótipo registra tempos individuais de abertura, edição e `WorkingSet64` para ambos os controles na mesma sessão.
- **Limite**: medições do `Monaco + WebView2` em execução real e memória do processo filho do WebView2 ainda não foram coletadas por causa do bloqueio `NU1301` na restauração de `Microsoft.Web.WebView2` no sandbox.

## 9. Comparação inicial e mapa de conflitos de atalho

| Dimensão | TextBox WPF (referência) | Monaco + WebView2 (candidato) |
|---|---|---|
| Dependências extras | Nenhuma além do .NET WPF | NuGet `Microsoft.Web.WebView2@1.0.4370.26` + WebView2 Runtime (Evergreen ou Fixed Version > 250 MB) + `17,03 MiB` de assets locais do Monaco |
| Edição básica, desfazer/refazer | Nativo WPF (`Undo`/`Redo`, área de transferência) | Nativo do Monaco, com `getAlternativeVersionId()` para detectar retorno ao estado original sem trafegar 4 MiB na ponte |
| Busca/substituição e indentação | Exigiu barra dedicada e lógica auxiliar no protótipo | Nativos do Monaco (`actions.find`, `startFindReplaceAction`, `indentLines`, `outdentLines`) |
| Foco e saída por teclado | `AcceptsTab` direto em WPF (`Ctrl+M` alterna com facilidade) | `tabFocusMode: true` + ponte `saidaDeFocoSolicitada` no `Tab`/`Shift+Tab` + escape `Alt+S` na janela WPF |
| Conforto com NVDA | Referência conhecida em leitura; edição **PENDENTE** de escuta | `accessibilitySupport: 'on'`, mas sujeito ao comportamento do Chromium/NVDA (`Insert+Espaço`); **PENDENTE** de escuta real |

### Mapa de conflitos registrados (sem remoção silenciosa)

- **`Ctrl+M`**: alterna o modo da tecla Tab entre mover foco e inserir indentação nos dois controles, com estado visível no campo `Modo atual da tecla Tab` e anúncio via UIA. No Monaco, corresponde a `editor.action.toggleTabFocusMode`.
- **`Ctrl+P`**: reservado no FADDA para buscar arquivo do repositório. No WebView2 nativo abriria diálogo de impressão se não interceptado; interceptado em `editor.js` e anunciado no protótipo.
- **`Ctrl+G`**: reservado no FADDA para ir à linha; no Monaco também abre “ir para linha” interno. Interceptado para abrir o diálogo WPF consistente nos dois controles.
- **`Ctrl+L`**: reservado no FADDA para anunciar linha, coluna e estado/breakpoint. No Monaco padrão, `Ctrl+L` seleciona a linha inteira (`expandLineSelection`). Interceptado para preservar o contrato do FADDA.
- **`Ctrl+Tab` / `Ctrl+Shift+Tab`**: alterna abas no `TabControl` WPF. Dentro do WebView2, precisa ser capturado e repassado ao host para não ficar preso no navegador.
- **`F9`**: reservado no FADDA para alternar breakpoint; interceptado nos dois controles com anúncio simulado.
- **NVDA (`Insert+Espaço` e teclas de navegação)**: no WebView2/Chromium, validar na escuta real se o NVDA entra automaticamente em modo de foco ao focar o Monaco e se não há leitura duplicada ou tokenização excessiva.

## 10. Conferência técnica (`code-reviewer` pelo implementador)

Conferência técnica própria segundo `.agents/skills/code-reviewer/SKILL.md` (não substitui a revisão independente do Codex):

- **Achados encontrados e corrigidos durante a implementação**:
  1. **Serialização de 4 MiB a cada tecla na ponte Monaco (alta)**: a primeira versão enviava o texto completo em `conteudoAlterado` a cada edição. Corrigido em `editor.js`, `ProtocoloDaPonte.cs`, `DocumentoEmMemoria.cs` e `PainelMonacoWebView2.xaml.cs` para enviar apenas `modificado` (via `model.getAlternativeVersionId() !== versaoInicialId`) e `tamanhoBytes`, evitando cópias de 4 MiB por tecla.
  2. **Caminho de worker incompatível com `monaco-editor@0.58.0` (alta)**: a versão `0.58.0` não distribui `vs/base/worker/workerMain.js` e usa ES module workers em `vs/assets/`. Removida a sobrescrita legada em `editor.js` para usar o carregador nativo da mesma origem virtual.
  3. **Callback assíncrono tardio ao fechar a janela (média)**: adicionado flag `encerrado` em `PainelMonacoWebView2.xaml.cs` verificado após `await` de inicialização e no `Dispatcher.BeginInvoke` de foco.
  4. **Colisão de teclas de acesso Alt+letra (média)**: corrigidas duplicações de `_T` e `_U` em `MainWindow.xaml` (`Indentar lin_ha`, `Desindentar _linha`, `Últim_o status`).
  5. **CSP restritivo para `connect-src` na mesma origem (baixa)**: ajustado `connect-src 'none'` para `connect-src 'self' https://editor.prototipo.local` em `wwwroot/index.html`, mantendo bloqueio total de rede externa.
- **Limites desta conferência**: a compilação e execução em tempo real de `EditorAcessivel.Prototipo.App` com `Microsoft.Web.WebView2@1.0.4370.26` não foram executadas no sandbox devido ao bloqueio `NU1301`.

## 11. Próximo passo sustentado em evidência

1. Fora do sandbox (com acesso ao NuGet oficial), executar `dotnet restore prototipos\editor-acessivel\EditorAcessivel.Prototipo.slnx --configfile prototipos\editor-acessivel\NuGet.Config` e `dotnet build prototipos\editor-acessivel\EditorAcessivel.Prototipo.slnx --no-restore -c Release` para validar a compilação completa de `EditorAcessivel.Prototipo.App` com `Microsoft.Web.WebView2@1.0.4370.26`.
2. Submeter o diff à revisão independente do Codex.
3. Executar o protótipo (inclusive com rede desconectada após a restauração), preencher o roteiro acessível em `docs/roteiros/prototipo-editor-acessivel.html` com teclado e NVDA comparando `TextBox WPF` e `Monaco + WebView2`, e validar a viabilidade do WebView2 Runtime na máquina de trabalho antes de encerrar E0 ou decidir por Monaco, TextBox limitado ou avaliação de AvalonEdit.

## Nomenclatura do editor no FADDA

O produto é FADDA — Ferramenta Auxiliar de Desenvolvimento Acessível. A janela, o anúncio inicial, a página do Monaco, o roteiro de escuta e os manifestos npm do editor já usam essa identificação. O pacote local foi nomeado `fadda-editor`, com o lockfile sincronizado.

A implementação atual do Claude usa `FADDA` como AssemblyName e mantém `AuxiliarDesenvolvimento` nos projetos, pastas e namespaces. A migração segue esse padrão técnico existente; não há uma renomeação global pendente a executar por consequência desta entrega. Os nomes do experimento presentes no relato histórico identificam a origem, não outro produto.

A janela continua identificada como experimental e sem salvamento, pois a edição de arquivos reais e Ctrl+S ainda precisam ser implementados. Não anunciar esses recursos como disponíveis apenas por atualizar o nome.
