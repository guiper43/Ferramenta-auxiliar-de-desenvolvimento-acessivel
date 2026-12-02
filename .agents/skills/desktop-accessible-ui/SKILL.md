---
name: desktop-accessible-ui
description: Orienta a criação e revisão de telas WPF do auxiliar de desenvolvimento acessível, incluindo navegação por teclado, foco, visualizador de código e anúncios no NVDA.
---

# Interface WPF acessível

Use a [especificação do projeto](../../../docs/especificacao-auxiliar-desenvolvimento.md), especialmente as seções de teclado, NVDA e visualizador de código. Reaproveite os controles nativos, estilos existentes e recursos do tema Windows. Garanta contraste alto, foco visível e uma indicação de estado que não dependa de cor.

- Mantenha a lista de repositórios como ponto de partida. Dê nomes acessíveis aos controles, mantenha a ordem de Tab previsível e ofereça retorno explícito ao repositório selecionado.
- Exponha rótulos, estados e notificações via UI Automation. Anuncie conclusão, falha e breakpoint uma vez por evento e permita reler o status. Atualize logs em segundo plano preservando foco, seleção e posição de leitura.
- No visualizador, preserve a navegação textual de um controle nativo de somente leitura. Valide leitura por linha e caractere, numeração sob demanda e anúncio de linha, coluna e breakpoint. Confira Ctrl+P, Ctrl+G, F9 e o retorno ao ponto de parada.
- Valide o percurso relevante no Windows usando só teclado e NVDA. Registre separadamente a cobertura automatizada e o resultado observado no leitor de tela.
