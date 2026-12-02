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

Ainda falta testar um repositório com acentos no caminho.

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

## Fase 2: executor de processos, build e sincronização

Branch: `feature/build-e-sincronizacao`

1. Executor de processos compartilhado: captura assíncrona das saídas padrão e de erro, código de saída, cancelamento com `Process.Kill(entireProcessTree: true)` e resultados distintos para falha ao iniciar, erro de execução e cancelamento.
2. `IBuildRunner`: executa `.bat` via `cmd.exe /c` ou a ferramenta diretamente, com a raiz cadastrada como pasta de trabalho.
3. `IContextPathSynchronizer`: chama o `powershell.exe` conforme o contrato acima, interpreta o código de saída e as linhas de resumo e impede uma segunda sincronização do mesmo repositório enquanto a primeira estiver em execução.
4. Verificação antes de cada sincronização: repete as duas verificações de caminho do cadastro, porque o repositório pode ter ganhado arquivos ou sido movido. Se algum arquivo passar de 259 caracteres, a sincronização não é iniciada, e o status lista os arquivos e indica mover o repositório para uma pasta mais curta e usar Localizar repositório. Não há opção de continuar mesmo assim, porque o pacote ficaria incompleto sem nenhuma indicação para quem o consulta.
5. Extração de causa da falha de build para Maven e Gradle, com resumo e posição no log. Sem causa identificável, usa a última mensagem capturada.
6. Status independente por repositório para build e sincronização, consulta do estado em execução, cancelamento, releitura da mensagem final e janela de log completo que preserva foco e posição de leitura durante atualizações.

Critério de saída: build com sucesso e com falha, releitura da mensagem com NVDA, abertura do log e sincronização chamando o `.ps1` diretamente.

## Fase 3: visualizador de código

Branch: `feature/visualizador-de-codigo`

1. Aba Código com o controle validado na fase 0, somente leitura, com margem de números de linha.
2. Ctrl+P para buscar arquivos por nome ou caminho relativo, ignorando `.git`, `target`, `build` e `node_modules`.
3. Ctrl+G para ir à linha e atalho de localização que anuncia linha, coluna e estado do breakpoint.
4. F9 para marcar ou remover breakpoint com anúncio, mantendo os breakpoints no ViewModel mesmo sem sessão de debug.
5. Indicação de breakpoint e de linha pausada com símbolo e texto na margem, nunca apenas por cor.

## Fase 4: processo auxiliar Java

Branch: `feature/depurador-java`

1. Projeto Maven com `AttachingConnector` em socket restrito a `127.0.0.1`.
2. Protocolo JSON por linha. Comandos: `conectar`, `definirBreakpoint`, `removerBreakpoint`, `continuar`, `pausar`, `passarPor`, `entrar`, `sair`, `obterPilha`, `obterVariaveis`, `expandirObjeto` e `desconectar`. Eventos: `conectado`, `breakpointAtivo`, `breakpointPendente`, `breakpointIndisponivel`, `parado`, `retomado` e `desconectado`.
3. Breakpoints pendentes com `ClassPrepareRequest`, convertendo o arquivo para o nome da classe a partir da declaração `package` e incluindo classes internas.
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

- **Configurações globais.** A pasta de publicação do Context Pack, o caminho do JDK e o caminho do script são da aplicação, não de cada repositório. A proposta é um segundo arquivo, `dados\configuracoes.json`, com a mesma gravação atômica.
- **Script de sincronização.** O `build-copilot-context.ps1` fica fora deste repositório e seu caminho entra nas configurações globais. O script calcula o próprio hash para invalidar o cache, então atualizá-lo força uma reconstrução completa na sincronização seguinte.
- **Omissão silenciosa no script.** Corrigida na cópia local do script em 2 de dezembro de 2026. Quando o arquivo não é encontrado e o caminho tem 260 caracteres ou mais, ele entra em `$skipped` com o motivo e aparece no `08_SECURITY_REPORT.txt` e na contagem `other skipped` da saída. Arquivos rastreados que foram apagados continuam ignorados sem registro, como antes. A sincronização ainda termina com código 0, então o aplicativo mantém a verificação prévia que bloqueia a sincronização. A correção precisa chegar à versão distribuída do script para proteger quem o executa manualmente.
- **Caminhos longos no Windows.** Ligar `LongPathsEnabled` exige administrador e não foi testado. O Windows PowerShell 5.1 pode continuar limitado mesmo com a opção ligada, então a proteção não depende dela.
- **Política de execução.** O `-ExecutionPolicy Bypass` resolve a política local, mas uma política definida por GPO em `MachinePolicy` ou `UserPolicy` prevalece sobre ele. Nas máquinas da equipe, isso precisa ser verificado com `Get-ExecutionPolicy -List`. Se a GPO exigir `AllSigned`, o script precisará ser assinado.
- **Localização do JDK.** A depuração exige um JDK com o módulo `jdk.jdi`. A proposta é usar `JAVA_HOME` e permitir sobrescrever o caminho nas configurações globais.
