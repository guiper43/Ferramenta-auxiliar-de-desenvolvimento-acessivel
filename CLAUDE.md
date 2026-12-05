# Auxiliar de desenvolvimento acessível no Claude Code

@AGENTS.md

As regras de colaboração com o Codex e de entrega em uma instalação de uso com caminho fixo estão em `AGENTS.md`, na seção Colaboração e entrega para uso. Aplique-as em cada fase. Consulte também as [decisões após a fase 6](docs/decisoes-pos-fase6.md) antes da próxima implementação.

## Integração com o Claude Code

- Use as entradas em `.claude/skills` para descobrir as skills. Cada entrada indica onde ler as instruções canônicas antes de executar a tarefa.
- Quando uma revisão independente for delegada, forneça ao agente `.claude/agents/code-reviewer.md` o diff, a branch base e os resultados de validação disponíveis.

## Coordenação das revisões

Ao iniciar ou retomar uma entrega, trocar de branch, preparar uma revisão ou commit, leia a skill [revisao-multi-ia](.agents/skills/revisao-multi-ia/SKILL.md), também disponível como `/revisao-multi-ia`. Inclua o caminho da skill em cada encaminhamento a revisores. A sequência, os critérios de escalonamento, a escolha de modelos e esforços e o tratamento dos pareceres ficam nessa fonte canônica.

As responsabilidades e a obrigatoriedade da revisão estão em `AGENTS.md`. O [fechamento da atualização](docs/revisao-conjunta.md#fechamento-da-atualização) orienta o registro documental.
