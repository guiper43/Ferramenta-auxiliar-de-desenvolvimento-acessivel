# Especificação da Ferramenta auxiliar de desenvolvimento acessível (FADDA)

Especificação funcional e técnica da primeira versão

As [decisões após a fase 6](decisoes-pos-fase6.md), registradas em 5 de dezembro de 2026, complementam esta especificação para a próxima entrega: navegação por repositório, seleção Maven/Gradle, ContextPath existente, logs por repositório e instalação de uso fixa. Nos pontos explicitamente alterados, as decisões confirmadas desse complemento substituem as regras anteriores. Os detalhes marcados como pendentes ainda não são critérios fechados de implementação.

Aplicativo nativo e portátil para Windows, operável com teclado e NVDA. A primeira versão reúne cadastro de repositórios, execução de build, sincronização do ContextPath e depuração Java local. A lista de repositórios é o ponto de partida para todas essas ações.

## 1. Cadastro de repositórios

- **Adicionar repositório.** O usuário seleciona a pasta local. O aplicativo valida que ela pertence a um repositório Git, identifica sua raiz e lê o nome original a partir do remoto origin. Mostra o nome antes de salvar. Se não houver origin ou o nome não puder ser extraído, solicita a confirmação do nome original.

- **Nome do pacote.** O destino é fixo: `<OneDrive do usuário atual>\<nome-original>-context-path`, o mesmo padrão do fluxo atual com os .bat. Por exemplo, seguros-auto-simulacao gera seguros-auto-simulacao-context-path no OneDrive de quem está usando o aplicativo. O destino é calculado a cada uso e não é gravado no cadastro. Cada cadastro tem um identificador próprio. O aplicativo detecta cadastro repetido da mesma pasta e sinaliza se outro repositório já usa o mesmo nome original, e portanto o mesmo destino.

- **Repositórios salvos.** O cadastro aparece na lista da tela inicial logo após ser salvo. Enter ou Abrir repositório abre o ambiente do repositório, com as funções Código, Build, Debug e Sincronização, sem escolher a pasta novamente.

## 2. Portabilidade e persistência

O aplicativo é distribuído em uma pasta extraível. A proposta é publicar o WPF com o runtime .NET incluído, usando os executáveis de Git, PowerShell e JDK disponíveis conforme a ação. As operações usam as permissões da conta atual.

O arquivo dados\repositorios.json fica ao lado do executável. Guarda versão do formato, identificador, nome original, caminho local, ferramenta de build escolhida, Maven ou Gradle, e configurações de debug. Caminhos internos à pasta portátil podem ser relativos. Credenciais ficam fora desse arquivo.

A gravação usa um arquivo temporário no mesmo diretório e substituição do arquivo anterior após a validação, com uma cópia de recuperação. As gravações são serializadas e erros de leitura ou escrita são anunciados. Ao atualizar o app, preserva-se a pasta dados. Ao migrar de máquina, a ação Localizar repositório atualiza o caminho sem perder o cadastro.

## 3. Build e sincronização

- **Executar build.** A aba Build oferece Maven, com o mvnw.cmd, e Gradle, com o gradlew.bat. O primeiro controle da aba é a caixa Ferramenta de build. A ferramenta é detectada pelo wrapper presente na raiz quando não há escolha salva, pode ser trocada pelo usuário, e a escolha fica no cadastro. As ações são clean install, install, build detalhado, testes, testes detalhados e teste de uma única classe. No Gradle, clean install e install equivalem a clean build e build. Cada botão mostra o comando real em inglês, como Executar clean install ou Executar build, e a ajuda explica em português o que ele faz. Os botões de build são botões de estado: o do build em andamento fica pressionado, e acioná-lo de novo cancela o build; não há botão Cancelar build. As ações principais também ficam no menu Alt+M. O teste de uma classe abre a lista das classes de teste encontradas em src/test/java e src/test/kotlin, com filtro por nome. Pelo menu, o teste de classe roda direto a classe de teste aberta no editor, e, com o cursor dentro de um método da classe de teste, um item roda só esse método (`-Dtest=Classe#metodo` no Maven e `--tests Classe.metodo` no Gradle). O método vem da estrutura do editor, só em arquivos Java, e vale para qualquer método declarado direto na classe de teste do arquivo, anotado ou não; métodos de classes internas ficam fora dessa opção. Os itens do menu não se apresentam como itens de marcar: enquanto uma ação roda, o nome do item muda para a ação de parar (por exemplo, Parar execução da aplicação, Parar todos os testes ou Parar o teste do método), e acioná-lo com Enter cancela; nos itens de executar e depurar a aplicação, o atalho anunciado passa de Shift+F10 ou Shift+F9 para Ctrl+F2. Enquanto um método roda, o menu mostra o item de parar desse método. A pasta de trabalho é a raiz cadastrada.

- **Sincronizar codebase.** Inicia o PowerShell diretamente com o build-copilot-context.ps1 e os argumentos do cadastro, sem passar por um .bat. O adaptador usa o contrato real do script para informar origem e destino. O script é distribuído com o aplicativo, na pasta scripts ao lado do executável, e não precisa ser configurado. Para evoluí-lo, Instalar nova versão do script substitui o arquivo embutido por outro .ps1 que declare os parâmetros Repository e Output e guarda a versão anterior. A pasta de publicação é o OneDrive do usuário atual, lido das variáveis OneDriveCommercial ou OneDrive, e não pode ser alterada pela interface. Sem OneDrive, a sincronização e o cadastro avisam e não prosseguem. O aplicativo também recusa a publicação quando a origem e o destino coincidem ou quando uma pasta contém a outra.

- **Resultado da sincronização.** O status mostra o resultado reportado pelo script para a geração ou atualização do pacote. Se o destino for uma pasta sincronizada por um serviço externo, a confirmação desse serviço depende de uma integração própria.

- **Resultado do build.** O código de saída determina o estado final. Quando a saída traz uma causa identificável, o aplicativo mostra o resumo e permite ir ao trecho correspondente. Caso contrário, exibe a mensagem final capturada e oferece acesso ao log completo.

Build e sincronização têm status próprios por repositório. O aplicativo captura a saída padrão e a saída de erro sem bloquear a interface. Em execução, o usuário consulta o estado ou solicita cancelamento. O build é cancelado pelo próprio botão de estado. O botão Cancelar sincronização só aparece enquanto a sincronização do repositório aberto está em execução; se ele some com o foco, o foco vai ao campo de situação da mesma aba. No fim, pode reler a mensagem final e abrir a saída completa. Falha ao iniciar, erro de execução e cancelamento têm mensagens distintas.

## 4. Fluxo de teclado e NVDA

A tela inicial oferece uma lista com nome acessível e uma ordem de Tab previsível. As ações ficam próximas à lista. Abrir, Localizar e Remover cadastro ficam indisponíveis enquanto nenhum repositório está selecionado, como na lista vazia; Adicionar repositório fica sempre disponível. Ao abrir um repositório, a janela troca a lista pelo ambiente daquele repositório: o título mostra o nome, a aba Código vem primeiro e o foco vai para a árvore de arquivos. As funções ficam em abas nativas, navegáveis com Ctrl+Tab: Código (Alt+1 leva à árvore), Build (Alt+2), Debug (Alt+3) e Sincronização (Alt+4). Alt+M abre o menu do repositório, nesta ordem: Executar aplicação, Executar debug, Executar todos os testes, Executar somente essa classe de teste, Executar somente o método (só com o cursor num método de teste) e os submenus Build, com os demais builds, a ferramenta e o perfil do Spring, o log do build e a sincronização, e Execução e debug, com Parar aplicação, a saída da aplicação, as variáveis de ambiente, os comandos de depuração e a porta de debug. Os atalhos de código e depuração só valem com um repositório aberto. Fechar repositório, ou Ctrl+Shift+W, volta à lista com o foco no item do repositório. Se houver build, sincronização ou depuração em andamento, uma confirmação lista o que será cancelado, com o foco em Não; ao confirmar, o aplicativo cancela tudo e só volta à lista depois do término confirmado. A depuração apenas se desconecta, e a aplicação depurada continua em execução. Fechar a janela segue o mesmo fluxo. Nenhuma informação necessária depende apenas de cor.

O NVDA anuncia conclusão, falha ou breakpoint uma vez por evento. A mensagem fica disponível para consulta sob demanda. A atualização da saída em segundo plano preserva o foco, a seleção e a posição de leitura. Mudanças de foco ocorrem quando o usuário aciona um comando de navegação.

A interface usa controles nativos WPF e expõe nomes, estados e notificações pela UI Automation. A leitura de código, o retorno ao ponto de parada e os anúncios de status devem ser validados no Windows com NVDA já na primeira versão.

## 5. Depuração Java na primeira versão

O usuário seleciona um repositório e conecta o app a uma JVM local, como uma aplicação Spring Boot já iniciada em modo debug. O endereço fica restrito ao loopback. A interface expõe conexão, execução, pausa e desconexão. Os atalhos de passo e inspeção ficam disponíveis nos estados em que a JVM aceita essas ações.

Um processo auxiliar Java conecta à JVM via JDWP usando a JDI do JDK. O WPF recebe eventos de parada e envia comandos por um canal local. A JDI fornece controle da execução, pontos de parada, pilha e variáveis disponíveis na thread suspensa. [<u>Referência da JDI no JDK 21</u>](https://docs.oracle.com/en/java/javase/21/docs/api/jdk.jdi/module-summary.html)

- **Sessão.** O usuário marca ou remove breakpoints, avança, entra ou sai de um método, continua a execução e encerra a conexão. A interface diferencia breakpoint ativo, pendente de carregamento da classe e indisponível na linha escolhida.

- **Inspeção.** Os painéis Código, Variáveis e Pilha de chamadas são navegáveis pelo teclado. A seleção de um quadro atualiza as variáveis daquele ponto. Campos de objetos podem ser expandidos sob demanda. Ao continuar, os dados da pausa são retirados da visualização ativa.

- **Localização.** O app anuncia arquivo, linha e método ao parar. Se o código local estiver ausente, ambíguo ou sem correspondência de linha, informa a condição e mantém a inspeção disponível quando a JVM fornecer os dados. A ação Ir ao ponto de parada abre o local resolvido e move o cursor para a linha.

## 6. Visualizador de código integrado

Evolução planejada: o usuário solicitou edição e salvamento de código, documentados no [planejamento do editor acessível](planejamento-editor-de-codigo.md). A seleção do componente depende de protótipo com NVDA. Os parágrafos abaixo descrevem o comportamento atual de somente leitura, que permanece até a implementação e o aceite da nova feature.

Arquivos locais do repositório abrem em modo somente leitura na aba Código. A margem exibe números de linha. O conteúdo mantém a navegação por caracteres e linhas do leitor de telas, com numeração falada sob demanda. O atalho de localização informa linha, coluna e estado do breakpoint.

- **Alt+1.** Leva à árvore Arquivos do repositório, à esquerda do código, no arquivo aberto. A árvore mostra pastas antes de arquivos, junta as pastas que só têm uma subpasta e usa as setas do controle nativo para expandir, recolher e navegar. Enter abre o arquivo no código, e Escape volta ao código.

- **Ctrl+F4.** Fecha o arquivo aberto na aba Código, a partir do código ou da árvore. O código volta ao estado sem arquivo, o fechamento é anunciado e o foco continua onde estava. Uma abertura ainda em andamento é descartada. Sem arquivo aberto, o atalho só anuncia que nenhum arquivo está aberto.

- **Ctrl+O (próximo incremento, decidido em 7/12/2026).** Abre o fluxo de escolha de arquivo do repositório, substituindo Ctrl+P. Manter a árvore existente e adicionar ao lado dela o botão Pesquisar arquivos, usando a busca por nome ou caminho relativo. Implementação e validação pendentes; critérios no [planejamento do editor](planejamento-editor-de-codigo.md#próximo-incremento-antes-do-copilot-abertura-e-pesquisa-de-arquivos).

- **Ctrl+G.** Move o cursor até a linha informada.

- **F9.** Marca ou remove o breakpoint da linha atual e anuncia a ação.

O visualizador indica a linha pausada e preserva a posição de leitura quando a interface estiver em outro painel. O usuário pode retornar ao local suspenso com um comando dedicado, sem precisar encontrar de novo o arquivo.

## 7. Arquitetura e injeção de dependência

C# com WPF e MVVM para a interface. Microsoft.Extensions.DependencyInjection é a escolha proposta para registrar dependências no ponto de composição em App.xaml.cs. ViewModels e casos de uso recebem suas dependências pelo construtor. A lógica de aplicação mantém referências independentes de WPF, Git, PowerShell e JDI.

- **Interface.** A janela e os ViewModels mantêm seleção, estado visual, comandos e foco. Um adaptador da interface anuncia mudanças via UI Automation.

- **Aplicação.** Os casos de uso cadastram e localizam repositórios, iniciam build e sincronização e coordenam a sessão de debug. Eles trabalham com contratos como IRepositoryStore, IGitRepositoryInfo, IBuildRunner, IContextPathSynchronizer e IJavaDebugger.

- **Infraestrutura.** Os adaptadores implementam esses contratos com JSON, Git, processos Windows, PowerShell e o processo Java auxiliar. Build e sincronização reutilizam o mesmo executor de processos para captura de saída, cancelamento e código de saída. O fluxo de debug mantém seu próprio canal de comandos e eventos.

- **Ciclo de vida.** Persistência e serviços sem estado podem ser compartilhados pelo aplicativo. A janela principal mantém o ViewModel por toda sua vida útil. Cada execução tem cancelamento próprio, e cada sessão Java é criada por uma fábrica injetada e libera os recursos ao desconectar.

Os casos de uso podem ser exercitados com substitutos em memória e resultados de processos simulados. Para substituir um script ou adicionar um novo fluxo de desenvolvimento, o ponto de composição registra os adaptadores necessários e a tela usa os casos de uso correspondentes.

## 8. Critérios de aceite

- **Cadastro portátil.** Cadastrar, fechar e reabrir. Copiar a pasta do app, relocalizar um repositório movido e conservar seu ContextPath.

- **Build e ContextPath.** Executar casos de sucesso e falha, reler a mensagem final com NVDA e abrir o log. Confirmar que a sincronização chama diretamente o .ps1 com um repositório de teste.

- **Debug acessível.** Conectar ao Spring Boot local, abrir código, marcar breakpoint, disparar a requisição, consultar variável e pilha, voltar à linha e continuar usando teclado e NVDA.

Antes da implementação, conferir o caminho, a versão de PowerShell, os parâmetros e o código de saída do script atual com um repositório de teste. Validar também o anúncio de posição no controle de código com NVDA.

## Evolução planejada: chat integrado ao editor

O chat com GitHub Copilot via SDK e a investigação de uma reserva Microsoft 365 estão especificados como proposta no [estudo de integração](estudo-chat-copilot-sdk.md). São próximos passos, não recursos da primeira versão já implementados. A proposta começa com leitura e explicação de contexto escolhido; sugestões aplicáveis dependem do editor seguro. Provedor, identidade e destino do contexto devem ser explícitos; troca por esgotamento exige alternativa elegível e não transfere automaticamente histórico entre serviços. APIs experimentais e elegibilidade corporativa/pessoal precisam de prova antes da implementação correspondente.

O [planejamento de chat e sessões](planejamento-chat-e-sessoes-copilot.md), atualizado em 6 de dezembro de 2026, detalha conversas persistentes por repositório/conta/serviço, rascunhos, navegação acessível, leitura offline e retomada pelo SDK. A reserva Microsoft 365 integra o objetivo inicial, condicionada à elegibilidade comprovada; a troca cria conversa vinculada após prévia do contexto. Exclusão, arquivamento e liberação da sessão têm comportamentos distintos. Esses requisitos estão planejados, não implementados.

No mesmo incremento de Ctrl+O, planejar Alt+Seta para cima/baixo para percorrer declarações do arquivo atual, com foco preservado e anúncio de tipo, nome e linha. O alvo inicial é Java, usando estrutura do buffer não salvo; os comandos não podem mover linhas ou alterar texto. Critérios, dependência de provedor/parser e limites estão no [plano do editor](planejamento-editor-de-codigo.md#complemento-do-mesmo-incremento-navegação-entre-declarações). Estado: planejado, antes do Copilot.
