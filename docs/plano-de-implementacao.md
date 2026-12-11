> Organização em 6 de dezembro de 2026: os protótipos de visualizador e JDI da fase 0 foram removidos da árvore atual, pois foram substituídos pelo aplicativo em src/. Os caminhos e comandos de prototipos/ abaixo são registros históricos; consulte o commit b685870 para recuperar esses arquivos. Não são instruções executáveis no checkout atual.

# Plano de implementação inicial

## Ajustes acordados após a fase 6

Em 5 de dezembro de 2026, o usuário definiu os [ajustes da versão inicial](decisoes-pos-fase6.md), a implementar sobre `feature/distribuicao-portatil` antes da integração à `main`. O documento separa decisões confirmadas, propostas e pendências. Executar aplicação fica para uma feature futura. O usuário relatou teste da fase 6 em máquina limpa, ainda sem resultados por passo ou confirmação específica de escuta com NVDA. Esta atualização é documental, sem implementação ou nova validação de código; o histórico completo das fases 3 a 6 permanece na branch de distribuição.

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
| Processo auxiliar Java | JDK 11 ou superior, Maven, JDI do módulo `jdk.jdi` e Gson empacotado no JAR | Gson evita escrever um parser de JSON. O JAR roda com o JDK configurado, pois a JDI não existe em um JRE. |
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

### Resultados da fase 4

Implementada na branch `feature/depurador-java`, criada a partir de `feature/visualizador-de-codigo`, em 3 de dezembro de 2026. O Maven 3.9.16 foi instalado em `%LOCALAPPDATA%\Programs\apache-maven-3.9.16`, depois de conferir o SHA-512 publicado pela Apache. O projeto traz o Maven Wrapper com o SHA-256 da mesma distribuição, então outra máquina compila com `src\depurador-java\mvnw.cmd -B clean package`, que baixa e confere o Maven na primeira execução. O resultado é `target\depurador-java.jar`, com o Gson embutido, executado com `java -jar` usando um JDK 21.

**Protocolo.** Uma mensagem JSON por linha, em UTF-8. Todo comando pode trazer `id`, devolvido na resposta direta e no erro correspondente.

| Comando | Campos | Resposta |
| --- | --- | --- |
| `conectar` | `host`, `porta` | `conectado` com `jvm`. Só aceita `localhost` ou endereço literal de loopback, sem consulta de DNS para outros nomes. |
| `definirBreakpoint` | `arquivo`, `linha` | `breakpointPendente`, `breakpointAtivo` com `classe` e `metodo`, ou `breakpointIndisponivel` com `motivo`. Aceito antes de conectar. |
| `removerBreakpoint` | `arquivo`, `linha` | `breakpointRemovido`. |
| `continuar`, `passarPor`, `entrar`, `sair` | | `retomado` com `motivo`, seguido de `parado` nos passos. |
| `pausar` | | `parado` com motivo `pausa`, na thread `main`, na primeira thread com código fora da plataforma ou, sem ela, na primeira thread com quadros. Se nenhuma puder ser apresentada, a aplicação é retomada e o `erro` traz o `id`. |
| `obterPilha` | | `pilha` com `quadros`: `indice`, `classe`, `metodo`, `arquivo`, `linha`. |
| `obterVariaveis` | `quadro` | `variaveis` com `nome`, `tipo`, `valor` e `objetoId` quando expansível, e `informacaoLocalAusente`. |
| `expandirObjeto` | `objetoId` | `objeto` com `campos`; vetores trazem `tamanho` e até 100 elementos. |
| `desconectar` | | `desconectado`, e o processo termina. A aplicação depurada continua em execução. |

Eventos espontâneos: `parado`, com `motivo` (`breakpoint`, `passo` ou `pausa`), `thread` e `local` com `classe`, `metodo`, `arquivo` e `linha`; `desconectado` quando a aplicação termina; e `erro`, com `comando`, `id` e `mensagem`. O `arquivo` do `local` é o caminho do fonte informado pela JVM, como `br/exemplo/Tardia.java`. A fase 5 o resolve dentro do repositório.

**Decisões:**

- O breakpoint é identificado pelo caminho relativo do arquivo no repositório. A observação usa o nome do arquivo com `addSourceNameFilter`, e cada classe preparada só é aceita quando seu caminho de fonte termina o caminho do breakpoint. Isso separa arquivos homônimos e cobre classes internas, anônimas e as demais classes do mesmo arquivo.
- Uma linha é indisponível quando está dentro do intervalo de um método carregado e não tem código. O breakpoint continua observado: se uma classe anônima ou local carregada depois tiver código na linha, ele passa a ativo.
- Breakpoints e passos suspendem só a thread do evento, para não travar outros atendimentos de uma aplicação Spring Boot. Uma segunda thread que chega a um breakpoint durante a pausa fica suspensa em fila e é apresentada depois do `continuar`.
- Os passos ignoram classes `java.*`, `javax.*`, `jdk.*`, `sun.*` e `com.sun.*`.
- Cada passo pertence à thread que o iniciou. Se outra thread estiver em fila ou parar em breakpoint antes do fim do passo, ela é apresentada com `passoInterrompido` trazendo o nome da thread do passo, cuja requisição é cancelada; um evento de passo que chegue depois do cancelamento é ignorado e a thread segue em execução.
- Os identificadores de objetos valem apenas na pausa em que foram exibidos. Depois de continuar, expandir um objeto antigo responde que a aplicação não está pausada.
- Textos são resumidos em 200 caracteres. Tipos numéricos embrulhados mostram o valor e enums mostram o nome da constante, sem invocar métodos na JVM depurada.

**Revisão independente do Codex.** Cinco achados:

- Alto: um passo podia apresentar a parada de outra thread como se fosse o resultado do passo, e a requisição do passo continuava armada. Corrigido como descrito nas decisões, com teste de duas threads. A repetição da suíte revelou a corrida residual de um evento de passo já gerado antes do cancelamento, também corrigida; dez execuções seguidas passaram.
- Médio: respostas diretas não devolviam o `id`. Corrigido em todos os comandos, com teste.
- Médio: uma desconexão concorrente podia deixar o processo esperando a entrada. `desconectar` agora sempre responde `desconectado` e encerra o laço, mesmo se a JVM já tiver fechado a conexão.
- Alto, tratado na fase 5: dois módulos com o mesmo caminho de pacote, como `a/src/main/java/br/Util.java` e `b/src/main/java/br/Util.java`, não são distinguíveis dentro da JVM, que identifica a classe pelo pacote. Quem sabe que o caminho é compartilhado é o aplicativo, que tem a lista de arquivos do repositório. Na fase 5, F9 avisa quando o caminho do pacote existe em mais de um módulo, e a resolução da parada informa a ambiguidade.
- Médio, tratado na fase 5: linhas de `package`, `import`, comentário ou em branco fora de métodos ficariam pendentes para sempre, porque o auxiliar não tem o fonte. O aplicativo tem, e na fase 5 recusa o F9 nessas linhas.

**Segunda rodada do Codex.** Três achados sobre as correções, todos corrigidos:

- O passo era reconhecido pela thread, então um evento de passo antigo da mesma thread podia ser tomado pelo passo novo. Agora o evento só vale quando sua requisição é a `StepRequest` do passo ativo.
- Uma falha ao ler o quadro da thread durante `pausar` deixava a JVM suspensa sem resposta. A pausa agora é desfeita e o `erro` traz o `id`; o mesmo vale para paradas em fila cuja thread não pode mais ser lida.
- Uma parada em fila de um breakpoint removido ainda era apresentada depois do `continuar`. Ela agora é descartada e a thread retomada, com teste.

A repetição da suíte mostrou que `pausar` podia falhar com uma thread ainda iniciando. A escolha da thread agora ignora as que não podem ser lidas e, se a `main` ainda não roda código da aplicação, usa a primeira thread com quadros.

**Terceira rodada do Codex.** Dois achados, corrigidos:

- Alto: o leitor de eventos podia já ter retirado da fila da JDI a parada de um breakpoint quando `removerBreakpoint` e `continuar` chegavam antes dele. A parada seria anunciada depois da remoção. Agora o evento só vira pausa se a requisição ainda estiver registrada; caso contrário, o conjunto de eventos é retomado. A corrida depende da ordem de bloqueio entre threads e não tem teste determinístico; a verificação na fila interna continua coberta pelo teste anterior.
- Médio: um campo numérico como `1e2147483648` lançava `NumberFormatException` fora do tratamento e encerrava o auxiliar. Os números agora são convertidos com faixa e integralidade exatas, e qualquer falha vira `erro` com o `id`, com teste de expoente, valor acima de `int` e número fracionário.

**Quarta rodada do Codex.** As duas correções anteriores foram confirmadas. Novo achado alto, corrigido: o conector `dt_socket` da JDI aplica o prazo de 5 segundos só à conexão TCP. Uma porta local que aceitasse o socket sem responder ao handshake JDWP travaria o auxiliar, inclusive para `desconectar`. A conexão agora usa uma `Connection` própria da SPI pública da JDI, com o mesmo prazo no handshake, na criação da JVM virtual e na leitura do nome e da versão. Ao expirar, o socket é fechado e o `erro` traz o `id`. Depois de conectada, a leitura deixa de ter prazo. Um teste existente fica 6 segundos ocioso antes da parada para provar que a sessão continua viva.

**Quinta rodada do Codex.** Dois achados altos sobre a correção anterior, corrigidos:

- O prazo por leitura do socket era renovado a cada fragmento recebido, e a liberação acontecia antes de registrar os breakpoints pendentes. Agora um único prazo, contado desde o início do `conectar`, fecha o socket ao expirar, a menos que a conexão já tenha sido confirmada como pronta. A confirmação acontece só depois de registrar os breakpoints pendentes. Se a falha ocorrer nesse registro, a sessão é encerrada com `desconectado` e o `erro` traz o `id`; o aplicativo inicia um novo auxiliar para tentar de novo. Esse caminho não tem teste próprio, porque exigiria um servidor JDWP falso que respondesse às primeiras consultas; ele usa o mesmo fechamento por prazo coberto pelos testes.
- Um tamanho de pacote enviado pela porta era usado para alocar memória sem limite. Pacotes acima de 64 MiB fecham a conexão como falha de protocolo.

**Sexta rodada do Codex.** Dois achados médios, corrigidos:

- O fechamento agendado podia chegar depois de `confirmarPronta`, que então aceitava uma conexão já fora do prazo. A confirmação agora compara o instante atual com o limite absoluto e recusa a conexão vencida.
- O resumo de um texto pedia à JVM o conteúdo inteiro antes de cortar em 200 caracteres. Um texto acima do limite de 64 MiB derrubaria a sessão. Agora, nas JVMs 9 ou mais novas, o resumo lê só os primeiros 200 caracteres do vetor interno da `String` (`value` em `byte[]` com `coder`). Outras estruturas usam a leitura completa, então JVMs 8 ou mais antigas continuam sujeitas ao limite.

**Sétima rodada do Codex.** Dois achados médios sobre a leitura parcial, corrigidos: o decodificador UTF-16 juntava um substituto isolado ao caractere seguinte, e o ramo de `char[]` ignorava `offset` e `count` das JVMs antigas. Cada par de bytes agora vira uma unidade `char` na ordem nativa, a reticência depende do tamanho real do texto, e o ramo de `char[]` foi removido em favor da leitura completa. O teste cobre um substituto isolado seguido de texto e um emoji atravessando o limite de 200 caracteres.

**Oitava rodada do Codex.** Um achado médio, corrigido: na saída em UTF-8, o substituto isolado e o emoji cortado no limite viravam `?`, indistinguível de um ponto de interrogação real. O corte agora recua um caractere para não partir um par, e um substituto genuinamente isolado aparece como o texto `D83D`. O cliente de teste passa cada linha pela mesma codificação UTF-8 da saída real.

**Nona rodada do Codex.** Dois achados médios, corrigidos: valores `char`, inclusive elementos de `char[]`, ainda saíam como `?` quando eram substitutos, e o corte descartava um substituto isolado na posição 200. Os `char` agora usam a mesma marcação `XXXX`, e o resumo lê 201 unidades para recuar só quando a posição 200 inicia um par completo. O teste cobre um `char[]` com um par e uma interrogação literal e um substituto isolado na posição 200.

**Décima rodada do Codex.** As correções da nona rodada foram confirmadas. Um achado médio foi aceito como limite conhecido: um substituto isolado e o texto literal `D83D` produzem o mesmo resumo. A correção completa exigiria escapar toda barra invertida, e caminhos do Windows e expressões regulares passariam a ser lidos pelo NVDA com barras duplicadas. O resumo é uma prévia legível, não uma cópia exata do valor, e a ambiguidade só aparece com texto malformado ao lado de um escape literal idêntico.

**Testes.** 16 testes JUnit compilam uma aplicação de exemplo com `-g` e a iniciam com JDWP em porta aleatória de `127.0.0.1`: recusa fora do loopback, porta sem JVM, comando inválido, parada com pilha, variáveis, objeto, enum, passo e remoção, continuação com descarte dos objetos, desconexão com a aplicação viva, breakpoint pendente que ativa ao carregar a classe, vetor expandido, linha indisponível, arquivos homônimos, entrar e sair, pausa, compilação sem variáveis locais, encerramento da aplicação, `id` nas respostas diretas, passo interrompido por outra thread , parada em fila descartada depois de remover o breakpoint, número fora da faixa, texto de 70 milhões de caracteres e texto em UTF-16 resumidos, e quatro servidores falsos: um que não responde, um que responde só ao handshake, um que envia o handshake em fragmentos além do prazo e um que anuncia pacote acima do limite. Cada falha tem de chegar dentro do prazo, com o `id`. A suíte passou em 15 execuções seguidas antes da terceira rodada e em mais 10 depois de cada rodada seguinte e também pelo wrapper, sem avisos do compilador.

## Fase 5: integração da depuração na interface

Branch: `feature/sessao-de-debug`

1. `IJavaDebugger` na infraestrutura, iniciando o JAR com o JDK configurado e criado por uma fábrica injetada para cada sessão.
2. Estados da sessão (desconectado, conectado em execução, pausado) controlando quais comandos e atalhos ficam habilitados.
3. Painéis Variáveis e Pilha de chamadas como `TreeView` e `ListView` nativos. A seleção de um quadro atualiza as variáveis, e ao continuar os dados da pausa são retirados.
4. Resolução do local de parada a partir do `sourcePath` da JDI, procurando em `src/main/java` e `src/test/java` de todos os módulos e informando quando o arquivo estiver ausente, ambíguo ou sem a linha.
5. Anúncio de arquivo, linha e método ao parar e comando Ir ao ponto de parada.

Critério de saída: o roteiro de debug acessível dos critérios de aceite, do início ao fim, com teclado e NVDA.

### Resultados da fase 5

Implementada na branch `feature/sessao-de-debug`, criada a partir de `feature/depurador-java`, em 3 de dezembro de 2026.

**Entrega:**

- `DepuradorJavaPorProcesso` inicia `java -jar depurador\depurador-java.jar` com o `java.exe` de `JAVA_HOME`, ou o `java` do `PATH`. Cada resposta é associada ao comando pelo `id`, com prazo de 30 segundos. Os eventos chegam na thread da interface antes da resposta correspondente. Se o processo terminar, os comandos pendentes falham e a sessão é encerrada com as últimas linhas do erro padrão. Sem Java instalado, a mensagem pede um JDK 21 e a variável `JAVA_HOME`.
- O projeto de infraestrutura compila o auxiliar Java com o Maven Wrapper quando os fontes mudam e copia o JAR para `depurador\` na saída e na publicação.
- `SessaoDeDepuracao` controla os estados desconectada, conectando, em execução e pausada. Ao conectar, envia os breakpoints do repositório e resume quantos ficaram ativos, pendentes ou indisponíveis. Ao continuar ou avançar, a pausa é retirada antes de enviar o comando, para que uma nova parada que chegue durante o comando não seja apagada.
- F9 recusa linhas fora de `src/main/java` ou `src/test/java`, em branco, de comentário, `package` e `import`. Avisa quando o caminho do pacote existe em mais de um módulo. Conectado, informa se o breakpoint ficou ativo no método, pendente até a classe ser carregada ou indisponível. Ctrl+L inclui o estado do breakpoint e se a execução está pausada na linha.
- A aba Debug tem o campo Porta, os botões Conectar, Desconectar, Continuar, Pausar, Passar por cima, Entrar no método, Sair do método e Ir ao ponto de parada, o campo Situação do debug, a lista Pilha de chamadas e a árvore Variáveis. A porta é salva no repositório.
- Atalhos globais: F5 conecta ou continua, Shift+F5 desconecta, F6 pausa, F10 passa por cima, F11 entra, Shift+F11 sai e Ctrl+J vai ao ponto de parada. Um atalho fora do estado certo explica o motivo em vez de ficar em silêncio.
- Ao parar, o aplicativo abre o arquivo na aba Código com o foco na linha e anuncia o motivo, o arquivo, a linha, o método e a thread. Quando o local não é resolvido, explica se o código é da plataforma Java, se o arquivo não está no repositório ou se existe em mais de um módulo.
- Enter em um quadro da pilha abre o arquivo na linha do quadro. A seleção de um quadro carrega as variáveis dele. Objetos e vetores expandem sob demanda com a seta para a direita. Ao continuar, a pilha e as variáveis são limpas.

**Revisão independente do Codex.** Quatro achados, corrigidos:

- Alto: a sessão passava a em execução antes de terminar de enviar os breakpoints salvos. Um F9 nesse intervalo podia remover um ponto que o laço de envio ainda ia definir. Agora a sessão continua em conectando até a lista enviada ao auxiliar coincidir com a lista atual, repetindo remoções e definições até estabilizar. F9 nesse intervalo só altera a lista local, que é reconciliada em seguida.
- Alto: se continuar ou avançar falhasse, a interface ficava em execução com a JVM ainda pausada. Agora a pausa anterior é restaurada e reanunciada, a menos que outra parada tenha chegado. Um comando sem resposta em 30 segundos encerra o processo auxiliar, o que fecha a conexão, retoma a JVM e encerra a sessão.
- Médio: a leitura do arquivo ao parar podia terminar depois de continuar ou desconectar e ainda trocar o arquivo, mover o foco e anunciar a parada antiga. A abertura agora confere a geração da pausa antes de exibir o código, e nada é anunciado ou consultado se a pausa mudou.
- Médio: fechar a janela não encerrava o processo auxiliar com prazo. O fechamento agora aguarda o descarte da sessão, que fecha a entrada do auxiliar e o termina à força depois de 3 segundos.

**Segunda rodada do Codex.** Quatro achados sobre as correções, corrigidos:

- Alto: fechar sem sessão chamava `Close` dentro do próprio `Closing`. O fechamento agora cancela os pedidos repetidos durante o descarte e fecha pelo `Dispatcher` depois do retorno.
- Alto: a sincronização ainda podia definir um ponto removido depois do cálculo do lote. Cada ponto é conferido na lista local logo antes do envio, e o teste exige que o ponto removido nunca seja definido.
- Médio: um prazo esgotado era tratado como recusa e restaurava a pausa. O contrato expõe `Ativo`, e a perda do auxiliar encerra a sessão em vez de restaurar a pausa.
- Médio: o foco e o cursor agendados no `Dispatcher` ainda podiam aplicar uma pausa antiga. A posição solicitada carrega a validação da geração até esses callbacks.

**Terceira rodada do Codex.** As quatro correções anteriores foram confirmadas. Dois achados novos, corrigidos:

- Alto: uma conexão podia começar enquanto o aplicativo fechava, e o processo auxiliar novo escaparia do descarte com prazo. A sessão agora marca o fechamento antes do primeiro `await` e recusa conectar, inclusive quando a listagem do Git termina depois do pedido de fechamento.
- Médio: ao trocar de quadro, a árvore de variáveis mantinha os valores do quadro anterior até a nova consulta, e uma falha deixava esses valores sob a nova seleção. A árvore agora é limpa assim que a seleção muda.

**Quarta rodada do Codex.** As duas correções anteriores foram confirmadas em parte. Dois achados, corrigidos:

- Alto: uma conexão já em andamento podia enviar os breakpoints ao auxiliar depois de o fechamento ter encerrado a entrada dele, e a exceção do fluxo fechado escaparia. A sessão confere o fechamento depois da resposta da conexão, e o envio trata fluxo fechado como auxiliar encerrado. O semáforo de escrita deixa de ser descartado, para que um envio tardio não falhe fora do tratamento.
- Médio: a falha de uma consulta de variáveis ou de pilha obsoleta ainda era anunciada. O anúncio agora só acontece se a pausa e o quadro ainda forem os atuais.

**Quinta rodada do Codex.** As duas correções anteriores foram confirmadas. Dois achados, corrigidos:

- Alto: uma falha ao gravar a porta de debug escapava do comando Conectar e podia derrubar o aplicativo. A falha agora é anunciada e a conexão não é tentada. Esse caminho não tem teste automatizado, porque o projeto não tem testes dos view models.
- Médio: se a aplicação depurada encerrasse a conexão logo depois de conectar, o aplicativo ainda anunciava a conexão como bem-sucedida. A sessão confere se o auxiliar ainda é o dela antes de devolver o resultado, com teste.

**Sexta rodada do Codex.** As duas correções anteriores foram confirmadas. Um achado médio, corrigido: com o arquivo aberto na aba Código, recompilar depois de editar e conectar de novo fazia a parada usar o texto antigo em memória, e o cursor podia cair em outra instrução. A navegação da depuração agora relê o arquivo no disco e só troca o texto exibido quando ele mudou. O F9 continua validando a linha pelo texto exibido, que é atualizado na primeira parada nesse arquivo ou ao reabri-lo com Ctrl+P.

**Testes automatizados.** 147 testes da aplicação, entre eles a resolução do fonte, as regras de breakpoint e a sessão com um depurador simulado: estados, breakpoints antes e depois de conectar, remoção durante o envio inicial, paradas resolvidas, ausentes, ambíguas e da plataforma, nova parada durante o comando de retomada, falha ao retomar e encerramento pela aplicação e pelo fechamento. 50 testes de infraestrutura, com 3 de ponta a ponta usando o JAR real e uma aplicação Java com JDWP em porta aleatória: parada, pilha, variáveis, expansão de vetor, passo, pausa e desconexão com a aplicação viva.

**Roteiro com UI Automation.** Um script envia as teclas ao aplicativo compilado, ligado a uma aplicação Java com JDWP na porta 5077, e lê o foco e o último status pela UI Automation. Os 27 passos passaram: F10 desconectado explica que não há sessão, F5 conecta, F9 recusa a linha de `import`, a parada no breakpoint coloca o foco na linha, Ctrl+L, os botões habilitados em cada estado, foco no item da pilha, variáveis do quadro `main`, expansão de `historico`, Enter no quadro, Ctrl+J, F10, Shift+F11, F11, remoção do breakpoint, F5 continuar, F6 pausar em `Thread.sleep`, Shift+F5 com a aplicação ainda em execução e o fechamento da janela conectada, sem deixar o processo auxiliar vivo. O script revelou e levou à correção do foco que ficava na lista e na árvore em vez do item, de anúncios repetidos na ordem errada, da corrida entre a resposta do passo e a nova parada e do texto da pausa em código da plataforma.

**Escuta com NVDA.** Realizada pelo usuário em 3 de dezembro de 2026 com o roteiro interativo, sobre uma cópia da publicação da fase 5 ligada a uma aplicação Java de pedidos com JDWP na porta 5005. Os 14 passos funcionaram: a aba Debug desconectada, a conexão com F5, a marcação do breakpoint, a parada ao disparar a requisição, a pilha de chamadas, as variáveis do quadro, a troca de quadro, Enter no quadro com Ctrl+J, entrar e passar por cima, sair do método com a inspeção do pedido, a remoção do breakpoint seguida de continuar, o atalho fora do estado, a pausa e a desconexão. Isso atende ao critério de saída da fase.

## Fase 6: distribuição

Branch: `feature/distribuicao-portatil`

1. Script de publicação que gera a pasta portátil com o app self-contained e o JAR do auxiliar.
2. Atualização que preserva a pasta `dados`.
3. Execução completa dos critérios de aceite em uma máquina limpa.

### Resultados da fase 6

Itens 1 e 2 implementados na branch `feature/distribuicao-portatil`, criada a partir de `feature/sessao-de-debug`, em 4 de dezembro de 2026. Decisões do usuário: a atualização é feita por um script incluído no pacote; entre o script de sincronização instalado e o do pacote, fica o mais novo; o JDK continua vindo de `JAVA_HOME` ou do `PATH`, sem configuração própria.

**Entrega:**

- `distribuicao\publicar.ps1` executa o `dotnet publish` self-contained `win-x64` em `artefatos\AuxiliarDesenvolvimento-<versão>`, confere o executável, o JAR do depurador e o script de sincronização, inclui `atualizar.cmd`, `atualizar.ps1` e `LEIA-ME.txt`, grava `versao.txt` e `manifesto.txt` com a lista de arquivos e gera o zip. A versão vem de `git describe --always --dirty` ou de `-Versao`. Uma pasta de saída que já exista é recusada sem alteração, porque pode estar em uso como instalação, e o zip é montado em `.zip.tmp` antes de substituir o anterior.
- `atualizar.cmd` chama o `atualizar.ps1` com `-ExecutionPolicy Bypass` e, aberto com duplo clique, pede a pasta em uso e espera uma tecla antes de fechar. O `atualizar.ps1` roda da pasta extraída e atualiza a pasta em uso no lugar. Antes de qualquer escrita, ele:
  - resolve os caminhos curtos 8.3 com `GetLongPathName` e recusa pastas iguais ou uma dentro da outra;
  - recusa a pasta sem o executável e recusa a atualização se o executável ou o JAR do depurador estiverem abertos, testando a abertura exclusiva, o que independe da grafia do caminho;
  - obtém um bloqueio exclusivo em `.atualizacao.lock`, apagado ao fechar, contra duas atualizações simultâneas;
  - valida os manifestos: recusa caminhos absolutos, componentes vazios ou terminados em ponto ou espaço, que o Windows normaliza, e entradas em `dados`, e trata `/` e `\` como iguais. O manifesto novo precisa listar o executável, o JAR e o script, e coincidir exatamente com os arquivos do pacote;
  - recusa junções, links simbólicos e conflitos entre arquivo e pasta nos caminhos que vai gravar ou remover. Arquivos do OneDrive, que também têm o atributo de ponto de nova análise, são aceitos;
  - no modo de linguagem restrito, explica em português que não pode continuar.
- A atualização copia os arquivos do pacote, remove apenas os listados no manifesto anterior que saíram do novo, grava o manifesto novo por último e nunca toca em `dados`. Sem manifesto anterior, nada é removido. Uma falha no meio informa o motivo, e repetir a atualização conclui o trabalho.
- O script de sincronização do pacote só substitui o instalado quando é estritamente mais novo pelo `$generatorVersion`, lido pelo prefixo numérico para aceitar sufixos como `4.0.3+local`. A troca usa `File.Replace` com o instalado em `scripts\build-copilot-context.anterior.ps1` e restaura o original se o principal sumir numa falha. Quando o instalado é igual com outro conteúdo, mais novo ou não comparável, ele é mantido, e o do pacote vai para `scripts\build-copilot-context.pacote.ps1`. A mensagem final informa a versão anterior e a nova do aplicativo, as contagens e o destino do script.
- `LEIA-ME.txt` traz os requisitos, a primeira instalação, a atualização passo a passo e o que fazer quando a política do computador bloquear o atualizador. O README explica a publicação.

**Revisão independente do Codex.** Sete rodadas com `/codex:adversarial-review --scope working-tree`, pelo script do plugin `codex@openai-codex` 1.0.6.

- Primeira rodada, seis achados, corrigidos: a republicação apagava uma saída com `dados`; junções podiam desviar cópias e exclusões; repetir depois de uma troca interrompida podia destruir o backup do script; uma pasta no lugar de um arquivo gerava falso sucesso; a detecção do depurador por linha de comando falhava com caminhos 8.3; uma versão `4.0.3+local` não era comparável e o script do usuário era trocado.
- Segunda rodada, seis achados, corrigidos: um manifesto sem o executável o apagava; `dados.\` passava pela validação; a republicação ainda apagava instalações sem `dados`, e agora qualquer saída existente é recusada; uma falha parcial do `ReplaceFile` podia destruir o backup, e os nomes `.anterior` e `.pacote` foram separados; a resolução do caminho longo enumerava ancestrais e quebrava na raiz da unidade; uma versão fora do intervalo do `System.Version` interrompia a atualização no meio.
- Terceira rodada, cinco achados. Quatro corrigidos: o manifesto precisa coincidir com os arquivos do pacote; bloqueio contra atualizações simultâneas; normalização das barras; mensagem própria para o modo de linguagem restrito. O quinto ficou como limite conhecido: se o `ReplaceFile` falhar no meio e a cópia de restauração também falhar, a reexecução instala o script do pacote. A cópia local continua em `.anterior.ps1` e pode ser reinstalada pelo aplicativo. O Codex concordou na rodada seguinte.
- Quarta rodada, dois achados médios, corrigidos: arquivos do OneDrive eram recusados como junções, e a checagem passou a usar `LinkType`; a orientação de cópia manual no modo restrito passou a preservar também a pasta `scripts`.
- Quinta rodada, um achado médio, corrigido: a mensagem do modo restrito sugeria Instalar nova versão do script, que também falha sob essa política.
- Sexta rodada, um achado médio, corrigido: o LEIA-ME não orientava quem tem o atualizador bloqueado por uma política de assinatura.
- Sétima rodada: a correção foi confirmada. Um achado médio foi recusado. Sob uma GPO `AllSigned`, um script de sincronização do pacote sem assinatura bloquearia a sincronização. Isso vale para o script embutido hoje, com ou sem o atualizador, e já está em Política de execução nos pontos em aberto. A solução é assinar os scripts na publicação, se a política for confirmada, e não verificar assinaturas no atualizador.

**Testes automatizados.** 147 testes da aplicação e 81 de infraestrutura, sendo 31 da atualização, que executam o `atualizar.ps1` real no Windows PowerShell 5.1 sobre pastas temporárias com espaços e acentos: preservação de `dados` e de arquivos fora do manifesto, remoção de obsoletos, ausência de manifesto anterior, as decisões sobre o script de sincronização, recusas por pasta sem executável, sobreposição, entradas inválidas, arquivos obrigatórios ausentes ou fora do manifesto, junção, pasta no lugar de arquivo, executável ou JAR abertos, processo vivo, atualização simultânea e modo restrito.

**Verificação manual.** `publicar.ps1 -Versao teste-fase6` gerou a pasta com 413 arquivos e um zip de 64 MB. Uma cópia da publicação usada nas fases anteriores, sem manifesto e com `dados`, foi atualizada pelo `atualizar.cmd` várias vezes: `dados\repositorios.json` ficou idêntico byte a byte, o aplicativo abriu depois e a atualização levou 3 segundos. Com o aplicativo aberto e com um `java -jar` real segurando o JAR, a atualização foi recusada sem alterar nada. O destino informado com o nome curto `GUILHE~1.MAN` foi resolvido para o caminho longo. O `publicar.ps1` recusou a pasta de saída existente.

**Pendente:**

- Escuta com NVDA do `atualizar.cmd` por duplo clique: o pedido da pasta, a mensagem de sucesso, uma mensagem de erro e a pausa final.
- Item 3: critérios de aceite completos em uma máquina limpa, a partir do zip.
- Comportamento do aplicativo sob `ConstrainedLanguage` ou `AllSigned` por GPO, que afeta a sincronização e a validação de Instalar nova versão do script. Isso já existia antes desta fase.

## Ajustes para a versão inicial após a fase 6

Branch `feature/ajustes-versao-inicial`, criada a partir de `feature/distribuicao-portatil`. O planejamento, as decisões D1 a D7 e o registro completo de cada incremento, com escopo, validações e rodadas de revisão, estão no [plano dos ajustes pós-fase 6](plano-ajustes-pos-fase6.md). Resumo em 5 de dezembro de 2026:

- **Incremento 1, Build com seleção da ferramenta.** Commit `44804f5`. Caixa Ferramenta de build como primeiro controle, botões com o comando real em inglês e ajuda em português, Cancelar build visível só durante o build e anúncio de início no clique. Build sem avisos e testes aprovados, exceto a falha ambiental conhecida de `GitCliTests`. Codex sem achados procedentes na última rodada. UI Automation e escuta com NVDA pendentes; roteiro em `docs/roteiros/incremento1-build.html`.
- **Incremento 2, Navegação por repositório.** Lista de repositórios como entrada, ambiente do repositório aberto com abas nativas, Fechar repositório com Ctrl+Shift+W e confirmação do que será cancelado. Fechamento cancela e aguarda build, sincronização, listagem de classes e depuração, com prazo único de 30 segundos. Build sem avisos, 168 testes de aplicação aprovados e UI Automation do fluxo de abrir e fechar aprovada. Sete rodadas do Codex com GPT-6.2-Sol em esforço médio; a última sem achados procedentes. Escuta com NVDA pendente; roteiro em `docs/roteiros/incremento2-navegacao.html`.
- **Execução da aplicação Spring Boot.** Shift+F10 executa e Shift+F9 depura pelo `mvnw spring-boot:run`, com perfil do Spring escolhido na aba Build e Ctrl+F2 para parar. O depurador conecta sozinho e libera o início só depois dos breakpoints. Build sem avisos e testes aprovados; cinco rodadas do Codex com GPT-6.2-Sol em esforço médio, a última sem bloqueantes e com um achado baixo aceito. UI Automation e escuta com NVDA pendentes; registro em [planejamento da execução da aplicação](planejamento-execucao-da-aplicacao.md) e roteiro em `docs/roteiros/execucao-da-aplicacao.html`.
- **Incrementos 3 a 5.** ContextPath existente, instalação em local fixo e logs de build ainda não implementados. O incremento 5 aguarda os `.bat` do Sicredi (D6).

## Pontos em aberto na especificação

- **Configurações globais.** A pasta de publicação passou a ser o OneDrive do usuário e o script passou a ser embutido, então `dados\configuracoes.json` deixou de existir. O caminho do JDK, quando chegar a fase de debug, volta a precisar de um lugar para ser guardado.
- **Script de sincronização.** Decidido com o usuário: o `build-copilot-context.ps1` é distribuído com o aplicativo em `scripts\build-copilot-context.ps1`, ao lado do executável, e o aplicativo sempre usa esse arquivo. A versão embutida é a 4.0.1 com a correção de caminhos longos descrita abaixo. O botão Instalar nova versão do script copia um `.ps1` escolhido para esse lugar, depois de conferir que ele declara os parâmetros `Repository` e `Output`, e guarda a versão substituída em `scripts\build-copilot-context.anterior.ps1`. A tela mostra a versão lida de `$generatorVersion`. O script calcula o próprio hash para invalidar o cache, então uma nova versão força uma reconstrução completa na sincronização seguinte.
- **Omissão silenciosa no script.** Corrigida na cópia local do script em 2 de dezembro de 2026. Quando o arquivo não é encontrado e o caminho tem 260 caracteres ou mais, ele entra em `$skipped` com o motivo e aparece no `08_SECURITY_REPORT.txt` e na contagem `other skipped` da saída. Arquivos rastreados que foram apagados continuam ignorados sem registro, como antes. A sincronização ainda termina com código 0, então o aplicativo mantém a verificação prévia que bloqueia a sincronização. A correção precisa chegar à versão distribuída do script para proteger quem o executa manualmente.
- **Caminhos longos no Windows.** Ligar `LongPathsEnabled` exige administrador e não foi testado. O Windows PowerShell 5.1 pode continuar limitado mesmo com a opção ligada, então a proteção não depende dela.
- **Política de execução.** O `-ExecutionPolicy Bypass` resolve a política local, mas uma política definida por GPO em `MachinePolicy` ou `UserPolicy` prevalece sobre ele. Nas máquinas da equipe, isso precisa ser verificado com `Get-ExecutionPolicy -List`. Se a GPO exigir `AllSigned`, o script precisará ser assinado.
- **Localização do JDK.** A depuração exige um JDK com o módulo `jdk.jdi`. Decidido com o usuário em 4 de dezembro de 2026: a primeira versão usa `JAVA_HOME` ou o `java` do `PATH`, sem configuração própria. O `LEIA-ME.txt` do pacote informa o requisito.

## Próximas features planejadas: editor e chat com Copilot

O [editor de código acessível](planejamento-editor-de-codigo.md) e o [chat com Copilot SDK](estudo-chat-copilot-sdk.md) são entregas futuras, sem inclusão automática na versão inicial de trabalho. O estudo do chat registra integração .NET, acessibilidade, contexto do editor, consumo e opções de reserva Microsoft 365, incluindo diferenças entre conta corporativa e pessoal.

Sequência planejada: C0, viabilidade e elegibilidade das contas; C1, chat WPF acessível; C2, contexto escolhido do editor; C3, controle de consumo e reserva explícita; C4, aplicação de sugestões após edição segura; C5, distribuição e aceite. Os critérios completos e dependências estão no estudo. C0 pode anteceder o editor; C1/C2 dependem do ciclo de repositório pós-fase 6; C4 depende de E1/E2 do editor. Nenhuma etapa C foi implementada ou testada nesta pesquisa.

### Aprofundamento do chat em 6 de dezembro de 2026

O [plano de chat, sessões e reserva](planejamento-chat-e-sessoes-copilot.md) detalha C0a/C0b (GitHub e elegibilidade Microsoft), C1a/C1b (persistência, navegação, streaming e retomada), C2 (contexto), C3a/C3b (reserva inicial e uso), C4 (sugestões futuras) e C5 (distribuição e NVDA). A primeira versão pretendida inclui guardar e alternar conversas, recuperar rascunhos e oferecer reserva Microsoft elegível. Não misturar a sessão de um serviço com a de outro. Sem elegibilidade, o chat GitHub constitui entrega parcial a aceitar explicitamente. Nenhuma etapa foi implementada nesta pesquisa.

### Prioridade antes do chat — 7 de dezembro de 2026

Após a integração do editor em andamento, entregar Ctrl+O para abrir arquivo, preservar a árvore existente e adicionar ao lado dela o botão Pesquisar arquivos. Reutilizar a busca por nome/caminho do repositório e a proteção de alterações pendentes. Este incremento precede C0 do Copilot; [critérios de aceite no plano do editor](planejamento-editor-de-codigo.md#próximo-incremento-antes-do-copilot-abertura-e-pesquisa-de-arquivos). Estado: planejado.

O escopo anterior ao Copilot inclui também navegação entre declarações com Alt+Up/Down, inspirada no IntelliJ, após Ctrl+O e o botão de pesquisa. Implementar sobre a estrutura do arquivo atual e validar que não altera o conteúdo. Conferir a dependência de provedor de símbolos/parser Java conforme os [critérios do editor](planejamento-editor-de-codigo.md#complemento-do-mesmo-incremento-navegação-entre-declarações).

### Evoluções Java registradas — 7 de dezembro de 2026

Planejar J1 (lista de símbolos e anúncio do método atual), J2 (seleção estrutural e recolhimento), J3 (orientação contextual de breakpoints preservando JDI), J4 (contexto de método/classe integrado a C2 do chat) e J5 (navegação semântica, inicialmente Ctrl+Alt+B para ir às implementações). Escopo, dependências e aceite no [plano do editor](planejamento-editor-de-codigo.md#evoluções-java-após-a-navegação-estrutural).

Tree-sitter é a base de estrutura local para J1–J4; Ctrl+Alt+B exige resolução semântica e homologação de servidor, com JDT LS como candidato. Essas evoluções não bloqueiam automaticamente o chat e não pertencem todas ao incremento imediato Ctrl+O/Alt+Up/Down. Manter distribuição por usuário e privilégios mínimos. Estado: planejado, sem implementação nesta atualização.

### Próxima entrega da frente alternativa — 8 de dezembro de 2026

Ctrl+O, pesquisa de arquivos e navegação Java Alt+Up/Down foram integrados na principal em `bbeb544`, com aceite manual ainda pendente. Próximo incremento escolhido: **J1 — Estrutura acessível do arquivo Java**, com lista pesquisável de declarações, salto direto e contexto de classe/método na consulta de posição. Reutilizar o worker existente, sem nova infraestrutura. [Escopo e critérios de aceite](planejamento-editor-de-codigo.md#próxima-entrega-da-frente-alternativa-j1--estrutura-acessível).

A nova implementação deve partir do commit integrado, reconciliando primeiro a worktree antiga. J2–J5 continuam evoluções posteriores; a outra frente do Claude mantém seu escopo próprio. Nenhum código foi alterado ao registrar esta escolha.


### J1 — Estrutura Java em worktree separada

Implementado e revisado na branch `feature/estrutura-java-acessivel`, baseada em `bbeb544`, preservando a frente principal. Estrutura pesquisável (Ctrl+F12), assinaturas/hierarquia e contexto Java no Ctrl+L. O Claude corrigiu os achados da revisão complementar e do Sol; o mesmo Sol médio confirmou as correções e o ajuste final sem novos achados. Build sem avisos/erros; 214 testes do editor e 303 da aplicação aprovados (517). Registro das rodadas, limites e roteiro no [planejamento do editor](planejamento-editor-de-codigo.md#execução-de-j1-na-worktree-alternativa).

A validação no WebView2 real e a escuta com NVDA continuam pendentes; assinaturas muito extensas são abreviadas e diferenças no trecho omitido exigem pesquisa específica ou leitura na linha. Sem commit, integração ou publicação de J1; o commit da interface aguarda a escuta do usuário conforme `AGENTS.md`.

**Migração para a worktree principal — 8 de dezembro de 2026.** A pedido do usuário, as mudanças de J1 foram trazidas para a branch `feature/ajustes-versao-inicial`, sobre `c013233` (suporte a Gradle e revisões de reserva). O código entrou por mesclagem de três vias sem conflito; o `MainWindow.xaml` reúne o texto de ajuda do Gradle e as mudanças de J1. A worktree antiga `feature/navegacao-codigo-java` não tinha nada além do já integrado em `bbeb544`. Na principal: build sem avisos, Aplicação 307/307, Editor 214/214 e Infraestrutura 153/153. Publicado em `artefatos\FADDA` como `c013233-estrutura-java`, com o roteiro `docs/roteiros/estrutura-java.html`. Escuta com NVDA pendente; sem commit.

### Menus Ações no Git — 11 de dezembro de 2026

Entrega autorizada pelo usuário para implementação direta pelo Codex, com revisões adicionais solicitadas por agy e Muse. Branch `feature/menus-acoes-git`, base `d9cc5d659a9681cf32703ee9989ecdfec99a9883`.

- Alterações e Preparadas passam a ter um único botão Ações após a lista. O menu contém as operações de arquivo antes distribuídas entre os botões. Em Preparadas, Tab segue para amend, mensagem, desativar verificação e controles de commit/envio. A ajuda informa Alt+O para acesso direto à mensagem.
- Os comandos e parâmetros permanecem os mesmos. O menu devolve o foco ao botão antes de executar o comando; operações pela lista preservam o comportamento anterior. Escape retorna ao botão. A documentação distingue essas origens de foco.
- Build Debug concluído sem avisos nem erros. Aplicação: 371/371. Editor: 288 testes existentes aprovados e dois novos casos WPF aprovados. Estes conferem o percurso com MoveFocus, foco inicial do menu, Escape roteado, invocação UI Automation de todos os itens com comandos e seleções distintos, parâmetros por ação, percurso completo de Tab/Shift+Tab até os botões de commit/envio, foco antes/depois do comando e tecla de acesso O sem perder o rascunho. Não equivalem a digitação física nem à escuta real.
- Infraestrutura: primeira execução teve 218 aprovados e 22 falhas. O teste de encerramento de processo passou isolado. O teste de atualização portátil passou ao corrigir `PSModulePath` apenas no processo de teste para os módulos do Windows PowerShell, conforme diagnóstico já registrado no planejamento de execução da aplicação. Reexecução completa com esse ambiente: 240/240 aprovados. Total final: 901 testes aprovados, somando aplicação, editor e os dois casos novos.
- Revisão Sol: GPT 6.2 Sol, esforço médio, agente `revisao_sol`, diff desta branch. Dois achados sobre a especificação corrigidos e confirmados pelo mesmo revisor; sem pendências de código reportadas. Consumo não fornecido.
- Autorização externa: após o bloqueio inicial da aprovação automática, o usuário autorizou explicitamente neste chat o envio do diff e dos fontes envolvidos ao Gemini pelo agy e ao Muse. As duas revisões foram executadas em modo somente leitura, sem terminal nos revisores; agy em `plan` com sandbox, Muse com escrita, terminal e web desativados.
- Gemini: `gemini-4-neon-medium`, esforço médio, acionado por pedido explícito do usuário. Primeira rodada sem achados bloqueantes; apontou cobertura parcial do teste e limpeza da pasta temporária, além de referências editoriais de foco. Corrigidos; segunda rodada do mesmo modelo confirmou as correções, sem regressões. O teste foi ampliado para todos os itens, ida/volta completa de Tab e limpeza após liberar serviços. A rodada também distinguiu cobertura com dublê síncrono de validação real do GitViewModel assíncrono.
- Muse: `muse-wonder-1.0`, esforço médio, acionado por pedido explícito. Sem achados bloqueantes. Sugestão baixa de desabilitar ações sem seleção/ocupado mantida como melhoria futura: os comandos preservam o comportamento anterior de anunciar a indisponibilidade, sem mudar regras Git nesta entrega. Hipótese baixa sobre atalhos globais com popup aberto incluída no roteiro manual; não foi tratada como defeito confirmado.
- Evidências externas: execuções concluídas com código zero. Pareceres em `%TEMP%\fadda-revisao-menus-acoes` (`agy-parecer.txt`, `agy-rechecagem.txt`, `muse-parecer.txt`). Diff da primeira rodada: SHA-256 `7050E6465CF08EC006633F495F83013127E20FB29F35EF20EE46CF8EC6BBD8E3`, base `d9cc5d6`; após ele, apenas testes e documentação foram ajustados. Consumo/custo não fornecidos pelos executores.
- Rechecagem Sol dos ajustes: detectou que o mesmo comando simulado e a mesma seleção não distinguiam ligações trocadas. Teste ajustado para comandos identificados por ação e objetos diferentes para cada lista; os dois casos passaram novamente. O mesmo revisor confirmou a correção, sem novos achados; `git diff --check` passou.
- Roteiro atualizado em `docs/roteiros/tela-de-git.html`, passo 18, incluindo Enter/Espaço, setas, Tab/Shift+Tab, lista vazia e rascunho. Ajuste posterior no `ContextMenu` (`MainWindow.Git.cs`) e na asserção de escopo de foco de `AcoesDoGitWpfTests` garantiu fechamento por `Escape` e aprovação também quando o executor de testes roda sem permissão de primeiro plano do Windows. Funcionalidade validada pelo usuário; escuta exaustiva de casos de borda no NVDA registrada separadamente dos testes automatizados.

- Publicação de 11 de dezembro de 2026: versão `d9cc5d6-menus-acoes` gerada com `distribuicao/publicar.ps1` em pasta temporária fora de `artefatos` e instalada em `artefatos/FADDA`, substituindo `git-stash`. Build Release concluído; dois casos WPF dos menus também aprovados em Release. Nenhum FADDA estava em execução na troca. Os 575 arquivos do pacote conferidos por SHA-256; cadastro, cópia de segurança e script de sincronização preservados e conferidos antes/depois. ZIP `artefatos/FADDA.zip` com 575 entradas na raiz fixa `FADDA`, sem dados pessoais. Roteiro `artefatos/FADDA-roteiro-de-teste.html` idêntico a `docs/roteiros/tela-de-git.html`, incluindo passo 18. Temporários de geração e recuperação da troca removidos após a conferência. SHA-256 do ZIP: `D484D4A8CCCB0933462D38329DA49D6693E22D3EB2E582D70D575D53D591713A`.

### Clonagem no cadastro — 11 de dezembro de 2026

Pedido do usuário: na tela inicial, Adicionar repositório deve oferecer clonagem via Git. Branch `feature/clonagem-repositorios`, base `d9cc5d6`, sobre as alterações dos menus Ações. O problema relatado nos rótulos do menu foi cancelado pelo usuário e não integra esta entrega.

- Fluxo: escolha entre pasta existente e Clonar via Git; endereço, nova pasta, escolha da pasta pai, situação, clonagem e cancelamento. Depois de clonar, reutiliza análise e confirmação do cadastro (nome e ContextPath), com seleção do novo item na lista.
- Implementação: contrato e validação em Aplicação, execução pelo GitCli existente e diálogo nativo WPF. Destino existente é recusado; clone usa argumentos separados, stdin fechado, cancelamento da árvore de processos e prazo de 30 minutos. Arquivos parciais são preservados. Falha ao encerrar o Git bloqueia nova tentativa naquele diálogo e informa o impedimento.
- Critérios automatizados e suíte completa: build Debug e Release sem erros ou avisos. Aplicação: 392/392 aprovados (incluindo 21 casos em `PedidoDeClonagemTests`). Editor: 298/298 aprovados (incluindo 3 casos WPF em `DialogoDeClonagemTests` e 5 casos em `CadastroComClonagemTests`). Infraestrutura: 246/246 aprovados (incluindo 6 testes em `GitCliClonagemTests`, após sincronizar o cancelamento com a criação do processo filho e o descarte de handles sob carga paralela). Total final: 936/936 testes aprovados.
- Revisões independentes: por decisão registrada do usuário, a etapa do GPT Sol foi substituída por revisão independente dupla (Gemini 4 Carbon em esforço médio e Muse Code `muse-wonder-1.0` em esforço médio, somente leitura), pois a implementação havia sido feita pelo próprio GPT. Diff inicial: SHA-256 `7F447A626CE853FA06132CE75DF1E8BA0A706E285F945BF39319C9BD1BFE4051`. Achado médio procedente corrigido em `PedidoDeClonagem.cs` (restrição de esquemas URI a `https` e `ssh` conforme a especificação e bloqueio de credenciais `usuario:senha@` na regex SCP, com 5 novos casos de teste). Suposta duplicidade de tecla Alt+P em `DialogoDeClonagem.xaml` recusada por evidência no código (`_Pasta` usa Alt+P e `P_rocurar` usa Alt+R; teclas E, P, R, S e L sem colisão). Rótulo `Fechar` após tentativa interrompida e corrida externa de sistema de arquivos mantidos como limites aceitos. Rechecagem do Muse (`muse-wonder-1.0`, esforço médio) sobre o diff atualizado (SHA-256 `F48873EAF4D65196FAA8A22CA735370B773B711E75C226986F8CCABA7157E573`, pareceres em `%TEMP%\fadda-revisao-clonagem`) confirmou todas as correções, sem regressões nem achados bloqueantes. Consumo/custo não fornecidos pelo executor.
- Validação manual e publicação: usuário confirmou validação funcional do menu Ações e do `git clone` e autorizou o commit e integração na `main`; a escuta detalhada no NVDA de cenários de erro, cancelamento e autenticação remota permanece registrada separadamente dos testes automatizados. Versão `d9cc5d6-clonagem-repositorios` publicada em pasta temporária fora de `artefatos` e instalada em `artefatos/FADDA`, preservando `dados` e script de sincronização `4.0.2` (574 entradas de manifesto conferidas por SHA-256), com `artefatos/FADDA.zip` (575 entradas na raiz fixa `FADDA`, sem dados pessoais, SHA-256 `54D391AC614DB86A35AAF8F5D876C2BA3BCDCCB8820DADD243138D8603872E74`).


## Compatibilidade do depurador com JDK 11 ou superior — 11 de dezembro de 2026

Entrega isolada em `feature/depurador-java-11`, baseada em `2abcf06`, sem alterar o checkout em uso pelo Claude. O auxiliar usa o JDK instalado indicado por `JAVA_HOME`, com fallback para `java` no `PATH` se o executável não existir nesse diretório. Não há seleção por versões exatas nem limite superior: 11 é o mínimo de compatibilidade do bytecode e das APIs, não uma versão que precise ser instalada junto de um JDK posterior. O JDK deve incluir `jdk.jdi`. O FADDA abre sem Java; build e execução de cada aplicação continuam seguindo os requisitos daquele projeto.

O auxiliar e seus testes compilam com `--release 11`. Records, pattern matching, switch expressions e Stream.toList foram substituídos por equivalentes compatíveis. A chave dos breakpoints preserva igualdade por arquivo e linha. O exemplo de teste usa uma thread daemon convencional e classe compatível com Java 11. A dependência exclusiva de testes passou para JUnit 5.13.4, cuja [documentação](https://docs.junit.org/5.13.4/user-guide/) admite Java 8 ou superior; não é distribuída no JAR. As referências ao JDK 21 nos relatos anteriores registram o ambiente usado naquelas validações, não o requisito atual.

Validação: `mvnw.cmd -B clean verify` passou no Temurin 11.0.33.1+1 e no Temurin 21.0.8.9, com 17 testes em cada execução e nenhum ignorado. O JDK 11 portátil foi obtido da Adoptium e seu SHA-256 foi conferido antes da extração, sem modificar JAVA_HOME ou PATH do usuário. O build da solução passou sem avisos nem erros. Os três testes de integração C#/JAR em `Depuracao` passaram com o JDK 11. Outras versões posteriores não foram testadas nesta entrega.

Revisão independente por GPT 6.2 Sol, esforço médio, sobre os 13 arquivos da entrega: dois achados baixos corrigidos (consulta duplicada do nome de enum via JDI e documentação de JAVA_HOME/PATH). A rodada complementar confirmou ambos resolvidos, sem novos achados. O pacote foi inspecionado: 234 classes base, incluindo Gson, com bytecode máximo 55, sem JUnit; o mesmo JAR iniciou nos JDKs 11 e 21. Escuta com NVDA não executada nesta entrega; a mensagem de Java ausente agora orienta JDK 11 ou superior. Integração direta na main autorizada pelo usuário após as validações e a revisão. As mudanças foram aplicadas sobre bd1576b, sem sobreposição com a entrega do Claude sobre logs na árvore. Não houve publicação.
