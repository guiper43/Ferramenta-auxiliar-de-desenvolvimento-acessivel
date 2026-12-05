---
name: sdd
description: Planeja, implementa e audita incrementos do auxiliar de desenvolvimento acessível a partir da especificação e dos critérios de aceite.
---

# Desenvolvimento guiado por especificação

Antes de iniciar ou retomar a entrega e de preparar revisão ou commit, leia a [coordenação de revisão](../revisao-multi-ia/SKILL.md). Aplique apenas a etapa atribuída; não inicie uma cadeia de revisores a partir de uma revisão delegada.

Use a [especificação funcional e técnica](../../../docs/especificacao-auxiliar-desenvolvimento.md) para definir o comportamento. Quando houver um plano de implementação no checkout, use-o para identificar a fase e a ordem de validação.

1. Delimite o incremento. Vincule cada entrega à seção e ao critério de aceite correspondente e liste as dependências que precisam ser confirmadas.
2. Distribua responsabilidades entre interface WPF/MVVM, casos de uso e adaptadores de infraestrutura, conforme a especificação. Preserve a portabilidade dos dados, a fronteira de processos e a depuração Java restrita ao loopback.
3. Planeje evidências verificáveis. Para sincronização, confirme o contrato real do script. Para o visualizador, confirme cedo a navegação e os anúncios no NVDA. Use os comandos de build e teste que existirem no checkout.
4. Na revisão de aceite, associe cada critério a código, teste ou observação. Indique se foi validado, atendido parcialmente ou ficou pendente. Registre separadamente o aceite manual com teclado e NVDA e a validação da instalação portátil.
