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

Com o SDK .NET 10 e um JDK 11 ou superior instalados, há dois modos.

Lançar uma versão instalável, com atualização automática:

```powershell
.\distribuicao\publicar.ps1 -Lancar
```

Lance sempre a partir da `main`. O lançamento exige a árvore sem alterações rastreadas pendentes, nenhum arquivo novo em `src`, `distribuicao` ou na configuração do build, e o `gh` autenticado. A versão é `X.Y.(Z + commits desde a tag vX.Y.Z)`, ou a informada com `-Versao`. O script empacota com o Velopack (`vpk`, restaurado de `dotnet-tools.json`) e publica a release no repositório público `guiper43/FADDA`, que só guarda os instaladores. Quem instala pelo `FADDA-win-Setup.exe` recebe as versões novas sozinho: ao abrir, a FADDA baixa a versão nova, avisa pelo leitor de tela e a instala na próxima abertura.

Na instalação, o aplicativo fica em `%LOCALAPPDATA%\FADDA\current` e os dados do usuário em `%LOCALAPPDATA%\FADDA-dados`, com as pastas `dados` e `scripts`, que as atualizações não alteram. Na primeira abertura, o cadastro e o script de sincronização de uma instalação anterior em `%LOCALAPPDATA%\Programs\FADDA` são copiados para lá, e a pasta antiga é mantida. Cada script de sincronização trazido por uma versão é considerado uma vez: ele só substitui o instalado quando é mais novo, e o anterior fica em `scripts\build-copilot-context.anterior.ps1`. Uma versão escolhida depois em Instalar nova versão do script é mantida.

Gerar a pasta portátil e o zip em `artefatos`, para testes:

```powershell
.\distribuicao\publicar.ps1
```

A pasta e o zip se chamam `FADDA-<versão>`, com a versão de `git describe` ou a informada com `-Versao`. A versão portátil guarda `dados` e `scripts` ao lado do executável e não se atualiza sozinha.

Consulte a [especificação funcional e técnica](docs/especificacao-auxiliar-desenvolvimento.md) para os fluxos de uso, a arquitetura e os critérios de aceite com teclado e NVDA.
