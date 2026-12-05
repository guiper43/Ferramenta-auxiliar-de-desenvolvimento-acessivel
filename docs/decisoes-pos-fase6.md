# Decisões para a versão inicial após a fase 6

Registro da conversa com o usuário em 5 de dezembro de 2026. Estes requisitos orientam a próxima implementação pelo Claude e a revisão pelo Codex. Não representam funcionalidades já implementadas ou validadas. A base de implementação é `feature/distribuicao-portatil`, que reúne as fases 3 a 6; este registro foi preparado no checkout `main`.

## Objetivo e escopo

Ajustar as funcionalidades existentes antes da integração à `main`, para uso inicial no trabalho na semana de 7 de dezembro de 2026. Executar a aplicação pelo auxiliar fica para uma feature futura; não incluir botão ou fluxo de execução nesta entrega.

O Claude implementa. O Codex auxilia na especificação, documentação e revisão, sem alteração direta de código. Aplicam-se o `AGENTS.md` e o [fluxo de revisão conjunta](revisao-conjunta.md).

## Build: seleção da ferramenta e nomes das ações

- Ao entrar em Build, o primeiro controle deve ser uma caixa de seleção entre Maven e Gradle.
- A seleção deve refletir a configuração do repositório e atualizar os comandos e seus nomes conforme a ferramenta. Preservar a escolha por repositório.
- Não apresentar ações Gradle com nomes herdados do Maven, como chamar `clean build` de `clean install`.
- Os nomes acessíveis devem permitir identificar a ação e a ferramenta sem anunciar um nome inadequado. O usuário citou “Executar build Gradle” como exemplo para a ação `clean build`.

**Pendente:** fechar o texto dessa ação. Foi proposta a alternativa “Limpar e executar build Gradle” para explicitar a limpeza, mas não houve escolha final. A lista completa de rótulos Maven/Gradle também deve ser definida antes da implementação.

## Navegação por repositório

- A entrada do aplicativo é a navegação pelos repositórios cadastrados.
- Abrir um repositório entra em seu ambiente de trabalho, com Build, Sincronização, Debug e Código. A seleção fica vinculada ao repositório aberto.
- Para escolher outro repositório, é necessário fechar o atual e retornar à navegação dos repositórios. Fechar não remove o cadastro.
- Substituir o modelo de navegação dependente de Ctrl+1, Ctrl+2, Ctrl+3 e Ctrl+4 por uma navegação que comporte novas funções. O controle específico ainda será definido; menu de funções por setas, Tab e Enter foi uma proposta, não uma escolha final.
- Preservar a operação integral por teclado e NVDA. Ao retornar à lista, devolver o foco ao repositório anterior. Atalhos de ações específicas de código e depuração não precisam ser removidos por causa dessa mudança.

### Fechamento e operações ativas

O usuário pediu o fluxo do IntelliJ como referência: sair do ambiente do repositório fecha seu trabalho ativo, mediante confirmação quando houver operações em andamento. A confirmação deve explicar o efeito e permitir confirmar com OK ou cancelar a saída.

Build e sincronização iniciados pelo aplicativo devem ser cancelados ao confirmar a saída. Só retornar à lista depois de tratar o encerramento; uma falha deve ser informada, sem anunciar fechamento bem-sucedido indevidamente.

**Distinção necessária para o debug:** a documentação do IntelliJ diferencia desconectar de uma JVM externa e terminar o processo. Desconectar deixa a aplicação em execução. A proposta para o escopo atual é desconectar o depurador e informar esse efeito na confirmação, preservando a JVM externa. Ainda falta confirmar se o usuário deseja também a opção de terminar essa JVM; não interpretar a referência ao IntelliJ como autorização para matá-la sempre. Referência: [Attach to process, JetBrains](https://www.jetbrains.com/help/idea/attach-to-process.html).

**Propostas ainda não confirmadas:** foco inicial em Cancelar e retorno direto quando não houver operações em andamento.

## ContextPath existente

- Incluir a caixa “Usar ContextPath existente” no cadastro e permitir alterar a configuração em cadastros existentes.
- Quando marcada, permitir informar ou selecionar a pasta e salvar o caminho por repositório, sem renomear o contexto existente.
- O usuário confirmou que o caminho será sempre a raiz do ContextPath; `published` estará dentro dela. Passar essa raiz ao script, sem acrescentar outro nome de pasta ou tratar o caminho como `published`.
- Quando desmarcada, manter o destino automático atual no OneDrive, calculado pelo nome original do repositório.
- A escolha explícita substitui a obrigatoriedade anterior de um único destino calculado; o nome `copilot-logs` não se aplica ao ContextPath.

Na implementação, preservar as validações de sobreposição com o código, limites de caminho, conflito de destino entre cadastros e associação do contexto ao repositório. Não sobrescrever silenciosamente a associação de um contexto pertencente a outro repositório.

**Pendente técnico:** definir a migração do cadastro, o comportamento quando a pasta escolhida não estiver disponível e a aplicabilidade da exigência atual de OneDrive ao modo de caminho explícito. Não alterar a política de associação do script sem verificar seu contrato.

## Logs de build por repositório

- Cada repositório tem sua própria pasta de logs; não usar uma configuração única para todos.
- Antes do primeiro build sem essa configuração, permitir ao usuário escolher a pasta padrão. Salvar a escolha por repositório e permitir alterá-la depois.
- Gravar a saída do build nessa pasta, além de mantê-la disponível pela interface. Não fixar o destino em `copilot-logs` nem criar uma pasta com esse nome automaticamente.
- Os nomes devem identificar a data e o tipo de log, conforme o padrão dos scripts `.bat` do Sicredi usados pelo usuário.

Os `.bat` não estão nesta máquina. O formato exato de data, os tipos e extensões, as regras de colisão e a forma de captura e gravação ainda precisam ser conferidos em scripts ou exemplos fornecidos posteriormente. Não afirmar compatibilidade com o padrão do Sicredi antes dessa conferência.

**Proposta a detalhar:** um arquivo por execução com comando, saída padrão, erros e resultado final, inclusive falha ou cancelamento; anúncio de falha de gravação. Essa composição não foi confirmada como o contrato dos `.bat`. Definir também o efeito de cancelar o seletor de pasta e de uma pasta sem permissão de escrita antes de implementar.

## Instalação de uso em local fixo

O problema relatado não é a palavra `artefatos`, mas a necessidade de procurar a cada fase uma pasta diferente para abrir o programa.

- Manter uma instalação de uso em caminho fixo, com o mesmo caminho do executável entre entregas.
- Atualizar essa instalação preservando dados e configurações pelo atualizador existente, respeitando também a política do script de sincronização.
- Pacotes de publicação, testes e históricos podem continuar em pastas versionadas; não apresentá-las como um novo local de uso a cada fase.
- O caminho definitivo ainda não foi escolhido. Este registro não cria nem atualiza uma instalação.

A regra compartilhada está em [AGENTS.md](../AGENTS.md), importada por [CLAUDE.md](../CLAUDE.md).

## Validação e situação da fase 6

O usuário informou que testou a fase 6 em uma máquina limpa. Não foram detalhados os passos, os resultados individuais nem a escuta do atualizador com NVDA. Registrar o relato sem converter todos os critérios de aceite em aprovados. Complementar o histórico da fase 6 na branch de implementação quando esses resultados forem informados.

Para os próximos ajustes, os critérios de aceite devem verificar separadamente:

- Seleção Maven/Gradle, persistência da escolha e coerência entre nome anunciado e comando executado.
- Entrada e saída do repositório, cancelamento da confirmação, encerramento das operações e retorno do foco.
- Sincronização na raiz de um ContextPath existente sem renomeá-lo, além do modo automático anterior.
- Escolha e persistência da pasta de logs por repositório e gravação conforme o padrão que ainda será confirmado.
- Atualização da instalação fixa, preservando os dados e o caminho usado para abrir o programa.

Build e testes automatizados, UI Automation e escuta real com NVDA terão registros separados. Não houve implementação, nova execução de testes, revisão de código ou integração de branches nesta atualização documental.
