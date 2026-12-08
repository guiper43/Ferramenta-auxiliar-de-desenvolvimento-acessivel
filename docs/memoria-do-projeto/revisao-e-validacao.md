# Revisão e validação

## Rechecar correções que alteram o estado da operação

- **Quando se aplica.** Uma correção mexe em cancelamento, prazo, concorrência, estado da interface ou encerramento de processo.
- **O que funcionou.** Pedir ao revisor para verificar o cenário original e seguir também os caminhos alterados pela correção. No depurador, uma rodada confirmou as correções anteriores e encontrou um travamento no handshake. A rodada seguinte encontrou problemas no prazo do handshake depois da primeira correção.
- **Evidência.** Achados e correções registrados em `docs/plano-de-implementacao.md`, fase 4, quarta e quinta rodadas. A comparação entre a revisão atual e uma primeira análise sem o parecer do implementador segue como experimento.
- **Evidência adicional.** No fechamento do repositório do incremento 2 dos ajustes pós-fase 6, foram sete rodadas do Codex. Cada correção de cancelamento, prazo ou descarte da depuração revelou um caminho vizinho: prazos consecutivos, descarte não aguardado, tarefa com falha guardada e repetida em todo fechamento posterior. Fonte em `docs/plano-ajustes-pos-fase6.md`, resultados do incremento 2.
- **Quando revalidar.** Depois de mudar o código que trata o achado ou algum caminho vizinho que compartilha estado.

## Combinar UI Automation com escuta real

- **Quando se aplica.** Mudanças em foco, navegação por teclado, comandos habilitados por estado ou anúncios.
- **O que funcionou.** Usar UI Automation para conferir foco, habilitação e status em sequências repetíveis. Usar o NVDA para verificar a fala e a navegação pelo fluxo completo.
- **Evidência.** Na aba Debug, o roteiro de 27 passos com UI Automation encontrou problemas de foco, ordem de anúncios e atualização de estado antes de passar. Em 3 de dezembro de 2026, a escuta com NVDA confirmou os 14 passos do roteiro manual. Fonte em `docs/plano-de-implementacao.md`, fase 5, roteiro com UI Automation e escuta com NVDA.
- **Quando revalidar.** Quando mudar a sequência de teclas, o destino do foco ou a informação que precisa ser falada ao usuário.

## Roteiro de UI Automation em PowerShell

- **Quando se aplica.** Roteiros de UI Automation escritos em `.ps1` e executados pelo Windows PowerShell 5.1, principalmente com `MessageBox`.
- **O que funcionou.** Salvar o `.ps1` em UTF-8 com BOM, porque sem ele o PowerShell 5.1 lê errado os nomes acentuados. Procurar a `MessageBox` entre os descendentes da janela principal, e não na raiz. Os botões da `MessageBox` aparecem como `Pane`, sem padrão de invocação; acioná-los com `SendKeys`, por exemplo Shift+Tab e Enter. Simular um build longo com um `gradlew.bat` falso que chama `ping` e conferir, no fim, que nenhum `ping` restou.
- **Evidência.** Roteiro do fechamento com build em andamento no incremento 2 dos ajustes pós-fase 6, em 5 de dezembro de 2026. Fonte em `docs/plano-ajustes-pos-fase6.md`, resultados do incremento 2.
- **Quando revalidar.** Ao trocar a `MessageBox` por um diálogo próprio ou ao executar o roteiro no PowerShell 7.


## Limites de texto na ponte WPF/WebView2

- **Quando se aplica.** Listas de símbolos e contexto que repetem texto do código em mensagens JSON.
- **O que funcionou.** Limitar os campos de apresentação antes de atravessar a ponte, mantendo o índice completo para pesquisa. Limitar a quantidade de itens sozinho não limita bytes: caminhos podem repetir uma assinatura extensa. Ao abreviar strings UTF-16, preservar os pares substitutos; um emoji dividido pode invalidar toda a mensagem recebida pelo `System.Text.Json`.
- **Evidência.** Em J1, o Sol reproduziu um fonte Java íntegro de aproximadamente 199 KB gerando mais de 39 MB em 200 itens. Após a correção, mediu 59.946 bytes e confirmou busca por termo omitido da apresentação. Os testes cobrem campos com 200 caracteres, contexto com 1000 e emoji nas fronteiras. Fonte: [execução de J1](../planejamento-editor-de-codigo.md#execução-de-j1-na-worktree-alternativa).
- **Quando revalidar.** Ao mudar campos, quantidade de resultados, hierarquia, abreviações ou o serializador. Tempo de pesquisa em hierarquias extensas continua sem medição de desempenho.

## Preservar bytes de dependências verificadas por hash

- **Quando se aplica.** Recursos distribuídos com manifesto de tamanho e SHA-256, especialmente em novos checkouts Windows.
- **O que funcionou.** Desabilitar conversão automática de fim de linha apenas nos recursos empacotados cuja identidade é verificada por hash. Conferir bytes e hashes reais, sem atualizar o manifesto para acomodar uma conversão acidental.
- **Evidência.** O checkout separado de J1 converteu o JavaScript do Tree-sitter para CRLF e fez o teste de manifesto falhar. Com a regra específica em `.gitattributes`, JavaScript e licenças ficaram idênticos ao `HEAD` e os testes passaram.
- **Quando revalidar.** Ao atualizar dependências ou criar checkout/publicação em outra configuração de Git.
