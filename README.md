# Ferramenta auxiliar de desenvolvimento acessível

Aplicativo nativo e portátil para Windows, voltado a pessoas cegas que desenvolvem software, com foco inicial no ecossistema Java. O projeto prevê operação por teclado e suporte ao leitor de telas NVDA.

## Primeira versão

- Cadastrar repositórios Git locais e manter suas configurações entre sessões.
- Executar builds e sincronizar o ContextPath do repositório selecionado, com acesso ao status e aos logs.
- Conectar a uma JVM local para marcar pontos de parada, avançar na execução e inspecionar variáveis e a pilha de chamadas.
- Abrir e navegar pelo código-fonte em um visualizador integrado de leitura.

## Estado do projeto

O projeto está na fase de especificação. A arquitetura proposta usa C# com WPF e MVVM para a interface e um processo auxiliar Java com JDI para a depuração local.

Consulte a [especificação funcional e técnica](docs/especificacao-auxiliar-desenvolvimento.md) para os fluxos de uso, a arquitetura e os critérios de aceite com teclado e NVDA.
