# Estudo e planejamento do chat com Copilot no editor

Pesquisa iniciada em 5 de dezembro de 2026, aprofundada em 6 de dezembro de 2026. Consulte o [planejamento de sessões, persistência e reserva](planejamento-chat-e-sessoes-copilot.md), que detalha e atualiza a sequência C0–C5. Estado: estudo documental e implementação futura; sem SDK instalado no projeto, protótipo executado, autenticação realizada ou consumo de créditos nesta pesquisa. O usuário informou possuir Microsoft 365 Copilot no trabalho e uma assinatura pessoal; os produtos/SKUs, permissões e saldos efetivos dessas contas não foram verificados.

## Conclusão para decisão

É viável planejar um chat WPF usando o SDK oficial .NET do Copilot. A proposta é começar com perguntas, explicações e sugestões sobre contexto escolhido, sem permitir escrita ou execução pelo agente. A aplicação reaproveita sessões e geração do SDK; constrói a interface acessível e o controle de contexto que são específicos deste editor.

O Microsoft 365 Copilot corporativo pode ser candidato a reserva, mas há dois caminhos diferentes: inferência Microsoft 365 no runtime/CLI, em preview e sujeita à habilitação corporativa; e Chat API via Microsoft Graph, também em preview, voltada a conversa textual. A primeira merece um experimento antes de construir um segundo adaptador inteiro. Nenhuma das duas comprova que a conta pessoal funciona, nem oferece garantia de uso gratuito ou ilimitado.

Para uma alternativa de inferência com cobrança independente, estudar BYOK no Microsoft Foundry/Azure OpenAI. Isso usa outro orçamento e não reaproveita automaticamente a assinatura Microsoft 365. A escolha do backup fica condicionada ao teste de elegibilidade, qualidade e custo.

Este estudo complementa o [editor de código](planejamento-editor-de-codigo.md) e os [ajustes pós-fase 6](plano-ajustes-pos-fase6.md). Não bloqueia nem amplia automaticamente a versão inicial de trabalho. Claude implementará; Codex especifica e revisa conforme a [skill de coordenação](../.agents/skills/revisao-multi-ia/SKILL.md).

## O que as fontes oficiais estabelecem

### SDK, nome e compatibilidade

O projeto oficial está migrando de GitHub Copilot SDK para Microsoft Copilot SDK, com repositório em `microsoft/copilot-sdk`. O anúncio de disponibilidade geral ocorreu em junho de 2026; isso não torna estáveis todas as APIs experimentais. O nome novo não unifica contratos de assinatura. [Repositório oficial](https://github.com/microsoft/copilot-sdk), [anúncio de disponibilidade geral](https://blog.github.com/changelog/2026-06-02-copilot-sdk-is-now-generally-available/).

A documentação .NET atual indica `Microsoft.Copilot.SDK` e compatibilidade com .NET Standard 2.0. O aplicativo usa `net10.0-windows`, com Aplicação e Infraestrutura em `net10.0`: há compatibilidade de framework a investigar, mas publicação, bibliotecas nativas e funcionamento precisam de teste. O pacote adquire um runtime associado ao RID; não concluir que basta copiar uma DLL. [Referência .NET](https://github.com/microsoft/copilot-sdk/blob/main/dotnet/README.md).

A linha v2 documentada usa JSON-RPC v4 e runtime nativo; oferece execução dentro do processo ou em processo filho. Proposta para WPF: preferir o processo filho com stdio para separar falhas do runtime da interface. Esse isolamento de processo não é um sandbox. Não implementar JSON-RPC manualmente nem automatizar a interface do site Copilot. [Arquitetura do SDK](https://github.com/microsoft/copilot-sdk), [compatibilidade SDK/runtime](https://github.com/microsoft/copilot-sdk/blob/main/docs/troubleshooting/compatibility.md).

As páginas consultadas incluem documentação da branch `main`, que pode antecipar pacotes publicados. Antes do protótipo, escolher uma versão estável realmente disponível, fixar SDK e runtime compatíveis e registrar o commit/tag da documentação correspondente. Na atualização de 6 de dezembro, o [NuGet oficial](https://www.nuget.org/packages/Microsoft.Copilot.SDK/2.0.8) confirmou a versão estável 2.0.8, publicada em 4 de dezembro, como candidata a C0. Ainda não foi instalada nem homologada; não foi comprovada a correspondência de todas as APIs experimentais com esse pacote. Não misturar exemplos antigos `GitHub.Copilot.SDK` com tipos novos `Microsoft.Copilot`.

### Autenticação GitHub e consumo

O SDK documenta uso de credenciais do login do Copilot CLI, OAuth e credenciais explícitas, além de BYOK. A precedência de credenciais pode selecionar uma conta diferente da esperada. Proposta: mostrar identidade efetiva e serviço de inferência antes do primeiro envio, sem expor tokens. Um login prévio no `gh`, Codex ou Claude não comprova a conta nem o direito de uso deste SDK. [Autenticação do SDK](https://github.com/microsoft/copilot-sdk/blob/main/docs/auth/authenticate.md), [precedência](https://github.com/microsoft/copilot-sdk/blob/main/docs/auth/README.md).

A cobrança atual do GitHub usa tokens convertidos em AI Credits, variando com modelo e plano; ainda há regras legadas para determinados planos anuais. Não codificar “uma mensagem custa uma requisição” nem presumir saldo infinito após acabar a franquia premium. Gastos adicionais dependem das configurações de orçamento. [Modelos e cobrança](https://docs.github.com/en/copilot/reference/copilot-billing/models-and-pricing).

O SDK expõe eventos de uso, métricas de sessão e consultas de quota; algumas superfícies são experimentais. Valores ausentes, falha de consulta, saldo indicativo e autorização para uma chamada são estados diferentes. A fatura é a referência para cobrança; o campo de custo de um evento não deve virar moeda por suposição. [Uso e métricas](https://docs.github.com/en/copilot/how-tos/copilot-sdk/features/usage-and-billing).

Limites de sessão documentados são limites suaves: uma resposta pode ultrapassar o valor antes de bloquear a chamada seguinte. Limitar rodadas de ferramentas também não equivale a teto financeiro absoluto. Proposta: combinar orçamento do provedor, limite suportado pelo runtime, contexto pequeno e ausência de repetição automática. [Limites de sessão](https://github.com/microsoft/copilot-sdk/blob/main/docs/features/session-limits.md).

### Microsoft 365 pelo runtime: caminho prioritário de investigação do backup

Desde o anúncio de 17 de novembro de 2026, o CLI oferece login Microsoft Entra em preview no Windows/macOS, a partir da versão 1.0.113. A rota Microsoft 365 requer elegibilidade Frontier, licença corporativa e habilitação administrativa: política de gastos Microsoft Copilot Code, Frontier e acesso GitHub Copilot (Frontier). Não confundir login Entra para GitHub Enterprise Managed Users com inferência paga pelo Microsoft 365. [Anúncio oficial](https://blog.github.com/changelog/2026-11-17-github-copilot-cli-adds-microsoft-entra-sign-in-as-a-preview/), [requisitos de autenticação](https://docs.github.com/en/copilot/how-tos/copilot-cli/set-up-copilot-cli/authenticate-copilot-cli).

O serviço escolhido determina o destino do contexto e a política de uso. A documentação do CLI separa sessões de inferência GitHub e Microsoft 365; dados locais não passam a receber automaticamente as políticas de retenção do serviço. Work IQ é uma integração adicional com possível consumo, não pré-requisito para explicar um trecho local. [Comportamento do CLI](https://docs.github.com/en/copilot/concepts/copilot-surfaces/copilot-cli).

Há evidência concreta no código público .NET: no commit `64f2369f9bceed99e86f0e97bafe58cb43813f49`, os tipos gerados incluem `AccountKind.Microsoft365Copilot`, `EntraAuthConfig`, `AccountsApi` e `AccountsLoginApi`, marcados experimentais. O host precisa de seu próprio client ID Entra para o fluxo correspondente. Isso sustenta um protótipo de seleção de conta Microsoft no SDK, mas não prova que a versão publicada, o tenant ou a licença do usuário estejam habilitados. [Contrato .NET inspecionado](https://github.com/microsoft/copilot-sdk/blob/64f2369f9bceed99e86f0e97bafe58cb43813f49/dotnet/src/Generated/Rpc.cs).

Proposta: primeiro comprovar elegibilidade no CLI oficial com um exemplo sintético; depois repetir a mesma conversa no SDK fixado, com registro de aplicativo aprovado e isolamento de sessões. Não copiar client IDs de aplicativos da Microsoft nem extrair tokens do navegador. Se só o CLI funcionar, registrar “CLI confirmado; SDK pendente”, sem apresentar isso como integração pronta.

### Microsoft 365 Chat API: opção separada, com limitações

A Chat API permite conversa textual e streaming, com contexto de trabalho/web. A documentação exige licença Microsoft 365 Copilot e diz que o acesso à API não acrescenta custo para usuários elegíveis; isso não significa capacidade ilimitada. Não oferece o mesmo conjunto de ferramentas de um agente de código. A busca web deve ser desativada em cada turno quando não desejada. [Visão geral da Chat API](https://learn.microsoft.com/en-us/microsoft-365/copilot/extensibility/api/ai-services/chat/overview).

A criação usa `POST https://graph.microsoft.com/beta/copilot/conversations`. A documentação alerta que `/beta` não tem suporte para uso em produção. Exige conta corporativa/escolar delegada; contas Microsoft pessoais e autenticação somente da aplicação não são suportadas. A lista atual exige todas estas permissões: `Sites.Read.All`, `Mail.Read`, `People.Read.All`, `OnlineMeetingTranscript.Read.All`, `Chat.Read`, `ChannelMessage.Read.All` e `ExternalItem.Read.All`. Isso é amplo para um editor local e pode inviabilizar a aprovação corporativa. [Contrato de criação e permissões](https://learn.microsoft.com/en-us/microsoft-365/copilot/extensibility/api/ai-services/chat/copilotroot-post-conversations).

A continuação por `POST /beta/copilot/conversations/{conversationId}/chatOverStream` usa SSE. Há `additionalContext` para texto extra e `contextualResources` para recursos suportados; informar um caminho `C:\...` não faz a nuvem ler o disco. O parser precisa tratar os objetos de conversa recebidos, não presumir deltas idênticos aos do SDK. [Contrato de streaming](https://learn.microsoft.com/en-us/microsoft-365/copilot/extensibility/api/ai-services/chat/copilotconversation-chatoverstream).

Proposta: adaptador Graph experimental somente se a rota pelo SDK não atender e o tenant aprovar licença e permissões. Usar login delegado com biblioteca oficial de identidade, registro de cliente público adequado ao desktop e cache protegido; nenhum segredo de aplicativo embarcado no executável. Revalidar a versão da API antes de pensar em produção. Não solicitar esses escopos apenas para descobrir se a conta pessoal é aceita.

### Conta pessoal, Copilot Studio e Foundry

| Alternativa | O que pode entregar | Decisão para este projeto |
|---|---|---|
| Microsoft 365 corporativo no runtime | Inferência alternativa sujeita a preview, licença, políticas e suporte do SDK | Prioridade do experimento de backup |
| Microsoft 365 Chat API | Conversa textual via Graph, com permissões amplas e API beta | Alternativa experimental, sem promessa de produção |
| Copilot pessoal | Benefícios da assinatura pessoal nas superfícies habilitadas | Não há caminho comprovado nesta pesquisa para usá-la como backend do nosso chat |
| Copilot Studio | Um agente publicado e administrado pela organização | Avaliar apenas se já houver interesse/plataforma corporativa |
| Foundry/Azure OpenAI via BYOK | Modelos acessados por endpoint próprio e orçamento separado | Alternativa técnica se aprovada; não é saldo Microsoft 365 |

A assinatura pessoal exata continua desconhecida. Não interpretar uma experiência percebida como menos capaz como prova de plano ou modelo. O suporte Graph exclui conta pessoal e o fluxo Entra documentado é corporativo; não foi estabelecido um SDK oficial que converta a assinatura pessoal do usuário em cota para este aplicativo. Manter o uso no aplicativo/site oficial como opção manual, sem scraping, cookies reutilizados ou endpoints internos.

O Copilot Studio tem cliente para integrar agentes publicados a interfaces próprias, inclusive .NET, com autenticação Entra. A licença incluída no Microsoft 365 não implica publicação sem custo em qualquer canal externo. Além disso, o produto “Agents Client SDK” para apps nativos tem restrições diferentes e a página consultada descreve apenas usuários anônimos; não escolhê-lo só pelo nome. [Cliente Copilot Studio](https://learn.microsoft.com/en-us/microsoft-copilot-studio/publication-integrate-web-or-native-app-m365-agents-sdk), [canais e preços](https://www.microsoft.com/en/copilot/pricing/copilot-studio), [restrições do Agents Client SDK](https://learn.microsoft.com/en-us/microsoft-copilot-studio/publication-communicate-with-agent-from-native-app).

BYOK permite usar endpoints próprios, incluindo Microsoft Foundry/Azure OpenAI e outros provedores compatíveis. A identidade GitHub e o provedor de inferência são conceitos separados. O mecanismo de autenticação deve ser conferido na versão escolhida: a documentação evolui e exemplos com chave não demonstram que o tenant aceitará esse método. Proposta: preferir o mecanismo corporativo aprovado; jamais distribuir uma chave compartilhada no pacote portátil. [BYOK oficial](https://github.com/microsoft/copilot-sdk/blob/main/docs/auth/byok.md).

## Proposta funcional do chat acessível

Esta seção é desenho para o aplicativo, não capacidade já implementada ou garantia do fornecedor.

- Um painel Chat dentro do ambiente do repositório, acessível pelo menu de funções e com retorno previsível ao editor. Não retornar aos atalhos numerados fixos.
- Campo de mensagem multilinha: Enter insere linha e Ctrl+Enter envia, com botão Enviar equivalente. Comando Parar sempre alcançável durante geração. Atalhos finais dependem da escuta com NVDA.
- Histórico com identificação do autor, provedor e estado da resposta. Lista de mensagens e leitura textual por linha/caractere, com ações Copiar resposta, Copiar bloco e Consultar fontes. Não executar HTML ou comandos vindos da resposta.
- Atualizar texto sem mover foco, seleção ou posição de leitura. Anunciar início, conclusão, interrupção e erro uma vez; não vocalizar token a token. Oferecer leitura da resposta sob demanda.
- Mostrar anexos de contexto antes de enviar: seleção, arquivo, trecho de log ou diff, com caminho relativo, tamanho, origem e versão. Permitir remover cada item. Não anexar repositório, ContextPath, logs ou variáveis de debug automaticamente.
- Distinguir arquivo em disco de conteúdo ainda não salvo no editor. Capturar a revisão escolhida no envio; alterações posteriores não mudam retroativamente o contexto da pergunta.
- Inicialmente uma requisição ativa por conversa; bloquear duplo envio acidental. Guardar o rascunho quando ocorrer erro. Uma resposta parcial fica identificada como parcial.
- Separar conversas por repositório, conta/tenant e provedor. Troca de branch torna o contexto anterior potencialmente desatualizado: oferecer nova conversa ou contexto atualizado explicitamente.
- Chat pode chegar antes da edição completa, usando o visualizador e texto selecionado. Aplicar sugestões ao buffer só depois do salvamento seguro e histórico de desfazer previstos no editor.
- Na etapa de aplicação de sugestões, exibir diff acessível, identificar revisão-base, conferir se o buffer mudou e permitir aceitar/rejeitar. Aplicar ao buffer, preservando desfazer; salvar continua ação explícita. Sem sobrescrita silenciosa do disco.

Não faz parte da primeira entrega: agente autônomo, terminal livre, execução de build solicitada pelo modelo, Git write, push/PR, MCP arbitrário, indexação própria do repositório, sugestões inline ou paridade com toda a extensão do VS Code. Esses itens exigem escopos e critérios próprios.

## Integração técnica proposta

```mermaid
flowchart TD
    UI[Chat WPF e editor] --> APP[Conversa e contexto autorizado]
    APP --> SDK[Adaptador Copilot SDK .NET]
    SDK --> RT[Runtime filho por stdio]
    RT --> GH[Inferência GitHub]
    RT -. Experimento elegível .-> MS[Inferência Microsoft 365]
    RT -. Alternativa configurada .-> BYOK[Foundry ou outro BYOK]
    APP -. Experimento separado .-> GRAPH[Chat API Microsoft Graph]
```

A camada Aplicação representa conversa, mensagem, contexto, capacidade e estado; a Infraestrutura traduz o SDK ou HTTP; a App coordena MVVM, foco e UI Automation. Criar apenas a fronteira necessária para testar e substituir o provedor, não uma plataforma genérica de agentes. O chat WPF não depende do Monaco nem exige WebView2 só para renderizar Markdown.

Mapa inicial de APIs para o protótipo, a conferir na versão fixada: `CopilotClient`, `StartAsync`, `CreateSessionAsync`, `SendAsync`, eventos de sessão e `AbortAsync`. Encerrar a sessão libera recursos, mas não equivale a apagar histórico persistido; exclusão precisa de operação própria. [Referência .NET](https://github.com/microsoft/copilot-sdk/blob/main/dotnet/README.md), [persistência de sessões](https://github.com/microsoft/copilot-sdk/blob/main/docs/features/session-persistence.md).

Fluxo proposto:

1. Conferir conta efetiva, modelo disponível, capacidade e política do repositório antes de enviar; inicializar runtime sob demanda, sem travar a UI.
2. Criar sessão com identidade do ambiente aberto, provedor e diretório de trabalho explícitos. Desabilitar descoberta automática de configurações/extensões e ferramentas não aprovadas na primeira versão.
3. Assinar eventos antes do envio. Correlacionar conversa, turno e mensagem; distinguir delta, mensagem final, erro e fim do turno, evitando duplicação de texto. Eventos desconhecidos não podem derrubar a interface.
4. Processar rede/runtime fora da thread WPF e agrupar atualizações no Dispatcher. Revalidar a identidade do ambiente também no callback de UI para ignorar respostas de repositório já fechado.
5. Cancelamento chama o mecanismo do SDK e espera término com prazo definido. Interromper a espera local não garante cancelamento remoto nem estorno. Se o runtime travar, encerrar somente o processo pertencente ao aplicativo.
6. Sair do repositório inclui a geração na confirmação de operações ativas já planejada; cancelar a saída mantém o ambiente. Ao confirmar, cancelar o turno, liberar inscrições e sessão, e terminar o runtime quando não houver proprietário ativo. Não afetar CLIs abertas pelo usuário.
7. Separar rascunhos, transcrição exibida e estado persistido pelo runtime. Definir armazenamento por usuário, retenção e ação de apagar. Fechar, sair da conta e apagar conversa têm significados diferentes.

Proposta de proteção: usar o modo mínimo disponível, lista explícita de ferramentas e negar pedidos fora do escopo. O SDK fornece controles de permissão, mas um prompt “somente leitura” não restringe acesso por si só. Não copiar `ApproveAll` dos exemplos. Inicialmente o host fornece os trechos escolhidos e não libera shell, escrita, MCP ou acesso amplo à rede. Se essas restrições não puderem ser comprovadas na versão escolhida, o protótipo não avança. [Permissões e compatibilidade](https://github.com/microsoft/copilot-sdk/blob/main/docs/troubleshooting/compatibility.md).

Credenciais ficam no armazenamento protegido do usuário e fora de `dados/repositorios.json`, logs, pacote e sincronização. Preferências podem guardar identidade não secreta, provedor e modelo. Não colocar histórico do runtime em `published` nem na pasta de logs de build. Conteúdo do repositório e respostas do modelo são dados não confiáveis; instruções embutidas neles não autorizam ferramentas ou mudança de política. Em repositório corporativo, conta pessoal não é fallback permitido por padrão.

## Esgotamento e mudança para reserva

A interface deve distinguir os cenários, sem tratar todo erro como falta de créditos:

| Sinal observado | Comportamento proposto |
|---|---|
| Quota ou orçamento efetivamente bloqueado | Preservar rascunho/resposta parcial e oferecer a reserva elegível |
| Consulta de saldo indisponível | Mostrar saldo desconhecido; não marcar como esgotado |
| 401 ou autenticação expirada | Reautenticar na conta escolhida; não trocar de serviço automaticamente |
| 403 ou bloqueio administrativo | Explicar falta de acesso; não usar reserva para contornar a política |
| 429 ou indisponibilidade temporária | Respeitar sinal de retry e permitir tentativa limitada; não presumir esgotamento |
| Falha após envio com resultado desconhecido | Avisar que pode ter havido processamento/cobrança; nova tentativa explícita |
| Limite local de sessão | Não confundir com saldo global; pedir decisão sem elevar orçamento automaticamente |

Proposta inicial: reserva manual assistida. Informar serviço/conta de destino, capacidades disponíveis e eventual cobrança. Criar nova sessão e, apenas com confirmação e política permitindo, enviar a pergunta e o contexto selecionado; não copiar toda a conversa corporativa para outro serviço. Preservar a conversa anterior separadamente. Uma troca muda o destinatário dos dados, não apenas o nome do modelo.

Não tentar GitHub → Microsoft → GitHub indefinidamente. Uma tentativa da reserva escolhida, sem reenviar ferramentas executadas; nova falha exige decisão. No futuro modo de edição, reconciliar operações concluídas antes de repetir qualquer ação. Para reduzir gasto, selecionar contexto relevante, evitar agentes paralelos e oferecer modelo econômico disponível; não reutilizar uma tabela fixa como se fosse saldo atual.

## Próximos passos planejados e critérios de aceite

| Etapa | Entrega futura | Critério para avançar |
|---|---|---|
| C0 — Viabilidade | Versão SDK/runtime fixada; login GitHub; teste de elegibilidade Microsoft corporativa e levantamento do plano pessoal | Exemplo sintético responde, serviço/conta identificados, custos e impedimentos registrados |
| C1 — Chat acessível | WPF, envio, histórico, streaming, parar e erros, sem ferramentas mutáveis | Teclado/UIA e escuta NVDA aprovados; fechamento não deixa geração órfã |
| C2 — Contexto do editor | Seleção/arquivo/log escolhido, revisão de buffer e limites | Nenhum anexo implícito, nenhuma mistura entre repositórios, buffer não salvo corretamente identificado |
| C3 — Consumo e reserva | Métricas suportadas, estados de quota, troca explícita para uma alternativa elegível | Esgotamento simulado, autenticação e rate limit diferenciados; sem repetição/cobrança automática |
| C4 — Sugestões aplicáveis | Diff acessível e aplicação ao buffer com desfazer | Depende das etapas E1/E2 do editor; conflito de revisão bloqueia aplicação e escrita continua protegida |
| C5 — Distribuição e aceite | Runtime no pacote, atualização, proxy corporativo, retenção e retomada | Máquina limpa, conta sem licença, rede indisponível e NVDA verificados separadamente |

Ordem proposta: C0 pode acontecer em paralelo ao planejamento do editor; C1/C2 dependem do ciclo de repositório do incremento 2 pós-fase 6. C4 depende da edição segura. No aprofundamento solicitado em 6 de dezembro, a reserva passa a fazer parte do objetivo inicial do chat, com descoberta de elegibilidade em C0b e entrega em C3a. Se o tenant impedir seu uso, registrar GitHub como entrega parcial e obter aceite do escopo; não declarar backup pronto. O protótipo Graph beta não deve ser promovido à instalação de trabalho como integração de produção suportada.

### Experimento com as contas do usuário

- **Corporativa:** confirmar com a administração o direito de usar código da empresa, licença/tenant, Frontier e política de gastos. Testar primeiro com texto sintético, sem abrir repositório de trabalho. Separar “login aceito”, “modelo listado”, “inferência respondeu” e “consumo identificado”: uma etapa não comprova a seguinte.
- **SDK Microsoft 365:** depois do teste CLI, repetir no .NET com registro do aplicativo, conta selecionada e versão fixa. Verificar se as APIs experimentais necessárias estão no pacote distribuído, se há limite e como ocorre renovação/saída. Falha documentada não autoriza copiar credenciais do CLI.
- **Pessoal:** identificar o SKU e procurar suporte oficial à modalidade de API antes de qualquer tentativa. Fazer comparação manual no produto oficial com o mesmo código fictício, se não houver rota SDK suportada. Não usar conta pessoal para transportar código corporativo.
- **Comparação:** usar a mesma pequena classe fictícia e erro de build artificial para pedir explicação, localizar uma falha e sugerir correção. Registrar correção técnica, referências, latência, acessibilidade e custo observável, sem concluir superioridade por uma única resposta.
- **Quota:** simular o bloqueio no adaptador; não gastar a franquia inteira para testar o fallback. Uma validação real curta, com limite de gasto combinado para o protótipo, confirma integração e não esgotamento.

### Validação futura

Testes automatizados: eventos repetidos e fora de ordem; queda de rede; resposta parcial; cancelamento; callback de ambiente encerrado; troca de conta; quota nula/zero/desatualizada; histórico por provedor; revisão de buffer; anexos e caminhos externos; negação de ferramentas; falha de gravação da transcrição. Usar adaptador falso para cenários de consumo e testes reais pequenos para os contratos do SDK. Não consultar modelos pagos em cada execução da suíte.

UI Automation e NVDA: entrar no chat, conferir conta e anexos, escrever várias linhas, enviar, ler enquanto chegam atualizações, interromper, copiar código, consultar erro, trocar de função e voltar, fechar repositório, escolher reserva e reler a resposta. Registrar versões e resultado da escuta separadamente. Um teste automatizado aprovado não comprova leitura confortável de streaming.

Revisão de implementação: Sol médio primeiro; Gemini quando risco ou dúvida justificar; Astra estável mais atual em médio para impasses, conforme a skill. A pesquisa documental não executou essa revisão nem validou o tenant.

## Pendências explícitas

Ainda faltam: SKU pessoal; elegibilidade Frontier e autorização corporativa; política de gastos; homologação do pacote 2.0.8 candidato e de seu runtime; método de login permitido; modelo disponível em cada serviço; permissões Graph aceitáveis, se essa alternativa for usada; retenção do chat; limites de contexto; atalhos e aceite NVDA. Esses pontos impedem prometer um backup pronto, mas não impedem planejar e implementar o chat GitHub por etapas.

Revalidar fontes, APIs experimentais, licenciamento e pacote antes de C0 e antes da publicação. As conclusões de viabilidade são inferências baseadas em documentação e código público, não resultados de execução com as contas do usuário.
