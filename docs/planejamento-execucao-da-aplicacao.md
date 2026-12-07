# Planejamento: executar e depurar a aplicação

Pedido do usuário em 7 de dezembro de 2026: executar a aplicação do repositório com um atalho, como no IntelliJ e no VS Code, diferenciando execução normal e depuração e verificando qual perfil está em uso. Estado: planejado, sem implementação.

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

- Gradle (`gradlew bootRun`): fica para o incremento seguinte, porque a depuração com porta configurável exige um script de inicialização. Enquanto isso, o FADDA avisa que a execução ainda só atende Maven.
- Projetos com vários módulos executáveis e escolha da classe principal.
- Variáveis de ambiente e argumentos extras da aplicação.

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
