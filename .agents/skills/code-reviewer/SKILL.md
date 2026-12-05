---
name: code-reviewer
description: Revisa código, diffs e PRs do auxiliar de desenvolvimento acessível, com foco em regressões, teclado, NVDA e integração com processos locais.
---

# Revisão de código

Antes de iniciar ou retomar a entrega e de preparar revisão ou commit, leia a [coordenação de revisão](../revisao-multi-ia/SKILL.md). Aplique apenas a etapa atribuída; não inicie uma cadeia de revisores a partir de uma revisão delegada.

Leia `AGENTS.md` e a parte pertinente da [especificação](../../../docs/especificacao-auxiliar-desenvolvimento.md). Confira o diff em relação à branch base e o código ao redor antes de atribuir um problema à mudança.

- Na interface WPF, confira ordem de Tab, foco e seleção durante atualizações assíncronas, anúncios duplicados e disponibilidade dos comandos em cada estado.
- Em build e sincronização, confira argumentos, diretório de trabalho, código de saída, captura das duas saídas, cancelamento e descarte de processos. Confira o contrato do script antes de assumir seus parâmetros.
- Na depuração Java, confira a restrição ao loopback, a limpeza da sessão e o descarte dos dados de inspeção ao continuar. Considere classes ainda não carregadas e código local ausente ou ambíguo.
- Na persistência, confira compatibilidade dos cadastros, gravação serializada, recuperação e tratamento de falhas parciais.

Ordene achados por impacto. Para cada achado, informe arquivo, linha, cenário de reprodução e consequência. Identifique as hipóteses que ainda precisam de verificação. Registre separadamente qualquer teste real com NVDA que estiver pendente. Se não houver achados, diga isso e informe os limites da revisão.
