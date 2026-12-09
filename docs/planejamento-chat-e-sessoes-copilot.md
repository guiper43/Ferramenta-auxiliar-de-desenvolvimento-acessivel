# FADDA — Plano de integração do chat, sessões e reserva Microsoft 365

Pesquisa e proposta de 6 de dezembro de 2026. Complementa o [estudo de viabilidade](estudo-chat-copilot-sdk.md). Estado: planejamento, sem instalação do SDK, login, chamada de inferência, consumo de créditos ou teste com as contas do usuário. As decisões abaixo são propostas para implementação pelo Claude e revisão pelo Codex; não capacidades já entregues.

## Decisão recomendada

Implementar GitHub Copilot como serviço principal e preparar desde o primeiro incremento a reserva Microsoft 365 corporativa, com seleção explícita. Comprovar a rota Microsoft 365 no SDK antes de prometer disponibilidade. A existência de uma assinatura não comprova elegibilidade do tenant. A conta pessoal permanece sem rota homologada.

Organizar o chat em conversas persistentes por repositório. Cada conversa pertence a uma conta e a um serviço de inferência. O usuário poderá criar, renomear, buscar por título, abrir, arquivar, reabrir, exportar e excluir conversas. Trocar para a reserva cria outra conversa vinculada à original; não troca silenciosamente o destinatário de um histórico existente.

A interface, o histórico local e as regras de contexto pertencem ao FADDA. O SDK mantém o estado necessário à inferência. Não implementar outro motor de agentes, interpretar arquivos internos do runtime como formato próprio nem construir infraestrutura distribuída para um aplicativo desktop.

## Evidências oficiais verificadas

| Tema | Evidência e consequência |
|---|---|
| Pacote publicado | O NuGet apresentou `Microsoft.Copilot.SDK` 2.0.8 como versão estável, publicada em 4/12/2026, com alvos .NET 10 e .NET Standard 2.0. É candidata ao experimento, não versão homologada do FADDA. Há versões preview posteriores. [NuGet](https://www.nuget.org/packages/Microsoft.Copilot.SDK/2.0.8). |
| Contrato .NET | A referência consultada documenta `CopilotClientMode.Empty`, `RuntimeConnection.ForSpawnedStdio()`, `BaseDirectory`, `EnableConfigDiscovery`, `Extensions`, `State.EnableCrossSessionStore` e eventos. Também documenta `CreateSessionAsync`, `ResumeSessionAsync`, `ListSessionsAsync`, `GetEventsAsync`, `SendAsync`, `AbortAsync`, `DisposeAsync` e `DeleteSessionAsync`. Dispose preserva estado em disco; excluir é outra operação. Conferir assinaturas e opções na versão fixada. [Referência .NET](https://github.com/microsoft/copilot-sdk/blob/main/dotnet/README.md). |
| Persistência do runtime | Uma sessão que processou mensagem pode ser retomada pelo ID. O runtime mantém seu estado em disco. A aplicação precisa controlar concorrência: acesso simultâneo à mesma sessão não é garantia de funcionamento. Retomada precisa restabelecer configurações pertinentes; compactação de contexto não equivale à exclusão do histórico do usuário. [Persistência](https://github.com/microsoft/copilot-sdk/blob/main/docs/features/session-persistence.md). |
| Identidade GitHub | A documentação apresenta fluxo de dispositivo e autenticação gerenciada pelo runtime. Um cliente desktop não deve embarcar segredo de OAuth; exemplos de troca de código em servidor não são receita para WPF. [OAuth](https://github.com/microsoft/copilot-sdk/blob/main/docs/setup/github-oauth.md). |
| Microsoft 365 no CLI/runtime | A rota Entra está em preview, disponível no CLI Windows/macOS a partir de 1.0.113. A inferência Microsoft 365 requer licença corporativa, Frontier e habilitações administrativas, incluindo política de gastos Copilot Code. Não confundir identidade Entra para GitHub EMU com uso dos modelos Microsoft 365. [Autenticação oficial](https://docs.github.com/en/copilot/how-tos/copilot-cli/set-up-copilot-cli/authenticate-copilot-cli). |
| Quota e consumo | `assistant.usage` é efêmero; não reaparece automaticamente na retomada. Métricas acumuladas e quota têm APIs próprias, algumas experimentais. Para Microsoft 365, capacidade/autorização são decisões do serviço e quantidades podem ser indicativas: `0/0` não é prova de esgotamento. Valores ausentes não são zero. Não somar novamente eventos ao recuperar totais. [Métricas oficiais](https://docs.github.com/en/copilot/how-tos/copilot-sdk/features/usage-and-billing). |
| Graph como alternativa | A Chat API oferece respostas textuais e streaming, com licença Microsoft 365 Copilot elegível. A documentação informa ausência de custo adicional dessa API para esse público; isso não se aplica automaticamente à rota Copilot Code nem significa uso ilimitado. [Visão geral](https://learn.microsoft.com/en-us/microsoft-365/copilot/extensibility/api/ai-services/chat/overview). |
| Limites Graph | `POST /beta/copilot/conversations` cria conversa. Streaming usa `/beta/copilot/conversations/{id}/chatOverStream`, com `locationHint`, texto e contexto adicional; cada evento SSE contém um objeto de conversa. Contas pessoais e permissões de aplicação não são suportadas. Exige todos os escopos delegados listados, incluindo Mail.Read e Sites.Read.All. Beta não é suportado para produção. [Criação](https://learn.microsoft.com/en-us/microsoft-365/copilot/extensibility/api/ai-services/chat/copilotroot-post-conversations), [streaming](https://learn.microsoft.com/en-us/microsoft-365/copilot/extensibility/api/ai-services/chat/copilotconversation-chatoverstream). |

Limite da pesquisa: a documentação `main` pode antecipar o pacote. As consultas diretas a alguns arquivos/tag do SDK não retornaram conteúdo e a API pública GitHub atingiu rate limit. Não foi conferida a correspondência binária entre 2.0.8 e todas as APIs experimentais Entra. O contrato Entra citado no estudo anterior permanece evidência histórica, não validação renovada do pacote. C0 deve registrar pacote, runtime, hash e fonte correspondente, compilando uma amostra mínima antes de integrar. Não copiar exemplos que suprimem avisos experimentais globalmente.

## Duas rotas para a reserva

**Prioridade: Microsoft 365 no mesmo SDK/runtime.** Testar login corporativo, identificação da conta efetiva, lista de modelos e uma resposta sintética. A seleção da conta deve ser explícita na criação e retomada; se a versão só permitir mudar uma conta global, usar runtime separado por identidade/serviço, sem afetar sessões existentes. Confirmar o registro de aplicativo e as APIs Entra exigidas na versão publicada. Não copiar IDs de aplicativos da Microsoft nem extrair credenciais do navegador.

**Alternativa de laboratório: Graph Chat API.** Só avaliar se o SDK não atender e o tenant autorizar os escopos. Implementar adaptador HTTP separado; preservar conversationId opaco e interpretar snapshots SSE por IDs, sem concatenar todo objeto como delta. Guardar a transcrição local: os endpoints consultados não comprovam descoberta de todas as conversas do aplicativo/site Microsoft Copilot, exclusão remota ou retomada ilimitada. Não inventar GET/DELETE nem prometer sincronização com o histórico do site. Revalidar endpoints antes de desenvolver. Enquanto beta, não declarar esse adaptador pronto para produção corporativa. Desabilitar web a cada turno quando dispensável não elimina o grounding corporativo padrão; se o requisito for responder exclusivamente sobre anexos locais, demonstrar esse isolamento ou rejeitar Graph para esse modo.

Se nenhum caminho Microsoft estiver habilitado, mostrar “Reserva Microsoft 365 indisponível nesta conta” com o motivo. Permitir continuar usando o GitHub quando disponível. Não substituir por conta pessoal, Copilot Studio ou Foundry sem nova escolha: são produtos, políticas e orçamentos distintos. A arquitetura da primeira versão contempla a reserva; sua ativação depende da prova de viabilidade.

## Modelo de conversa e sessão

“Conversa” é o registro visível no FADDA; “sessão do provedor” é o vínculo técnico usado para continuar a inferência. Não usar apenas o ID do runtime como identidade do produto.

| Entidade proposta | Campos mínimos e responsabilidade |
|---|---|
| Conversa | IdConversa local aleatório, IdRepositorio do cadastro, Titulo, ContaId opaca, TenantId quando aplicável, ServicoInferencia, Rota (SDK/Graph), CriadaEmUtc, AtualizadaEmUtc, Arquivada, ConversaOrigemId opcional, VersaoFormato. |
| VinculoDeSessao | IdSessaoProvedor, versão SDK/runtime, perfil de armazenamento, capacidade de retomada e último evento reconciliado. Não persistir token. |
| Mensagem | IdMensagem local, autor, ordem local, texto, estado, IdTurno, ID externo opcional e contexto associado. Modelo efetivo e serviço registrados por resposta, pois podem variar. |
| Turno | Preparado, Enviando, Gerando, Concluido, Cancelado, Falhou ou ResultadoDesconhecido. IdOperacao local evita duplo envio no FADDA, sem alegar idempotência remota. |
| ContextoDoTurno | Caminho relativo, seleção/arquivo/log, conteúdo exato autorizado, revisão/hash, branch/commit observados e indicação de buffer não salvo. Não reler silenciosamente outro conteúdo ao reenviar. |
| EstadoDeNavegacao | Rascunho, mensagem selecionada, posição de leitura, filtro e última conversa aberta. Não confundir seleção na lista com geração ativa. |
| UsoObservado | Conta/serviço, instante, origem da medida, unidade, valor opcional, caráter indicativo/autoritativo e ID para deduplicação. Sem converter crédito em reais por suposição. |

Uma conversa vazia existe localmente antes de haver estado durável do runtime. Repositório relocalizado mantém a identidade do cadastro; outro clone cadastrado não herda conversas apenas por ter a mesma URL. Mudar de branch não apaga o histórico: marcar os anexos antigos e exigir seleção explícita do contexto atualizado no próximo envio.

## Persistência local: primeira implementação simples

Proposta: armazenamento por usuário em `%LOCALAPPDATA%\FADDA\chat`, separado do cadastro portátil, dos repositórios, ContextPath/published e logs de build. Isso deve ser explicado na interface: copiar a pasta portátil do aplicativo não transportará automaticamente conversas ou contas.

Começar com um arquivo JSON versionado por conversa, usando o padrão existente `ArquivoJsonAtomico<T>` da Infraestrutura. Guardar transcrição, rascunho, vínculo e metadados juntos, evitando transação distribuída entre esses registros. Um índice resumido para listar títulos é derivado e reconstruível; nunca é a única fonte da conversa. Não gravar um único JSON gigante com todas as conversas.

A classe atual serializa gravações por instância; não resolve concorrência entre instâncias/processos. Manter uma instância de repositório por caminho e bloqueio entre processos para a raiz do chat. Uma segunda instância pode mostrar histórico em leitura, sem enviar, excluir ou gravar simultaneamente. Não reutilizar o mesmo estado do runtime em dois processos.

Salvar antes do envio: pergunta, contexto escolhido e estado Preparado; depois persistir Enviando antes de chamar o provedor. Ao terminar, gravar resposta e estado terminal. Se a gravação inicial falhar, não enviar. Se falhar após a chamada, preservar buffer em memória, avisar que o histórico não foi salvo e impedir novo envio até recuperação ou decisão de descartar. Nunca reexecutar uma chamada apenas para consertar a persistência.

Durante streaming, agrupar checkpoint da resposta parcial e rascunho, com proposta inicial de intervalo de 1 segundo; salvar imediatamente em troca de conversa e encerramento normal. Esse intervalo é meta de implementação, não garantia contra queda de energia. Em encerramento abrupto, a tela pode recuperar apenas o último checkpoint. Na reabertura, marcar turnos não terminais como ResultadoDesconhecido e reconciliar pelo SDK sem reenviar. Rascunhos não são enviados automaticamente após recuperação.

Carregar a lista por metadados e o texto somente da conversa aberta, fora da thread WPF. A primeira versão busca por título e filtra por repositório, serviço e arquivamento. Busca global no conteúdo pode ficar para depois. Medir 500 conversas com 200 mensagens cada; meta proposta: primeira página em até 1 segundo na máquina de referência e UI responsiva. Se os snapshots ficarem caros, particionar mensagens ou adotar SQLite por decisão medida, sem antecipar dependência agora. Não truncar silenciosamente históricos para atingir a meta.

Histórico local e estado do runtime são duas cópias sensíveis. Definir ACL por usuário, impedir coleta de conteúdo em logs de diagnóstico e manter credenciais no armazenamento protegido do Windows. JSON e transcrições do runtime não são automaticamente criptografados por existir login seguro. Requisito corporativo de criptografia em repouso deve ser fechado em C0; se houver exigência, homologar proteção de ambas as cópias antes do piloto, não apenas da transcrição do FADDA. Não prometer portabilidade de dados protegidos pelo usuário Windows.

Retenção proposta: sem exclusão automática inicialmente; mostrar uso em disco e oferecer excluir/exportar explicitamente. Arquivar só oculta da lista principal. Excluir exige cancelar trabalho e confirmar; manter marcador de exclusão até remover estado do runtime e arquivos locais, incluindo .bak, temporários e índice, para que recuperação não ressuscite a conversa. Se a remoção externa falhar, mostrar exclusão pendente. Exclusão local não equivale a apagar retenção do serviço remoto. Exportação textual é explícita e não exporta credenciais nem permissões do runtime.

## Integração nas camadas existentes

- Aplicação/Chat: Conversa, Mensagem, ContextoDoTurno, CoordenadorDeConversas, política de reserva e interfaces estreitas de persistência e provedor. Não expor eventos SDK à UI.
- Infraestrutura/Chat: adaptador Copilot SDK, armazenamento atômico e credenciais; Graph somente no experimento autorizado. Fixar dependências aqui, preservando o domínio independente do SDK.
- App: ChatViewModel, lista de conversas, histórico, editor de mensagem e seletor de serviço/conta, com controles WPF nativos sempre que possível.

Adaptador deve oferecer criar/retomar, enviar com eventos normalizados, cancelar, liberar e excluir quando suportado. Capacidade não suportada deve ser explícita. Não criar interfaces para dezenas de provedores hipotéticos.

Proposta de configuração do SDK: modo Empty, processo filho por stdio, BaseDirectory próprio por perfil de conta/serviço, descoberta de configuração e extensões desligadas, sem ferramentas ou memória entre conversas. Negar solicitações de permissão fora do escopo. Reaplicar na retomada; não confiar em permissões lembradas. Stdio isola falhas de processo, não é sandbox. Testar a restrição efetiva no C0, incluindo tentativa de ler outro arquivo, executar shell e escrever. O modelo recebe apenas contexto escolhido pelo host.

Fluxo do adaptador: verificar identidade → criar/retomar sessão → assinar eventos → enviar → persistir atualizações correlacionadas → consolidar resposta final → aguardar estado terminal. `SendAsync` aceito não significa resposta concluída. Mensagem final substitui/reconcilia seus deltas por ID; não concatenar novamente. Estado ocioso sem resposta pode significar erro ou cancelamento e precisa de interpretação. Evento desconhecido não derruba o chat.

Manter uma geração ativa por ambiente de repositório na primeira versão. Navegar para outra conversa continua permitido: o envio nesta outra fica indisponível até a conclusão/cancelamento. O dono da geração é o coordenador, não o painel visível. Callback valida IdConversa, IdTurno e identidade do ambiente, inclusive no Dispatcher. Finalização de A não modifica o rascunho de B, não muda a seleção nem rouba foco.

Ao fechar repositório, seguir a confirmação existente para operações ativas. Cancelar saída mantém geração e ambiente. Confirmar solicita cancelamento, persiste parcial e libera com prazo; se necessário encerra somente o runtime filho do FADDA. Não terminar processos de CLI do usuário. Falha de cancelamento deixa resultado desconhecido, sem afirmar estorno nem término remoto comprovado.

## Navegação acessível entre conversas

Entrada pela função Chat do repositório, sem guias numeradas fixas. Lista com título, serviço, atualização e estado, além de ações Nova conversa, Renomear, Arquivar, Mostrar arquivadas, Exportar e Excluir. Filtro por título com rótulo acessível. Não abrir conversa por simples passagem de foco: Enter ou ação Abrir confirma seleção.

Ao abrir, anunciar título, serviço, quantidade de mensagens e estado. Reabrir não envia mensagem nem exige login para ler o histórico local. Autenticação é solicitada apenas para continuar uma conversa cujo serviço a exige.

Separar lista de conversas, lista de mensagens e campo de composição. Enter no campo insere linha, Ctrl+Enter envia; botão equivalente. Mensagens identificam autor e estado parcial/final, permitem leitura por linha/caractere e cópia. Renderizar Markdown como conteúdo inerte, com texto acessível e ações para blocos de código. Não executar HTML ou scripts da resposta.

Guardar rascunho e posição de leitura por conversa. Atualização de uma resposta não deve reordenar a lista sob o foco; atualizar ordenação ao sair do item ou por comando. Informar quantidade de respostas não lidas, sem movimentar seleção. Anunciar conclusão uma vez, mencionando o título se estiver lendo outra conversa; não anunciar cada token. O usuário escolhe ir ao fim, não é arrastado enquanto lê mensagens antigas.

Proposta de escuta: criar A, escrever e enviar; enquanto gera, abrir B e escrever rascunho; ouvir conclusão de A sem perder B; voltar a A, copiar trecho, voltar a B; fechar e reabrir FADDA; localizar A pelo título sem rede; conferir rascunho de B; arquivar e reabrir; exportar; excluir com cancelamento. Testar recuperação de falha e reserva com a mesma navegação. Nenhuma dessas etapas foi executada nesta pesquisa.

## Reserva sem perda de sessão nem troca oculta de conta

1. Classificar o erro usando contrato real do adaptador, não só texto da mensagem. Diferenciar limite financeiro, rate limit, ausência de licença, autenticação expirada, política e indisponibilidade.
2. Preservar a conversa GitHub, inclusive parcial e estado desconhecido. Uma interrupção não comprova que nenhuma cobrança ocorreu.
3. Mostrar “Continuar no Microsoft 365 Copilot” somente como opção configurada/elegível, com conta, tenant, rota, modelo disponível e informação de cobrança conhecida. Se a consulta falhar, mostrar disponibilidade desconhecida.
4. Abrir prévia do que será transferido: pergunta pendente e anexos escolhidos; resumo de turnos anteriores somente se selecionado. Preferir seleção manual a gerar resumo pago automaticamente. Um resumo é texto editável, não histórico completo nem prova de equivalência de contexto.
5. Criar conversa nova com vínculo para a original, novo ID de sessão e métricas próprias. Registrar o consentimento e o conteúdo exato transferido. Não copiar arquivos internos de sessão entre serviços.
6. Uma tentativa por ação do usuário. Falha na reserva mantém ambas as conversas e não provoca ciclo automático. Ao voltar ao GitHub, retomar a conversa original; mensagens Microsoft não entram nela sem nova seleção explícita.

401 pede autenticação; 403/política não autoriza contorno; 429 exige observar Retry-After quando disponível e não prova fim de créditos. Bloqueio local do usuário não deve ser ignorado trocando de serviço. Não transferir código corporativo para conta pessoal como reserva implícita. Unidade/limite Microsoft não deve ser somado ao saldo GitHub como se fosse uma carteira única.

## Plano incremental revisado

Mantém os identificadores C0–C5 do estudo para não perder referências; acrescenta subdivisões.

| Etapa | Entrega | Critérios de aceite verificáveis |
|---|---|---|
| C0a | Contrato SDK e GitHub | Fixar versão/runtime; compilar; identificar conta efetiva; uma resposta sintética; ferramentas negadas; reiniciar e retomar sem retransmitir pergunta; registrar consumo disponível. |
| C0b | Reserva Microsoft 365 | Confirmar licença/políticas e registro do aplicativo; inferência sintética no SDK com conta explícita; repetir após reinício. Se falhar, documentar motivo e manter reserva desabilitada. Graph só em experimento separado. |
| C1a | Conversas locais e navegação | Criar/renomear/arquivar/abrir/excluir, guardar rascunho e ler offline. Recuperar arquivo corrompido sem apagar histórico válido. Fechar e reabrir mantém IDs, ordem e seleção. Sem dependência de conta para testes locais. |
| C1b | Chat e retomada GitHub | Streaming sem duplicação; cancelar; runtime cai e histórico continua legível; retomada reaplica restrições; troca A/B não mistura respostas nem rouba foco. Uma geração ativa por ambiente. |
| C2 | Contexto do editor | Seleção/arquivo/log autorizado e revisão congelada; buffer não salvo identificado; mudança de branch/repositório não reaproveita contexto automaticamente. |
| C3a | Reserva desde a primeira versão de chat | Simular esgotamento; prévia da transferência; nova conversa Microsoft vinculada; sem reenviar após falha incerta. Teste real curto apenas após C0b. C3 faz parte do objetivo inicial, ainda que a disponibilidade dependa do tenant. |
| C3b | Uso e diagnósticos | Preservar quota desconhecida/indicativa; restaurar métricas sem dupla contagem; simular 0/0, 401, 403 e 429; mostrar data/origem e não prometer teto financeiro rígido por limite suave. |
| C4 | Sugestões ao editor | Depende de edição segura E1/E2; diff acessível, revisão-base, aceitar/rejeitar, desfazer e salvamento explícito. Fora do chat inicial. |
| C5 | Distribuição e aceite | Runtime correto em máquina limpa, atualização preservando histórico, proxy corporativo, segunda instância, retomada sem rede, retenção/exclusão e escuta NVDA. |

Primeiro marco: C0a/C0b + C1a/C1b. Segundo: C2 + C3a/C3b. Publicação inicial pretendida: ambos os marcos e C5 aprovados; se o tenant bloquear C0b, registrar entrega parcial GitHub e solicitar aceite do escopo, sem declarar o backup implementado.

## Matriz mínima de testes

- Persistência: conversa vazia, rascunho, cancelamento normal, queda após gravar Enviando, resposta recebida antes da gravação final, disco cheio, acesso negado, backup corrompido, migração de formato e versão futura recusada sem regravação.
- Sessão: estado do runtime ausente com transcrição local presente; conta diferente; runtime incompatível; duas instâncias; eventos repetidos; resposta final repetindo deltas; conclusão tardia após fechar ambiente.
- Navegação: A gera enquanto B está selecionada; fechar/reabrir conserva seleção; filtro não perde foco; resposta nova não move leitor; rascunho vazio e multilinha.
- Reserva: limite confirmado, quota não disponível, 0/0 Microsoft, 401/403/429, parcial/resultado incerto, consentimento cancelado, falha ao criar sessão nova e retorno à original.
- Exclusão: runtime em uso, falha ao excluir estado, .bak que não pode ressuscitar, exclusão repetida após reinício; exportação sem tokens.
- Integração real: fixture sintética pequena por serviço, com versão e conta registradas sem segredos. Testes comuns usam provedor falso, sem chamadas pagas em cada build.
- NVDA: roteiro de A/B acima e prévia da transferência, com versões do Windows, NVDA, SDK/runtime e resultado observado. Automatização de UI não substitui escuta.

## Decisões ainda abertas

Elegibilidade da conta corporativa, SKU pessoal, registro de aplicativo permitido, comportamento efetivo da versão fixada com Microsoft 365, política corporativa de armazenamento/criptografia e limites de contexto. Local de armazenamento e metas de desempenho acima são recomendações técnicas a validar no primeiro incremento, não preferências já confirmadas pelo usuário.

Não instalar SDK, pedir escopos Graph, autenticar contas ou consumir créditos só para completar a documentação. A etapa de implementação deverá trazer a configuração concreta, o orçamento do experimento e os critérios de aprovação aplicáveis.

## Prioridade atualizada em 7 de dezembro de 2026

Antes de iniciar a implementação C0, concluir a integração do editor e o incremento de abertura de arquivos com Ctrl+O, árvore existente e botão Pesquisar arquivos ao lado dela, conforme o [plano do editor](planejamento-editor-de-codigo.md#próximo-incremento-antes-do-copilot-abertura-e-pesquisa-de-arquivos). A pesquisa do Copilot permanece disponível; a ordem de execução foi alterada por decisão do usuário.

O mesmo incremento pré-Copilot foi ampliado para incluir Alt+Up/Down entre declarações do arquivo atual, com critérios de estrutura Java e NVDA definidos no plano do editor.
