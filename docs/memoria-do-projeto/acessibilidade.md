# Acessibilidade

## Anúncio ao mudar de foco

- **Quando se aplica.** Abertura de arquivo, troca de painel ou outra ação que mude o foco e também anuncie um status.
- **O que funcionou.** No protótipo WPF, o NVDA descartava o anúncio quando ele saía junto com a mudança de foco. Adiar o anúncio para `ApplicationIdle` funcionou na abertura e ao abrir arquivo com Ctrl+O.
- **Evidência.** Escuta real com NVDA em 2 de dezembro de 2026. Fonte em `docs/plano-de-implementacao.md`, fase 0, resultados da escuta.
- **Quando revalidar.** Quando mudar o controle, a ordem de foco ou o momento do anúncio. Para o futuro diff, experimentar a troca de lado pelo teclado e conferir se o NVDA identifica a versão e a posição de leitura.

## Um retorno assíncrono pode mover o foco depois que a ação perdeu validade

- **Quando se aplica.** Ações que carregam um arquivo ou agendam foco e cursor após uma confirmação ou mudança de estado.
- **O que funcionou.** No debug, conferir se a pausa ainda estava vigente antes de exibir o arquivo e repetir a verificação no callback que aplicava foco e cursor. A primeira verificação sozinha deixava uma janela para uma pausa antiga alterar a interface.
- **Evidência.** Problema identificado em revisão independente e na rechecagem da correção. O fluxo integrado foi verificado por UI Automation e o roteiro com NVDA passou depois. Fonte em `docs/plano-de-implementacao.md`, fase 5, primeiras duas rodadas e resultados de validação. A escuta confirma o roteiro executado.
- **Evidência adicional.** No incremento 2 dos ajustes pós-fase 6, cada abertura de repositório cria um `AmbienteDoRepositorio`. Busca de arquivo, posicionamento no código e teste de classe conferem a mesma instância do ambiente antes de agir, e os callbacks de foco conferem se ainda há repositório aberto, para que um resultado de uma abertura anterior não altere o repositório reaberto. Fonte em `docs/plano-ajustes-pos-fase6.md`, resultados do incremento 2. Escuta com NVDA pendente.
- **Quando revalidar.** Quando mudar uma ação que possa terminar depois de o usuário trocar de painel, arquivo, seleção ou repositório aberto.


### Retorno de foco vinculado à carga do editor

Na estrutura Java (J1), descartar uma resposta recebida após a troca não bastou: uma resposta válida podia já ter agendado o foco no Dispatcher. O retorno passou a carregar identidade e número da carga desde a abertura do diálogo, com conferência antes do agendamento, no callback, após inicialização pendente e no JavaScript. Recarga com o mesmo identificador também invalida o retorno. O foco legítimo de uma nova abertura permanece independente. O Sol reproduziu o problema e confirmou a correção; testes automatizados cobrem troca, recarga, fechamento e retorno vigente. Escuta com NVDA e WebView2 real pendente. Revalidar ao mudar agendamento, carga ou mensagens de foco. Registro na [execução de J1](../planejamento-editor-de-codigo.md#execução-de-j1-na-worktree-alternativa).
