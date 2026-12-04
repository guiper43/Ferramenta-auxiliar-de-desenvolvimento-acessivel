# Revisão e validação

## Rechecar correções que alteram o estado da operação

- **Quando se aplica.** Uma correção mexe em cancelamento, prazo, concorrência, estado da interface ou encerramento de processo.
- **O que funcionou.** Pedir ao revisor para verificar o cenário original e seguir também os caminhos alterados pela correção. No depurador, uma rodada confirmou as correções anteriores e encontrou um travamento no handshake. A rodada seguinte encontrou problemas no prazo do handshake depois da primeira correção.
- **Evidência.** Achados e correções registrados em `docs/plano-de-implementacao.md`, fase 4, quarta e quinta rodadas. A comparação entre a revisão atual e uma primeira análise sem o parecer do implementador segue como experimento.
- **Quando revalidar.** Depois de mudar o código que trata o achado ou algum caminho vizinho que compartilha estado.

## Combinar UI Automation com escuta real

- **Quando se aplica.** Mudanças em foco, navegação por teclado, comandos habilitados por estado ou anúncios.
- **O que funcionou.** Usar UI Automation para conferir foco, habilitação e status em sequências repetíveis. Usar o NVDA para verificar a fala e a navegação pelo fluxo completo.
- **Evidência.** Na aba Debug, o roteiro de 27 passos com UI Automation encontrou problemas de foco, ordem de anúncios e atualização de estado antes de passar. Em 3 de dezembro de 2026, a escuta com NVDA confirmou os 14 passos do roteiro manual. Fonte em `docs/plano-de-implementacao.md`, fase 5, roteiro com UI Automation e escuta com NVDA.
- **Quando revalidar.** Quando mudar a sequência de teclas, o destino do foco ou a informação que precisa ser falada ao usuário.
