# Auxiliar de desenvolvimento acessível no Claude Code

@AGENTS.md

## Integração com o Claude Code

- Use as entradas em `.claude/skills` para descobrir as skills. Cada entrada indica onde ler as instruções canônicas antes de executar a tarefa.
- Quando uma revisão independente for delegada, forneça ao agente `.claude/agents/code-reviewer.md` o diff, a branch base e os resultados de validação disponíveis.
