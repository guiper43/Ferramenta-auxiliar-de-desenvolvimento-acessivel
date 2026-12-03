# Plano de implementação inicial

Plano para entregar a primeira versão descrita na [especificação](especificacao-auxiliar-desenvolvimento.md). A ordem das fases ataca primeiro os riscos que podem mudar a arquitetura: a acessibilidade do visualizador de código com NVDA e o contrato do script de sincronização.

## Decisões técnicas

| Tema | Decisão | Motivo |
| --- | --- | --- |
| Runtime .NET | .NET 10 (LTS), `win-x64`, publicação self-contained em pasta | Versão LTS atual; a especificação pede runtime incluído e pasta extraível. |
| Interface | WPF com MVVM usando CommunityToolkit.Mvvm | Gera comandos e propriedades observáveis sem código repetitivo. É a única dependência de interface além do WPF. |
| Injeção de dependência | Microsoft.Extensions.DependencyInjection em `App.xaml.cs` | Conforme a especificação. Sem Generic Host, que não é necessário nesta versão. |
| Persistência | `System.Text.Json` e `File.Replace(temporario, destino, recuperacao)` | `File.Replace` já faz a substituição com cópia de recuperação que a especificação descreve. Um `SemaphoreSlim` serializa as gravações. |
| Anúncios ao NVDA | `AutomationPeer.RaiseNotificationEvent` | Evento UIA de notificação suportado pelo NVDA. Permite anunciar uma vez por evento sem mover o foco. |
| Visualizador de código | `TextBox` nativo somente leitura com `IsReadOnlyCaretVisible` | Controle nativo com `TextPattern`, que o NVDA lê por caractere e linha. Precisa ser validado na fase 0 antes de qualquer alternativa como AvalonEdit. |
| Canal com o processo Java | Entrada e saída padrão do processo auxiliar, uma mensagem JSON por linha | Não abre portas, morre junto com o processo e é simples de testar. |
| Processo auxiliar Java | JDK 21, Maven, JDI do módulo `jdk.jdi` e Gson empacotado no JAR | Gson evita escrever um parser de JSON. O JAR roda com o JDK configurado, pois a JDI não existe em um JRE. |
| Testes | xUnit para os projetos .NET e JUnit para o auxiliar Java | Os casos de uso são testados com substitutos em memória, como a especificação prevê. |

## Estrutura da solução

```
src/
  AuxiliarDesenvolvimento.App/              WPF, ViewModels, Views, composição em App.xaml.cs
  AuxiliarDesenvolvimento.Aplicacao/        Entidades, casos de uso e contratos, sem referência a WPF
  AuxiliarDesenvolvimento.Infraestrutura/   JSON, Git, processos, PowerShell e cliente do depurador
  depurador-java/                           Processo auxiliar Java com JDI
tests/
  AuxiliarDesenvolvimento.Aplicacao.Tests/
  AuxiliarDesenvolvimento.Infraestrutura.Tests/
```

Três projetos .NET bastam para separar interface, aplicação e infraestrutura. Uma camada de domínio separada não traz ganho nesta versão.

Seguindo o `AGENTS.md`, conceitos de domínio ficam em português e elementos técnicos em inglês: `Repositorio`, `PontoDeParada`, `ConfiguracaoDeDebug`, `RepositorioViewModel`, `IRepositorioStore`. A especificação usa `IRepositoryStore`, que foi ajustado por representar um conceito do domínio. `IBuildRunner`, `IGitRepositoryInfo`, `IContextPathSynchronizer` e `IJavaDebugger` permanecem como na especificação.

## Fase 0: validações antes da implementação

Branch: `feature/validacoes-iniciais`

1. Protótipo descartável do visualizador: janela WPF com `TextBox` somente leitura, margem de números de linha, Ctrl+G e anúncio de linha e coluna. Validar com NVDA a leitura por linha e caractere, a preservação da posição ao trocar de painel e o anúncio sob demanda.
2. Protótipo de anúncio: botão que dispara `RaiseNotificationEvent` e confirmação de que o NVDA fala a mensagem uma única vez sem perder o foco.
3. Execução do `build-copilot-context.ps1` contra um repositório de teste, confirmando na prática o contrato levantado na seção seguinte, incluindo um caminho com acentos e uma falha provocada.
4. Prova de conceito da JDI: conectar a um Spring Boot iniciado com `-agentlib:jdwp=transport=dt_socket,server=y,suspend=n,address=127.0.0.1:5005`, marcar um breakpoint e ler variáveis.

Critério de saída: os quatro resultados registrados neste documento. Se o `TextBox` falhar com NVDA, a decisão sobre o visualizador é revista antes da fase 3.

### Resultados da fase 0

| Item | Estado | Evidência |
| --- | --- | --- |
| 1. Visualizador com NVDA | Validado com NVDA | `prototipos/visualizador`, com SDK .NET 10.0.404. |
| 2. Anúncio por notificação UIA | Validado com NVDA | Botão Simular conclusão do build, atalhos e abertura de arquivo. |
| 3. Script de sincronização | Validado | Ver a execução de referência no contrato abaixo. |
| 4. Prova de conceito da JDI | Validado com aplicação Java simples e Spring Boot | `prototipos/jdi`; depuração local com Corretto 21.0.12 e Spring Boot 3.5.10. |

**Escuta com NVDA.** Realizada pelo usuário em 2 de dezembro de 2026, seguindo o roteiro abaixo:

| Passo | Resultado |
| --- | --- |
| 1. Abertura | O NVDA leu o nome do editor com o arquivo e os atalhos do texto de ajuda. O anúncio `aberto, N linhas` não foi falado. |
| 2. Leitura por linha e caractere | Funcionou, sem leitura de números de linha. |
| 3. Ctrl+G | Funcionou. |
| 4. F9 e Ctrl+L | Funcionou. |
| 5. Saída em segundo plano e retorno com Ctrl+1 | Funcionou, sem interrupção da leitura e com a posição preservada. |
| 6. Simular conclusão do build e Último status | Funcionou, com um único anúncio. |
| 7. Tab e Shift+Tab | Funcionou, sem prender o foco no editor e sem leitura de sublinhado. |

A notificação funciona quando o foco já está estável, como no botão e nos atalhos. Na abertura, ela foi disparada junto com a ativação da janela e a mudança de foco, e o NVDA descartou a mensagem ao anunciar o foco. Regra para a fase 1: anúncios que acompanham uma mudança de foco são disparados depois que o foco se estabiliza.

Na nova escuta, com o anúncio adiado para a prioridade `ApplicationIdle` do dispatcher, o NVDA falou `aberto, N linhas` ao iniciar o protótipo e depois do Ctrl+O. O texto de ajuda com os atalhos é lido quando o foco volta à janela, comportamento padrão do NVDA para a descrição do controle focado.

**Protótipo do visualizador.** `TextBox` somente leitura com margem de números de linha desenhada fora da árvore de acessibilidade, Ctrl+O, Ctrl+G, Ctrl+L para linha, coluna e breakpoint, F9, Ctrl+1 e Ctrl+2 para alternar entre Código e Saída, saída acrescentada a cada 3 segundos e anúncios por `RaiseNotificationEvent`, repetidos no campo Último status.

Verificação automatizada pela UI Automation em 2 de dezembro de 2026:

- O editor aparece como Edit com o nome `Código: AplicacaoDeExemplo.java`, recebe o foco ao abrir, expõe `HelpText` com os atalhos e informa `IsReadOnly` verdadeiro.
- O `TextPattern` navega por unidade de linha e de caractere: a linha 31 e o primeiro caractere vieram corretos, e o cursor aparece como intervalo de seleção.
- A margem de linhas não aparece na árvore, então o NVDA não a lê nem a alcança pela navegação de objetos.
- O campo Último status e o controle de abas vieram sem nome. O `Target` de um `Label` não preencheu o nome do campo, então os nomes passaram a ser definidos com `AutomationProperties.Name`. Na fase 1, todo campo precisa de nome explícito.
- Os rótulos com tecla de acesso expõem um filho Text com o sublinhado literal, como `Último _status:`. A escuta com NVDA deve confirmar se o modo de navegação lê o sublinhado.

O SDK .NET 10.0.404 está instalado para todos os usuários pelo `winget`, em `C:\Program Files\dotnet`, que já está no `PATH`. Para testar com duplo clique, `dotnet publish prototipos\visualizador -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o prototipos\visualizador\publicacao` gera `Visualizador.exe` e coloca `AplicacaoDeExemplo.java` e o PDB na mesma pasta. Sem argumento de linha de comando, o executável abre o exemplo dessa pasta. A distribuição final é self-contained e não depende dessa instalação.

Roteiro de escuta com NVDA:

1. Abrir o protótipo com `prototipos\jdi\aplicacao\AplicacaoDeExemplo.java` e confirmar que o NVDA anuncia o arquivo aberto uma única vez.
2. Ler o código com setas para cima e para baixo, por linha, e com setas laterais, por caractere. Confirmar que nenhum número de linha é lido.
3. Pressionar Ctrl+G, digitar 31 e confirmar. Verificar se o NVDA lê a linha 31 ao voltar ao editor.
4. Pressionar F9 duas vezes e confirmar os anúncios de breakpoint marcado e removido. Marcar de novo e conferir o Ctrl+L.
5. Pressionar Ctrl+2, aguardar novas linhas na saída e verificar se o NVDA não é interrompido e o cursor não se move. Voltar com Ctrl+1 e conferir com Ctrl+L se a posição foi preservada.
6. Ir com Tab até Simular conclusão do build, acionar e confirmar um único anúncio. Ir ao Último status e reler a mensagem.
7. Percorrer a janela com Tab e Shift+Tab e confirmar que o editor não prende o foco.

**Prova de conceito da JDI.** O depurador conectou em 51 ms a uma aplicação iniciada com `-agentlib:jdwp=transport=dt_socket,server=y,suspend=n,address=127.0.0.1:5005` e cumpriu o roteiro da especificação:

- Recusou um host fora do loopback antes de tentar conectar.
- Registrou dois breakpoints como pendentes porque a classe ainda não estava carregada. Na primeira requisição, ativou o da linha 31 e marcou o da linha 28 como indisponível, por não ter código executável.
- Ao parar, informou arquivo, linha, método e thread, a pilha com dois quadros, as variáveis do quadro selecionado e os campos de um objeto expandidos sob demanda. A inspeção completa levou 28 ms.
- Passou por cima de uma linha e mostrou a nova variável `premio`.
- Desconectou com `dispose`, e a aplicação continuou atendendo requisições.

Achados para as fases 4 e 5:

- O breakpoint deve ser resolvido pelo nome do arquivo com `ClassPrepareRequest.addSourceNameFilter`, e não pelo nome da classe. Um arquivo `.java` pode declarar várias classes, como `Apolice` e `CalculadoraDePremio` no exemplo, e a JDI as entrega separadamente.
- Só dá para declarar um breakpoint indisponível quando a classe que contém aquele trecho do arquivo é carregada. Até lá, ele permanece pendente.
- As variáveis locais só aparecem quando o código é compilado com `-g`. Maven e Gradle fazem isso por padrão, mas o aplicativo deve avisar quando a JVM não fornecer essas informações.
- Neste ambiente de execução do assistente, o `HttpServer` do JDK falhou ao criar o seletor NIO por uma restrição de sockets locais. Por isso, o exemplo usa `ServerSocket`. O teste com Spring Boot, que usa NIO, precisa ser feito na sessão normal do usuário.

**Repetição com Spring Boot.** Foi usado um endpoint HTTP em Spring Boot 3.5.10, com Java 21 e portas HTTP e JDWP restritas ao loopback. A requisição parou no breakpoint do endpoint. O depurador exibiu a pilha e a variável local, avançou uma linha e se desconectou. A requisição em andamento e uma segunda requisição terminaram com a resposta esperada. Em execução separada, a aplicação Java de exemplo foi compilada sem a tabela de variáveis locais. O depurador informou a ausência dos dados e completou os passos de navegação e desconexão.

## Contrato do build-copilot-context.ps1

Levantado da versão 4.0.1 do script, com o comportamento do PowerShell verificado nesta máquina.

**Execução.** Requer Windows PowerShell 5.1 ou superior. Sem política definida, o Windows usa `Restricted` e bloqueia o script. Nesta máquina, o script foi desbloqueado com `Unblock-File` e a política de `CurrentUser` passou a `RemoteSigned`, o que basta para executá-lo. Como outras máquinas podem continuar em `Restricted`, o aplicativo passa `-ExecutionPolicy Bypass`, que vale apenas para o processo iniciado:

```
powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File <script> -Repository <raiz> -Output <destino>
```

**Parâmetros.**

| Parâmetro | Padrão | Uso pelo aplicativo |
| --- | --- | --- |
| `-Repository` | `.` | Raiz cadastrada. O script recusa subpastas do repositório. |
| `-Output` | `.copilot-context` | Caminho absoluto `<pasta de publicação>\<nome-original>-ContextPath`. Um caminho relativo seria resolvido dentro do repositório. |
| `-MaxFileBytes` | 20 MiB | Não enviado. |
| `-ForceRebuild` | desligado | Não enviado na primeira versão. |
| `-Validate` | desligado | Não enviado na primeira versão. |
| `-MaxNewCommits` | 200 | Não enviado. |

**Destino.** O script grava `state.json`, `sync.lock` e `analysis-cache` no destino, e o pacote publicado em `<destino>\published`. É essa subpasta que o usuário adiciona como fonte do Copilot. O destino não pode conter o repositório.

**Limite do destino.** O script recusa qualquer pasta gerada com mais de 200 caracteres. A mais profunda é `<destino>\published\git-history\<hash do commit>`, que soma 23 caracteres mais o tamanho do hash ao destino. O destino pode ter no máximo 137 caracteres em repositórios com hash SHA-1, o padrão do Git, e 113 em repositórios SHA-256. A medição confirmou o limite: 137 caracteres passou e 138 falhou, independentemente do conteúdo do repositório.

**Limite da origem.** O Windows PowerShell 5.1 não enxerga arquivos cujo caminho completo passa de 259 caracteres, e esta máquina está com `LongPathsEnabled` desligado. O script descarta esses arquivos em silêncio: termina com código 0, não os lista no `08_SECURITY_REPORT.txt` e o `17_VALIDATION_REPORT.txt` informa `PASS`. O arquivo some de `content`, mas continua aparecendo no histórico Git, o que pode levar o Copilot a concluir que ele não existe mais. Arquivos com até 259 caracteres foram publicados; com 260 e 261, foram omitidos.

**Resultado.**

- Sucesso termina com código 0 e seis linhas na saída padrão, entre elas `Snapshot:`, `Copilot context generated:`, `Published files:` e `Sensitive exclusions:`. O resumo anunciado usa a contagem de arquivos publicados e atualizados.
- `pending: N` com N maior que zero indica histórico Git ainda não arquivado. O status informa que é preciso sincronizar de novo.
- Falha termina com código 1 e a mensagem do `throw` na saída de erro, seguida da posição no script. O aplicativo anuncia a primeira linha. As mensagens já distinguem destino de outro repositório, sincronização simultânea no mesmo destino, caminho longo, arquivo alterado durante a leitura e falha de validação, que aponta para `published\17_VALIDATION_REPORT.txt`.
- Avisos chegam na saída padrão com o prefixo localizado, como `AVISO:`.
- A saída usa a página de código do console, 850 nesta máquina. O executor precisa decodificar com a página OEM do sistema para não corromper caminhos com acentos.

**Execução de referência.** Em 2 de dezembro de 2026, contra este repositório, com destino em `%TEMP%\ctx-ferramenta\Ferramenta-ContextPath`:

| Cenário | Código | Resultado |
| --- | --- | --- |
| Primeira execução | 0 | 14 arquivos publicados, 1 commit arquivado, `17_VALIDATION_REPORT.txt` com `STATUS: PASS`, cerca de 2 segundos. |
| Segunda execução sem mudanças | 0 | 14 inalterados e o mesmo `Snapshot`. |
| Repositório apontando para `docs` | 1 | `Run against the Git repository root, not a subdirectory.` |
| Destino com 173 caracteres | 1 | `Output path is too long for conservative Windows PowerShell compatibility`. |
| Destinos de 120 a 155 caracteres em repositório de teste com commits, log de build e arquivos de caminho longo | 0 até 137, 1 a partir de 138 | A pasta do histórico Git é a primeira a passar de 200 caracteres. |
| Arquivos de origem com caminho completo de 257 a 261 caracteres | 0 | Publicados até 259. Omitidos sem aviso a partir de 260. |

Com acentos no caminho do repositório, no destino, no nome do arquivo, no conteúdo e na mensagem do commit, a sincronização terminou com código 0 e preservou os acentos em todos os arquivos publicados. A saída padrão veio na página de código 850: lida como UTF-8, `validação` virou `valida��o`; decodificada como 850, ficou correta.

**Cancelamento.** Encerrar o processo é seguro. O arquivo `published\PUBLICATION_IN_PROGRESS.txt` permanece, o bloqueio é liberado com o fim do processo e a execução seguinte reconstrói o pacote automaticamente.

## Fase 1: base da solução e cadastro de repositórios

Branch: `feature/cadastro-de-repositorios`

1. Criar a solução, os projetos, os testes e o `Directory.Build.props` com `Nullable` e `TreatWarningsAsErrors`.
2. Entidade `Repositorio` com identificador, nome original, caminho local, destino do ContextPath, comando de build opcional e configuração de debug.
3. `IRepositorioStore` implementado em JSON em `dados\repositorios.json`, com campo de versão do formato, caminhos relativos quando internos à pasta portátil, gravação atômica e erros de leitura ou escrita propagados como resultado anunciável.
4. `IGitRepositoryInfo` sobre o `git.exe`: `rev-parse --show-toplevel` para a raiz e `remote get-url origin` para o nome original, removendo o sufixo `.git` de URLs HTTPS e SSH.
5. Casos de uso: adicionar repositório, com detecção de pasta repetida e de destino em conflito; listar; remover; localizar repositório movido, atualizando apenas o caminho.
6. Proteção contra caminhos longos no cadastro, na relocalização e na alteração da pasta de publicação:
   - O destino `<pasta de publicação>\<nome-original>-ContextPath` precisa caber no limite do destino, calculado como 177 menos o tamanho do hash informado por `git rev-parse --show-object-format`. Se não couber, o cadastro não é salvo e a mensagem informa o tamanho atual, o máximo e que a solução é escolher uma pasta de publicação mais curta.
   - Ao alterar a pasta de publicação, todos os cadastros são verificados de novo, e a alteração é recusada se algum deixar de caber.
   - O aplicativo lista os arquivos com `git ls-files -c -o --exclude-standard`, a mesma descoberta do script, e avisa quando algum caminho completo passa de 259 caracteres, informando quantos são e o maior deles. O cadastro é salvo, porque o usuário pode mover o repositório depois.
6. Tela principal: lista com nome acessível, botões de ação ao lado, ordem de Tab previsível e diálogo de cadastro que mostra o nome detectado ou pede confirmação quando não houver origin.

Critério de saída: cadastrar, fechar, reabrir e relocalizar um repositório movido usando apenas teclado e NVDA.

### Resultados da fase 1

Implementada na branch `feature/cadastro-de-repositorios` em 2 de dezembro de 2026.

| Entrega | Especificação | Evidência |
| --- | --- | --- |
| Solução com `Aplicacao`, `Infraestrutura`, `App` e dois projetos de teste, com `Directory.Build.props` | Seção 7 | `AuxiliarDesenvolvimento.slnx`. Compila sem avisos com `TreatWarningsAsErrors`. |
| Entidade `Repositorio` e regras de cadastro em `CadastroDeRepositorios` | Seção 1 | 45 testes em `AuxiliarDesenvolvimento.Aplicacao.Tests`. |
| Nome original pelo remoto origin, com HTTPS, SSH, Azure DevOps e caminho local | Seção 1 | `NomeOriginalTests`. Sem origin, o diálogo pede o nome. |
| Cadastro repetido da mesma pasta e destino já usado por outro repositório | Seção 1 | `CadastroDeRepositoriosTests`. |
| `repositorios.json` e `configuracoes.json` com versão do formato, caminhos relativos dentro da pasta portátil, gravação atômica serializada e cópia `.bak` | Seção 2 | 16 testes em `AuxiliarDesenvolvimento.Infraestrutura.Tests`, incluindo recuperação da cópia e cópia da pasta do aplicativo. |
| Localizar repositório movido, preservando identificador e destino | Seções 2 e 8 | `LocalizaRepositorioMovidoPreservandoIdentificadorEDestino`. Recusa pasta de outro repositório. |
| Proteção contra caminhos longos | Contrato do script | Destino até 137 caracteres, ou 113 em SHA-256, no cadastro, na relocalização e na troca da pasta de publicação. Aviso para arquivos acima de 259 caracteres. |
| Tela principal e diálogo de cadastro | Seção 4 | Verificados pela UI Automation, ver abaixo. |

**Verificação pela UI Automation**, com uma cópia do aplicativo e dados de teste:

- Ao abrir, o foco vai para o primeiro item da lista, e o status informa a quantidade de cadastros.
- A lista se chama `Repositórios cadastrados`, tem texto de ajuda com o atalho Delete e cada item expõe `nome, caminho`. Um cadastro cuja pasta não existe expõe `nome, pasta não encontrada, caminho` e mostra o mesmo texto na tela, sem depender de cor.
- Ordem de Tab: lista, Adicionar repositório, Localizar repositório, Remover cadastro, Pasta de publicação, Alterar pasta de publicação e Último status. Todos os campos têm nome acessível.
- Adicionar este repositório pelo seletor de pastas do Windows abriu o diálogo de cadastro com o foco no nome detectado pelo origin, o destino calculado e a situação `Pronto para salvar.`. Um nome inválido mostrou o motivo na situação. Ao salvar, o status anunciou o cadastro, o foco voltou ao novo item e o arquivo foi gravado com a cópia `.bak`.
- Remover pediu confirmação com o botão Não como padrão. Depois de confirmar, o status anunciou a remoção, o foco foi para o item seguinte e o arquivo foi atualizado.
- A caixa de confirmação do Windows expõe os botões Sim e Não como painéis, sem o papel de botão. O NVDA pode não anunciá-los como botões.

**Pendências que dependem do usuário:**

1. Roteiro do critério de saída com NVDA: abrir o `src\AuxiliarDesenvolvimento.App\publicacao\AuxiliarDesenvolvimento.App.exe`, definir a pasta de publicação, adicionar um repositório, fechar, reabrir, mover a pasta do repositório e usar Localizar repositório.
2. Confirmar como o NVDA lê a caixa de confirmação da remoção. Se não anunciar os botões, ela será trocada por um diálogo WPF próprio.
3. Confirmar se o NVDA lê o texto de ajuda do campo de nome, que traz o aviso de caminhos longos quando houver.

**Limites conhecidos:**

- A troca da pasta de publicação grava primeiro os destinos e depois `configuracoes.json`. Uma falha entre as duas gravações deixa os destinos atualizados e a pasta antiga nas configurações. A tela anuncia a falha, e repetir a troca corrige o estado.
- Localizar repositório pelo seletor de pastas não foi automatizado, porque o seletor do Windows se mostrou instável sob automação. O comportamento está coberto pelos testes de aplicação.

**Destino fixo no OneDrive.** Branch `feature/publicacao-no-onedrive`, decidida com o usuário para seguir o fluxo atual dos .bat. O destino é sempre `<OneDrive do usuário atual>\<nome-original>-context-path`. O OneDrive vem da variável `OneDriveCommercial` e, na falta dela, de `OneDrive`. O destino é calculado a cada uso e deixou de ser gravado em `repositorios.json`, e a pasta de publicação saiu de `configuracoes.json` e da tela, que só a exibe. Uma cópia do aplicativo usada por outra pessoa publica no OneDrive dela. Sem OneDrive, cadastro e sincronização avisam e não prosseguem. Cadastros antigos com `destinoContextPath` continuam sendo lidos, e o campo é descartado na próxima gravação. Isso substitui a troca da pasta de publicação e o limite conhecido acima sobre ela.

- O fluxo atual tem um repositório que publica numa subpasta especial do destino. A regra fixa não cobre essa exceção; se ela continuar necessária, será um destino próprio apenas nesse cadastro.
- Hipótese a verificar: a sincronização do OneDrive pode prender arquivos durante a publicação do script, que grava muitos arquivos e mantém `sync.lock` aberto.

## Fase 2: executor de processos, build e sincronização

Branch: `feature/build-e-sincronizacao`

1. Executor de processos compartilhado: captura assíncrona das saídas padrão e de erro, código de saída, cancelamento com `Process.Kill(entireProcessTree: true)` e resultados distintos para falha ao iniciar, erro de execução e cancelamento.
2. `IBuildRunner`: executa `.bat` via `cmd.exe /c` ou a ferramenta diretamente, com a raiz cadastrada como pasta de trabalho.
3. `IContextPathSynchronizer`: chama o `powershell.exe` conforme o contrato acima, interpreta o código de saída e as linhas de resumo e impede uma segunda sincronização do mesmo repositório enquanto a primeira estiver em execução.
4. Verificação antes de cada sincronização: repete as duas verificações de caminho do cadastro, porque o repositório pode ter ganhado arquivos ou sido movido. Se algum arquivo passar de 259 caracteres, a sincronização não é iniciada, e o status lista os arquivos e indica mover o repositório para uma pasta mais curta e usar Localizar repositório. Não há opção de continuar mesmo assim, porque o pacote ficaria incompleto sem nenhuma indicação para quem o consulta.
5. Extração de causa da falha de build para Maven e Gradle, com resumo e posição no log. Sem causa identificável, usa a última mensagem capturada.
6. Status independente por repositório para build e sincronização, consulta do estado em execução, cancelamento, releitura da mensagem final e janela de log completo que preserva foco e posição de leitura durante atualizações.

Critério de saída: build com sucesso e com falha, releitura da mensagem com NVDA, abertura do log e sincronização chamando o `.ps1` diretamente.

### Resultados da fase 2

Implementada na branch `feature/build-e-sincronizacao`, criada a partir da fase 1, em 2 de dezembro de 2026.

| Entrega | Especificação | Evidência |
| --- | --- | --- |
| `ExecutorDeProcessos` com as duas saídas decodificadas na página OEM do sistema, código de saída, cancelamento da árvore de processos e falha ao iniciar | Seções 3 e 7 | `ProcessosTests`: acentos, código 3, executável inexistente e cancelamento de um `ping` em menos de 10 segundos. |
| `BuildRunnerCmd`, que executa o comando configurado com `cmd.exe /d /s /c` na raiz do repositório | Seção 3 | `.bat` em pasta com espaço retornando código 2. O `cmd.exe` cobre `.bat`, `gradlew.bat` e `mvn`, que no Windows é `mvn.cmd`. |
| `ContextPathSynchronizerPowerShell`, que chama o `.ps1` diretamente com `-Repository` e `-Output` | Seção 3 e contrato do script | Script de teste confirma os argumentos. Falha do script chega pela saída de erro com código 1. |
| `CentralDeExecucoes` com estado próprio de build e de sincronização por repositório, bloqueio de execução simultânea do mesmo tipo e cancelamento | Seção 3 | `CentralDeExecucoesTests`. |
| Verificações antes de sincronizar: script configurado, pasta encontrada, limite do destino e arquivos acima de 259 caracteres | Contrato do script | `SincronizacaoNaoIniciaComArquivoDeCaminhoLongo` e `SincronizacaoNaoIniciaComDestinoAcimaDoLimite`. |
| `InterpretadorDeBuild`, com causa do Maven, do javac e do Gradle, e última mensagem como alternativa | Seção 3 | `InterpretadoresTests`. |
| `InterpretadorDeSincronizacao`, com arquivos publicados, histórico pendente e arquivos ignorados | Contrato do script | `InterpretadoresTests`. |
| Comando de build e script de sincronização configuráveis pela interface | Seção 2 | `configuracoes.json` ganhou `caminhoDoScriptDeSincronizacao`. |
| Janela de log, com mensagem final, botão Ir para a causa, atualização sem mover o cursor e retorno ao repositório com Escape | Seções 3 e 4 | Verificada pela UI Automation. |

**Verificação pela UI Automation**, com o script real e este repositório:

- Ordem de Tab: lista, Sincronizar codebase, Executar build, Cancelar execução, Ver log do build, Ver log da sincronização, Configurar comando de build, Adicionar, Localizar, Remover, situação do build, situação da sincronização, pasta de publicação, script e último status.
- Sincronizar codebase anunciou o início e, ao terminar, `16 arquivos publicados, 16 atualizados`. O pacote foi gerado em `published`.
- Um build configurado para falhar com código 2 anunciou `falhou com código 2. Última mensagem: erro inesperado`. O log manteve os acentos de `módulo`.
- O log abriu com o foco no texto. Voltar ao repositório fechou a janela e devolveu o foco ao item do repositório.

**Correção feita durante a fase:** a gravação atômica falhava de forma intermitente com `Não foi possível remover o arquivo a ser substituído`, porque o antivírus ou o indexador do Windows prendiam o arquivo por alguns milissegundos. A substituição agora faz até 5 tentativas com espera crescente. Seis execuções seguidas da suíte passaram.

**Pendências que dependem do usuário:**

1. Roteiro do critério de saída com NVDA: configurar o script e um comando de build real, sincronizar, executar um build com sucesso e outro com falha, ouvir os anúncios de início e fim, reler a situação do build com Tab, abrir o log e usar Ir para a causa.
2. Confirmar se o NVDA continua lendo o log sem interrupção enquanto um build longo acrescenta linhas.
3. Testar com um projeto Maven ou Gradle real para conferir a causa extraída. Esta máquina não tem Maven nem Gradle.

**Limites conhecidos:**

- O cancelamento não foi verificado pela interface. Está coberto pelos testes do executor e da central.
- Build e sincronização guardam estado apenas durante a sessão. Ao reabrir o aplicativo, a situação volta a `não executado nesta sessão`.

### Escuta com NVDA das fases 1 e 2 e abas por função

**Escuta com NVDA.** Realizada pelo usuário em 2 de dezembro de 2026: cadastro, localização, remoção com confirmação, sincronização no OneDrive, build com sucesso e com falha, log, Ir para a causa e instalação de nova versão do script atendem ao esperado. Isso encerra as pendências 1 e 2 das fases 1 e 2 que dependiam do NVDA. Continuam pendentes o build com Maven ou Gradle real e o teste de debug com Spring Boot.

**Abas por função.** Branch `feature/abas-por-funcao`, a pedido do usuário. A janela principal passou a ter as abas Repositórios, Build, Sincronização e Debug, com Ctrl+1 a Ctrl+4 levando o foco à aba escolhida, além de Ctrl+Tab. A caixa Repositório selecionado, acima das abas, vale para todas, e Último status fica abaixo delas. Cada aba mostra só os comandos da sua função. A aba Debug exibe apenas a situação até a fase 5. Ao fechar a janela de log, o foco volta ao botão que a abriu, e o botão da janela passou a se chamar Fechar log.

Verificação pela UI Automation com uma cópia do aplicativo: foco inicial no repositório da lista; Ctrl+2, Ctrl+3, Ctrl+4 e Ctrl+1 focam a aba correspondente, e Tab vai ao primeiro comando; o build com falha anunciou a causa; Escape no log devolveu o foco a Ver log do build.

- Pendente de escuta com NVDA: anúncio da aba ao usar Ctrl+1 a Ctrl+4 e leitura da caixa Repositório selecionado.

### Menu de build com Maven e Gradle

Branch `feature/menu-de-build`, a pedido do usuário. O comando de build livre deu lugar a ações fixas, executadas pelo wrapper do repositório:

| Ação | Maven, `mvnw.cmd` | Gradle, `gradlew.bat` |
| --- | --- | --- |
| Clean install | `-B clean install` | `--console=plain clean build` |
| Install | `-B install` | `--console=plain build` |
| Build detalhado | `-B -e -X install` | `--console=plain --info --stacktrace build` |
| Testes | `-B test` | `--console=plain test` |
| Testes detalhados | `-B -e -DtrimStackTrace=false -Dsurefire.useFile=false test` | `--console=plain --info --stacktrace test` |
| Testar uma classe | `-B [-pl ./<módulo>] -Dtest=<classe> -Dsurefire.failIfNoSpecifiedTests=true test` | `--console=plain :<projeto registrado>:test --tests <classe>` |

- A ferramenta é detectada pelo `mvnw.cmd` ou `gradlew.bat` na raiz, com o Maven tendo prioridade quando os dois existem. Os botões Maven e Gradle da aba gravam a escolha no cadastro, no campo `ferramentaDeBuild`. Cadastros antigos com `comandoDeBuild` continuam sendo lidos, e o campo é ignorado.
- As classes de teste vêm de `git ls-files`, em `src/test/java` e `src/test/kotlin`, com nome terminado em `Test`, `Tests`, `IT` ou `TestCase`. O diálogo filtra por nome, Seta para baixo leva à lista e Enter testa a escolhida. No Maven, a ação seleciona o módulo com `-pl` quando necessário e exige que Surefire encontre a classe. No Gradle, um script de inicialização temporário consulta o diretório de cada projeto registrado nos settings e seleciona somente a tarefa `test` do projeto que contém a classe.
- As mensagens começam pelo resultado, como `Sucesso: clean install de servico.` e `Falha: testes de servico, código 1.`, e a situação do build mostra o último comando e a ferramenta.
- Não há mais `mvn` ou `gradle` do PATH como alternativa: sem o wrapper da ferramenta escolhida, o build avisa e não inicia.

Verificação pela UI Automation com um repositório de teste e wrappers que só ecoam os argumentos: Maven detectado e marcado; clean install com sucesso; testes com falha e causa anunciada; diálogo com foco no filtro, filtro por `regra`, seta para a lista e Enter executando `-Dtest=br.demo.RegraIT`; foco de volta a Testar uma classe; escolha do Gradle anunciada, gravada no cadastro e usada no install seguinte.

**Correção feita durante a verificação:** o aplicativo fechava ao abrir a aba Build, porque o CommunityToolkit lança exceção quando um comando com parâmetro de tipo valor recebe `null` antes de o `CommandParameter` ser aplicado. O parâmetro da ação passou a ser anulável.

- Pendente com o usuário: escuta com NVDA da aba Build e do diálogo de classe de teste, e um build real com Maven e com Gradle.
- No teste de classe, o Gradle exige um projeto inequívoco para o diretório encontrado. O seletor usa os projetos registrados no build principal.
- No Maven, o teste de uma classe usa `-pl` sem `-am`. Quando o módulo depende de outros módulos do projeto, rode Install antes, para que as dependências estejam atualizadas no repositório local. O comando pede que o Surefire encontre a classe, mas não garante a execução se o projeto configurar `skipTests`.

### Revisão independente integrada

O relatório `docs/relatorio-de-revisao.txt` revisou as branches da fase 0 ao menu de build. As correções da cópia consolidada foram trazidas para `feature/menu-de-build`, com estes ajustes combinados com o usuário:

- **Script 4.0.2.** As proteções novas mudaram o conteúdo do script, então a versão passou a 4.0.2 para identificar o script distribuído. A validação da raiz Git passou para antes da criação da pasta de saída e da gravação do `owner.json`, para que uma execução manual apontando para uma subpasta falhe sem associar o destino à origem errada. O `owner.json` fica na raiz do destino no OneDrive, fora de `published`, a pasta usada pelo Copilot. A mesma alteração precisa chegar à cópia oficial do script.
- **Navegação.** Os botões Voltar ao repositório sugeridos pela revisão não foram adotados. Ctrl+1 passou a levar o foco ao repositório selecionado, ou à lista quando ela estiver vazia, em vez do cabeçalho da aba. Alt+P continua focando a caixa Repositório selecionado.
- **Cópia de segurança.** Gravidade média: depois de uma recuperação, a gravação seguinte substituía a cópia válida `.bak` pelo arquivo corrompido. Os dados recuperados ficavam no arquivo principal, mas a redundância se perdia. A gravação agora preserva a cópia válida.
- **Depuração.** O teste com Spring Boot encerra a pendência do protótipo JDI. A depuração integrada ao aplicativo ainda precisa de aceite próprio.

- Pendente de escuta com NVDA: Ctrl+1 a Ctrl+4, com Ctrl+1 levando ao repositório selecionado.

## Fase 3: visualizador de código

Branch: `feature/visualizador-de-codigo`

1. Aba Código com o controle validado na fase 0, somente leitura, com margem de números de linha.
2. Ctrl+P para buscar arquivos por nome ou caminho relativo, ignorando `.git`, `target`, `build` e `node_modules`.
3. Ctrl+G para ir à linha e atalho de localização que anuncia linha, coluna e estado do breakpoint.
4. F9 para marcar ou remover breakpoint com anúncio, mantendo os breakpoints no ViewModel mesmo sem sessão de debug.
5. Indicação de breakpoint e de linha pausada com símbolo e texto na margem, nunca apenas por cor.

### Resultados da fase 3

Implementada na branch `feature/visualizador-de-codigo`, criada a partir de `main`, em 3 de dezembro de 2026.

| Entrega | Especificação | Evidência |
| --- | --- | --- |
| Aba Código, Ctrl+5, com o `TextBox` somente leitura validado na fase 0 e margem de números de linha desenhada fora da árvore de acessibilidade | Seção 6 | `PainelDeCodigo` e `MargemDeLinhas`. Verificado pela UI Automation. |
| Ctrl+P busca arquivos do repositório selecionado por nome ou caminho relativo | Seção 6 | `BuscaDeArquivos` e `ArquivosDeCodigo`, com testes. A lista vem de `git ls-files`, sem `.git` e `node_modules` em qualquer nível e sem `target` e `build`, exceto dentro de uma raiz de fontes `src/<conjunto>/<java, kotlin, groovy, scala ou resources>`, para não esconder pacotes Java chamados `build`. A ordem é caminho igual, nome igual, nome que começa pelo termo, nome que contém o termo e caminho que contém o termo. O diálogo mostra até 200 resultados e informa quantos existem. |
| Leitura do arquivo | Seção 6 | `LeitorDeCodigoNoDisco`: UTF-8 com ou sem BOM, UTF-16 com BOM e Latin-1 quando o arquivo não é UTF-8. Recusa arquivo binário e acima de 4 MiB, e recusa caminho fora do repositório, inclusive por link simbólico ou junção. |
| Ctrl+G vai para a linha e Ctrl+L anuncia linha, coluna, breakpoint, pausa e caminho | Seção 6 | `TextoDeCodigo` calcula linha e coluna pelo conteúdo, com as mesmas quebras de linha do `TextBox`, sem depender do layout da aba. |
| F9 marca ou remove o breakpoint com anúncio | Seção 6 | `PontosDeParada`, por repositório e arquivo, mantidos durante a sessão do aplicativo, sem sessão de debug. |
| Breakpoint e linha pausada indicados na margem pelos símbolos `●` e `►`, sem depender de cor | Seção 6 | `MargemDeLinhas`. A linha pausada é recebida por `CodigoViewModel.IndicarPausa`, acionado pela fase 5. |

**Verificação pela UI Automation**, com uma cópia do aplicativo e este repositório cadastrado:

- Ctrl+P abriu `Buscar arquivo em ferramenta` com o foco no filtro. O filtro `CodigoTests` mostrou `1 de 107 arquivos.`, Seta para baixo levou ao item e Enter abriu o arquivo com o foco no editor `Código: CodigoTests.cs` e o status `CodigoTests.cs aberto, 198 linhas.`.
- O `TextPattern` leu a linha do cursor. Ctrl+G com 20 levou à linha 20. Ctrl+L anunciou `Linha 20, coluna 1, sem breakpoint.` e o caminho; F9 anunciou `Breakpoint marcado na linha 20.`, e Ctrl+L passou a informar `com breakpoint`.
- Ctrl+2 e depois Ctrl+5 devolveram o foco ao editor na mesma posição. Uma linha fora do intervalo no Ctrl+G mostrou o aviso, e Escape devolveu o foco ao editor.
- A árvore do painel tem só o editor e as barras de rolagem: a margem não aparece. Tab sai do editor para Último status e Ctrl+1 volta ao repositório.

**Revisão independente do Codex.** A primeira rodada apontou quatro achados de gravidade média, todos corrigidos com testes:

- Um link simbólico ou uma junção listados pelo Git podiam exibir arquivo fora do repositório. A abertura resolve o destino final de cada parte do caminho.
- Trocar de repositório enquanto o Git listava os arquivos podia abrir o arquivo do repositório anterior. A busca é descartada com anúncio quando a seleção muda.
- A exceção por pasta `src` deixava passar saídas de build de módulos agrupados sob `src`. A exceção passou a exigir uma raiz de fontes reconhecida.
- Com mais de 200 resultados, o caminho relativo digitado por inteiro podia ficar de fora. O caminho exato passou a ser o primeiro.

Na conferência, o Codex apontou mais três pontos. Dois foram corrigidos: a busca também é descartada quando Localizar repositório troca a pasta do mesmo cadastro durante a listagem, e o Ctrl+G descarta o salto quando outro arquivo termina de abrir enquanto o diálogo está aberto. O terceiro ficou como limite conhecido, abaixo.

**Escuta com NVDA.** Realizada pelo usuário em 3 de dezembro de 2026, com o roteiro interativo. Todos os passos funcionaram:

| Passo | Resultado |
| --- | --- |
| 1. Abrir arquivo com Ctrl+P | Funcionou como esperado. |
| 2. Leitura por linha e caractere | Funcionou com setas, Ctrl+setas laterais, Home e End, sem leitura de números de linha. |
| 3. Ir para linha com Ctrl+G | Funcionou e recusou linhas fora do intervalo. |
| 4. Localização com Ctrl+L | Funcionou. |
| 5. Breakpoint com F9 | Funcionou. |
| 6. Troca de aba e retorno com Ctrl+5 | Funcionou, com a posição preservada. |
| 7. Tab, Shift+Tab e Ctrl+1 | Funcionou. |
| 8. Último status | Funcionou. |

A indicação da linha pausada e o retorno ao ponto de parada serão ouvidos na fase 5.

**Limites conhecidos:**

- Breakpoints não são gravados em disco e se perdem ao fechar o aplicativo. Não acompanham edições do arquivo feitas fora do aplicativo.
- A busca relê a lista do Git a cada Ctrl+P. Em repositórios muito grandes pode haver espera antes do diálogo abrir.
- Os links são verificados antes da leitura, e o arquivo é aberto de novo pelo nome. Trocar uma pasta do checkout por uma junção nesse intervalo de milissegundos ainda permitiria ler um arquivo externo. Como o aplicativo roda localmente com a conta do próprio usuário, isso não dá acesso a nada que ele já não tenha.
- O projeto App não tem testes automatizados. Os fluxos do `CodigoViewModel`, incluindo os descartes por seleção ou arquivo trocados, são cobertos pela UI Automation e pela revisão, não por testes de unidade.

## Fase 4: processo auxiliar Java

Branch: `feature/depurador-java`

1. Projeto Maven com `AttachingConnector` em socket restrito a `127.0.0.1`.
2. Protocolo JSON por linha. Comandos: `conectar`, `definirBreakpoint`, `removerBreakpoint`, `continuar`, `pausar`, `passarPor`, `entrar`, `sair`, `obterPilha`, `obterVariaveis`, `expandirObjeto` e `desconectar`. Eventos: `conectado`, `breakpointAtivo`, `breakpointPendente`, `breakpointIndisponivel`, `parado`, `retomado` e `desconectado`.
3. Breakpoints pendentes com `ClassPrepareRequest.addSourceNameFilter`. Use o nome do arquivo no filtro e confirme o caminho do fonte para distinguir arquivos homônimos. Considere as classes internas e as demais classes declaradas no mesmo arquivo.
4. Variáveis de objetos expandidas sob demanda por identificador de objeto, sem enviar a árvore inteira.
5. Testes JUnit com uma aplicação Java de exemplo iniciada em modo debug.

## Fase 5: integração da depuração na interface

Branch: `feature/sessao-de-debug`

1. `IJavaDebugger` na infraestrutura, iniciando o JAR com o JDK configurado e criado por uma fábrica injetada para cada sessão.
2. Estados da sessão (desconectado, conectado em execução, pausado) controlando quais comandos e atalhos ficam habilitados.
3. Painéis Variáveis e Pilha de chamadas como `TreeView` e `ListView` nativos. A seleção de um quadro atualiza as variáveis, e ao continuar os dados da pausa são retirados.
4. Resolução do local de parada a partir do `sourcePath` da JDI, procurando em `src/main/java` e `src/test/java` de todos os módulos e informando quando o arquivo estiver ausente, ambíguo ou sem a linha.
5. Anúncio de arquivo, linha e método ao parar e comando Ir ao ponto de parada.

Critério de saída: o roteiro de debug acessível dos critérios de aceite, do início ao fim, com teclado e NVDA.

## Fase 6: distribuição

Branch: `feature/distribuicao-portatil`

1. Script de publicação que gera a pasta portátil com o app self-contained e o JAR do auxiliar.
2. Atualização que preserva a pasta `dados`.
3. Execução completa dos critérios de aceite em uma máquina limpa.

## Pontos em aberto na especificação

- **Configurações globais.** A pasta de publicação passou a ser o OneDrive do usuário e o script passou a ser embutido, então `dados\configuracoes.json` deixou de existir. O caminho do JDK, quando chegar a fase de debug, volta a precisar de um lugar para ser guardado.
- **Script de sincronização.** Decidido com o usuário: o `build-copilot-context.ps1` é distribuído com o aplicativo em `scripts\build-copilot-context.ps1`, ao lado do executável, e o aplicativo sempre usa esse arquivo. A versão embutida é a 4.0.1 com a correção de caminhos longos descrita abaixo. O botão Instalar nova versão do script copia um `.ps1` escolhido para esse lugar, depois de conferir que ele declara os parâmetros `Repository` e `Output`, e guarda a versão substituída em `scripts\build-copilot-context.anterior.ps1`. A tela mostra a versão lida de `$generatorVersion`. O script calcula o próprio hash para invalidar o cache, então uma nova versão força uma reconstrução completa na sincronização seguinte.
- **Omissão silenciosa no script.** Corrigida na cópia local do script em 2 de dezembro de 2026. Quando o arquivo não é encontrado e o caminho tem 260 caracteres ou mais, ele entra em `$skipped` com o motivo e aparece no `08_SECURITY_REPORT.txt` e na contagem `other skipped` da saída. Arquivos rastreados que foram apagados continuam ignorados sem registro, como antes. A sincronização ainda termina com código 0, então o aplicativo mantém a verificação prévia que bloqueia a sincronização. A correção precisa chegar à versão distribuída do script para proteger quem o executa manualmente.
- **Caminhos longos no Windows.** Ligar `LongPathsEnabled` exige administrador e não foi testado. O Windows PowerShell 5.1 pode continuar limitado mesmo com a opção ligada, então a proteção não depende dela.
- **Política de execução.** O `-ExecutionPolicy Bypass` resolve a política local, mas uma política definida por GPO em `MachinePolicy` ou `UserPolicy` prevalece sobre ele. Nas máquinas da equipe, isso precisa ser verificado com `Get-ExecutionPolicy -List`. Se a GPO exigir `AllSigned`, o script precisará ser assinado.
- **Localização do JDK.** A depuração exige um JDK com o módulo `jdk.jdi`. A proposta é usar `JAVA_HOME` e permitir sobrescrever o caminho nas configurações globais.
