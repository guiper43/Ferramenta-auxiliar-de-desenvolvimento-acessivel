# Plano dos ajustes para a versão inicial após a fase 6

Plano de 5 de dezembro de 2026, revisado com o Codex (rodada 1). Fonte dos requisitos: `docs/decisoes-pos-fase6.md` da branch `main`, commit `ef07220`. O mapeamento do código foi feito em `origin/feature/distribuicao-portatil` (`0749e30`). Os incrementos 1 a 6 e a renomeação para FADDA estão implementados; os resultados ficam nas seções Resultados de cada incremento, ao fim deste plano.

## Base e entrega

- Branch de trabalho: `feature/ajustes-versao-inicial`, criada a partir de `feature/distribuicao-portatil`.
- Cinco incrementos, cada um com build, testes, revisão do Codex e commit próprios. A navegação vem antes porque muda a janela principal da qual os outros dependem. A instalação fixa vem antes dos logs, porque não depende dos `.bat`.
- Cada incremento só começa depois de fechadas as decisões marcadas como bloqueantes para ele. Prazo não substitui decisão: qualquer comportamento provisório precisa ser aprovado pelo usuário como decisão própria.
- Os incrementos podem gerar pacotes usados no trabalho. Por isso, o formato do cadastro é definido uma única vez, no incremento 3, já com todos os campos desta entrega.

## Decisões pendentes

Cada item traz uma recomendação para o usuário confirmar ou trocar. Em 5 de dezembro de 2026 o usuário aprovou as recomendações de D1 a D4. Depois, a pedido do usuário, os botões de D1 passaram a mostrar só o comando real em inglês, sem a ferramenta, conforme os [resultados do incremento 1](#resultados-do-incremento-1).

| Id | Decisão | Bloqueia | Recomendação |
|---|---|---|---|
| D1 | Rótulos e teclas de acesso das ações Maven e Gradle | Incremento 1 | Tabela da seção Build |
| D2 | Navegação entre funções e atalho para fechar o repositório | Incremento 2 | `TabControl` nativo dentro do ambiente, sem atalhos numéricos; botão Fechar repositório com Ctrl+Shift+W |
| D3 | Foco inicial da confirmação de saída e saída direta sem operações ativas | Incremento 2 | Foco em Cancelar; sem operações ativas, incluindo preparação e finalização, sair sem confirmar |
| D4 | Debug ao sair: só desconectar ou também oferecer terminar a JVM | Incremento 2 | Só desconectar, informando que a aplicação continua em execução |
| D5 | ContextPath existente: pasta indisponível, OneDrive no modo explícito, pastas com dono divergente ou sem registro | Incremento 3 | Ver seção ContextPath |
| D6 | Padrão de nomes, conteúdo e local dos logs conforme os `.bat` do Sicredi | Incremento 5 | Último log em `copilot-build-evidence/latest-gradle-build.txt` dentro do repositório, que o script de sincronização indexa como evidência. Desde 7/12/2026 não há histórico nem pasta de logs a escolher; ver a revisão de D6 nos resultados do incremento 5 |
| D7 | Caminho fixo da instalação de uso | Incremento 4 | `%LOCALAPPDATA%\Programs\AuxiliarDesenvolvimento`, fora de pastas sincronizadas pelo OneDrive; com D8, `%LOCALAPPDATA%\Programs\FADDA` |
| D8 | Alcance da troca do nome para Ferramenta auxiliar de desenvolvimento acessível, sigla FADDA | Renomeação | Título da janela, LEIA-ME, mensagens do atualizador, `FADDA.exe`, pasta padrão `Programs\FADDA` e pacotes `FADDA-<versão>`; projetos, namespaces e pacote Java mantidos |
| D9 | Navegação de arquivos em árvore | Incremento 6 | Árvore fixa à esquerda do código, como a janela Project do IntelliJ; ver seção Incremento 6 |
| D10 | Fechar arquivo e botões que não se aplicam ao estado atual | Incremento 7 | Ctrl+F4 fecha o arquivo e mantém o foco; Cancelar sincronização oculto fora da sincronização, como Cancelar build; Abrir, Localizar e Remover cadastro desabilitados sem seleção; ver seção Incremento 7 |

## Incremento 1: Build com seleção da ferramenta

Estado atual: dois `RadioButton` em um `GroupBox`, botões com nomes do Maven (`Clean install`, `Install`) e `HelpText` misturando as duas ferramentas. `AcaoDeBuild` usa nomes Maven, e `ComandosDeBuild.Descrever` devolve `clean install` também para Gradle.

Mudanças:

- `ComboBox` “Ferramenta de build” como primeiro controle da área Build, com Maven e Gradle. Sem ferramenta salva nem detectada, a caixa fica sem seleção e os botões de ação ficam desabilitados, com a orientação no `HelpText`.
- A escolha continua salva por `CadastroDeRepositorios.AlterarFerramentaDeBuildAsync`. A detecção pelo wrapper só preenche a caixa quando não há escolha salva.
- Renomear `AcaoDeBuild` para nomes neutros: `LimparEConstruir`, `Construir`, `ConstruirComDetalhes`, `Testar`, `TestarComDetalhes`, `TestarClasse`. Os argumentos não mudam.
- `ComandosDeBuild.Descrever(ferramenta, acao, classe)` passa a receber a ferramenta. Os botões ligam `Content` e `AutomationProperties.Name` a propriedades do `ExecucoesViewModel`, recalculadas ao trocar a ferramenta.

Proposta para D1:

| Ação | Maven | Gradle | Nome acessível |
|---|---|---|---|
| `LimparEConstruir` | _Limpar e instalar | _Limpar e executar build | texto + “Maven” ou “Gradle” |
| `Construir` | _Instalar | _Executar build | idem |
| `ConstruirComDetalhes` | Instalar com log _detalhado | Executar build com log _detalhado | idem |
| `Testar` | Executar _testes | Executar _testes | idem |
| `TestarComDetalhes` | Executar testes com l_og detalhado | Executar testes com l_og detalhado | idem |
| `TestarClasse` | Testar uma cl_asse | Testar uma cl_asse | idem |

As teclas de acesso (letra após o sublinhado) mantêm a mesma letra por ação nas duas ferramentas e serão conferidas contra as demais da função Build antes da implementação. O `HelpText` mostra o comando real, por exemplo `gradlew.bat clean build`. As mensagens de início e conclusão usam o mesmo texto do botão.

Testes: `ComandosDeBuildTests` para nome e argumentos por ferramenta e ação; teste do view model para a troca de ferramenta atualizar os nomes sem executar ação.

## Incremento 2: Navegação por repositório

Estado atual: `TabControl` com Repositórios, Build, Sincronização, Debug e Código; `ComboBox` de repositório no topo; Ctrl+1 a Ctrl+5 trocam de aba. O fechamento da janela chama `DepuracaoViewModel.EncerrarAsync`, que marca a sessão como encerrada de forma definitiva. `CentralDeExecucoes.Cancelar(id)` só pede o cancelamento. Build e sincronização fazem validações assíncronas antes de registrar a execução, então `EmAndamento` não enxerga essa preparação. `CodigoViewModel.Selecionar` só troca o id e mantém o arquivo aberto.

### Telas e teclado

- A janela alterna entre a lista de repositórios, que é a entrada, e o ambiente do repositório aberto. O `ComboBox` de repositório sai.
- Enter ou o botão Abrir repositório abre o selecionado. O ambiente mostra o nome do repositório, um `TabControl` nativo com Build, Sincronização, Debug e Código, e o botão Fechar repositório. Novas funções viram novas abas; Ctrl+Tab e Ctrl+Shift+Tab continuam funcionando pelo controle nativo.
- Ctrl+1 a Ctrl+5 deixam de existir e os `HelpText` que os citam são atualizados. Ctrl+P, Ctrl+G, Ctrl+J e as teclas F de depuração só valem com um repositório aberto.
- Escape não ganha função global nesta entrega, para não competir com `ComboBox`, diálogos e o editor.
- Foco definido: ao abrir o ambiente, na aba Build; ao fechar, no item do repositório fechado; ao cancelar a confirmação, no controle que tinha o foco antes do pedido de fechamento.

### Ciclo de vida do repositório aberto

- Cada abertura recebe um identificador de sessão do ambiente. Buscas, callbacks de foco, posicionamento no código e resultados assíncronos conferem esse identificador antes de agir, inclusive quando o usuário fecha e reabre rapidamente o mesmo cadastro.
- `CentralDeExecucoes` registra a operação antes das validações assíncronas, na situação de preparação, para que fechamento e `EmAndamento` a enxerguem. Durante o fechamento, a central recusa novas operações daquele repositório.
- A tarefa de término de uma execução só é concluída depois do fim confirmado do processo e da finalização associada, como a gravação do log no incremento 5. Se o encerramento do processo falhar, a execução continua contando como ativa e pode ser cancelada de novo.
- `SessaoDeDepuracao` separa o encerramento reutilizável, usado ao fechar o repositório, do encerramento definitivo, usado ao fechar o aplicativo. O encerramento reutilizável também invalida e aguarda uma conexão em preparação.
- `CodigoViewModel` limpa arquivo, cursor e indicadores ao fechar o repositório, e os comandos de código exigem que o arquivo aberto pertença ao repositório do ambiente.

### Fechamento

1. Bloqueia novas operações do repositório e consulta preparações, execuções e a sessão de depuração.
2. Sem nada ativo, volta direto à lista, conforme D3.
3. Com algo ativo, confirmação que lista o que será cancelado e informa que o debug será desconectado sem encerrar a aplicação. Cancelar desbloqueia as operações e mantém o repositório aberto.
4. Ao confirmar, cancela tudo primeiro e depois aguarda cada término.
5. Só volta à lista depois do término confirmado. Se algo falhar ou não terminar no tempo limite, informa a falha, mantém o repositório aberto e permite nova tentativa.
6. O fechamento da janela usa o mesmo fluxo e depois aplica o encerramento definitivo do debug.

Testes: `CentralDeExecucoesTests` para fechar durante a validação Git, durante a execução, com falha do `Kill` seguida de nova tentativa e com recusa de nova operação durante o fechamento; `SessaoDeDepuracao` para fechar durante a conexão, reabrir o mesmo repositório e abrir outro; view model para abrir, fechar sem operações, cancelar a confirmação, falha no encerramento e limpeza do código ao trocar de repositório. Roteiro de UI Automation e escuta com NVDA para Tab, Shift+Tab, Ctrl+Tab, teclas de acesso, foco e anúncios.

## Incremento 3: ContextPath existente

Estado atual: o destino é sempre calculado por `PublicacaoDoContextPath.DestinoDe(nomeOriginal, raiz)` no OneDrive, como `<nome>-context-path`. O cadastro exige o OneDrive em `AnalisarPastaAsync`. O conflito entre cadastros é verificado pelo nome original. O script prioriza `owner.json`, usa `state.json` como alternativa, compara o `repository` com a raiz local atual e recusa pasta não vazia sem nenhum dos dois registros. A limpeza do script percorre `published\content` recursivamente.

### Cadastro e migração

- `Repositorio` ganha `CaminhoDoContextPath`, nulo no modo automático, e `PastaDeLogs`, nula até o incremento 5 usá-la. Os dois campos entram juntos no formato 2, para que uma versão intermediária não regrave o cadastro sem um deles.
- Um arquivo da versão 1 é lido como modo automático. Antes da primeira gravação no formato 2, o aplicativo guarda uma cópia permanente `repositorios.v1.json`, que a cópia `.bak` rotativa não substitui.
- Voltar a um pacote anterior deixa o cadastro ilegível para ele. O `LEIA-ME` passa a descrever o retorno suportado: restaurar `repositorios.v1.json`, perdendo as configurações novas. O `atualizar.ps1` passa a avisar e pedir confirmação quando o pacote instalado for mais antigo que o formato do cadastro. Atualizadores já distribuídos não recebem essa proteção.

### Destino

- Uma única função resolve o destino de um repositório: o caminho explícito ou o calculado. `CentralDeExecucoes.SincronizarAsync`, a situação da função e o cadastro usam essa função.
- Validações do modo explícito: caminho absoluto, pasta existente, separada do repositório nos dois sentidos, limite de `LimitesDeCaminho.MaximoDoDestino` pelo tamanho do hash do repositório e sem link simbólico ou junção. A mensagem de limite, no modo explícito, orienta a escolher uma pasta mais curta, não a encurtar o nome.
- Conflito entre cadastros: recusar igualdade e contenção nos dois sentidos entre destinos resolvidos, explícitos ou automáticos. A regra vale ao adicionar, configurar e voltar ao modo automático, com a validação final feita sob o acesso exclusivo do cadastro, antes de salvar.
- O script recebe a raiz como `-Output`, como hoje, e cria `published` dentro dela.

### Associação ao repositório

O aplicativo repete a precedência do script antes de chamá-lo e distingue cinco casos, sem alterar a política do script nem reescrever o dono:

- `owner.json` com a raiz atual: aceita.
- Sem `owner.json`, com `state.json` cuja raiz é a atual: aceita.
- Registro ilegível: recusa e explica.
- Dono com outra raiz, inclusive o mesmo repositório em outro caminho: recusa e informa a raiz registrada. Reassociar após relocalização fica como decisão futura.
- Pasta não vazia sem nenhum registro: recusa, informando que o script não publica nela.

A verificação definitiva continua no script.

### Interface

Caixa “Usar ContextPath existente” no diálogo de cadastro, com campo e botão Escolher pasta. Botão Configurar ContextPath na função Sincronização para cadastros existentes, com o mesmo diálogo.

Proposta para D5:

- Pasta explícita indisponível: a sincronização não começa e a mensagem orienta a reconectar a pasta ou desmarcar a opção. O aplicativo não cria a pasta.
- OneDrive: exigido só no modo automático. O cadastro com caminho explícito funciona sem OneDrive.
- Dono divergente ou pasta sem registro: o usuário confere os ContextPath reais antes da implementação, para saber se esses casos acontecem no uso dele.

Testes: migração do formato 1 para 2 com a cópia permanente, recusa do formato 3; resolução e validações do destino explícito; destinos iguais e aninhados entre cadastros; os cinco casos de associação; sincronização passando a raiz explícita ao script.

## Incremento 4: Instalação de uso em local fixo

Estado atual: `publicar.ps1` gera `artefatos\AuxiliarDesenvolvimento-<versão>`, e `atualizar.cmd` atualiza no lugar uma pasta em uso, preservando `dados` e o script de sincronização mais novo.

Mudanças:

- Depois de D7, copiar uma vez a instalação atual do usuário para o caminho fixo, com confirmação dele, e seguir usando o atualizador existente. Não há instalador novo.
- Documentar no `LEIA-ME` e no contexto para retomar o caminho fixo e o fluxo: publicar, extrair e rodar `atualizar.cmd` apontando para o caminho fixo.
- Incluir o aviso de formato do cadastro descrito no incremento 3, se ainda não estiver no atualizador.

Testes: `AtualizacaoPortatilTests` para o aviso de formato; registro manual da atualização preservando `dados` e o caminho do executável.

## Incremento 5: Logs de build por repositório

Estado atual: a saída do build fica só na memória de `Execucao` e na Janela de log. O script publica como conteúdo os arquivos `.txt` e `.log` rastreados ou não ignorados pelo Git dentro do repositório, e trata como evidência bruta indexada só `copilot-build-evidence/latest-gradle-build.txt` e `gradle-logs/latest.txt`. Logs fora do repositório não entram no ContextPath.

Mudanças propostas, sujeitas a D6:

- Usa o campo `PastaDeLogs` do formato 2.
- No primeiro build sem pasta configurada, o aplicativo pede a pasta. O efeito de cancelar o seletor e de uma pasta sem permissão de escrita será decidido em D6; a proposta é não iniciar o build e informar o motivo.
- A pasta é capturada no início de cada execução, então mudá-la durante um build ativo vale só para o próximo.
- Um arquivo por execução, com comando, saída padrão, erros e resultado final, inclusive falha e cancelamento. A gravação faz parte da finalização aguardada pelo fechamento. O resultado do build e o da gravação são anunciados separadamente. Um nome já existente não é sobrescrito.
- O nome do arquivo fica isolado em uma única classe.

Questão para D6: se o log deve ficar dentro do repositório para entrar no ContextPath como conteúdo ou evidência, ou fora dele, como os `.bat` costumam fazer.

Recomendação: implementar depois de receber os `.bat`.

Decisão D6 em 6 de dezembro de 2026: sem os `.bat`, o usuário enviou o script de sincronização na versão 3, que só leva ao contexto do Copilot os logs em `copilot-build-evidence/latest-gradle-build.txt` e `gradle-logs/latest.txt`, como a versão 4.0.2 distribuída. O usuário aprovou a recomendação, para confirmação na escuta:

- Ao terminar cada build, inclusive com falha, falha ao iniciar (também sem o wrapper na raiz) ou cancelamento, a FADDA substitui `copilot-build-evidence/latest-gradle-build.txt` na raiz do repositório, por arquivo temporário e troca, depois de confirmar que a pasta `copilot-build-evidence` fica fisicamente dentro do repositório, sem coincidir com a raiz, e que ela não é uma junção ou um link, cujo conteúdo o script ignora. Um caminho completo acima de 259 caracteres, que o script não lê, também é recusado, com a orientação de mover o repositório. As verificações e gravações em disco rodam fora da thread da interface. O nome é o que o script indexa, também para Maven.
- Durante a sincronização do mesmo repositório, o script lê esse arquivo em etapas e aborta se ele mudar. Por isso, um build que termina durante a sincronização guarda o conteúdo e a própria sincronização o grava ao terminar, inclusive cancelada; a mensagem do build avisa o adiamento, a da sincronização informa a gravação e a situação do build passa a mostrar o resultado.
- A mesma gravação cria na pasta de logs um arquivo `<aaaa-MM-dd_HH-mm-ss>-<nome-original>.txt`, que começa pela data para ordenar por horário e nunca coincidir com um nome reservado do Windows, com o nome original limitado a 100 caracteres, escrito em temporário e movido sem sobrescrever, com sufixo `-2`, `-3` quando o nome já existe. A pasta de logs fica fora do repositório, para que o histórico não apareça no Git nem no ContextPath; a verificação compara também o caminho físico informado pelo Windows (`GetFinalPathNameByHandle`, no ancestral existente mais próximo), que cobre junções, links, unidades do `subst` e nomes curtos, ao configurar e a cada gravação. Se o Windows não informar o caminho físico, a pasta é recusada. Ao configurar e a cada gravação, a pasta também é recusada dentro de outro repositório cadastrado, cuja sincronização levaria o histórico; uma pasta em outro repositório Git não cadastrado fica por conta do usuário, para não consultar o Git a cada build.
- No primeiro build sem pasta de logs, a FADDA pede a pasta. Cancelar a escolha não inicia o build e informa o motivo. O fechamento do repositório aguarda a gravação da pasta escolhida e informa uma falha dela, como faz com o ContextPath. O botão Configurar pasta de logs troca a pasta depois. A pasta é conferida ao gravar: se faltar, é criada; se a gravação falhar, o resultado do build não muda e a mensagem orienta a configurar outra pasta.
- O arquivo traz repositório, pasta, ação, comando, início, término, resultado final e a saída, com as linhas da saída de erro marcadas com `[erro]`. Como o script ignora arquivos acima de 20 MiB, o `latest-gradle-build.txt` fica limitado a 16 MiB: acima disso, guarda o cabeçalho e o final da saída, com um aviso de quantas linhas iniciais foram omitidas (se a última linha sozinha passar do limite, fica o final dela, marcado como cortado) e, só nesse caso, o resultado encurtado a 4000 caracteres; o arquivo do histórico, gravado linha a linha, fica integral. Um build cancelado ainda na preparação, antes de registrar a execução (por exemplo, ao fechar o repositório enquanto o Git confere a raiz), não grava log: o `latest-gradle-build.txt` continua descrevendo o último build que chegou a ser executado ou que falhou ao iniciar.
- A mensagem final informa o resultado do build e, em seguida, o da gravação dos logs, numa só notificação para que um anúncio não interrompa o outro.
- Questões para a escuta: o `latest-gradle-build.txt` aparece como arquivo não rastreado no Git; se a FADDA deve ignorá-lo localmente ou se o repositório já o ignora.

## Renomeação para FADDA

Pedido do usuário em 5 de dezembro de 2026: o aplicativo passa a se chamar Ferramenta auxiliar de desenvolvimento acessível, com a sigla FADDA. Feita antes do incremento 5 porque muda a pasta padrão do incremento 4, que o usuário ainda não adotou.

Mudanças:

- Título da janela: “Ferramenta auxiliar de desenvolvimento acessível (FADDA)” na lista de repositórios e “<repositório> - FADDA” com um repositório aberto, para o NVDA ler o nome do repositório primeiro sem repetir o nome longo.
- Executável `FADDA.exe`, com produto e descrição do arquivo no nome completo. Pacotes `FADDA-<versão>` e pasta padrão `%LOCALAPPDATA%\Programs\FADDA`.
- `atualizar.ps1` reconhece também a pasta com o `AuxiliarDesenvolvimento.App.exe` das versões anteriores, recusa a atualização com qualquer um dos dois aberto e remove os arquivos do nome antigo mesmo sem manifesto anterior. A mensagem final avisa que atalhos para o executável antigo precisam ser refeitos.
- `LEIA-ME`, `README` e especificação com o novo nome. Projetos, namespaces, o pacote Java `auxiliar` e o nome do repositório não mudam, porque são nomes técnicos e a troca não muda nada para quem usa.

Testes: `AtualizacaoPortatilTests` para a atualização de uma pasta com o nome antigo, com e sem manifesto, e para a recusa com cada executável aberto.

## Incremento 6: Árvore de arquivos

Pedido do usuário em 6 de dezembro de 2026, antes da integração à `main`: navegar entre os arquivos do repositório numa árvore expansível, como no IntelliJ, em vez de percorrer a lista plana da busca, que vai do primeiro ao último arquivo num só nível.

Decisão D9, pela recomendação, para confirmação na escuta:

- A aba Código ganha, à esquerda da margem e do código, a árvore Arquivos do repositório, como a janela Project do IntelliJ. A busca com Ctrl+P continua igual.
- Alt+1, o atalho da janela Project no IntelliJ, leva à árvore em qualquer aba do repositório aberto. O foco vai ao arquivo aberto no código, com as pastas dele expandidas; sem arquivo aberto, ao último item selecionado ou ao primeiro. Tab também entra na árvore pela ordem da aba.
- A árvore mostra os mesmos arquivos da busca: rastreados ou não ignorados pelo Git, sem as saídas de build. Pastas vêm antes dos arquivos, em ordem alfabética sem diferenciar maiúsculas.
- Uma pasta sem arquivos e com uma única subpasta aparece junto com ela, como `src/main` ou `java/br/com/empresa`, como o IntelliJ faz com pacotes. Isso poupa setas nas pastas de pacote do Java.
- Teclas do controle nativo: setas para cima e para baixo percorrem os itens visíveis; seta para a direita expande a pasta ou vai ao primeiro filho; seta para a esquerda recolhe ou vai à pasta de cima. Enter abre o arquivo e leva ao código, ou expande e recolhe a pasta. Escape volta ao código. O duplo clique abre o arquivo.
- A árvore é carregada ao abrir o repositório e lida de novo a cada Alt+1 pressionado fora dela, preservando as pastas expandidas e o item selecionado, para mostrar arquivos criados fora da FADDA. Ela nunca é trocada enquanto tem o foco: Alt+1 dentro da árvore só leva ao arquivo aberto, e uma lista que chega enquanto o foco está na árvore é descartada até o próximo Alt+1. A exceção é a árvore ainda vazia: ela é preenchida mesmo com o foco, inclusive quando um Alt+1 substitui a primeira carga, e o foco vai ao primeiro item; se ela continuar vazia, por falha ou por não haver arquivos, o motivo é anunciado a quem está nela. Se a atualização falhar, a falha é anunciada e o Alt+1 leva à árvore com a última lista carregada. Uma pasta que passa a aparecer junto com a subpasta fica expandida se alguma das pastas juntas estava expandida. Ao fechar o repositório, ela é descartada.

Testes: `ArvoreDeArquivosTests` para a ordem, os caminhos relativos e a junção das pastas; UI Automation do percurso com Alt+1, setas, Enter, Escape e Ctrl+P.

## Incremento 7: Fechar arquivo e botões conforme o estado

Pedido do usuário em 6 de dezembro de 2026: fechar o arquivo da aba Código com Ctrl+F4; deixar os botões Cancelar ativos só quando houver algo em execução, como build ou sincronização; e não oferecer Remover cadastro quando não houver repositório para remover.

Decisão D10, pela recomendação, para confirmação na escuta:

- Ctrl+F4, o atalho de fechar a guia do editor no IntelliJ, fecha o arquivo aberto tanto no código quanto na árvore. O código volta ao texto de nenhum arquivo aberto, o anúncio diz qual arquivo foi fechado e o foco continua onde estava. Uma abertura ainda em andamento é descartada, pela mesma numeração das aberturas do incremento 6. Sem arquivo aberto, o atalho só repete o anúncio de nenhum arquivo aberto. O item da árvore continua selecionado, e o próximo Alt+1 volta a ele.
- Cancelar sincronização passa a seguir Cancelar build: só aparece enquanto a sincronização do repositório aberto está em execução. Ocultar, em vez de desabilitar, mantém o padrão já aceito no incremento 1 e tira o botão da ordem de Tab. Se ele some com o foco, o foco vai ao campo Situação da sincronização.
- Remover cadastro, Abrir repositório e Localizar repositório exigem um repositório selecionado e ficam desabilitados sem seleção, como na lista vazia. Enter e Delete na lista usam os mesmos comandos. Adicionar repositório continua sempre disponível. Os demais botões Cancelar da aplicação são os dos diálogos, que só fecham o diálogo e ficam fora desta regra; a depuração não tem botão Cancelar, e Desconectar já depende da sessão ativa.

Testes: UI Automation da lista vazia e com repositório, de Ctrl+F4 no código, na árvore e sem arquivo, e de Cancelar sincronização em repouso, durante e depois de uma sincronização.

## Validação e revisão

- Em cada incremento: `dotnet build AuxiliarDesenvolvimento.slnx -c Release` e `dotnet test AuxiliarDesenvolvimento.slnx -c Release`, roteiro de UI Automation quando houver, roteiro HTML de escuta com NVDA para o usuário. Cada resultado é registrado separadamente no plano de implementação da branch.
- Revisão adversarial do Codex sobre o diff do incremento antes do commit, conforme [revisão conjunta](revisao-conjunta.md).
- O plugin `codex@openai-codex` 1.0.6 passou a funcionar depois da instalação do Node.js, a partir da rodada 4 do incremento 1. As rodadas anteriores usaram a CLI `codex exec -s read-only`. A coordenação segue a skill `revisao-multi-ia`, com GPT-6.2-Sol em esforço médio.
- Cada incremento termina com uma versão publicada em `artefatos\AuxiliarDesenvolvimento-<incremento>` e, ao lado dela, o roteiro `AuxiliarDesenvolvimento-<incremento>-roteiro-de-teste.html`, copiado de `docs/roteiros/`. O roteiro fica fora da pasta publicada porque o `atualizar.cmd` recusa arquivos que não estão no manifesto. O usuário escuta as versões com NVDA depois e pede correções de interface uma a uma.

## Revisão do plano pelo Codex

Rodada 1, em 5 de dezembro de 2026, com `codex exec -s read-only` sobre o checkout `0749e30` e o rascunho anterior deste plano. Doze achados, todos procedentes após conferência no código e incorporados:

1. Operações em preparação invisíveis ao fechamento (alta): registro antes das validações e bloqueio durante o fechamento.
2. Término da tarefa sem confirmar o fim do processo (alta): término só após fim confirmado; falha mantém a execução ativa.
3. Encerramento do debug definitivo e conexão em preparação (alta): encerramento reutilizável separado do definitivo.
4. Código do repositório anterior após trocar (alta): limpeza no fechamento e conferência do repositório nos comandos.
5. Destinos aninhados entre cadastros (alta): recusa de igualdade e contenção.
6. Perda de `PastaDeLogs` entre versões do formato 2 (média): os dois campos entram juntos no formato 2.
7. Retorno a versão anterior e `.bak` rotativa (média): cópia permanente da versão 1, aviso no atualizador e procedimento no `LEIA-ME`.
8. Pergunta sobre a origem da pasta não resolvia a associação (média): cinco casos com a precedência do script.
9. Afirmação errada sobre os logs publicados pelo script (média): estado atual corrigido.
10. Gravação do log fora do término aguardado (média): gravação dentro da finalização.
11. Contrato de teclado e foco indefinido, Escape global (média): `TabControl` nativo, sem Escape global, foco definido.
12. Exceção por prazo contornando D6 (média): removida; instalação fixa antecipada.

O escopo da próxima rodada é o diff de cada incremento.

## Resultados do incremento 1

Situação em 5 de dezembro de 2026: commit `44804f5` em `feature/ajustes-versao-inicial`. Versão de teste em `artefatos\AuxiliarDesenvolvimento-incremento1-build`, com o roteiro `artefatos\AuxiliarDesenvolvimento-incremento1-build-roteiro-de-teste.html`.

Escopo: `ComboBox` “Ferramenta de build” como primeiro controle da área Build, com a escolha salva por repositório. Cada botão mostra o comando real em inglês, como “Executar clean install” ou “Executar build”, sem citar `mvnw.cmd`, `gradlew.bat` nem a ferramenta. A ajuda de cada botão explica em português o que o comando faz. “Cancelar build” só aparece enquanto um build do repositório selecionado está em execução; se ele estava com o foco ao sumir, o foco vai para a situação do build. O anúncio “Iniciando …” sai no clique, antes das validações do Git, e o teste de classe anuncia “Listando as classes de teste de …”. A `CentralDeExecucoes` recebe a ferramenta escolhida. Uma reserva por repositório e tipo cobre a operação inteira, inclusive a listagem e o diálogo do teste de classe. A listagem tem prazo de 60 segundos, e o `GitCli` encerra o processo do Git que não responder em 60 segundos.

Mudança em relação a D1, a pedido do usuário: os rótulos e os nomes acessíveis usam o comando real, e a ferramenta fica apenas na caixa.

Limites aceitos:

- `ImportantMostRecent` pode descartar o “Iniciando …” quando o resultado chega logo depois.
- O processo do build continua sem prazo, porque o usuário dispõe de “Cancelar build”. Só as consultas ao Git têm prazo.

### Build e testes automatizados

- `dotnet build AuxiliarDesenvolvimento.slnx -c Release`: 0 avisos e 0 erros.
- `AuxiliarDesenvolvimento.Aplicacao.Tests`: 161 aprovados.
- `AuxiliarDesenvolvimento.Infraestrutura.Tests`: 82 aprovados e 1 falha ambiental em `GitCliTests.RetornaNuloParaPastaForaDeRepositorioOuInexistente`, porque a pasta do usuário nesta máquina é um repositório Git. A falha não envolve código deste incremento.
- Nesta sessão, o build exigiu remover `NoDefaultCurrentDirectoryInExePath` do processo, porque o alvo do depurador Java chama `mvnw.cmd` pela pasta atual.
- Não há projeto de testes da camada App. A coordenação das gravações, as reservas e a reconferência depois do diálogo no `ExecucoesViewModel` não têm teste automatizado.

### UI Automation e NVDA

Pendentes. A escuta deve conferir:

- o anúncio da caixa com e sem ferramenta e ao trocar a ferramenta pelas setas;
- os nomes e a ajuda dos botões;
- as teclas de acesso: no Maven, Alt+C, I, X, T, U e A; no Gradle, Alt+C, B, I, T, K e A;
- a leitura do nome longo do teste detalhado no Maven;
- “Cancelar build” aparecendo só durante o build, e o foco indo para a situação do build quando ele some;
- o atraso do anúncio de início e a ordem de Tab.

### Revisão

Primeira versão, com rótulos em português:

- Agente `code-reviewer`: 3 achados médios e 5 baixos. Procedentes e corrigidos: sublinhado da tecla de acesso na palavra errada, troca rápida perdendo a última escolha, orientação só em botões fora do Tab, repetição de “com” nos nomes e parâmetro sem uso no `CanExecute`.
- Codex com `codex exec -s read-only`, antes da instalação do Node.js:
  - Rodada 1: 2 achados médios, ferramenta anterior executada durante a gravação e perda da última escolha. Corrigidos.
  - Rodada 2: 3 achados médios, fila contaminada por exceção, escolha pendente de um repositório sumindo ao alterar outro e anúncio suprimido entre repositórios. Corrigidos com o controle por repositório.
  - Rodada 3: sem achados procedentes.

Versão atual, com o comando real nos botões, pelo plugin oficial do Codex e GPT-6.2-Sol:

- Rodadas 4 a 6, em esforço baixo, padrão do Codex na época. Achados corrigidos: ferramenta passada explicitamente à central, reconferência da seleção depois do diálogo de classe, reserva cobrindo toda a operação e prazo na listagem de classes com encerramento do Git.
- Rodada 7, revisão completa em esforço médio, thread `01a246ce-3902-7d91-8f11-07bc606eaa94`. Leitura das skills confirmada. Cinco achados, todos corrigidos:
  - repositório desatualizado depois do diálogo de classe;
  - reserva presa por consulta ao Git sem prazo;
  - encerramento do Git sem confirmação;
  - falta de anúncio imediato no teste de classe;
  - verificação de arquivos na thread da interface.
- Rodadas 8 a 12, confirmação em esforço médio, threads `01a246d8-66fe-7901-b707-6ce40db7f923`, `01a246dd-ee9f-75a0-a6d8-27c88f3e1deb`, `01a246e3-1cde-7822-a137-ac992abd4609`, `01a246ea-40c7-7050-aa97-3869c5a23ca2` e `01a246ef-f013-71d1-ae36-402684a31484`. As correções da rodada 7 foram confirmadas. Os novos achados, um médio e os demais baixos, foram corrigidos:
  - `AggregateException` do encerramento da árvore de processos escapando do tratamento;
  - classes entregues depois do prazo;
  - ações de build habilitadas sem repositório selecionado;
  - aviso quando um processo iniciado pelo Git pode continuar em execução;
  - teste do prazo do Git sem corrida: um script com uma cópia do `ping` de nome único substitui o Git, e o teste encerra a cópia se ela restar. Com o encerramento restrito ao processo raiz, o teste falha.
- Não procedente: incluir a ferramenta no nome acessível dos botões, que contraria o pedido do usuário. A escuta com NVDA confirmará se o comando basta.
- Limites aceitos:
  - Se o usuário trocar a ferramenta durante o diálogo de classe, o teste usa a ferramenta mais recente, depois de gravada.
  - Uma chamada `File.Exists` bloqueada pelo sistema de arquivos mantém a reserva até retornar. A interface continua responsiva.
  - O teste do prazo confere a árvore só ao final.
- O ajuste da rodada 12, a limpeza do processo restante no teste, não passou por nova rodada, por ser só de teste. Ele foi verificado com o encerramento restrito ao processo raiz.

## Resultados do incremento 2

Situação em 5 de dezembro de 2026: commit `071f10e` em `feature/ajustes-versao-inicial`. Versão de teste em `artefatos\AuxiliarDesenvolvimento-incremento2-navegacao`, com o roteiro `artefatos\AuxiliarDesenvolvimento-incremento2-navegacao-roteiro-de-teste.html`, copiado de `docs/roteiros/incremento2-navegacao.html`.

Escopo:

- A janela abre na lista de repositórios. Enter ou “Abrir repositório” abre o ambiente, com o nome do repositório no título e no topo, “Fechar repositório” e as abas Build, Sincronização, Debug e Código. O foco vai para a aba Build.
- Saíram o `ComboBox` de repositório, a aba Repositórios e Ctrl+1 a Ctrl+5. Ctrl+Shift+W fecha o repositório. Ctrl+P, Ctrl+G e as teclas F de depuração só valem com um repositório aberto.
- Cada abertura cria um `AmbienteDoRepositorio`. Busca de arquivo, posicionamento no código e teste de classe conferem o ambiente antes de agir. Os callbacks de foco conferem se ainda há repositório aberto.
- A `CentralDeExecucoes` reserva a operação antes das validações do Git, recusa novas operações do repositório durante o fechamento e expõe `CancelarEAguardarAsync`, que cancela tudo e aguarda cada término.
- O `ExecutorDeProcessos` tenta encerrar a árvore do processo a cada 5 segundos até o fim confirmado. Enquanto isso, a execução continua ativa e pode ser cancelada de novo.
- A `SessaoDeDepuracao` ganhou o fechamento reutilizável, que invalida a conexão em preparação por geração e aguarda conexão e descarte pendentes. O fechamento do aplicativo continua definitivo.
- Fechamento: sem atividade, volta direto à lista, com foco no item do repositório. Com atividade, a confirmação lista o que será cancelado, com “Não” como padrão. O cancelamento e a espera têm prazo único de 30 segundos. Se algo não terminar, o repositório continua aberto, a mensagem diz o que restou e o usuário pode tentar de novo. A caixa da ferramenta de build fica bloqueada durante o fechamento, que aguarda a gravação pendente. Alt+F4 usa o mesmo fluxo.

Limites aceitos:

- Um processo descendente que o Windows recusa encerrar pode continuar em execução. A janela de log mostra o aviso.
- `ImportantMostRecent` pode descartar um anúncio quando outro chega logo depois.

### Build e testes automatizados

- `dotnet build AuxiliarDesenvolvimento.slnx -c Release`: 0 avisos e 0 erros.
- `AuxiliarDesenvolvimento.Aplicacao.Tests`: 168 aprovados. Novos testes cobrem o fechamento durante a validação do Git e durante a execução, a recusa de operações durante o fechamento, o processo que não termina com nova tentativa, o fechamento durante a conexão de depuração, a reabertura e a falha no descarte do depurador.
- `AuxiliarDesenvolvimento.Infraestrutura.Tests`: 82 aprovados e a mesma falha ambiental do incremento 1.
- Não há projeto de testes da camada App. Abertura, fechamento e foco foram conferidos por UI Automation.

### UI Automation e NVDA

UI Automation, com um repositório falso cujo `gradlew.bat` espera 40 segundos:

- título inicial sem repositório e foco na lista;
- abrir: título com o nome do repositório, foco na aba Build, lista oculta e ajuda do Fechar com Ctrl+Shift+W;
- fechar sem atividade: volta à lista com foco no item do repositório;
- Ctrl+Shift+W com build em execução: confirmação com “Não” focado e o texto do que será cancelado;
- “Não”: repositório aberto, foco de volta em “Executar build” e build em execução;
- “Sim”: build cancelado, volta à lista com foco no item, status “… fechado.” e nenhum processo restante;
- fechar a janela encerra o aplicativo.

NVDA pendente, conforme o roteiro `incremento2-navegacao.html`.

### Revisão

- Agente `code-reviewer`: achados procedentes corrigidos, entre eles depuração liberada durante o fechamento, conclusão do fechamento fora do `finally`, HelpText com Ctrl+1 e guardas nos callbacks de foco.
- Codex pelo plugin oficial, GPT-6.2-Sol em esforço médio:
  - Rodada 1, thread `01a247ae-6c33-7d23-bde6-b29d1c6e2bb9`, revisão completa. Achados corrigidos: prazo sem cobrir a depuração, gravação da ferramenta sem espera e troca da ferramenta durante o fechamento, diálogos abertos sobre a confirmação, laço de encerramento do processo saindo cedo ou esperando duas vezes, mensagens e restauração do foco no Alt+F4.
  - Rodadas 2 e 3, threads `01a247b4-336e-7d62-b0e0-ecf6d574d8ac` e `01a247ba-4da8-77d1-91e0-ac33424ed185`, confirmação. Achados corrigidos: prazos consecutivos em vez de um prazo global, descarte da depuração não aguardado e mensagem que afirmava desconexão.
  - Rodada 4, thread `01a247bf-0156-7331-a34e-36512c7d97a7`. Achados corrigidos: espera da central iniciada depois dos cancelamentos, descarte com falha contaminando fechamentos posteriores e mensagem vazia quando tudo terminava logo depois do prazo.
  - Rodada 5, thread `01a247c5-f6a7-7c73-ad52-4b7919306ce5`. Correções da rodada 4 confirmadas. Achados corrigidos: conexão com falha no descarte repetindo a exceção em todo fechamento posterior, coberta pelo teste `FalhaNoDescarteNaoImpedeFecharDeNovo`, e exceção do descarte escapando do fechamento sem mensagem, inclusive no Alt+F4.
  - Rodada 6, thread `01a247cb-e71c-71b3-9753-da14514823ac`. Achado corrigido: a tarefa do comando de conexão repetia a mesma falha nas novas tentativas de fechar. A hipótese de uma `TimeoutException` da própria tarefa ser lida como prazo vencido também foi tratada.
  - Rodada 7, thread `01a247d0-1eb4-73f3-a04e-5830b5ad1320`: sem achados procedentes.
- Hipóteses aceitas como limite: os callbacks de `Cancelar()` rodam de forma síncrona, mas no fluxo atual só sinalizam o cancelamento; e o F5 descarta a tarefa do comando de conexão, cujas falhas esperadas já são anunciadas como resultado.
- Gemini Neon e Astra não foram acionados: os achados de cada rodada eram corrigíveis e foram confirmados na rodada seguinte.

## Resultados do incremento 3

Situação em 5 de dezembro de 2026: commit `7c59e40` em `feature/ajustes-versao-inicial`. Versão de teste em `artefatos\AuxiliarDesenvolvimento-incremento3-contextpath`, com o roteiro `artefatos\AuxiliarDesenvolvimento-incremento3-contextpath-roteiro-de-teste.html`, copiado de `docs/roteiros/incremento3-contextpath.html`.

D5 aplicada pela recomendação, para confirmação na escuta: pasta explícita indisponível não inicia a sincronização e não é criada; OneDrive exigido só no modo automático; dono divergente e pasta não vazia sem registro são recusados com mensagem. Os passos 7 a 9 do roteiro pedem a opinião do usuário sobre esses casos.

Escopo:

- Formato 2 do cadastro com `CaminhoDoContextPath` e `PastaDeLogs`. Ao migrar do formato 1, o aplicativo grava antes a cópia `repositorios.v1.json` por arquivo temporário e substituição; sem a cópia, nada é gravado. O `atualizar.ps1` pede confirmação quando o pacote é mais antigo que o formato do cadastro, com `-AceitarCadastroMaisNovo` para uso sem console. O `LEIA-ME` descreve o retorno a uma versão anterior.
- `PublicacaoDoContextPath.DestinoDe(repositorio)` resolve o destino explícito ou automático para o cadastro, a configuração e a sincronização. O modo explícito valida o nome, recusa prefixos `\\?\` e `\\.\`, caminho relativo, raiz de unidade, pasta inexistente, link simbólico ou junção no caminho e sobreposição com o repositório.
- `ConflitoComOutrosCadastros` recusa destino igual, contido ou que contenha o de outro cadastro e, sem OneDrive, a pasta automática `<nome>-context-path` de outro cadastro. A regra vale no cadastro, sob o acesso exclusivo, e de novo antes de cada sincronização.
- `AssociacaoDoContextPath` repete a precedência do script: `owner.json`, depois `state.json`; com os dois, ambos precisam apontar para a raiz atual. A comparação e o nome da propriedade não diferenciam maiúsculas. Registro ilegível, sem repositório ou de outra raiz e pasta não vazia sem registro são recusados.
- Interface: caixa “Usar ContextPath existente”, campo e “Escolher pasta” no cadastro e no diálogo “Configurar ContextPath” da aba Sincronização. A conferência do destino roda fora da thread da interface e descarta resultados antigos. Salvar recusa se a escolha mudar durante a conferência. A situação da aba mostra o caminho salvo sem acessar o disco.
- Configurar e sincronizar o mesmo repositório são mutuamente exclusivos. O fechamento aguarda a gravação do ContextPath no prazo único, mantém o repositório aberto se ela falhar e informa a falha também ao cancelar a confirmação.

Limites aceitos:

- Sem OneDrive, um caminho explícito que não use a pasta automática de outro cadastro só é confrontado com ela quando o OneDrive voltar; a sincronização revalida o conflito e a associação recusa a pasta de outro dono.
- Se a `.bak` do formato 1 for recuperada logo após a migração, vale o cadastro recuperado.
- O caminho explícito é absoluto. Em unidade removível que muda de letra, a sincronização informa a pasta indisponível.
- Uma consulta síncrona ao disco já iniciada precisa retornar para o cancelamento concluir.

### Build e testes automatizados

- `dotnet build AuxiliarDesenvolvimento.slnx`: 0 avisos e 0 erros.
- `AuxiliarDesenvolvimento.Aplicacao.Tests`: 195 aprovados, cinco execuções seguidas. Novos testes cobrem a associação (dono, estado, precedência, ilegível, sem repositório, maiúsculas), destino explícito sem OneDrive, entradas inválidas e prefixos de dispositivo, junção, conflitos entre cadastros, configuração e retorno ao automático, e a sincronização na pasta existente, indisponível, de outro dono e sobreposta a outro cadastro.
- `AuxiliarDesenvolvimento.Infraestrutura.Tests`: 88 aprovados e a mesma falha ambiental dos incrementos anteriores. Novos testes cobrem o formato 2, a cópia do formato 1 renovada, a recusa de gravar sem a cópia e o aviso do atualizador.
- Não há projeto de testes da camada App. A exclusão mútua, a espera do fechamento e a recusa de salvar com escolha alterada não têm teste automatizado.

### UI Automation e NVDA

UI Automation sobre uma cópia do aplicativo com cadastro no formato 1: ajuda do botão, situação automática, foco inicial na caixa, campo desabilitado até marcar, mensagens de caminho vazio, de outro dono e de pasta indisponível, destino e situação válidos, gravação no formato 2 com a cópia do formato 1, foco de volta em “Configurar ContextPath”, reabertura com foco no campo e cancelamento.

NVDA pendente, conforme o roteiro `incremento3-contextpath.html`.

### Revisão

- Agente `code-reviewer`: achados procedentes corrigidos, entre eles a cópia do formato 1 sem renovação, a conferência do destino na thread da interface a cada tecla e os prefixos de dispositivo.
- Codex pelo plugin oficial, GPT-6.2-Sol em esforço médio:
  - Rodada 1, thread `01a247e7-b144-7a72-a762-ceaa1a8df43f`, revisão completa. Seis achados: pasta explícita recriada durante as consultas ao Git, conflito aceito sem OneDrive, comparação do dono, `state.json` divergente com `owner.json` válido, nome sem validação no modo explícito e situação com outra resolução. Corrigidos; o segundo, mitigado e registrado como limite.
  - Rodada 2, thread `01a247f1-abf7-7150-ad0c-36bbe1e16fef`. Achados corrigidos: sobreposição não revalidada na sincronização, Salvar com escolha alterada durante a conferência e conferência final na thread da interface.
  - Rodada 3, thread `01a247f7-e815-7152-83b9-25ee3ae239d7`. Achado corrigido: sincronização logo após salvar podia usar o destino anterior.
  - Rodadas 4 a 7, threads `01a247fc-db7a-7162-bc3e-4a94a7b4d59d`, `01a24802-3c38-7eb1-97f3-b537c7109239`, `01a24807-b722-7f22-abdd-e6374feb7e91` e `01a2480d-3bb7-79d2-9b90-309af892d9d9`. Achados corrigidos no fechamento: espera pela gravação do ContextPath, falha da gravação mantendo o repositório aberto, consumo do resultado com outra falha simultânea ou ao cancelar e falha citada no cancelamento.
  - Rodada 8, thread `01a24812-2ac9-7e50-8f86-1d82af490b00`, com nova verificação do diff completo. Achado corrigido: a situação consultava a pasta na thread da interface; a mesma correção foi aplicada às conferências da sincronização.
  - Rodada 9, thread `01a24818-0d13-7563-ab46-18ea8a138ad3`: sem achados.
- Gemini Neon e Astra não foram acionados: os achados de cada rodada eram corrigíveis e foram confirmados na rodada seguinte.

## Resultados do incremento 4

Situação em 5 de dezembro de 2026: commit `5e72eb9` em `feature/ajustes-versao-inicial`. Versão de teste em `artefatos\AuxiliarDesenvolvimento-incremento4-instalacao-fixa`, com o roteiro `artefatos\AuxiliarDesenvolvimento-incremento4-instalacao-fixa-roteiro-de-teste.html`, copiado de `docs/roteiros/incremento4-instalacao-fixa.html`.

D7 aplicada pela recomendação, para confirmação na escuta: pasta fixa `%LOCALAPPDATA%\Programs\AuxiliarDesenvolvimento`, fora do OneDrive. O passo 6 do roteiro pede a opinião do usuário sobre a pasta e sobre um atalho. A cópia única da instalação atual fica com o usuário, pelos passos do `LEIA-ME`, porque a pasta em uso só ele conhece.

Escopo:

- `atualizar.ps1`: sem `-Destino`, a pergunta oferece a pasta padrão; só Enter a usa e informa “Usando a pasta padrão …”. Resposta com espaços ou aspas vazias, entrada encerrada sem resposta e `-Destino ''` são recusados sem alterar nada. A pasta padrão só é oferecida quando `LOCALAPPDATA`, com `/` trocado por `\`, é um caminho completo com letra de unidade ou com servidor e compartilhamento; caminho relativo, servidor sem compartilhamento e os prefixos `\\?\` e `\\.\` são recusados, e as mensagens só sugerem Enter quando a pasta padrão é oferecida. A falha de resolução vira mensagem. Quando a pasta padrão não existe ou não tem o executável, a mensagem orienta a primeira cópia. Um `-Destino` explícito não depende de `LOCALAPPDATA`.
- `LEIA-ME`: seções Pasta padrão (com a criação das pastas pelo teclado), Primeira instalação na pasta padrão, Mudar uma instalação existente para a pasta padrão (pasta vazia, cópia completa de `dados` e `scripts`, conferir a lista, sincronizar cada repositório e só apagar a pasta antiga se nenhum repositório ou ContextPath existente estiver dentro dela) e o passo 4 da atualização com Enter.
- O aviso de formato do cadastro já estava no atualizador desde o incremento 3.
- Roteiros: passam a ficar ao lado da pasta publicada, como `artefatos\AuxiliarDesenvolvimento-<versão>-roteiro-de-teste.html`, porque o `atualizar.cmd` recusa pacote com arquivo fora do manifesto. Os roteiros dos incrementos 1 a 3 foram movidos e o botão de copiar o resultado ganhou alternativa com campo focado quando a área de transferência falha.

### Build e testes automatizados

- `dotnet build AuxiliarDesenvolvimento.slnx -c Release`: 0 avisos e 0 erros.
- `AuxiliarDesenvolvimento.Aplicacao.Tests`: 195 aprovados.
- `AuxiliarDesenvolvimento.Infraestrutura.Tests`: 105 aprovados e a mesma falha ambiental dos incrementos anteriores. Os 51 testes de `AtualizacaoPortatilTests` passam; os novos cobrem Enter na pasta padrão, a orientação sem pasta padrão, respostas sem pasta, entrada encerrada, `-Destino` explícito com `LOCALAPPDATA` em unidade indisponível ou malformado, Enter com unidade indisponível, `LOCALAPPDATA` incompleto (relativo, servidor sem compartilhamento, prefixos de dispositivo) sem atualizar outra instalação, resposta vazia sem sugerir Enter nesse caso e `-Destino ''`.
- Teste manual: `echo.| atualizar.cmd` com `LOCALAPPDATA` simulado e uma cópia do pacote do incremento 3 atualizou a pasta padrão, preservou `dados` e manteve o script de sincronização.

### NVDA

Pendente, conforme o roteiro `incremento4-instalacao-fixa.html`.

### Revisão

- Codex pelo plugin oficial, GPT-6.2-Sol em esforço médio, rodadas 1 a 18. Cada rodada confirmou a correção anterior; os achados das rodadas 1 a 17 foram corrigidos:
  - Rodadas 1 a 6, threads `01a24829-ed84-7783-b966-1367db486c91`, `01a2482d-b6a3-7092-b5b9-6b9cc85f8fd4`, `01a24830-f142-7dd3-a713-1760d2672730`, `01a24834-5e23-79b1-a5a0-06934c9d1dd2`, `01a24838-0d96-7061-8dbb-5b0a5067e858` e `01a2483a-cbdb-7901-a9d5-ff686df19145`: orientações do `LEIA-ME` e do roteiro (repositório ou ContextPath dentro da pasta antiga, criação de `Programs`, cópia sobre pasta ocupada, renomear com o aplicativo aberto, roteiro após cópia cancelada, redação).
  - Rodadas 7 a 11, threads `01a2483e-8a86-7880-9ebd-bbed33468a30`, `01a24844-d675-7dc1-ab52-c7fb22a02d35`, `01a2484a-0a3e-7ca1-9b95-3473512d2984`, `01a2484f-ec55-7f21-b8c3-156895282c1b` e `01a24855-e481-7f50-8a59-c7149a0b442d`: `-Destino ''`, primeira instalação sobre pasta ocupada, entrada encerrada, respostas só com espaços ou aspas, caractere invisível tratado como vazio e a cópia do resultado nos roteiros.
  - Rodadas 12 a 15, threads `01a2485b-701d-77a2-986a-d18686b8a52d`, `01a24861-a469-72e0-bd60-ca7af8f18b8b`, `01a24865-d51c-79b2-8153-e8b211a1af51` e `01a24869-ff03-77a0-9b8d-80e7dc20be1e`: `LOCALAPPDATA` em unidade indisponível, malformado ou relativo.
  - Rodadas 16 e 17, threads `01a2486f-fcdc-75b3-8270-9bab3d6aefbb` e `01a24875-4d6e-7dc3-9713-01645f2c35f6`: servidor sem compartilhamento, `\\servidor\/` aceito por causa da barra, pergunta e mensagens que sugeriam Enter com `LOCALAPPDATA` inválido.
  - Rodada 18, thread `01a2487a-7137-7630-946b-9f08943435c7`: confirmou as correções. Um achado baixo não adotado: suprimir a sugestão de Enter quando a pasta padrão ainda não existe. Nesse caso o Enter não altera nada e devolve a orientação da primeira cópia, que é a informação útil para quem ainda não migrou; conferir a pasta antes da pergunta acessaria o disco, o que pode demorar com perfil em rede.
- Gemini Neon e Astra não foram acionados: os achados de cada rodada eram corrigíveis e foram confirmados na rodada seguinte.

## Resultados da renomeação para FADDA

Situação em 5 de dezembro de 2026: implementada em `feature/ajustes-versao-inicial` no commit `b2994dc`. Versão de teste em `artefatos\FADDA-renomeacao`, com o roteiro `artefatos\FADDA-renomeacao-roteiro-de-teste.html`, copiado de `docs/roteiros/renomeacao-fadda.html`. O roteiro do incremento 4 recebeu um aviso de substituição: a mudança para a pasta padrão, a atualização só com Enter e a opinião sobre D7 passaram para o roteiro da renomeação.

D8 aplicada pela recomendação, para confirmação na escuta. O passo 5 do roteiro pede a opinião do usuário sobre o título com um repositório aberto, a pronúncia da sigla e a pasta padrão.

Escopo, além do descrito na seção Renomeação para FADDA:

- O `atualizar.ps1` remove por último o `AuxiliarDesenvolvimento.App.exe`, para que uma falha ao remover os outros arquivos do nome antigo o mantenha e a nova tentativa ainda avise sobre os atalhos. O aviso aparece na conclusão, quando o executável antigo existia ou o manifesto anterior o listava, e na interrupção, se ele já tiver sido removido.
- O `LEIA-ME` separa a volta às versões dos incrementos 3 e 4, que leem o formato 2 e só trocam o executável, da volta às anteriores, que também restauram `dados\repositorios.v1.json`. A atualização manual explica a remoção dos cinco arquivos do nome antigo e a troca dos atalhos.
- O roteiro da escuta da fase 6 e o contexto para retomar usam os nomes `FADDA-<versão>` e `FADDA.exe`.

### Build e testes automatizados

- `dotnet build AuxiliarDesenvolvimento.slnx -c Release`: 0 avisos e 0 erros.
- `AuxiliarDesenvolvimento.Aplicacao.Tests`: 195 aprovados.
- `AuxiliarDesenvolvimento.Infraestrutura.Tests`: 112 aprovados e a mesma falha ambiental dos incrementos anteriores. Os 58 testes de `AtualizacaoPortatilTests` passam; os novos cobrem a atualização de uma pasta com o nome antigo, com e sem manifesto, a recusa com cada executável aberto, a nova tentativa com o manifesto anterior, a retomada sem manifesto após o PDB antigo bloqueado, a interrupção depois de remover o executável antigo e a ausência do aviso numa atualização comum.
- Teste manual: uma publicação de teste gerou o `FADDA.exe` com descrição e produto no nome completo. Uma cópia de `artefatos\AuxiliarDesenvolvimento-incremento4-instalacao-fixa` foi atualizada pelo pacote novo: 5 arquivos do nome antigo removidos, `dados` preservada, aviso de atalhos exibido, e o `FADDA.exe` abriu com o título “Ferramenta auxiliar de desenvolvimento acessível (FADDA)”.

### NVDA

Pendente, conforme o roteiro `renomeacao-fadda.html`.

### Revisão

- Codex pelo plugin oficial, GPT-6.2-Sol em esforço médio:
  - Rodada 1, thread `01a248d4-8112-7342-8bf1-2e6b28929769`, revisão completa. Achados corrigidos: volta ao incremento 4 restaurando o cadastro antigo sem necessidade, atualização manual mantendo o executável antigo, nova tentativa sem o aviso de atalhos e caminho antigo na preparação da escuta da fase 6.
  - Rodada 2, thread `01a248da-dd88-7691-8313-9f3ef447b4fb`. Achados corrigidos: retornos de carro no lugar de `\r` nos caminhos do cadastro no `LEIA-ME`, retomada sem manifesto sem o aviso e nomes antigos no roteiro da fase 6.
  - Rodadas 3 e 4, threads `01a248e0-73d7-7ac1-850d-9218a89e2144` e `01a248e6-3c78-79c2-b78b-a8a734dce4ec`. Achados corrigidos: aviso perdido quando a cópia do manifesto falha depois da remoção, aviso antes da remoção do executável antigo e teste que não reproduzia a falha. Em vez do registro persistente de migração sugerido na rodada 3, o aviso entra na mensagem de interrupção, sem estado novo a manter.
  - Rodada 5, thread `01a248ea-a4cd-7f72-be09-be561905604f`: sem achados.
- Gemini Neon e Astra não foram acionados: os achados de cada rodada eram corrigíveis e foram confirmados na rodada seguinte.

## Resultados do incremento 5

Situação em 6 de dezembro de 2026: commit `8e45a12` em `feature/ajustes-versao-inicial`. Versão de teste em `artefatos\FADDA-incremento5-logs`, com o roteiro `artefatos\FADDA-incremento5-logs-roteiro-de-teste.html`, copiado de `docs/roteiros/incremento5-logs.html`.

D6 aplicada como descrito na decisão de 6 de dezembro, para confirmação na escuta. O passo 6 do roteiro pergunta se o `latest-gradle-build.txt` deve ser ignorado localmente no Git.

Escopo:

- `LogDeBuild` reúne o nome do arquivo no histórico, o conteúdo, a recusa da pasta de logs e as duas gravações. A cópia no repositório fica limitada a 16 MiB, abaixo do limite de 20 MiB do script, mantendo o cabeçalho e o final da saída; o histórico é gravado linha a linha, sem montar o texto inteiro em memória. A gravação no repositório recusa uma pasta de evidências que seja junção ou link e um caminho acima de 259 caracteres, que o script ignoraria. `ICaminhosFisicos`, implementado por `CaminhosFisicosDoWindows`, informa o caminho físico pelo `GetFinalPathNameByHandle`.
- `CentralDeExecucoes` grava os logs ao fim do build e coordena a evidência com a sincronização do mesmo repositório por um semáforo curto e uma marca de publicação. A sincronização cancelada enquanto espera a gravação não chega a se registrar e não fica pendente durante o fechamento.
- `CadastroDeRepositorios.AlterarPastaDeLogsAsync` recusa caminho incompleto e pasta dentro do repositório ou de outro repositório cadastrado, que também é conferido a cada gravação do histórico; o cadastro em disco também recusa uma `PastaDeLogs` incompleta.
- Interface: botão Configurar pasta de logs (Alt+P), pedido da pasta no primeiro build ou teste de classe, situação do build com o resultado dos logs e a pasta configurada, e fechamento que aguarda a gravação da pasta.

### Build e testes automatizados

- `dotnet build AuxiliarDesenvolvimento.slnx -c Release`: 0 avisos e 0 erros.
- `AuxiliarDesenvolvimento.Aplicacao.Tests`: 224 aprovados. Os novos cobrem o conteúdo, o limite da cópia no repositório (linhas omitidas, última linha cortada, resultado encurtado só quando necessário) e o nome dos arquivos, a junção real em `copilot-build-evidence`, o caminho longo, a pasta dentro de outro cadastro, a numeração sem sobrescrever, a recusa por caminho físico e indeterminado, a pasta de evidências fora do repositório ou na raiz, o build com falha ao iniciar, cancelado e durante a sincronização, o cancelamento na preparação e o da sincronização que aguarda a gravação.
- `AuxiliarDesenvolvimento.Infraestrutura.Tests`: 117 aprovados e a mesma falha ambiental dos incrementos anteriores. Os novos de `CaminhosFisicosDoWindowsTests` usam junção com link relativo e unidade do `subst`. Junções e unidades do `subst` com destino acima de 260 caracteres não foram testadas porque o Windows recusa criá-las ou abri-las.

### NVDA

Pendente, conforme o roteiro `incremento5-logs.html`.

### Revisão

- Codex pelo plugin oficial, GPT-6.2-Sol em esforço médio, 29 rodadas, da thread `01a24961-2588-7723-b558-f574de05fde4` (rodada 1) à `01a24a1f-18e1-7683-b3d2-8e64b70cb547` (rodada 29). Achados corrigidos, em resumo:
  - Rodadas 1 a 3: primeiro build depois do fechamento, build trocando a evidência durante a sincronização, evidência antiga quando falta o wrapper, histórico dentro do repositório, arquivo incompleto com nome definitivo, JSON inválido em teste, link relativo sob junção, resultado da configuração perdido no fechamento, situação desatualizada depois da sincronização e gravações concorrentes da pasta.
  - Rodadas 4 a 8: nomes curtos 8.3, unidade alternativa e caminho físico longo, levando à resolução pelo Windows; falha da resolução tratada como recusa; prefixos `\\?\`; nomes de repositório longos ou reservados, resolvidos com a data no início e o limite de 100 caracteres; junção de `copilot-build-evidence` para fora do repositório.
  - Rodadas 9 a 13: verificações e gravações fora da thread da interface, evidência apontando para a raiz, caractere de controle no roteiro, histórico lento atrasando a evidência ou a sincronização, ferramenta trocada durante a escolha da pasta e cancelamento na preparação. Na rodada 12, em vez de gravar log de um build que não chegou a ser registrado, o cancelamento na preparação preserva o último log; o Codex aceitou na rodada 13.
  - Rodadas 14 a 18: sincronização cancelada enquanto aguardava a gravação, que deixou de se registrar e de ficar pendente no fechamento, e o teste correspondente, que passou a usar um `SynchronizationContext` controlado e falha sem a correção.
  - Rodadas 16 a 27: o script ignora arquivos acima de 20 MiB, levando ao limite de 16 MiB na cópia do repositório, com o resultado encurtado só quando necessário, o final da última linha preservado em bytes UTF-8 e avisos neutros; o histórico passou a ser gravado linha a linha. Rodada 23: junção em `copilot-build-evidence`, cujo conteúdo o script ignora. Rodadas 24 e 25: histórico dentro de outro repositório cadastrado, recusado na configuração e na gravação; uma árvore Git não cadastrada fica por conta do usuário, como o Codex aceitou na rodada 25.
  - Rodada 28: caminho do último log acima de 259 caracteres, recusado na gravação em vez de bloquear a sincronização; também foi corrigida uma instabilidade antiga no teste do log adiado.
  - Rodada 29, thread `01a24a1f-18e1-7683-b3d2-8e64b70cb547`: sem achados.
- Gemini Neon e Astra não foram acionados: os achados de cada rodada eram corrigíveis e foram confirmados na rodada seguinte.

### Revisão de D6 em 7 de dezembro de 2026: só o log no repositório

O usuário retirou a obrigatoriedade da pasta de logs: o log fica sempre no repositório original, no caminho que o script de sincronização já lê, e não há mais histórico fora dele.

- Cada build continua substituindo `copilot-build-evidence/latest-gradle-build.txt`, com as mesmas verificações de junção, link, caminho físico e tamanho. O build não pede pasta e a situação do build informa onde fica o log.
- Removidos o histórico (um arquivo por build), o botão Configurar pasta de logs (Alt+P), o pedido da pasta no primeiro build ou teste de classe, `CadastroDeRepositorios.AlterarPastaDeLogsAsync` e `Repositorio.PastaDeLogs`. Um `repositorios.json` antigo com `pastaDeLogs` continua sendo lido e a propriedade é descartada na próxima gravação.
- Build sem avisos. Aplicação 303/303, Editor 147/147 e Infraestrutura 151/152 com a falha ambiental conhecida de `GitCliTests`, que passou ao repetir só essa classe. Codex (GPT-6.2-Sol, médio) sem regressão funcional; os dois achados baixos, de documentação e roteiro, foram corrigidos. UI Automation da versão publicada em `artefatos\FADDA`: sem o botão Configurar pasta de logs, situação do build com o caminho do log, e Executar test gravou o `latest-gradle-build.txt` sem pedir pasta. Escuta com NVDA pendente, pelo passo 11 do roteiro.

## Resultados do incremento 6

Situação em 6 de dezembro de 2026: commit `b685870` em `feature/ajustes-versao-inicial`. Versão de teste em `artefatos\FADDA-incremento6-arvore-de-arquivos-2`, com o roteiro `artefatos\FADDA-incremento6-arvore-de-arquivos-2-roteiro-de-teste.html`, copiado de `docs/roteiros/incremento6-arvore-de-arquivos.html`. A primeira publicação, `artefatos\FADDA-incremento6-arvore-de-arquivos`, foi feita antes das rodadas 5 a 8 e fica substituída.

D9 aplicada pela recomendação, para confirmação na escuta.

Escopo:

- `ArvoreDeArquivos` monta, a partir da mesma lista da busca, a árvore com pastas antes de arquivos e as pastas de uma única subpasta juntas; cada nó guarda as pastas reais que representa.
- `CodigoViewModel` carrega a árvore ao abrir o repositório e a cada Alt+1 fora dela, cancela a listagem substituída, só reconstrói quando a lista muda e transfere a expansão e a seleção na thread da interface. Árvore, Ctrl+P e debug seguem uma regra única: cada abertura é numerada ao começar e não é exibida se uma mais nova já foi.
- `PainelDeCodigo` ganha a árvore Arquivos do repositório, com Alt+1, Enter, Escape e duplo clique. `PedidoDeFoco` descarta o foco pedido por Alt+1 ou pela abertura quando o usuário sai do elemento de origem antes da conclusão, e então a aba Código também não é selecionada.

### Build e testes automatizados

- `dotnet build AuxiliarDesenvolvimento.slnx -c Release`: 0 avisos e 0 erros.
- `AuxiliarDesenvolvimento.Aplicacao.Tests`: 231 aprovados. `ArvoreDeArquivosTests` cobre a ordem, os caminhos relativos, a junção de pastas e as pastas reais de um nó junto, antes e depois de ele se dividir.
- `AuxiliarDesenvolvimento.Infraestrutura.Tests`: 117 aprovados e a mesma falha ambiental dos incrementos anteriores.
- Não há testes automatizados da camada App; o comportamento de foco foi conferido por UI Automation e por revisão.

### UI Automation e NVDA

Roteiro em PowerShell com um repositório de exemplo: Alt+1 a partir da aba Build, setas, Enter em pasta e em arquivo, Alt+1 de volta ao arquivo aberto, Escape, Ctrl+P seguido de Alt+1, arquivo novo aparecendo só no Alt+1 dado fora da árvore com as pastas expandidas preservadas na divisão de `src/main`, Alt+1 seguido de Tab imediato e fechar e reabrir. Passou nas últimas execuções; duas execuções anteriores falharam de forma intermitente (foco no campo Último status e botão Abrir repositório não encontrado a tempo), sem causa atribuída no código pela revisão. Os cenários de listagem ou leitura lenta não são reproduzíveis por UI Automation neste ambiente e foram conferidos só por inspeção.

Escuta com NVDA pendente, conforme o roteiro `incremento6-arvore-de-arquivos.html`.

### Revisão

- Codex pelo plugin oficial, GPT-6.2-Sol em esforço médio, 9 rodadas, da thread `01a24c03-111f-71d2-8db1-02a0dc6a582f` (rodada 1) à `01a24c33-9ead-7942-9b3b-ec8771c781e4` (rodada 9). Achados corrigidos, em resumo:
  - Rodada 1: listagem atrasada roubando o foco, precedência entre árvore, Ctrl+P e debug, expansão perdida quando a junção de pastas muda, Alt+1 repetido acumulando listagens e Enter sustentado.
  - Rodadas 2 a 4: diálogo que devolve o foco ao mesmo elemento, estado restaurado antigo, falha silenciosa da atualização, troca da árvore sob o foco, abertura lenta puxando o foco ou a aba Código e pedidos de foco acumulados. Na rodada 4, em vez de transferir o foco entre contêineres, a árvore deixou de ser trocada enquanto tem o foco.
  - Rodadas 5 a 7: árvore vazia com o foco, pasta que passa a ser junta, Alt+1 sem foco depois de uma falha e anúncio da árvore que continua vazia.
  - Rodada 8: arquivo aberto localizado ignorando a caixa; passou a valer o caminho exato.
  - Recusados ou aceitos como limite: publicar a lista depois de o usuário entrar e sair da árvore durante a leitura não perde foco e foi recusado como defeito na rodada 7, com o texto do plano corrigido; num repositório sem arquivos, Alt+1 anuncia o motivo e mantém o foco onde está, em vez de levar a uma árvore vazia, apontado de novo na rodada 9 e mantido como limite.
  - Rodada 9: correção da rodada 8 confirmada.
- Gemini Neon e Astra não foram acionados: os achados de cada rodada eram corrigíveis, confirmados na rodada seguinte, e a simplificação da rodada 4 encerrou a classe de problemas de foco.

## Resultados do incremento 7

Situação em 6 de dezembro de 2026: commit `c6b6bc4` em `feature/ajustes-versao-inicial`. Versão de teste em `artefatos\FADDA-incremento7-fechar-arquivo-e-botoes`, com o roteiro `artefatos\FADDA-incremento7-fechar-arquivo-e-botoes-roteiro-de-teste.html`, copiado de `docs/roteiros/incremento7-fechar-arquivo-e-botoes.html`.

D10 aplicada pela recomendação, para confirmação na escuta.

Escopo:

- `CodigoViewModel.FecharArquivo` volta ao estado sem arquivo e sempre avança a numeração das aberturas, mesmo sem arquivo aberto, para descartar uma abertura em andamento. `PainelDeCodigo` trata Ctrl+F4 no painel inteiro, código e árvore, ignorando a repetição da tecla. A abertura do código da pausa descartada por Ctrl+F4 é anunciada como tal pelo debug, antes de qualquer falha da leitura.
- `ExecucoesViewModel.SincronizacaoEmExecucao` controla a visibilidade de Cancelar sincronização e muda depois da situação, para que o campo receba o foco já com o texto final. `MainWindow.DevolverFocoAoOcultar` serve aos dois botões Cancelar: com o foco de teclado no botão ocultado, leva-o ao campo de situação; com a janela inativa, atualiza o foco lógico.
- `MainWindowViewModel` desabilita Abrir, Localizar e Remover cadastro sem repositório selecionado.
- Limite aceito, por simetria com Cancelar build: o botão Cancelar sincronização não aparece durante a preparação, antes de a execução ser registrada; nessa fase o fechamento do repositório continua cancelando a operação.

### Build e testes automatizados

- `dotnet build AuxiliarDesenvolvimento.slnx -c Release`: 0 avisos e 0 erros.
- `AuxiliarDesenvolvimento.Aplicacao.Tests`: 231 aprovados.
- `AuxiliarDesenvolvimento.Infraestrutura.Tests`: 117 aprovados e a mesma falha ambiental dos incrementos anteriores.
- Não há testes automatizados da camada App; o comportamento foi conferido por UI Automation e por revisão.

### UI Automation e NVDA

Roteiro em PowerShell: lista vazia com Abrir, Localizar e Remover cadastro desabilitados e Adicionar habilitado; lista com repositório com todos habilitados; Ctrl+F4 no código, na árvore e sem arquivo, com o foco mantido e o anúncio; Cancelar sincronização ausente em repouso, presente durante uma sincronização real com o script embutido e ausente ao concluir, com o foco devolvido a Situação da sincronização já com o resultado. A sincronização de teste publicou no OneDrive a pasta `servico-de-teste-context-path`, enviada à Lixeira depois de cada execução.

Escuta com NVDA pendente, conforme o roteiro `incremento7-fechar-arquivo-e-botoes.html`.

### Revisão

- Rodada 1 com Gemini 4 Neon (XHigh) pela CLI do Antigravity em modo plan, somente leitura, porque o Codex estava indisponível; o pedido do usuário trocou a ordem da skill nesta entrega. Achados corrigidos: Ctrl+F4 sem arquivo aberto não descartava a abertura em andamento; Cancelar sincronização ocultado antes da atualização da situação, levando o foco a um campo com o texto antigo; mensagem do debug dizendo que outro arquivo foi aberto quando o arquivo foi fechado; foco lógico num botão ocultado com a janela inativa. Aceito como limite: o botão oculto durante a preparação da sincronização.
- Rodada 2 com o Codex pelo plugin oficial, GPT-6.2-Sol em esforço médio, thread `01a24c50-556c-73f2-b331-7256f600e2cc`: um achado baixo, o debug tratava a falha da leitura antes de verificar o descarte por Ctrl+F4 e afirmava que um arquivo foi fechado com o editor já vazio. Corrigido.
- Rodada 3, Codex, thread `01a24c55-02bf-79f3-b2f1-cb8c2d2e4be0`: correção confirmada, sem achados.
- Astra não foi acionado: os achados foram corrigíveis e confirmados.

## Feature adicional planejada: editor de código acessível

A pedido do usuário, a evolução do visualizador para edição e salvamento está documentada no [planejamento do editor de código](planejamento-editor-de-codigo.md), com pesquisa de componentes existentes, proposta funcional, integração com debug e critérios de aceite. É uma feature adicional aos cinco incrementos acima, sem implementação iniciada e sem inclusão automática na entrega inicial de trabalho. A integração depende da navegação e do fechamento do incremento 2; o protótipo de acessibilidade precede a escolha do componente. O uso de ContextPath existente continua sendo o incremento 3 e não depende do editor.

## Feature adicional planejada: chat e integração Copilot

Implementar futuramente o chat descrito no [estudo do Copilot SDK e alternativas Microsoft](estudo-chat-copilot-sdk.md), com etapas C0 a C5 e critérios de aceite. Começar por conversa acessível e contexto escolhido, sem ferramentas de escrita; aplicação de sugestões depende do editor seguro. Investigar Microsoft 365 corporativo como reserva por runtime/Entra e, separadamente, Chat API Graph; a assinatura pessoal ainda exige identificação e comprovação de suporte. Foundry/BYOK é alternativa com cobrança própria.

A elegibilidade, as APIs experimentais, o consumo e a escuta NVDA estão pendentes. Esta feature não altera os cinco incrementos prioritários nem bloqueia a versão inicial. Não há implementação iniciada.
