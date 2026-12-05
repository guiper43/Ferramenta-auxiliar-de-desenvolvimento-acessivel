# Auxiliar de desenvolvimento acessível no Claude Code

@AGENTS.md

As regras de colaboração com o Codex e de entrega em uma instalação de uso com caminho fixo estão em `AGENTS.md`, na seção Colaboração e entrega para uso. Aplique-as em cada fase. Consulte também as [decisões após a fase 6](docs/decisoes-pos-fase6.md) antes da próxima implementação.

## Integração com o Claude Code

- Use as entradas em `.claude/skills` para descobrir as skills. Cada entrada indica onde ler as instruções canônicas antes de executar a tarefa.
- Quando uma revisão independente for delegada, forneça ao agente `.claude/agents/code-reviewer.md` o diff, a branch base e os resultados de validação disponíveis.

## Revisão conjunta com o Codex

A revisão pelo Codex é etapa obrigatória de toda feature ou correção implementada e acontece antes do commit. Siga o [fluxo de revisão conjunta](docs/revisao-conjunta.md) ao preparar a entrega e encaminhar a revisão. Consulte também o [índice da memória do projeto](docs/memoria-do-projeto/indice.md) nas mudanças relacionadas, conforme o `AGENTS.md`.

Quando a revisão estiver impedida tecnicamente, por exemplo por indisponibilidade da CLI, falha de autenticação ou limite de uso, informe o usuário, registre no plano que a revisão ficou pendente e faça a revisão quando o impedimento acabar.

A escuta com NVDA feita pelo usuário continua registrada separadamente.
