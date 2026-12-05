# Revisão conjunta entre agentes

O procedimento de preparação, acionamento do Codex pelo plugin da OpenAI, escalonamento para Gemini e Astra e tratamento dos pareceres está na skill canônica [revisao-multi-ia](../.agents/skills/revisao-multi-ia/SKILL.md). As responsabilidades e regras permanentes estão em [AGENTS.md](../AGENTS.md).

Este documento mantém o fechamento documental. Os resultados de cada entrega continuam no plano de implementação e os aprendizados reutilizáveis na memória do projeto.

## Fechamento da atualização

Quando o usuário disser **“vamos atualizar”** como pedido neste projeto, ou solicitar a atualização da revisão, da memória ou do índice, aplique os passos abaixo. Se o pedido trouxer outro objeto explícito, como dependências ou o executável, siga esse escopo. Uma menção à frase em exemplo ou citação não aciona o fluxo.

1. Identifique a entrega em andamento ou o escopo informado. Confira a branch, o `HEAD` e o diff, os pareceres disponíveis para essa versão e as evidências de validação. Se a versão revisada ainda tinha mudanças sem commit, registre esse estado junto da referência à rodada. Um parecer de um diff anterior vale como histórico até a correção ser revalidada.
2. Atualize a seção da entrega no [plano de implementação](plano-de-implementacao.md). Registre o escopo, o parecer ou o estado pendente, a rodada quando identificável e o destino dos achados. Registre separadamente build e testes automatizados, UI Automation e escuta real com NVDA, com resultado e referência quando disponível. Um teste não executado fica pendente. Atualize também um relatório específico quando ele fizer parte da entrega ou o usuário o indicar. Referencie o registro principal para evitar repetir o mesmo parecer.
3. Atualize as entradas da memória do projeto, quando disponível no checkout, quando houver aprendizado reutilizável sustentado por evidência. Confira o índice e ajuste links ou descrições se a forma de encontrar o assunto mudou. Mantenha o índice curto, com uma entrada por tema. Pareceres, logs e resultados detalhados ficam no plano ou no relatório de origem.
4. Reaproveite a mesma seção da entrega e atualize a rodada existente quando ela já estiver registrada. Preserve o histórico se o resultado for de outra rodada. Ao finalizar, confira os links e diga o que mudou e o que ainda está pendente. Se o material já estiver em dia, indique que conferiu os arquivos. Este fechamento atualiza a documentação. Implementação, nova execução de revisão, commit e publicação seguem o escopo da entrega ou um pedido próprio.
