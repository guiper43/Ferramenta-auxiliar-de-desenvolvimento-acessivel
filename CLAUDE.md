# Auxiliar de desenvolvimento acessível no Claude Code

@AGENTS.md

## Integração com o Claude Code

- Ao publicar uma versão para teste ou uso, aplicar a regra [Substituição de versões locais](AGENTS.md#substituição-de-versões-locais): toda versão nova substitui diretamente `artefatos\FADDA`, preservando os dados do usuário, sem pasta com o nome da alteração. A política completa permanece em `AGENTS.md`, importado acima.
- Use as entradas em `.claude/skills` para descobrir as skills. Cada entrada indica onde ler as instruções canônicas antes de executar a tarefa.
- Quando uma revisão independente for delegada, forneça ao agente `.claude/agents/code-reviewer.md` o diff, a branch base e os resultados de validação disponíveis.

## Coordenação das revisões

Ao iniciar ou retomar uma entrega, trocar de branch, preparar uma revisão ou commit, leia a skill [revisao-multi-ia](.agents/skills/revisao-multi-ia/SKILL.md), também disponível como `/revisao-multi-ia`. Inclua o caminho da skill em cada encaminhamento a revisores. A sequência, os critérios de escalonamento, a escolha de modelos e esforços e o tratamento dos pareceres ficam nessa fonte canônica.

As responsabilidades e a obrigatoriedade da revisão estão em `AGENTS.md`. O [fechamento da atualização](docs/revisao-conjunta.md#fechamento-da-atualização) orienta o registro documental.
