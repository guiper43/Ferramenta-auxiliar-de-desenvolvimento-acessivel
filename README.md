# Ferramenta auxiliar de desenvolvimento acessível (FADDA)

Aplicativo nativo e portátil para Windows, voltado a pessoas cegas que desenvolvem software, com foco inicial no ecossistema Java. O projeto prevê operação por teclado e suporte ao leitor de telas NVDA.

## Primeira versão

- Cadastrar repositórios Git locais e manter suas configurações entre sessões.
- Executar builds e sincronizar o ContextPath do repositório selecionado, com acesso ao status e aos logs.
- Conectar a uma JVM local para marcar pontos de parada, avançar na execução e inspecionar variáveis e a pilha de chamadas.
- Abrir e navegar pelo código-fonte em um visualizador integrado de leitura.

## Estado do projeto

A primeira versão está implementada e em fase de distribuição. A interface usa C# com WPF e MVVM, e a depuração local usa um processo auxiliar Java com JDI.

## Publicação

Com o SDK .NET 10 e um JDK 11 ou superior instalados, gere a pasta portátil e o zip em `artefatos`:

```powershell
.\distribuicao\publicar.ps1
```

A versão vem de `git describe` e pode ser informada com `-Versao`. A pasta e o zip se chamam `FADDA-<versão>`. O pacote traz o `FADDA.exe` com o runtime incluído, o auxiliar de depuração, o script de sincronização, o `LEIA-ME.txt` e o `atualizar.cmd`. Para atualizar uma pasta em uso, extraia o zip em outra pasta e execute o `atualizar.cmd` informando a pasta em uso, ou só pressione Enter para atualizar a pasta padrão `%LOCALAPPDATA%\Programs\FADDA`. A pasta `dados` é preservada.

Consulte a [especificação funcional e técnica](docs/especificacao-auxiliar-desenvolvimento.md) para os fluxos de uso, a arquitetura e os critérios de aceite com teclado e NVDA.
