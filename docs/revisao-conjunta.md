# Revisão conjunta com o Codex

## Antes de chamar

1. Faça o build e os testes pertinentes. Em mudanças de interface, registre a execução do roteiro de UI Automation quando disponível. Identifique separadamente o que passou, falhou ou ficou pendente. A escuta real com NVDA continua com o usuário.
2. Confirme o checkout, o `HEAD`, a branch base e os arquivos em análise, incluindo os novos. Antes do commit, use `--scope working-tree`. Esse modo inclui mudanças em stage, fora de stage e arquivos novos. Se houver alterações de outra entrega, revise uma cópia isolada da alteração ou aguarde separar o escopo sem modificar o trabalho do usuário. Para revisar commits já feitos, use `--base <branch-base>` sem `--scope working-tree`. Mantenha a versão do diff estável até receber o parecer.

## Primeira rodada

Passe o objetivo, os critérios de aceite, o escopo e os caminhos da especificação, da skill `.agents/skills/code-reviewer/SKILL.md` e de `docs/memoria-do-projeto/indice.md`. Informe resultados objetivos dos testes, com comando ou referência quando disponível. Guarde a justificativa do implementador e as conclusões da própria revisão para a rodada seguinte, caso sejam relevantes.

Peça ao Codex para inspecionar o diff, os arquivos novos pertinentes e os chamadores afetados, especialmente quando a saída do plugin traz só o resumo do diff. Peça achados em português, com severidade, arquivo, linha, sequência que causa a falha e impacto. Peça que explicite hipóteses e pontos ainda não verificados. A revisão é somente leitura.

### Como acionar

Na sessão acompanhada, o usuário pode usar `/codex:adversarial-review --wait --scope working-tree` seguido do foco. O comando do plugin é reservado ao usuário. Quando o Claude já estiver autorizado a executar a revisão, ele pode chamar o script diretamente em primeiro plano. Resolva o arquivo `scripts/codex-companion.mjs` a partir do `installPath` da instalação habilitada de `codex@openai-codex`, registrado em `plugins/installed_plugins.json` no diretório de configuração do Claude Code. Use o checkout da entrega como diretório de trabalho e passe o foco como um único argumento.

```text
node <caminho-do-script> adversarial-review --wait --scope working-tree --json <foco>
```

O `--background` do comando oficial usa o executor do Claude Code. Passar essa opção diretamente ao script não o despacha em segundo plano na versão 1.0.6. Na execução direta, confira o código de saída e o resultado estruturado. Falha de execução, `parseError`, ausência de parecer ou escopo incorreto deixam a revisão pendente. Se houver impedimento técnico, siga a exceção registrada no `CLAUDE.md`.

## Correções e nova rodada

O Claude mantém o parecer do Codex identificável e registra o destino de cada achado. Corrige os procedentes, executa as verificações afetadas e documenta o motivo para recusar ou aceitar como limite um achado. Quando a correção mudar comportamento, a nova rodada recebe os achados relevantes, a correção aplicada, o diff atual e os resultados das verificações. Peça confirmação do cenário original e inspeção de regressões na correção.

Encerre a revisão quando os achados procedentes que bloqueiam a entrega forem resolvidos e os limites aceitos estiverem justificados. Registre no plano o escopo, o identificador da execução quando disponível, o destino dos achados e a validação ainda pendente. Registre na memória apenas o aprendizado reutilizável, com referência à evidência.

## Fechamento da atualização

Quando o usuário disser **“vamos atualizar”** como pedido neste projeto, ou solicitar a atualização da revisão, da memória ou do índice, aplique os passos abaixo. Se o pedido trouxer outro objeto explícito, como dependências ou o executável, siga esse escopo. Uma menção à frase em exemplo ou citação não aciona o fluxo.

1. Identifique a entrega em andamento ou o escopo informado. Confira a branch, o `HEAD` e o diff, os pareceres disponíveis para essa versão e as evidências de validação. Se a versão revisada ainda tinha mudanças sem commit, registre esse estado junto da referência à rodada. Um parecer de um diff anterior vale como histórico até a correção ser revalidada.
2. Atualize a seção da entrega no [plano de implementação](plano-de-implementacao.md). Registre o escopo, o parecer ou o estado pendente, a rodada quando identificável e o destino dos achados. Registre separadamente build e testes automatizados, UI Automation e escuta real com NVDA, com resultado e referência quando disponível. Um teste não executado fica pendente. Atualize também um relatório específico quando ele fizer parte da entrega ou o usuário o indicar. Referencie o registro principal para evitar repetir o mesmo parecer.
3. Atualize as entradas da [memória do projeto](memoria-do-projeto/indice.md) quando houver aprendizado reutilizável sustentado por evidência. Confira o índice e ajuste links ou descrições se a forma de encontrar o assunto mudou. Mantenha o índice curto, com uma entrada por tema. Pareceres, logs e resultados detalhados ficam no plano ou no relatório de origem.
4. Reaproveite a mesma seção da entrega e atualize a rodada existente quando ela já estiver registrada. Preserve o histórico se o resultado for de outra rodada. Ao finalizar, confira os links e diga o que mudou e o que ainda está pendente. Se o material já estiver em dia, indique que conferiu os arquivos. Este fechamento atualiza a documentação. Implementação, nova execução de revisão, commit e publicação seguem o escopo da entrega ou um pedido próprio.
