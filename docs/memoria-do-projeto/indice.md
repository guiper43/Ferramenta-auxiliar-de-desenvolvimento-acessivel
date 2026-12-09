# Memória técnica do projeto

Aprendizados reutilizáveis da Ferramenta Auxiliar de Desenvolvimento Acessível. As referências ao plano usam caminhos relativos à raiz do projeto e identificam a fase e a seção.

| Se a mudança envolver… | Consulte |
|---|---|
| WPF, teclado, foco, anúncios, NVDA, troca de painel ou diff | [Acessibilidade](acessibilidade.md) |
| Revisão independente, correções após revisão, ponte JSON/Unicode, hashes de dependências ou roteiros de UI Automation | [Revisão e validação](revisao-e-validacao.md) |

## Consulta

Para chat, contexto do editor e alternativas Microsoft 365, consulte o [estudo do Copilot SDK](../estudo-chat-copilot-sdk.md). Para implementar conversas persistentes, navegação entre sessões e reserva Microsoft 365, leia também o [planejamento detalhado](../planejamento-chat-e-sessoes-copilot.md). São pesquisa e planejamento; integração, licenças e escuta ainda não foram validadas.

Para a evolução da aba Código, consulte o [estudo e planejamento do editor](../planejamento-editor-de-codigo.md). O documento reúne pesquisa, planejamento e registros de implementação. J1 está na worktree alternativa, com testes e revisão registrados; o aceite no WebView2 real e com NVDA permanece pendente.

Antes da implementação e na primeira revisão, leia este índice e comece pelas entradas diretamente ligadas à mudança. Abra a fonte quando precisar recuperar o roteiro, conferir uma dúvida ou verificar a validade da evidência no código atual. A revisão usa os requisitos, o diff e as evidências. O parecer de quem implementou pode entrar depois da primeira análise.

## Atualização

Ao encerrar a entrega, quem implementou registra apenas aprendizados que mudariam uma decisão ou um teste futuros. Cada entrada descreve quando se aplica, o que funcionou, a evidência e quando revalidar. Atualize uma entrada existente quando o assunto for o mesmo. Resultados pendentes ficam identificados como hipótese ou teste proposto. O plano guarda o histórico completo de cada fase.

O pedido **“vamos atualizar”** aciona o [fechamento da atualização](../revisao-conjunta.md#fechamento-da-atualização), que confere os pareceres, as validações e a navegação do índice.

Para Alt+Up/Down e estrutura Java, consultar o [estudo de navegação entre declarações](../estudo-navegacao-declaracoes-java.md): escolha Tree-sitter WASM, ensaio isolado e contrato de worker/revisões. O ensaio não é validação no FADDA nem escuta NVDA.
