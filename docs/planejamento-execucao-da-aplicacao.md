# Planejamento: executar e depurar a aplicação

Pedido do usuário em 7 de dezembro de 2026: executar a aplicação do repositório com um atalho, como no IntelliJ e no VS Code, diferenciando execução normal e depuração e verificando qual perfil está em uso. Estado: implementado para Maven e, no incremento seguinte, para Gradle; escuta com NVDA pendente.

Motivação: no roteiro do editor unificado, o passo de depuração falhou porque a aplicação não estava em execução com o agente JDWP. Hoje o FADDA só conecta a uma JVM já iniciada em modo debug (especificação, seção 5).

## Decisões do usuário

- **Perfil.** Perfil do Spring (`spring.profiles.active`). O perfil do Maven fica fora.
- **Forma de execução.** Pelo wrapper do repositório, como o Spring Boot Dashboard do VS Code: `mvnw.cmd spring-boot:run`. Compila antes de rodar e não exige montar o classpath.
- **Atalhos.** Como no IntelliJ: Shift+F10 executa e Shift+F9 depura. Mais tarde, um menu com Alt+M substituirá a aba Build inteira.

## Comportamento proposto

1. **Perfis.** O FADDA procura `application-<perfil>.properties`, `.yml` e `.yaml` em `src/main/resources` e documentos com `spring.config.activate.on-profile` no `application.yml`. Também lê o `spring.profiles.active` padrão do `application.properties` ou `.yml`. A caixa Perfil do Spring oferece “Padrão do projeto” e os perfis encontrados. A escolha fica no cadastro do repositório, em campo opcional, sem mudar a versão do formato.
2. **Executar (Shift+F10).** Roda `mvnw.cmd spring-boot:run` na raiz, com `-Dspring-boot.run.profiles=<perfil>` quando há perfil escolhido. A saída é capturada como no build, sem bloquear a interface.
3. **Depurar (Shift+F9).** Acrescenta `-Dspring-boot.run.jvmArguments=-agentlib:jdwp=transport=dt_socket,server=y,suspend=y,address=127.0.0.1:<porta>`, com a porta de debug do cadastro. Quando a saída informa que a JVM está escutando, o FADDA conecta o depurador sozinho. Com `suspend=y`, como no IntelliJ, breakpoints da inicialização também param; se a conexão falhar, a aplicação é encerrada e o motivo é anunciado.
4. **Verificar o perfil em uso.** Ao iniciar, anuncia o perfil pedido. Quando o Spring informa os perfis ativos (“The following profiles are active” ou “No active profile set”), anuncia o perfil que a aplicação realmente usa. Ao subir (“Started … in … seconds”), anuncia a conclusão, o tempo e a porta HTTP quando aparecer na saída.
5. **Parar (Ctrl+F2).** Encerra a aplicação e todos os processos iniciados por ela; se houver depuração, ela é desconectada. Shift+F5 continua apenas desconectando o depurador.
6. **Uma execução por repositório.** Com a aplicação em execução, Shift+F10 e Shift+F9 avisam que ela já está rodando e lembram o Ctrl+F2. Fechar o repositório ou o FADDA entra na confirmação de operações em andamento e encerra a aplicação.
7. **Falhas.** Wrapper ausente, porta de debug ocupada (“bind failed”), “APPLICATION FAILED TO START” e término inesperado têm mensagens próprias. A saída completa fica disponível em Ver saída da aplicação.
8. **Interface.** Enquanto não houver o menu Alt+M, os controles ficam na aba Build: Perfil do Spring, Executar, Depurar, Parar aplicação, Situação da aplicação e Ver saída da aplicação. Os atalhos valem em qualquer aba com repositório aberto, inclusive no editor; Shift+F10 deixa de abrir o menu de contexto do Monaco.

## Fora deste incremento

- Gradle (`gradlew bootRun`): fica para o incremento seguinte, porque a depuração com porta configurável exige um script de inicialização. Atendido no [incremento seguinte](#incremento-seguinte-gradle).
- Projetos com vários módulos executáveis e escolha da classe principal.
- Variáveis de ambiente e argumentos extras da aplicação. Variáveis de ambiente atendidas no [incremento das variáveis](#incremento-seguinte-variáveis-de-ambiente); argumentos extras continuam fora.

## Validação

- Testes da montagem dos comandos (perfil, porta e escape dos argumentos), da detecção de perfis e da interpretação da saída (perfil ativo, aplicação iniciada, falha ao iniciar, porta ocupada).
- Ensaio com `governanca-cooperativa-api`: executar, depurar com breakpoint numa requisição, parar e fechar o repositório com a aplicação rodando.
- Escuta com NVDA dos anúncios e dos atalhos, registrada à parte.

## Resultado da implementação

- **Início suspenso.** O depurador Java retém o `VMStartEvent` até receber `liberarInicio`, que o FADDA envia depois de instalar os breakpoints. Assim, um breakpoint na primeira linha do `main` também para.
- **Conexão automática.** Usa a porta anunciada pela JVM e só aceita uma sessão existente do mesmo repositório e da mesma porta. Aguarda uma conexão manual em andamento e o diálogo de fechamento aberto, e desiste se a aplicação terminar ou for parada durante a espera.
- **Estado por execução.** Modo, porta HTTP e perfis efetivos ficam associados à execução que os anunciou. Um segundo Shift+F10 ou Shift+F9 durante a preparação é recusado.
- **Perfil.** A gravação do perfil é aguardada antes de iniciar e no fechamento. Se falhar, a caixa volta ao perfil gravado. A detecção aceita nomes com ponto, como `application-dev.local.yml`, exibe vários perfis ativos por padrão e prefere `.properties` ao YAML.
- **Limitação registrada.** Um processo descendente que sobreviva ao fim do Maven não é rastreado depois que o executor termina. Esse comportamento é anterior a esta entrega.
- **Validações automatizadas.** Build sem avisos. Testes: Aplicação 310/310, Infraestrutura 153/153, Editor 147/147 e depurador Java verde.
- **Revisão do Codex (Sol, médio).**
  - Rodada 1: três bloqueantes (início suspenso, modo compartilhado e corrida com F5) e achados de perfil e situação.
  - Rodada 2: um bloqueante (sessão manual em outra porta) e um achado alto (diálogo de fechamento).
  - Rodada 3: sem bloqueantes, um achado alto (conexão após parar).
  - Rodada 4: um achado alto (término espontâneo).
  - Rodada 5: sem bloqueantes. Ficou um achado baixo aceito: se Ctrl+F2 chega com a conexão já em curso, a falha do depurador ainda é anunciada depois de “Parando a aplicação”.
  - Os demais achados foram corrigidos.
- **Candidata.** `artefatos\FADDA-execucao-aplicacao`, com cópia do cadastro, e roteiro em `docs/roteiros/execucao-da-aplicacao.html`. A escuta com NVDA está pendente.
- **Situação em 7 de dezembro de 2026.** Commit feito a pedido do usuário antes da escuta com NVDA, que segue pendente com o roteiro. UI Automation não executada. A candidata só substitui `artefatos\FADDA` depois do aceite com NVDA.

## Ajuste após o primeiro teste: botões de estado e causa da falha

O usuário relatou em 7 de dezembro de 2026 que o botão Executar aplicação não mudava ao ser pressionado e que não ouviu anúncio sobre ele. Relatou também que a versão foi publicada como `FADDA-execucao-aplicacao` em vez de substituir a anterior.

- **Diagnóstico.** Por UI Automation no repositório governanca-cooperativa-api, a execução iniciava e os anúncios chegavam ao Último status. A aplicação falhava em cerca de 10 segundos por falta da variável `CPF_HASH_PEPPER`, e o FADDA anunciava a linha genérica do Maven (`[ERROR] Failed to execute goal ...`) em vez da causa.
- **Botões de estado.** Executar aplicação e Depurar aplicação viraram botões de alternância (`BotaoDeEstado`). Ficam pressionados da preparação até o fim da aplicação naquele modo, e pressioná-los de novo para a aplicação. O estado vem só do ViewModel e o Toggle por UI Automation também aciona o comando. Shift+F10 e Shift+F9 continuam só iniciando. Desistir antes de o perfil ser gravado cancela o início, e o campo de situação mostra “Preparando…” durante a preparação.
- **Causa da falha.** Sem o quadro APPLICATION FAILED TO START, o resumo usa a causa mais interna do rastro que segue “Application run failed”, sem o pacote da classe. Exemplo real: “IllegalStateException: A propriedade security.cpf.pepper (CPF_HASH_PEPPER) deve ser configurada com pelo menos 16 caracteres”.
- **Publicação.** A versão substituiu diretamente `artefatos\FADDA`, preservando `dados`. A pasta, o zip e o roteiro de `FADDA-execucao-aplicacao` foram removidos. A substituição antes da escuta com NVDA segue o pedido do usuário. Se a escuta revelar regressão, a versão anterior é recuperada recompilando o commit `6b21f86` com `distribuicao\publicar.ps1`.
- **Validações automatizadas.** Build sem avisos; Aplicação 316/316. UI Automation da versão publicada: o botão passa de Off a On ao pressionar, mostra “Preparando a execução”, volta a Off quando a aplicação termina e o motivo real é anunciado.
- **Revisão do Codex (Sol, médio).** Seis rodadas. Corrigidos: parar durante a gravação do perfil não impedia o início (P2), linha comum aceita como causa, exceções `java.lang.Exception`/`Error` rejeitadas, passo 10 fora do formulário do roteiro, campo de situação sem a preparação e retorno transitório a “Preparando” no fim. Aceito como limite: uma exceção com mensagem multilinha sem indentação faz o resumo usar a exceção externa.
- **Escuta com NVDA.** Pendente, pelo passo 10 do roteiro.

## Incremento seguinte: Gradle

Previsto em “Fora deste incremento”. Em 8 de dezembro de 2026, Executar (Shift+F10) e Depurar (Shift+F9) passam a atender repositórios Gradle, com os mesmos anúncios, botões de estado, perfil e conexão automática do depurador.

- **Comando.** `gradlew.bat --init-script <temporário> --console=plain --no-daemon --no-configuration-cache bootRun`, com `-PfaddaPerfilDoSpring=<perfil>` quando há perfil escolhido e `-PfaddaPortaDeDepuracao=<porta>` na depuração. O script de inicialização usa o mesmo mecanismo do teste de uma classe no Gradle: é gravado na pasta temporária e apagado ao fim.
- **Script de inicialização.** Só age quando há perfil escolhido ou porta de depuração, e só em tarefas `bootRun` do tipo `JavaExec`, para não quebrar uma tarefa agregadora de mesmo nome na raiz. No `doFirst` dessas tarefas: quando há perfil escolhido, junta aos argumentos os que vêm de `argumentProviders` e substitui um `--spring.profiles.active=` existente pelo perfil escolhido; na depuração, junta aos argumentos da JVM os de `jvmArgumentProviders` e troca qualquer agente JDWP (`-agentlib:jdwp`, `-Xrunjdwp`, `-Xdebug`) pelo agente com `suspend=y` em `127.0.0.1:<porta>`. Na depuração, o debug próprio do Gradle (`debugOptions`, `--debug-jvm`) é desligado quando o grafo de tarefas fica pronto, porque no Gradle 9 a propriedade já está travada no `doFirst`. Fica no `doFirst` para que `args` ou `jvmArgs` definidos no `build.gradle` não sobrescrevam a escolha.
- **Sem daemon e sem cache de configuração.** Com `--no-daemon`, a JVM da aplicação descende do processo iniciado pelo FADDA, e Ctrl+F2 a encerra junto com a árvore. Um daemon reaproveitado deixaria a aplicação fora da árvore. O custo é alguns segundos a mais no início de cada execução. `--no-configuration-cache` evita que um projeto com `org.gradle.configuration-cache=true` tente guardar o script temporário, que muda a cada execução e não seria reaproveitado.
- **Limites registrados.** O fluxo pressupõe um único módulo com `bootRun`: com vários, o Gradle seleciona todos e todos recebem a mesma porta de depuração: em paralelo eles a disputam e, em série, a primeira aplicação fica rodando e a seguinte não começa. Os perfis só são procurados em `src/main/resources` da raiz, então um único módulo executável em subpasta roda, mas seus perfis não aparecem no seletor. Os dois casos pertencem à escolha de módulo executável, que continua fora do escopo. Um agente JDWP vindo de `JAVA_TOOL_OPTIONS` ou `-agentpath:` no `bootRun` não é removido: na depuração a JVM falha com dois agentes e o motivo vem da linha do Gradle, como já acontece no Maven. Ao trocar a Ferramenta de build e executar a aplicação logo em seguida, antes de a troca ser gravada, a execução pode usar a ferramenta anterior: a janela é de milissegundos, já existia antes deste incremento e a correção exige ligar a execução da aplicação à gravação da ferramenta. O caminho temporário do script precisa passar pela validação de argumentos do cmd; um caminho recusado, antes só no teste de uma classe, agora também impede executar e depurar no Gradle, com mensagem própria.
- **Validações automatizadas.** Build sem avisos. Aplicação 307/307, Editor 185/185, Infraestrutura 153/153. Um wrapper falso confere os argumentos, o conteúdo do script e a remoção do temporário; a central de execuções confere o comando do Gradle e a falha sem `gradlew.bat`.
- **Revisão do Codex (Sol, médio).** Rodada 1: dois achados P2 corrigidos (perfil do `build.gradle` somado ao escolhido e agente JDWP duplicado); um P2 e um P3 sobre multimódulo aceitos como os limites acima. Rodada 2: os mesmos dois casos ainda ocorriam por `argumentProviders` e `jvmArgumentProviders`, corrigidos; texto do limite de vários `bootRun` corrigido. Rodada 3 interrompida pelo limite de uso. Em 8 de dezembro de 2026 a revisão final não rodou: o workspace Business do usuário ficou sem créditos do Codex. Por decisão do usuário, a revisão final passou ao Gemini, registrada abaixo.
- **Revisão independente (Claude Opus 5.5, subagente code-reviewer).** A pedido do usuário, no lugar da rodada 3 do Codex, sobre o diff com a correção do ensaio. Sem achado bloqueante no código. Confirmou que `-XX:TieredStopAtLevel=1`, acrescentado pelo `BootRun` no `exec()` depois do `doFirst`, não interfere no agente. Achados baixos de documentação e do roteiro corrigidos: estado e texto de Gradle desatualizados no início deste documento, junção dos providers descrita como incondicional, passo 12 sem a porta de depuração livre depois de Ctrl+F2 e o limite do JDWP por `JAVA_TOOL_OPTIONS`. Pela regra do `AGENTS.md`, este parecer não substitui a revisão do Codex.
- **Revisão final (Gemini 4 Neon XHigh, `agy` 1.5.25, modo `plan` com `--sandbox`).** No lugar do Codex, por decisão do usuário, recebendo requisitos, diff e evidências sem os pareceres anteriores. Sem achado bloqueante. Corrigidos: `bootRun` filtrado só pelo nome, que quebraria com uma tarefa agregadora `bootRun` na raiz (médio); ausência de `--no-configuration-cache` e `doFirst` registrado mesmo sem perfil nem porta (médio); `args` e `jvmArgs` sem guarda de nulo (baixo); testes do Gradle na central de execuções e da porta inválida no Gradle, e o passo 4 do roteiro que citava só o Maven (baixos). A corrida ao trocar a ferramenta foi aceita como limite, acima. Na rodada 2, de confirmação, o Gemini deu os cinco achados como resolvidos ou aceitos, sem regressão nos caminhos alterados e sem achado bloqueante.
- **Ensaio com Gradle real.** Com autorização do usuário, projeto do Spring Initializr com Gradle 9.9.3 e Spring Boot 4.2.0, cujo `bootRun` força `--spring.profiles.active=prod` em `args`, `qa` por `argumentProviders`, JDWP na porta 15999 por `jvmArgumentProviders` e `debugOptions` na porta 15998. Direto pelo comando: só o perfil `local` ficou ativo e, na depuração, a JVM teve um único agente, em `127.0.0.1:5077` com `suspend=y`. O ensaio revelou que `debug = false` no `doFirst` falha no Gradle 9 (“The value for property 'enabled' is final”); corrigido como descrito acima. Pela versão publicada, com UI Automation num cadastro de ensaio: Depurar aplicação conectou o depurador sozinho na porta 5077, anunciou “Perfil ativo: local.” e “Aplicação iniciada em 2,1 segundos, na porta 18081.”; Executar aplicação subiu em 13 segundos com o mesmo anúncio. Nos dois casos, Parar aplicação voltou o botão a não pressionado, nenhuma JVM do ensaio sobrou e as portas 18081, 5077, 15998 e 15999 ficaram livres. A árvore observada foi cmd, cliente do Gradle, daemon de uso único e aplicação. Depois das correções da revisão do Gemini, novo ensaio offline, pelo comando, num projeto multimódulo com `bootRun` agregador (`DefaultTask`) na raiz dependendo de `:app:bootRun`, `org.gradle.configuration-cache=true` e o mesmo `bootRun` hostil no módulo: a depuração subiu sem erro com um único agente em `127.0.0.1:5077` e só essa porta escutando; a execução normal teve só o perfil `local` ativo; encerrar a árvore liberou as portas e não deixou JVM.
- **Escuta com NVDA.** Pendente, pelo passo 12 do roteiro.

## Incremento seguinte: variáveis de ambiente

Pedido do usuário em 8 de dezembro de 2026: seguir para a próxima evolução da execução. Motivação real: o `governanca-cooperativa-api` lê `${CPF_HASH_PEPPER:}` no `application.yaml` e não sobe sem essa variável, o que fez o primeiro teste falhar. No início, o usuário não escolheu onde guardar os valores; seguiu-se a recomendação, com a alternativa registrada no passo 7 de `docs/roteiros/variaveis-de-ambiente.html`. Em 8 de dezembro de 2026, depois do commit, o usuário decidiu manter as variáveis no cadastro, cifradas, e não ler um arquivo `.env` do repositório.

- **Cadastro.** Cada repositório guarda uma lista de variáveis (nome e valor). Nomes aceitam letras ASCII, dígitos e `_`, sem começar por dígito, e não se repetem, sem diferença entre maiúsculas e minúsculas, como no Windows. Valores não aceitam caractere nulo.
- **Proteção.** No `repositorios.json`, o valor fica cifrado com a proteção de dados do Windows (DPAPI) do usuário atual. O nome fica legível. Um valor que não pode ser decifrado, como na pasta copiada para outro usuário ou computador, fica marcado como indisponível: a execução recusa com mensagem que pede para informá-lo de novo.
- **Execução.** Shift+F10 e Shift+F9 passam as variáveis no ambiente do processo do wrapper, herdadas pela JVM da aplicação, no Maven e no Gradle. Os valores não entram na linha de comando, no texto do comando nem nos anúncios. O anúncio de início diz quantas variáveis foram aplicadas.
- **Interface.** Na aba Build, o botão Variáv_eis de ambiente (Alt+E) abre um diálogo com a lista de variáveis do repositório, os campos Nome e Valor e os botões Adicionar ou atualizar, Remover, Salvar e Cancelar. Selecionar um item preenche os campos. O valor é exibido em texto comum, para que o NVDA o leia. Uma variável com valor indisponível só muda quando se digita um novo valor ou se usa Remover; Salvar sem mexer nela a preserva. O campo Situação, somente leitura, guarda a última mensagem, e os anúncios saem depois da troca de foco.
- **Fora deste incremento.** Argumentos extras da aplicação e variáveis aplicadas ao build e aos testes. A leitura de `.env` foi descartada por decisão do usuário: os valores ficam só no cadastro cifrado.

### Revisão e validação

- **Revisão.** O Codex (GPT 6.2 Sol, médio) recusou a revisão em 8 de dezembro de 2026 com “Your workspace is out of credits”. Pela decisão do usuário para esse cenário (“troque a revisão do codex para a revisão do agy usando o neon no máximo”), a revisão obrigatória passou à reserva 1: Gemini 4 Neon XHigh pelo `agy`, somente leitura e sem terminal.
- **Primeira rodada do Gemini: bloquear.** Achados procedentes e corrigidos:
  - Salvar ou Enter na lista trocava uma variável indisponível por valor vazio. Agora ela é preservada, e aplicar um valor vazio sobre ela pede um valor novo ou Remover.
  - Alt+I conflitava com `install` (Maven) e `build --info` (Gradle) na aba Build; o atalho passou a Alt+E.
  - O fechamento do repositório não aguardava a gravação das variáveis, e o diálogo abria durante o fechamento.
  - Uma falha do DPAPI ao cifrar escapava em outras gravações do cadastro; virou `FalhaDeOperacaoException`.
  - Anúncios simultâneos à troca de foco, HelpText da lista sobrescrito, foco na lista em vez do item e situação fora do Tab.
  - Um elemento nulo em `variaveisDeAmbiente` não acionava a recuperação pelo `.bak`.
  - O anúncio de início era contraditório quando havia variável recusada; o aviso de próxima execução não valia durante a preparação; um valor decifrado com caractere nulo não era recusado.
  - O texto de `VariavelDeAmbiente` mostrava o valor; agora mostra só o nome.
  - A correção levou novos testes: Gradle com caracteres especiais do cmd, build sem as variáveis, nulo no arquivo, limite do nome e valor vazio no DPAPI.
- **Segunda rodada do Gemini: aprovar com ressalvas.** Todos os achados da primeira rodada foram confirmados. As ressalvas, de baixa severidade, foram corrigidas:
  - os caminhos do passo 8 do roteiro tinham caracteres de controle;
  - o foco em item fora da área visível chamava `UpdateLayout` antes de `ScrollIntoView`;
  - Salvar podia gerar dois anúncios ou anunciar depois de a janela fechar; agora sai só o último, e apenas com o diálogo visível;
  - um teste pela central confirma que o build não recebe as variáveis do cadastro.
- **Terceira rodada do Gemini: aprovar.** As quatro ressalvas foram confirmadas como resolvidas, sem novas regressões.
- **Aceito como limite.** O diálogo e o ViewModel não têm testes automatizados de interface; o comportamento é conferido pelo ensaio por UI Automation e pela escuta com NVDA.
- **Validação.** Build sem avisos. Testes: Aplicação 326/326, Editor 218/218, Infraestrutura 159/159. No ensaio por UI Automation, o valor foi gravado cifrado e chegou à aplicação, que passou da validação de `CPF_HASH_PEPPER` e parou depois por falta do PostgreSQL local. A versão `variaveis-de-ambiente` substituiu `artefatos\FADDA` mantendo `dados`, com o roteiro em `artefatos\FADDA-roteiro-de-teste.html`. A escuta com NVDA segue pendente.
