---
name: revisao-multi-ia
description: "Coordena revisões com custo controlado: Sol médio primeiro, Gemini Neon sob necessidade e Astra estável mais atual em médio para questões persistentes. Não substitui a análise técnica da skill code-reviewer."
---

# Revisão entre Claude, Codex e Gemini

Use ao preparar ou acompanhar a revisão de uma entrega autorizada. Leia as regras de colaboração em [AGENTS.md](../../../AGENTS.md), os critérios técnicos da [code-reviewer](../code-reviewer/SKILL.md) e, quando existir no checkout, as entradas pertinentes de `docs/memoria-do-projeto/indice.md`.

O Claude coordena as chamadas pelo plugin `codex@openai-codex`, pelo CLI oficial `agy` e, como reserva, pelo CLI do Muse Code; não instale plugins de terceiros para esse fluxo. No chat do Codex, use os pareceres existentes para acompanhar a entrega e resolver divergências, sem repetir integralmente uma revisão válida do mesmo diff. A invocação da skill não autoriza commit, integração, publicação ou ampliação do escopo.

## Sequência de revisão e controle de custo

1. **Primeira revisão: GPT 6.2 Sol, esforço médio.** É o revisor padrão de toda feature ou correção de código antes do commit. Documentação isolada e ajustes sem alteração funcional não exigem automaticamente chamadas aos três modelos.
2. **Segunda opinião: Gemini 4 Neon.** Acione quando persistir dúvida relevante, houver divergência fundamentada ou as rodadas com Sol não convergirem. Em mudanças de risco elevado, como perda de dados, segurança ou concorrência, antecipe esta segunda opinião quando a evidência justificar. Confirme o esforço suportado e registre o escolhido; esta sequência não fixa esforço alto para o Gemini.
3. **Escalonamento final: Astra estável mais atual disponível, esforço médio.** Confirme na ferramenta/provedor a versão estável mais recente acessível no momento e registre seu identificador exato. Use para questões críticas ou complexas que continuem abertas após as etapas anteriores. Encaminhe a pergunta delimitada, o código pertinente, os pareceres divergentes e as evidências; não repita toda a revisão por padrão.

Encontrar um bug não significa falha do revisor. O Claude corrige o achado procedente, executa as verificações afetadas e o mesmo revisor confere a correção e seus impactos. Escalone por estagnação, contradição ou insuficiência de evidência, não pela simples existência de achados. A confirmação de uma correção pode conhecer o parecer anterior; a primeira análise do Gemini deve receber os requisitos e evidências sem as conclusões do Sol ou do implementador. Só depois compare os pareceres.

Não acione os três revisores automaticamente nem em paralelo por padrão. Não há número fixo de rodadas: após uma rodada que não acrescente evidência nem resolva a questão, registre o impasse e avalie o próximo nível. Se o Astra também não resolver, registre a pendência e solicite a decisão ou evidência necessária; não trate sua resposta como aprovação automática nem reinicie um ciclo indefinido.

Confirme modelo e esforço nos mecanismos suportados antes de cada execução. Não invente flags, não substitua modelos silenciosamente e não aumente esforço por conta própria. Se o modelo exigido estiver indisponível, registre o bloqueio; outra opinião não apaga a revisão obrigatória pendente, salvo pelas [revisões de reserva](#revisões-de-reserva) com a decisão do usuário. Registre por rodada modelo/versão, esforço, motivo do escalonamento, versão do diff e consumo/custo quando a ferramenta fornecer. Não estime economia como resultado medido.

## Leitura e delegação

Leia esta skill ao iniciar ou retomar uma entrega, ao trocar de branch e antes de encaminhar uma revisão ou preparar o commit. O coordenador inclui seu caminho e o da skill técnica em cada encaminhamento e solicita que o revisor confirme a leitura. Releia após atualização das instruções; não é necessário reler o arquivo a cada comando. Revisores delegados executam apenas a etapa recebida, somente leitura, sem iniciar outra cadeia de revisores por conta própria.

## Preparar a revisão

- Parta dos requisitos e critérios de aceite fechados com o usuário. Faça o build e os testes pertinentes antes de encaminhar o código. Registre separadamente UI Automation e escuta real com NVDA, inclusive o que ficou pendente.
- Identifique checkout, branch, HEAD, base, diff e arquivos novos. Preserve mudanças alheias à entrega; se houver mistura de escopos, use uma cópia isolada da alteração ou aguarde a separação sem modificar o trabalho do usuário. Mantenha o diff estável até receber os pareceres.
- Forneça objetivo, critérios de aceite, caminhos da especificação, da skill code-reviewer e da memória, além dos resultados objetivos das validações. Na primeira rodada, não forneça as conclusões de outro revisor nem a justificativa do implementador; reserve-as para a discussão posterior quando relevantes.
- Peça inspeção do diff, arquivos novos e chamadores afetados, não apenas do resumo. Solicite achados em português, com severidade, arquivo, linha, cenário e impacto, distinguindo hipóteses e limitações. A revisão é somente leitura.

## Codex pelo plugin da OpenAI

Na sessão acompanhada, o usuário pode usar `/codex:adversarial-review --wait --scope working-tree` seguido do foco. Esse comando do plugin é reservado ao usuário. Quando o Claude já estiver autorizado a executar a revisão, chame o script diretamente em primeiro plano.

Resolva `scripts/codex-companion.mjs` a partir do `installPath` da instalação habilitada de `codex@openai-codex`, registrado em `plugins/installed_plugins.json` no diretório de configuração do Claude Code. Use o checkout da entrega como diretório de trabalho e passe o foco como um único argumento.

```text
node <caminho-do-script> adversarial-review --wait --scope working-tree --json <foco>
```

Antes do commit, `--scope working-tree` inclui stage, alterações fora de stage e arquivos novos. Para commits já feitos, use `--base <branch-base>` sem `--scope working-tree`.

O `--background` do comando oficial usa o executor do Claude Code. Na versão 1.0.6, passá-lo diretamente ao script não despacha a execução em segundo plano. Confira a interface instalada antes de usar opções diferentes. Selecione GPT 6.2 Sol em médio na primeira etapa ou o Astra estável mais atual em médio no escalonamento final, pelos mecanismos suportados pelo plugin. Confira a configuração efetiva; não invente uma flag nem substitua o modelo ou esforço silenciosamente.

Confira código de saída e resultado estruturado. Falha de execução, `parseError`, ausência de parecer ou escopo incorreto deixam a revisão pendente. Informe impedimentos técnicos e registre-os no plano; retome a revisão quando forem resolvidos.

## Gemini pelo Antigravity CLI

Acione conforme os critérios da segunda etapa acima, ou por solicitação explícita. Não é uma rodada automática em toda entrega.

- Consulte a ajuda da versão instalada do `agy`, confira autenticação e descubra o identificador disponível do Gemini 4 Neon antes da primeira chamada. Não invente identificadores nem substitua silenciosamente o modelo solicitado.
- Use o modo não interativo para capturar o parecer. Restrinja o acesso ao escopo da revisão e verifique as permissões efetivas de ferramentas. Uma instrução textual de somente leitura não impõe isolamento.
- Preserve as proteções: não use `--dangerously-skip-permissions` nem desative o sandbox para viabilizar a execução. Se não conseguir respeitar o escopo, registre o impedimento em vez de ampliar permissões.
- Na primeira rodada, envie requisitos, diff e evidências de testes sem os pareceres anteriores. Confira código de saída, completude e escopo da resposta. Falha ou resposta incompleta não é aprovação.

## Revisões de reserva

Quando o Codex não puder revisar (limite de uso, workspace sem créditos, falha de autenticação que o usuário não consiga resolver), informe o motivo exato e peça a decisão do usuário. Com a decisão registrada, a revisão obrigatória passa à reserva na ordem abaixo, e o próximo nível só entra se o anterior também estiver indisponível. A reserva segue as mesmas regras desta skill: requisitos, diff e evidências sem pareceres anteriores na primeira rodada, correção dos achados procedentes e confirmação pelo mesmo revisor. Registre no planejamento o motivo, a decisão do usuário, o modelo e o esforço.

Antes de declarar o Codex indisponível, verifique `codex login status` e a mensagem do erro. Depois de trocar de conta ou de perfil no aplicativo, o broker do plugin pode continuar com o token antigo (“access token could not be refreshed”): encerre-o pelo `broker/shutdown` da sessão salva do repositório (`loadBrokerSession`, `sendBrokerShutdown` e `clearBrokerSession` de `scripts/lib/broker-lifecycle.mjs`), sem matar processos. Se o status passar a “Not logged in”, o usuário refaz o `codex login`; o login do CLI é separado do login do aplicativo.

### 1. Gemini 4 Neon pelo `agy`

- Rode a partir do checkout da entrega, em segundo plano, com o maior nível de Neon disponível em `agy models` (em 8 de dezembro de 2026, `gemini-4-neon-xhigh`) ou o nível que o usuário pedir. Confira a cota com `agy usage`.
- Use `--print` com o prompt, `--mode plan`, `--sandbox` e `--add-dir` para a pasta onde está o diff. Grave o diff completo num arquivo e informe o caminho no prompt.
- No modo `--print`, toda chamada de terminal que pede permissão é negada e encerra a execução sem parecer (“jetski: no output produced”). Em `--mode plan`, uma regra `permissions.allow` em `--settings` só libera o comando com texto idêntico; curingas não valem. `--mode auto` aprova sozinho e não é somente leitura. Por isso, proíba o terminal no prompt (“não use o terminal em nenhum momento; use apenas leitura de arquivo, listagem de diretório e busca”) e entregue no prompt o estado do Git, o log recente e o resumo do diff. As ferramentas de leitura de arquivo funcionam dentro e fora do repositório.
- Quando a execução terminar sem parecer, leia o motivo em `~/.gemini/antigravity-cli/brain/<conversa mais recente>/.system_generated/logs/transcript.jsonl`, nos passos com `status` `ERROR`.

### 2. Muse Code

- O CLI fica em `%LOCALAPPDATA%\Programs\muse\muse.cmd`, que pode não estar no `PATH` de shells abertos antes da instalação. Confira a versão com `--version`, os modelos com `muse exec --list-models` e a cota com `muse usage`. Use o modelo e o esforço pedidos pelo usuário; o catálogo não indica qual modelo é o mais forte.
- Rode `muse exec` em segundo plano com `--model <id>`, `--reasoning-effort <nível>`, `--workspace <checkout>`, `--prompt-file <arquivo>`, `--disable-write`, `--disable-shell`, `--disable-web-tools` e `--no-session-log`. `--disable-write` e `--disable-shell` impõem a revisão somente leitura pela ferramenta. Nunca use `--yolo`, `--disable-approval` ou `--disable-sandbox`.
- Nessas condições, a leitura de arquivos funciona sem aprovação, inclusive de arquivos fora do workspace, como o diff na pasta temporária. Como o terminal fica desligado, entregue no prompt o estado do Git e o resumo do diff.
- O Muse lê `AGENTS.md` e ignora `CLAUDE.md` quando os dois estão na mesma pasta; o aviso no stderr é esperado. No PowerShell, mensagens no stderr aparecem como `NativeCommandError` mesmo com código de saída 0: confira o código de saída e o parecer.

## Tratar os pareceres

Mantenha os pareceres separados, com revisor, modelo, versão do diff e referência da execução quando disponíveis. Resolva divergências por evidências no código e nos requisitos, não por votação.

O Claude corrige os achados procedentes, executa as verificações afetadas e justifica os recusados ou aceitos como limite. Quando uma correção mudar comportamento, encaminhe nova rodada ao revisor pertinente, com os achados, o diff atualizado e as validações. Peça confirmação do cenário original e inspeção de regressões nos caminhos alterados. A revisão complementar não substitui a revisão obrigatória do Codex.

Encerre quando os achados procedentes que bloqueiam a entrega estiverem resolvidos e os limites aceitos estiverem justificados. Registre no plano escopo, rodadas, destino dos achados e validações pendentes. Atualize a memória apenas com aprendizado reutilizável sustentado por evidência. Para o pedido “vamos atualizar”, siga o [fechamento da atualização](../../../docs/revisao-conjunta.md#fechamento-da-atualização).
