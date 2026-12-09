# Planejamento do editor de código acessível

Estudo e proposta de implementação registrados em 5 de dezembro de 2026, a pedido do usuário. Estado atualizado em 6 de dezembro de 2026: componentes do experimento E0 migrados para os projetos principais; integração funcional e validação com NVDA pendentes. Consulte o [registro da migração e revisão](prototipo-editor-acessivel.md). O [plano em duas etapas](#plano-em-duas-etapas-6-de-dezembro-de-2026), ao final, substitui a ordem E1–E3 para a próxima entrega e aguarda alinhamento com o usuário. O Claude implementará; o Codex acompanha especificação e revisão. Não confundir este editor com a escolha de um ContextPath existente: são entregas independentes.

## Objetivo e posição no plano

Evoluir a aba Código para permitir editar e salvar fontes locais do repositório aberto, reaproveitando um componente mantido e comportamentos conhecidos de editores atuais. Não construir um motor próprio de edição, histórico de desfazer, análise sintática ou protocolo de linguagem.

Esta é uma feature adicional aos cinco incrementos de ajustes após a fase 6. Seu estudo pode começar antes, mas a integração depende do ciclo de abertura e fechamento de repositórios do incremento 2. Não bloquear a versão inicial de trabalho nem antecipar o editor para ela sem decisão explícita do usuário. Executar aplicação continua fora do escopo atual.

A solicitação de planejar o editor está confirmada. A escolha do componente e os comportamentos propostos abaixo ainda precisam do aceite indicado nos pontos de decisão. Até a entrega ser aprovada, o visualizador atual permanece somente leitura.

## Evidências do código atual

Consulta na branch `feature/ajustes-versao-inicial`, com base commitada `0749e30` e alterações de Build em andamento. Nenhuma dessas alterações foi modificada neste estudo.

- `PainelDeCodigo.xaml` usa `TextBox` WPF, `IsReadOnly=True`, vínculo de conteúdo em sentido único e `AcceptsTab=False`. A margem é desenhada fora da árvore acessível. A leitura foi validada pelo usuário nas fases anteriores; isso não valida a edição.
- `CodigoViewModel` trabalha com um arquivo aberto. `ArquivoDeCodigo.Texto` e `TextoDeCodigo` representam o texto lido, não um documento editável com revisões. Não basta retirar `IsReadOnly`: cursor, linhas, busca e F9 precisam consultar o texto corrente.
- `LeitorDeCodigoNoDisco` retorna apenas texto. Lê UTF-8, reconhece BOM UTF-16 LE e usa Latin-1 como fallback. Não devolve codificação, BOM ou identidade da versão do arquivo. Esse fallback de leitura não comprova qual era a codificação original e não pode orientar um salvamento silencioso.
- `CodigoViewModel.AbrirNaLinhaAsync` relê o disco ao navegar na depuração e pode chamar `Mostrar`, substituindo o conteúdo exibido. Antes de editar, esse caminho precisa proteger documentos modificados.
- `PontosDeParada` guarda números de linha. Inserir ou apagar linhas pode deslocar os pontos. Uma linha no texto editado também pode não corresponder à classe carregada na JVM.

## Pesquisa e comparação de componentes

### TextBox nativo WPF

A Microsoft documenta comandos prontos de copiar, recortar, colar, desfazer e refazer. É a opção com menor mudança de dependências e serve de referência de acessibilidade já conhecida neste projeto. Porém, não fornece por si só um editor de código completo. Acrescentar manualmente busca, indentação e marcações complexas pode aumentar a manutenção que o usuário quer evitar. [Comandos WPF](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/how-to-hook-up-a-command-to-a-control-with-command-support).

### AvalonEdit

Componente WPF mantido pelo icsharpcode, usado por projetos como ILSpy e distribuído sob licença MIT. É uma alternativa de integração nativa. A documentação consultada não estabeleceu equivalência de navegação e fala com NVDA no cenário deste aplicativo; isso é uma lacuna de evidência, não uma conclusão de incompatibilidade. Não escolhê-lo apenas por ser WPF. [Repositório oficial](https://github.com/icsharpcode/AvalonEdit).

### Monaco dentro de WebView2

O Monaco é um componente de edição de código extraído do VS Code. Seu guia descreve suporte a leitores de tela, navegação por comandos, busca e revisão acessível de diferenças. É o candidato prioritário para o protótipo, pois permite reaproveitar mais recursos de edição. Não equivale a incorporar todo o VS Code nem garante IntelliSense Java ou compatibilidade com extensões da IDE. [Monaco](https://github.com/microsoft/monaco-editor), [guia de acessibilidade](https://github.com/microsoft/monaco-editor/wiki/Monaco-Editor-Accessibility-Guide).

O WebView2 exige runtime próprio, além do .NET. Evergreen depende da disponibilidade e política de atualização na máquina; Fixed Version pode acompanhar o pacote, mas aumenta seu tamanho e transfere a manutenção do runtime para o projeto. A documentação aponta mais de 250 MB para os binários Fixed Version e restrições de implantação, inclusive em caminhos de rede. A escolha precisa de validação na máquina corporativa e no pacote portátil. [Distribuição do WebView2](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/distribution).

### Recomendação técnica, ainda condicionada ao protótipo

Testar primeiro Monaco + WebView2, comparando sua operação com o `TextBox` atual. Não comprometer a entrega com esse componente antes de comprovar leitura, edição, foco, desempenho e distribuição. Se falhar nesses critérios, avaliar AvalonEdit pelo mesmo roteiro ou uma primeira edição limitada baseada no `TextBox`, com escopo explicitamente aceito. Escolher um único motor para produção; não criar três editores mantidos em paralelo nem uma camada genérica para componentes que não serão usados.

## Comportamentos conhecidos a reaproveitar

VS Code documenta salvamento explícito, indicação de documento modificado, indentação configurável e escolha de codificação. São referências de interação para esta proposta, não uma promessa de reproduzir toda a IDE. [Edição básica](https://code.visualstudio.com/docs/editing/codebasics).

O IntelliJ documenta acessibilidade e suporte a leitores de tela. Usar a IDE como referência de experiência, sem presumir que sua implementação seja um controle WPF reutilizável. [Acessibilidade do IntelliJ](https://www.jetbrains.com/help/idea/accessibility.html).

### Primeira entrega proposta

- Um arquivo editável por vez, aproveitando a busca Ctrl+P existente. Vários documentos abertos, criação/renomeação de arquivos, refatoração, terminal, Git integrado, formatação automática e complementação semântica Java ficam para incrementos posteriores.
- Digitar, selecionar, recortar/copiar/colar, desfazer/refazer, buscar e substituir no arquivo e ajustar indentação usando as funções do componente escolhido.
- Salvar explicitamente com Ctrl+S, sem autosave inicial. Indicar “modificado”, “salvando”, “salvo” e falha de gravação em texto acessível, sem depender de um asterisco ou cor e sem anunciar a cada tecla.
- Preservar conteúdo e posição ao trocar de função. Trocar de arquivo, fechar arquivo, fechar repositório ou aplicativo deve resolver alterações pendentes com Salvar, Descartar ou Cancelar. Cancelar interrompe a navegação; falha ao salvar mantém o documento aberto e modificado.
- No fechamento do repositório, resolver primeiro a decisão sobre o documento e depois a confirmação das operações ativas, antes de cancelar processos. Cancelar qualquer confirmação mantém o ambiente aberto; se o usuário já salvou, esse salvamento não é desfeito. Só liberar o documento após concluir o fechamento.
- Não incluir Hot Exit/recuperação de sessão implicitamente: sem essa feature, avisar no escopo que alterações ainda não salvas não têm garantia de recuperação após queda do aplicativo. Avaliar recuperação de rascunhos separadamente antes de declarar paridade com editores completos.

### Teclado proposto

| Ação | Atalho e comportamento |
|---|---|
| Salvar | Ctrl+S |
| Copiar, recortar, colar, selecionar tudo | Ctrl+C, Ctrl+X, Ctrl+V, Ctrl+A, preservando o comportamento nativo |
| Desfazer e refazer | Ctrl+Z e Ctrl+Y; manter histórico ao salvar e alternar funções |
| Buscar e substituir no arquivo | Ctrl+F e Ctrl+H; Escape fecha a busca e devolve cursor/seleção ao editor |
| Próxima ocorrência e anterior | F3 e Shift+F3 |
| Abrir arquivo e ir à linha | Manter Ctrl+P e Ctrl+G do aplicativo |
| Consultar posição | Manter Ctrl+L para linha, coluna e breakpoint, resolvendo eventual conflito do componente |
| Navegar entre funções | Preservar o contrato do incremento 2, sem atalhos Ctrl+1 a Ctrl+5 |
| Alternar comportamento de Tab | Ctrl+M, com anúncio do modo e comando equivalente acessível |
| Indentar e desindentar | Tab/Shift+Tab quando em modo de indentação; oferecer comandos no menu quando Tab mover o foco |
| Breakpoint e ponto de parada | Manter F9 e Ctrl+J, conforme restrições de debug abaixo |

O Monaco oferece alternância do comportamento de Tab; o aplicativo deve tornar o estado compreensível e garantir saída do editor. Proposta para este público: iniciar com Tab movendo o foco, permitir escolher indentação e guardar a preferência. Confirmar com o usuário na escuta. Mapear conflitos de Ctrl+Tab, Ctrl+L, F1, F9 e atalhos do NVDA antes de integrar. Não remover comandos existentes silenciosamente. A ajuda contextual deve ser curta, consultável e refletir os atalhos efetivos.

## Salvamento sem perda de dados

Estes são requisitos propostos para a integração do aplicativo, não funcionalidades garantidas pelo componente de edição.

1. Abrir um documento com identidade do repositório, caminho validado, conteúdo, codificação/BOM, quebras de linha e impressão da versão em disco. Preservar CRLF/LF e presença ou ausência de quebra final. Arquivos com quebras mistas precisam de preservação comprovada ou aviso e decisão explícita de normalização.
2. Codificação não identificada com confiança exige escolha explícita antes de gravar. Não substituir caracteres impossíveis de representar por `?`. Permitir cancelar ou converter para UTF-8 conscientemente. Um arquivo sem alteração não deve ser regravado nem convertido.
3. Comparar a versão em disco antes do salvamento; tamanho/data isolados não bastam para provar igualdade. Arquivo alterado externamente deve produzir conflito com opções de comparar, recarregar mediante descarte explícito ou cancelar. Sobrescrever exige confirmação específica; não escolher a cópia local automaticamente.
4. Usar APIs de sistema para temporário no mesmo diretório e substituição segura, preservando o original se a gravação falhar. Serializar salvamentos do mesmo documento, revalidar identidade/caminho e versão antes da substituição e documentar a janela residual de concorrência externa; não prometer eliminação de todas as corridas com outros processos.
5. Capturar uma revisão do texto ao salvar. Se o usuário continuar digitando, o fim do salvamento só marca essa revisão como persistida; as edições posteriores continuam modificadas. Não substituir o buffer atual pela versão que terminou de gravar.
6. Tratar arquivo removido, renomeado, somente leitura, falta de permissão e disco sem espaço sem perder o buffer. Não recriar arquivo removido nem elevar permissões silenciosamente.
7. Preservar a restrição ao repositório aberto, inclusive links/junções e troca de caminho entre abertura e salvamento. Arquivos externos não viram graváveis por serem apontados por uma mensagem do editor.
8. Manter inicialmente o limite de 4 MiB e a rejeição de binários, até haver medição que justifique mudança. Mensagens precisam distinguir indisponibilidade de edição de falha de leitura.

## Integração com build, sincronização e debug

Build e sincronização trabalham com arquivos em disco. Proposta quando houver alterações não salvas: oferecer Salvar e continuar, Usar versão em disco ou Cancelar, identificando o arquivo. Se salvar falhar, não iniciar a operação. Não publicar silenciosamente um texto diferente do que o usuário acredita estar sincronizando.

Para a primeira entrega, recomendar edição bloqueada enquanto houver sessão de depuração conectando, conectada, pausada ou encerrando. Explicar o motivo e oferecer a desconexão pelo fluxo existente; não encerrar a JVM por causa disso. Resolver documentos modificados antes de conectar e nunca sobrescrevê-los ao receber uma parada. Essa restrição precisa de aceite e evita introduzir Hot Code Replace nesta feature.

Mesmo desconectado, alterações podem invalidar breakpoints. No protótipo, avaliar o rastreamento de posições fornecido pelo componente, inclusive inserções, remoções e desfazer. Não implementar um algoritmo próprio sem necessidade. Uma posição acompanhada no buffer não comprova correspondência com bytecode: após edição, os pontos afetados ficam pendentes de revalidação; após remoção do trecho, nunca movê-los silenciosamente para outra instrução. Definir antes de integrar se a primeira entrega usa esse rastreamento ou uma política explícita de invalidar e remarcar os pontos do arquivo.

Salvar o fonte não recompila nem atualiza a JVM externa. Antes de depurar a versão editada, orientar a recompilação e reinício/recarregamento pelo fluxo disponível. Não afirmar que a aplicação em execução contém as alterações apenas porque o arquivo foi salvo.

## Arquitetura e distribuição

- Interface: componente escolhido, seleção/cursor, histórico de edição e comandos. Evitar substituir todo o texto a cada tecla, o que pode apagar desfazer e provocar anúncios redundantes.
- Aplicação: documento com estado modificado, revisão de salvamento, decisões de fechamento e contratos de leitura/gravação sem dependência de WPF/WebView2. A camada de aplicação não precisa reproduzir o motor de texto do componente.
- Infraestrutura: leitura com metadados, validação de caminho, detecção de conflito e gravação segura. Estender o contrato atual sem espalhar decisões de codificação nos ViewModels.
- Reutilizar a identidade de sessão do ambiente do incremento 2. Resultados antigos de abertura, salvamento ou foco não podem atingir outro documento ou um repositório reaberto.
- Se Monaco for aprovado: empacotar HTML/JS/CSS e workers localmente, com versões fixadas e licenças. O editor deve funcionar offline; não carregar código por CDN nem conteúdo remoto para abrir um fonte.
- Limitar a ponte WebView2 a mensagens tipadas, verificando origem, documento e revisão. Não interpolar conteúdo do repositório em scripts ou HTML executável; não expor execução de shell ou escrita arbitrária. Bloquear navegação externa e janelas inesperadas. A Microsoft exige validação de origem e mensagens ao expor APIs nativas. [Segurança WebView2](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/security).
- Definir runtime, política de atualização e pasta de dados do WebView2 antes da publicação. Dados transitórios do navegador não devem entrar no cadastro portátil ou na sincronização do código. Confirmar direitos de escrita e comportamento corporativo no caminho fixo de uso.

## Etapas de implementação e critérios de saída

### E0 — Protótipo do componente, sem alterar o editor de produção

Comparar Monaco + WebView2 com o controle atual usando o mesmo arquivo Java, arquivo com acentos e um arquivo próximo do limite. Registrar versões Windows, NVDA, .NET, componente e runtime. Medir abertura, resposta ao digitar, memória, tamanho do pacote e comportamento sem internet. Só escolher o componente após o usuário concluir o roteiro de edição com NVDA e confirmar viabilidade da distribuição. Se o candidato falhar, registrar o motivo antes de avaliar a alternativa.

### E1 — Documento e salvamento

Implementar leitura com metadados, estados e gravação protegida. Testes de ida e volta para UTF-8 com/sem BOM e codificações aceitas, acentos, CRLF/LF, quebra final, falha de gravação, conflito externo, documento removido e edições durante salvamento. Reabrir e comparar bytes quando nenhuma conversão foi autorizada. Testar links/junções, limites e recuperação após falha. Não depender de automação visual para esses contratos.

### E2 — Edição acessível e navegação

Integrar edição, desfazer/refazer, busca/substituição e indentação do componente, sem reimplementá-los quando já existem. Testar fechamento e troca de arquivo/repositório com Salvar, Descartar e Cancelar. UI Automation verifica foco e estados; a escuta confirma fala, leitura e ausência de armadilhas. Salvar ou alternar funções não pode apagar o histórico de desfazer.

### E3 — Operações, debug e pacote de uso

Integrar as decisões de texto não salvo com Build/ContextPath, a política de debug e os breakpoints. Testar paradas e callbacks tardios sem perda do buffer, substituição externa, encerramento e reabertura. Publicar no fluxo de instalação fixa e validar em máquina limpa/corporativa. Executar revisão pela skill `revisao-multi-ia`, com foco complementar nos riscos de gravação e integração.

### Roteiro mínimo de escuta real

1. Abrir Java com Ctrl+P; ouvir arquivo, estado editável e ajuda sob demanda.
2. Ler por linha, palavra e caractere; selecionar com Shift; conferir acentos, pontuação, indentação e linhas longas.
3. Digitar, apagar, colar várias linhas, desfazer e refazer sem leitura duplicada ou perda do cursor.
4. Alternar Tab entre foco e indentação, sair e retornar ao editor só pelo teclado.
5. Buscar, navegar pelos resultados, substituir uma ocorrência e desfazer; Escape retorna ao ponto esperado.
6. Salvar e conferir um único anúncio, estado persistido e cursor preservado.
7. Trocar de função e voltar; fechar arquivo/repositório e exercitar as três decisões sobre texto modificado.
8. Alterar o arquivo externamente e conferir o conflito; se houver diff, navegar pelas mudanças em uma apresentação acessível, sem depender de duas colunas visuais.
9. Conferir falha de gravação e retenção do texto, inclusive após cancelar o fechamento.
10. Validar política de edição durante debug, F9, Ctrl+L, Ctrl+J e recompilação, sem associar linha editada à JVM por suposição.

Entregar esse roteiro como HTML acessível e preenchível quando houver protótipo. Resultados automatizados, UI Automation e NVDA serão registrados separadamente; todos estão pendentes neste estudo.

## Decisões a fechar antes da implementação correspondente

- E0: componente após prova com NVDA; runtime WebView2 e viabilidade no ambiente de trabalho se Monaco for escolhido.
- E1/E2: aceitar um arquivo por vez e salvamento explícito; comportamento de codificações incertas e quebras mistas; expectativa de recuperação após falha do aplicativo.
- E2: confirmar os atalhos, modo inicial de Tab e ajuda; não presumir que atalhos do navegador funcionem sem conflitos no host WPF.
- E3: aceitar o bloqueio de edição durante debug, a política dos breakpoints e as opções de versão em disco antes de Build/ContextPath.
- Entrega: confirmar quando essa feature entra no cronograma, sem transformar o pedido de planejamento em implementação imediata.

## Referências e limites do estudo

As fontes oficiais estão vinculadas às conclusões acima. A documentação comprova capacidades dos produtos; não comprova sua integração neste aplicativo. A recomendação do Monaco é uma inferência técnica a validar. A consulta não instalou bibliotecas, executou protótipos ou testou NVDA. Não foi realizada revisão independente desta proposta por outro modelo nesta etapa.

## Integração futura com chat

O [estudo do chat com Copilot SDK](estudo-chat-copilot-sdk.md) define como compartilhar seleção e conteúdo com revisão identificada, apresentar respostas acessíveis e investigar uma reserva Microsoft 365. O chat pode começar usando o visualizador; aceitar sugestões no buffer depende das etapas E1/E2 deste editor e deve preservar desfazer, salvamento explícito e proteção contra conflitos. Não incorporar escrita autônoma ao escopo do editor por consequência dessa integração.

## Identificação do produto

O editor pertence ao FADDA — Ferramenta Auxiliar de Desenvolvimento Acessível. Seguir a identificação já adotada no executável principal. Os projetos e namespaces internos continuam com AuxiliarDesenvolvimento, conforme o código vigente do Claude; não renomear globalmente como parte desta feature.

## Plano em duas etapas (6 de dezembro de 2026)

Análise feita pelo Claude sobre o código migrado em `730caa7`, na branch `feature/ajustes-versao-inicial`, com `docs/plano-ajustes-pos-fase6.md` e `mk.txt` alterados localmente e preservados. É um plano para alinhamento: nenhuma linha de código foi alterada nesta análise.

### Situação verificada

- Build da solução: zero avisos e erros. Testes do editor: 42 aprovados. Testes da aplicação: 231 aprovados. Infraestrutura: 117 de 118 aprovados.
- A falha de Infraestrutura é `GitCliTests.RetornaNuloParaPastaForaDeRepositorioOuInexistente`. Causa: existe um repositório Git em `C:\Users\guilh`, e a pasta temporária do teste fica dentro dele, então o Git encontra essa raiz. É ambiental e anterior ao editor, não regressão. A falha de atualização portátil citada antes não se repetiu nesta execução. Correção proposta no teste: definir `GIT_CEILING_DIRECTORIES` para a pasta temporária. O repositório na pasta do usuário não deve ser alterado sem decisão dele.
- Nada disso comprova a interface nem a acessibilidade do editor.

### O que pode ser reaproveitado

| Componente | Situação | Uso proposto |
|---|---|---|
| `PainelMonacoWebView2` | Inicialização, diagnóstico de runtime ausente, origem virtual, bloqueio de navegação e janelas, ponte tipada, modo de Tab, foco e encerramento | Painel da janela do editor. Acrescentar o pedido de texto para salvar, a marcação de versão salva e o bloqueio de recarga |
| `editor.js` e `wwwroot/monaco` | Monaco 0.58.0 local, sem CDN; desfazer, refazer, seleção, área de transferência, busca, substituição e indentação nativos; interceptação de Ctrl+P, Ctrl+G, Ctrl+L, Ctrl+Tab e F9 | Mantidos. Acrescentar Ctrl+S e a versão salva. `getAlternativeVersionId` já indica o retorno ao estado salvo sem trafegar o texto a cada tecla |
| `ProtocoloDaPonte` e `ValidadorDeNavegacaoWebView` | Origem, tamanho, allowlist e descarte de documento anterior, com testes | Ampliados com novas mensagens e um número de pedido para respostas de salvamento |
| `VerificadorDeRuntimeWebView2` | Diagnóstico acessível sem instalação silenciosa | Reaproveitado sem mudança |
| `ArquivosDeCodigo.AbrirAsync` | Restrição ao repositório, links e junções, mensagens | A validação de caminho passa a ser compartilhada entre abrir e salvar |
| `LeitorDeCodigoNoDisco` | Limite de 4 MiB, binário, UTF-8 com e sem BOM, UTF-16 LE, fallback Latin-1 | Passa a informar o formato lido. O visualizador continua recebendo só o texto |
| `DialogoDeBuscaDeArquivo`, `DialogoIrParaLinha` da aplicação, `IDialogos`, `Notificador`, `AnunciadorUia` | Fluxos validados com NVDA no visualizador | Reaproveitados na janela. A cópia de `DialogoIrParaLinha` em `Editor/Views` fica com a janela de comparação |
| `AmbienteDoRepositorio` e `FecharRepositorioAsync` | Identidade da abertura e fechamento com confirmação das operações | Ponto de integração do fechamento seguro |
| `JanelaComparacaoDoEditor`, `PainelTextBoxReferencia`, `DialogoMedicoesEConflitos`, `ExemplosDeCodigo`, `RegistroDeMedicoes`, `AnalisadorDePosicaoTextBox`, `DocumentoEmMemoria` | Instrumentos de comparação do E0, com exemplos fictícios | Não entram na janela do editor. Corrigir as pendências da revisão agora e remover quando o motor for decidido com NVDA |

### O que falta

1. Ler o arquivo com formato: codificação, BOM, quebra de linha predominante, quebra mista, quebra final e impressão do conteúdo em disco.
2. Obter o texto do Monaco no momento de salvar. Hoje a ponte só informa “modificado” e o tamanho; não há mensagem que devolva o texto.
3. Gravar com segurança: temporário na mesma pasta, verificação de conflito, substituição e tratamento de removido, somente leitura e falta de permissão.
4. Estado do documento real: versão salva, versão atual, salvando, falha. O `DocumentoEmMemoria` compara textos e não tem versão salva.
5. Janela do editor ligada ao repositório aberto, com abertura e troca de arquivo.
6. Decisão Salvar, Descartar e Cancelar ao fechar a janela, trocar de arquivo, fechar o repositório e sair.
7. Proteção do buffer dentro do WebView2. Com as teclas de navegador ativas, F5 e Ctrl+R recarregam a página e apagam o conteúdo editado; o validador atual permite essa recarga por ser da mesma origem. Ctrl+S também precisa ser interceptado.
8. As quatro pendências da revisão, detalhadas no incremento 1.

### Riscos encontrados na análise

- **Quebras de linha no Monaco.** O modelo do Monaco usa uma única sequência de fim de linha. Um arquivo com CRLF e LF misturados seria normalizado ao editar. Por isso a quebra mista precisa de decisão explícita.
- **Codificação incerta.** O fallback Latin-1 lê qualquer byte, mas não prova que o arquivo era Latin-1 ou Windows-1252. Salvar nesse caso converteria por suposição.
- **Indentação.** Com `insertSpaces` e `detectIndentation` desligado, Tab insere espaços mesmo em arquivo indentado com tabulação. Tabulações coladas são preservadas. Para arquivos reais, ligar a detecção de indentação.
- **Falha do processo do WebView2.** O texto editado existe apenas no Monaco. Se o processo do navegador falhar, as alterações não salvas se perdem, como um aplicativo sem recuperação de sessão. Na primeira etapa, tratar `ProcessFailed` com anúncio claro e registrar a limitação; recuperação de rascunho fica fora do escopo.
- **Tamanho.** O arquivo pode passar de 4 MiB durante a edição. Propor que o salvamento recuse acima do limite de abertura, mantendo o buffer, para o arquivo continuar abrindo no FADDA.

### Arquitetura proposta, a mais simples compatível

Uma janela WPF não modal, pertencente à janela principal, com um único arquivo por vez. Sem outro executável e sem abstração para motores alternativos.

**Aplicação** (`Aplicacao/Codigo/Editor`, sem WPF):

- `FormatoDoArquivo`: codificação, BOM, quebra de linha, quebra mista, quebra final e se a codificação foi identificada com segurança.
- `ConteudoEmDisco`: texto, formato e impressão do conteúdo (SHA-256 e tamanho).
- `IArquivoDeTexto`: `LerAsync` e `GravarAsync(caminho, texto, formato, impressaoEsperada)`. A gravação retorna gravado com a nova impressão, conflito externo, removido, somente leitura, sem permissão, acima do limite ou falha de E/S.
- `DocumentoEditavel`: identidade do ambiente, caminho relativo, formato, impressão, versão salva e estados Sem alterações, Modificado, Salvando e Falha ao salvar. Concluir um salvamento marca a versão enviada; edições feitas durante a gravação continuam pendentes.
- `EdicaoDeArquivos`: abre e salva usando a validação de caminho de `ArquivosDeCodigo`, extraída para uso comum e revalidada no salvamento.

**Infraestrutura**: `ArquivoDeTextoNoDisco` implementa `IArquivoDeTexto` e reaproveita a decodificação de `LeitorDeCodigoNoDisco`, que continua servindo o visualizador. Gravação com `FileStream` e `FileOptions.WriteThrough` num temporário na mesma pasta e `File.Replace`, que preserva atributos e permissões do original. Antes de substituir, recalcular a impressão do disco. Não remover atributo somente leitura nem recriar arquivo removido sem confirmação.

**Interface** (`App/Editor`):

- `JanelaDoEditor` com o `PainelMonacoWebView2`, campo de arquivo com nome e caminho relativo, campo de estado consultável e botões Salvar, Abrir arquivo, Ir para linha, Modo de Tab e Fechar.
- `EditorViewModel` com os comandos e o `DocumentoEditavel`; os diálogos chegam por `IDialogos`.
- `DialogoDeAlteracoesPendentes` próprio, com botões Salvar, Descartar e Cancelar, Escape como Cancelar e o nome do arquivo na pergunta. A `MessageBox` expõe Sim, Não e Cancelar como painéis sem nome adequado.
- Configurações do WebView2: teclas aceleradoras do navegador desligadas, navegação cancelada depois da primeira carga, pasta de dados em `%LOCALAPPDATA%\FADDA\EditorWebView2`, fora da pasta portátil `dados`, e host virtual com nome do FADDA.

**Fluxo de salvamento:** o host envia `obterTextoParaSalvar` com um número de pedido; o editor devolve o texto e a versão do modelo; a aplicação grava. No sucesso, o host envia `marcarVersaoSalva` e o estado volta a Sem alterações apenas se a versão atual for a gravada. O histórico de desfazer permanece porque o modelo não é recriado.

**Coordenação com a janela principal:** um serviço do aplicativo, registrado na composição, mantém a janela do editor aberta e o ambiente a que pertence. `MainWindowViewModel.FecharRepositorioAsync` pede a ele que resolva o documento antes da confirmação das operações, como já previsto no planejamento. Descartar só se efetiva quando o fechamento termina; se a confirmação seguinte for cancelada, a janela continua com o buffer. Sair do FADDA já passa por esse fechamento.

### Etapa 1 — editor em janela separada

| Incremento | Entrega | Critérios | Evidência para encerrar |
|---|---|---|---|
| 1. Correções e proteção do editor | As quatro pendências da revisão; teclas do navegador desligadas, recarga bloqueada e Ctrl+S interceptado; `GIT_CEILING_DIRECTORIES` no teste de Git | Pendências, 10 | Testes novos falham antes e passam depois; suíte completa executada |
| 2. Formato e gravação segura, sem interface | `FormatoDoArquivo`, `IArquivoDeTexto`, `ArquivoDeTextoNoDisco`, `DocumentoEditavel` e `EdicaoDeArquivos` | 6, 7, 8 | Testes de bytes, conflitos e falhas em pastas temporárias; nenhuma dependência de WPF |
| 3. Janela do editor: abrir, editar e salvar | Entrada na aba Código, abertura do arquivo atual ou por Ctrl+P, edição, Ctrl+S e comando Salvar, estado acessível, conflito externo | 1 a 8, 10 | Testes da ponte e do ViewModel; roteiro de UI Automation; versão de teste com roteiro NVDA. Ponto de decisão do motor |
| 4. Fechamento seguro e convivência | Salvar, Descartar e Cancelar ao fechar a janela, trocar de arquivo, fechar o repositório e sair; visualizador atualizado após salvar o arquivo que ele mostra | 9, 11 | Testes de sequência de fechamento; UI Automation do fechamento com operações ativas; roteiro NVDA completo |
| 5. Revisão e fechamento da etapa | Revisão do Codex em cada incremento de código; aceite do usuário com NVDA; registro no plano e na memória | Todos | Pareceres, testes e escuta registrados separadamente |

**Detalhes do incremento 1:**

- `editor.js`: a medição de edição passa a medir do evento de alteração até o próximo quadro desenhado (`requestAnimationFrame`), separada do aviso de alteração, que continua com debounce de 60 ms. No `TextBox` de referência, medir até o despacho na prioridade `Render`. Os dois pontos finais não são equivalentes, e o relatório da janela de comparação informa essa diferença.
- `FocoECicloDeVidaWpfTests`: falhar explicitamente quando `Thread.Join` exceder o prazo.
- Comprimento do texto: renomear `tamanhoBytes` para `comprimentoEmCaracteres` na ponte, no `DocumentoEmMemoria` e nas medições, informando unidades UTF-16. O tamanho em bytes do arquivo real é calculado no host com a codificação do documento.
- Testes dos painéis reais: o projeto de testes do editor passa a referenciar o projeto do aplicativo e instancia `PainelTextBoxReferencia` e o `PainelMonacoWebView2` sem runtime, verificando diagnóstico, foco e encerramento. O comportamento do Monaco real fica com UI Automation e NVDA.

**Decisões de comportamento propostas para a etapa 1:**

- **Entrada.** Na aba Código, o botão “Editar em janela separada”, com Ctrl+Shift+E, abre o arquivo mostrado no visualizador. Sem arquivo aberto, a janela abre vazia e oferece Ctrl+P. Se a janela já estiver aberta, recebe o foco e oferece a troca de arquivo com a decisão sobre pendências.
- **Atalhos na janela.** Ctrl+S salva; Ctrl+P abre outro arquivo do repositório; Ctrl+G vai à linha; Ctrl+L informa linha, coluna e estado; Ctrl+M alterna o Tab; Ctrl+F e Ctrl+H buscam e substituem; Ctrl+Z, Ctrl+Y, Ctrl+A, Ctrl+C, Ctrl+X e Ctrl+V seguem o Monaco; Alt+F4 fecha a janela. F9 e os atalhos de depuração continuam apenas na janela principal e são anunciados como indisponíveis no editor.
- **Tab.** Começa movendo o foco, como no protótipo. Ctrl+M alterna e anuncia o modo. Em modo de indentação, Ctrl+M é a saída identificável; o campo de estado e a ajuda informam o modo atual.
- **Codificação incerta e quebra mista.** Abrir somente para leitura na janela, explicando o motivo; editar continua possível em outro programa. A alternativa é oferecer conversão explícita para UTF-8 ou normalização explícita da quebra de linha, com confirmação por arquivo.
- **Arquivo não modificado.** Ctrl+S anuncia que não há alterações e não grava.
- **Conflito externo.** “O arquivo foi alterado fora do FADDA desde que foi aberto.” Opções: Sobrescrever, com segunda confirmação; Recarregar do disco, descartando as edições; Cancelar, mantendo o buffer. A comparação das versões fica para a etapa 2.
- **Removido, somente leitura e sem permissão.** Mensagem específica, buffer preservado e nova tentativa possível. Arquivo removido só é recriado se o usuário confirmar.
- **Anúncios.** “Salvando” não é anunciado; o sucesso é anunciado uma vez após a gravação efetiva, e a falha traz o motivo. O estado fica consultável no campo de estado e no título da janela.
- **Depuração.** Na etapa 1, editar e salvar não depende da sessão de depuração. Ao salvar um arquivo com breakpoints ou com sessão conectada, anunciar uma vez que a JVM continua executando a versão compilada anteriormente e que os breakpoints desse arquivo podem não corresponder às linhas novas.

### Testes da etapa 1

**Automatizados (xUnit):**

- Infraestrutura, em pastas temporárias: ida e volta byte a byte para UTF-8 com e sem BOM e UTF-16 LE com BOM; CRLF, LF, com e sem quebra final; quebra mista e fallback Latin-1 marcados como não editáveis; binário e limite de 4 MiB; arquivo sem alteração não regravado; conflito por impressão diferente com o mesmo tamanho; arquivo removido; atributo somente leitura preservado; arquivo bloqueado por outro processo; temporário removido após falha; link ou junção que passe a apontar para fora do repositório entre abrir e salvar.
- Aplicação: estados do `DocumentoEditavel`; edição durante o salvamento continua pendente; falha mantém o documento modificado; sequência de decisões ao fechar, inclusive falha no salvamento impedindo o fechamento e Descartar efetivado só após o fechamento; troca de arquivo com falha de leitura mantém o documento atual; resultado de abertura ou salvamento de ambiente anterior ignorado.
- Ponte: novas mensagens, número de pedido, resposta de documento anterior descartada, Ctrl+S na lista de atalhos e limite de mensagem compatível com 4 MiB serializado.
- WPF: painéis reais em thread STA, com prazo verificado.

**Interface com UI Automation** (PowerShell 5.1, UTF-8 com BOM, conforme a memória do projeto), sobre um repositório de teste: abrir a janela pela aba Código; digitar, colar e salvar com SendKeys; comparar bytes do arquivo; modificar o arquivo por fora e conferir o conflito; fechar com pendências e cancelar; fechar o repositório com build simulado em andamento; conferir foco de volta à janela principal. A UI Automation confere foco, nomes e estados, não a fala.

**Roteiro de escuta com NVDA** (HTML preenchível em `docs/roteiros/` e ao lado da versão publicada em `artefatos`):

1. Abrir a janela pelo botão e por Ctrl+Shift+E; ouvir nome do arquivo, caminho e estado.
2. Ler por caractere, palavra e linha; conferir acentos, tabulações e linhas longas.
3. Digitar, apagar, Enter e editar no meio da linha; cursor anunciado no lugar esperado.
4. Selecionar caractere, palavra, linha e Ctrl+A; ouvir a seleção.
5. Copiar, recortar e colar várias linhas com acentos e tabulação em outro ponto e em outro programa; copiar não altera o estado.
6. Desfazer e refazer digitação, exclusão, recorte e colagem; sair com Tab, voltar e desfazer de novo.
7. Ctrl+M: ouvir o modo, indentar com Tab, sair e voltar só pelo teclado.
8. Ctrl+F, Ctrl+H, Escape e retorno ao cursor.
9. Ctrl+S e botão Salvar: um anúncio de sucesso; conferir o arquivo em outro programa.
10. Conflito externo: Cancelar mantém o texto; Sobrescrever pede confirmação.
11. Somente leitura e arquivo removido: mensagem clara e nova tentativa.
12. Fechar a janela, trocar de arquivo, fechar o repositório e sair do FADDA com pendências: Salvar, Descartar e Cancelar.
13. Aba Código continua funcionando, inclusive árvore, Ctrl+F4 e depuração, e mostra o conteúdo salvo.

Escuta, UI Automation e testes automatizados são registrados em colunas separadas. Se a escuta do incremento 3 reprovar o Monaco, a camada de aplicação e infraestrutura continua válida e o painel é substituído pela alternativa decidida com o usuário.

### Etapa 2 — integração ao visualizador da aba Código

Planejada apenas em linhas gerais; será detalhada depois do aceite da etapa 1.

1. **Painel único.** O `PainelMonacoWebView2` substitui o `TextBox` da aba Código. Árvore, Alt+1, Ctrl+P, Ctrl+G, Ctrl+L e Ctrl+F4 passam a operar sobre o `DocumentoEditavel`. Ctrl+F4 e a troca de arquivo pela árvore usam a mesma decisão de pendências da etapa 1. O `CodigoViewModel` deixa de manter `TextoDeCodigo` como fonte para cursor e busca.
2. **Breakpoints e pausa.** F9 marca pelas decorações do Monaco na margem, com anúncio e consulta por Ctrl+L. A linha pausada vira decoração com texto acessível. Pontos em linhas editadas ficam pendentes de revalidação; um trecho removido nunca move o ponto silenciosamente.
3. **Callbacks.** `AbrirNaLinhaAsync` e a parada da depuração não substituem documento modificado: posicionam o cursor se for o mesmo arquivo sem alterações, ou anunciam a divergência. Resultados de abertura, salvamento e foco conferem o ambiente e a identidade do documento, como no incremento 2 dos ajustes.
4. **Consistência com a JVM.** Guardar a impressão de cada fonte ao marcar breakpoints e ao conectar. Se a pausa ocorrer num arquivo salvo depois disso, avisar que a linha pode não corresponder ao código em execução. Build e ContextPath com alterações não salvas oferecem Salvar e continuar, Usar versão em disco ou Cancelar.
5. **Encerramento do experimento.** Remover a janela separada, ou mantê-la apenas como outra vista do mesmo documento, e remover a janela de comparação, o `TextBox` de referência e os exemplos fictícios.

### Decisões para alinhamento

1. Ordem e escopo dos incrementos 1 a 5 da etapa 1.
2. Codificação incerta e quebra mista: somente leitura na etapa 1 (recomendado) ou conversão explícita.
3. Entrada pela aba Código com Ctrl+Shift+E e botão (recomendado) ou menu próprio.
4. Etapa 1 sem bloqueio de edição durante a depuração, apenas com aviso ao salvar (recomendado), ou edição bloqueada com sessão ativa.
5. Correção do teste de Git com `GIT_CEILING_DIRECTORIES` neste trabalho (recomendado) ou em entrega própria.
6. Limitação aceita: sem recuperação de alterações após queda do aplicativo ou do processo do WebView2.

### Revisão

Toda entrega de código segue a skill `revisao-multi-ia`: GPT 6.2 Sol em médio antes de cada commit, com Gemini Neon antecipado no incremento 2 se houver dúvida sobre perda de dados ou concorrência. Este plano é documentação e não passou por revisão do Codex. Nenhum parecer substitui a escuta do usuário com NVDA.

### Resultados do incremento 2

Formato e gravação segura, sem interface, sobre a base `d811de7`. Nenhuma parte depende de WPF nem está registrada no DI; a integração vem no incremento 3.

- **Aplicação.** `FormatoDoArquivo` (codificação, quebra de linha e motivo de somente leitura), `ImpressaoDoConteudo` (tamanho e SHA-256), `ConteudoEmDisco` com o local físico do arquivo, `IArquivoDeTexto` e `SituacaoDoSalvamento`, `DocumentoEditavel` (versões salva e atual vindas do editor, salvamento em andamento, última falha e descrição do estado) e `EdicaoDeArquivos`. `CaminhoNoRepositorio` foi extraído de `ArquivosDeCodigo` sem mudar o comportamento do visualizador.
- **Infraestrutura.** `LeituraDeTexto` compartilhada pelo visualizador e pelo editor (limite de 4 MiB, binário, UTF-8 com e sem BOM, UTF-16 LE com BOM e decodificação estrita; UTF-32, BOM com bytes inválidos e Latin-1 abrem somente para leitura). `ArquivoDeTextoNoDisco` codifica e recusa caractere não representável, caractere nulo e excesso de tamanho; `GravacaoProtegida` faz a gravação em disco.
- **Gravação protegida.** O destino fica aberto sem compartilhamento de escrita da conferência até a substituição, o que bloqueia escritas externas no intervalo. A conferência usa tamanho e SHA-256 e não regrava conteúdo idêntico. O temporário é criado vazio na mesma pasta, sua pasta física é conferida e só então o texto é escrito com descarga em disco. `File.Replace` guarda uma cópia anterior, restaurada se o destino sumir na falha; após o sucesso, a identidade do arquivo conferido é verificada pelo handle. Se não for confirmada, a cópia é mantida e o usuário recebe o caminho dela, sem desfazimento automático. Resíduos que não puderem ser removidos são informados com o caminho físico.
- **Local físico.** A abertura registra o caminho final do arquivo (`GetFinalPathNameByHandle`) e recusa arquivos fisicamente fora da raiz física do repositório, com comparação que distingue maiúsculas. A gravação exige o mesmo local físico, inclusive na sobrescrita confirmada e na recriação; junção trocada depois da abertura resulta em “local alterado” e nada é gravado.
- **Validações.** Build sem avisos. Aplicação 270/270, Infraestrutura 151/151 e Editor 50/50. O teste de junção trocada para o irmão que difere só em maiúsculas usa uma pasta com distinção de maiúsculas e falha com a comparação anterior.
- **Revisão do Codex (GPT 6.2 Sol, médio).** Seis rodadas. A 1ª bloqueou por perda do original no `File.Replace`, corrida com edição externa, junção alterada, UTF-32, caractere nulo e classificação de existência. A 2ª, pelo desfazimento que podia apagar gravação concorrente, pela conferência da junção depois de escrever o temporário e pela verificação após o `Replace`. A 3ª, pela limpeza e pelo caminho da cópia baseados no caminho lógico. A 4ª, pela junção para diretório irmão em pasta com distinção de maiúsculas, na abertura; a 5ª, pelo mesmo caso na gravação. A 6ª aprovou com ressalva de cobertura, resolvida com o teste em pasta sensível a maiúsculas. Todos os achados foram procedentes e corrigidos. O Gemini Neon não foi acionado, porque cada rodada trouxe evidência nova e as correções convergiram.
- **Limites aceitos.** Os erros 1176 e 1177 do `ReplaceFileW`, a falha ao remover resíduos e uma troca de junção no intervalo entre a última conferência física e a chamada de `Replace` ou `Move` não têm teste automatizado. Não há recuperação após queda, como decidido. Nada disso foi exercitado pela interface nem ouvido com NVDA.

### Resultados do incremento 3

Janela separada de edição sobre a base `cea99dc`, com o Monaco em WebView2 e a gravação protegida do incremento 2.

- **Entrada.** Na aba Código, o botão Editar em janela separada e o atalho Ctrl+Shift+E abrem o arquivo exibido; sem arquivo, a janela abre a busca do Ctrl+P. Uma única janela por vez (`EditorEmJanela`), ligada ao repositório aberto; escolher o arquivo já aberto não o recarrega.
- **Janela.** Barra com Salvar (Ctrl+S), Abrir arquivo (Ctrl+P), Ir para linha (Ctrl+G), Consultar posição (Ctrl+L), modo de Tab (Ctrl+M), Buscar, Substituir, Desfazer, Refazer e Focar editor; campos Arquivo e estado, Modo de Tab e Último status; Alt+S volta à barra. F9, F5, Shift+F5, F6, F10, F11, Shift+F11 e Ctrl+J informam que a depuração funciona na janela principal. O editor recebe nome acessível com o nome do arquivo e ajuda com os atalhos. O foco vai ao texto quando o Monaco fica pronto, salvo se o usuário já tiver pressionado uma tecla ou saído do editor desde o início da abertura.
- **Ponte.** Novos tipos `documentoCarregado`, `textoAtual` (texto e versão por pedido, com prazo de 10 s), `marcarSalvo` e `bloquearEdicao`. Mensagens de documento exigem documento ativo e versão. Limite de mensagem ampliado para 32 MiB, acima do pior caso de escape JSON de um arquivo de 4 MiB.
- **Proteção contra perda.** Salvar, Descartar ou Cancelar ao fechar a janela, trocar de arquivo, fechar o repositório e sair do FADDA. A decisão bloqueia a edição no Monaco (readOnly temporário) antes de capturar o texto, volta a conferir depois de salvar e libera a edição ao cancelar, reabrindo a área de substituição e devolvendo o foco a ela quando possível. A troca de arquivo lê o próximo arquivo antes de decidir. Alteração externa oferece Sobrescrever (com segunda confirmação), Recarregar do disco (com confirmação e edição bloqueada até a carga) ou Cancelar. Arquivo removido só é recriado com confirmação e por `EdicaoDeArquivos.RecriarAsync`, que exige ausência (`ImpressaoDoConteudo.Ausente`) e recusa sobrescrever um arquivo que reapareceu. No fechamento do repositório, o editor é resolvido depois da confirmação de operações e depuração.
- **Depuração.** Sem bloqueio de edição; o primeiro salvamento de cada documento com breakpoint no arquivo ou depuração ativa no repositório acrescenta o aviso de que a aplicação continua com a versão compilada e de que os breakpoints podem não corresponder às linhas novas.
- **Validações.** Build sem avisos. Aplicação 270/270, Infraestrutura 153/153 e Editor 102/102 (ViewModel com disco real, ponte e criação da janela e do diálogo em STA). Versão de teste `artefatos\FADDA-editor-incremento3-janela-de-edicao` com o roteiro `docs/roteiros/editor-incremento3-janela-de-edicao.html`; o executável publicado iniciou sem falha. UI Automation pendente.
- **Escuta com NVDA (usuário, versão de teste do incremento 3).** O usuário editou um arquivo real na janela, ouviu as sugestões de texto do Monaco e aprovou a navegação. O retorno foi registrado aqui, sem preencher o roteiro passo a passo; os passos que não foram comentados, como conflito externo, recriação de arquivo removido, fechamento com pendências e arquivo grande, não têm resultado de escuta próprio.
- **Revisão do Codex (GPT 6.2 Sol, médio).** Onze rodadas, todos os achados procedentes e corrigidos. A 1ª bloqueou por descarte antes de cancelar o fechamento do repositório, corrida entre a verificação de pendências e a troca de arquivo e recriação que podia sobrescrever arquivo reaparecido; também apontou diálogo modal dentro do callback do WebView2, limite da ponte, busca tardia após o fechamento, anúncio duplo do modo de Tab e validação frouxa da ponte. A 2ª e a 3ª bloquearam por edições depois da última captura, na recarga após conflito e antes da confirmação de carga; a 4ª apontou reabertura do mesmo arquivo e área de substituição recolhida. Da 5ª à 10ª, só achados de foco (restauração do campo de substituição e foco pendente da inicialização). A 11ª não encontrou bloqueantes nem importantes. O Gemini Neon não foi acionado, porque cada rodada trouxe evidência nova e as correções convergiram.
- **Limites aceitos.** Se o usuário escolher Descartar ao fechar o repositório e o encerramento falhar depois (prazo ou gravação de configuração), o repositório continua aberto e as alterações descartadas não voltam. Texto aumentado no editor acima do limite da ponte não chega ao host: o salvamento informa após 10 s que nada foi gravado, e a troca ou o fechamento pedem decisão. A restauração de foco na substituição e o comportamento do readOnly temporário com NVDA não têm teste automatizado. O visualizador da aba Código só reflete o salvamento no incremento 4.

### Sugestões lidas e editor no modo aplicativo, no estilo do VS Code

Ajuste da janela de edição sobre a base `9e14cf2`, depois que o usuário pediu para replicar o comportamento acessível do VS Code.

- **Modo aplicativo.** A área do editor passou de `role="region"` para `role="application"`, como no VS Code, para o NVDA permanecer no modo de foco durante a edição.
- **Sugestões.** O `editor.js` acompanha a lista de sugestões do Monaco e envia à ponte `sugestaoFocada` (texto, detalhe, posição, total e se leva a instrução) e `sugestaoAceita`. O host anuncia pelo `AnuncioDeSugestao`: “Sugestão: println, 1 de 3. Tab aceita, setas percorrem, Escape fecha.” no primeiro item, “printf, 2 de 3” nos seguintes e “Sugestão aceita: println.” ao aceitar. O anúncio espera 150 ms e confere se o item ainda está em foco, evitando leituras antigas ao percorrer a lista depressa; texto e detalhe juntos são limitados a 200 caracteres.
- **Tab.** Com uma sugestão em foco, Tab aceita mesmo no modo em que Tab move o foco; sem lista, depois de Escape ou com “Sem sugestões”, Tab sai do editor. Shift+Tab sempre sai. Ctrl+Espaço abre as sugestões. A instrução falada cita só o Tab, porque o Enter nem sempre aceita. Bloquear a edição fecha a lista.
- **Ponte.** `sugestaoFocada` e `sugestaoAceita` exigem documento ativo e texto; a sugestão em foco exige posição entre 1 e o total.
- **Validações.** Build sem avisos. Aplicação 270/270, Infraestrutura 153/153 e Editor 115/115. A página do editor foi exercitada num navegador com a ponte simulada (anúncio, setas, Tab aceitando e Tab saindo sem lista), sem NVDA nem a janela real. Versão de teste `artefatos\FADDA-editor-sugestoes-estilo-vscode` com o roteiro `docs/roteiros/editor-sugestoes-estilo-vscode.html`. UI Automation pendente.
- **Escuta com NVDA (usuário).** A sugestão é lida corretamente e o Tab a aceita. Os demais passos do roteiro não foram comentados e não têm resultado de escuta próprio.
- **Revisão do Codex (GPT 6.2 Sol, médio).** Três rodadas. A 1ª bloqueou pelo Tab que saía do editor antes de a lista aparecer e não saía com a lista vazia (resolvido com o item em foco do próprio widget); também apontou anúncio antigo ao voltar depressa a um item, lista aberta durante o bloqueio da edição e limite aplicado a cada campo. A 2ª apontou que o Enter nem sempre aceita e que a repetição ignorava o detalhe; a 3ª, uma colisão na chave de repetição. Todos procedentes e corrigidos; sem bloqueantes na 3ª. O Gemini Neon não foi acionado.

### Etapa 2, incremento 1: editor e visualizador unificados na aba Código

Pedido do usuário sobre a base `3d51872`: tornar o editor e o visualizador uma coisa só. A janela separada de edição foi removida.

- **Aba Código.** O Monaco ocupa o lugar do visualizador, ao lado da árvore de arquivos. `EditorDeArquivoViewModel` passou a singleton e é a única fonte do documento; `PainelDeCodigo` implementa `ISuperficieDoEditor`. Sem arquivo, o editor informa como chegar à árvore (Alt+1) ou buscar um arquivo (Ctrl+P). Ctrl+Shift+E apenas leva o foco ao editor; Ctrl+F4 fecha o arquivo com Salvar, Descartar ou Cancelar e, durante uma abertura, descarta essa abertura.
- **Marcas de depuração.** Breakpoints e linha pausada viram decorações do Monaco na margem e só aparecem enquanto o texto está igual ao salvo. F9 e Ctrl+L levam a posição capturada no momento do atalho (documento, versão, linha e coluna); o F9 recusa o breakpoint com alterações não salvas.
- **Depuração.** Abrir um arquivo pela pausa ou pela pilha não mostra diálogos: confere o repositório, a geração da abertura e a versão, não recarrega o mesmo arquivo sem mudança e, com alterações pendentes, informa que o cursor não foi movido. O posicionamento só vale para o documento e a versão em que foi pedido.
- **Ponte.** Campos `Linhas` e `Focar`; atalhos Ctrl+F4, Ctrl+Shift+W, Ctrl+Shift+E e Alt+1. Atalhos reservados mantidos pressionados são ignorados.
- **Validações.** Build sem avisos. Aplicação 270/270, Infraestrutura 153/153 e Editor 137/137. Versão de teste `artefatos\FADDA-editor-unificado-aba-codigo` com o roteiro `docs/roteiros/editor-unificado-aba-codigo.html`. UI Automation pendente.
- **Escuta com NVDA (usuário, versão com as correções de Home e dos anúncios).** Passos 1 a 8, 10 e 11 do roteiro funcionaram: abrir pela árvore, trocar de aba e voltar sem perder o texto, editar e salvar, trocar de arquivo com alterações, Ctrl+F4, sair com Tab (aprovado como está), Ctrl+G e Ctrl+L, F9, sugestões e fechar o repositório e sair com alterações. O passo 9 (depuração) não foi concluído: o FADDA informou que não conseguiu conectar a 127.0.0.1:5005, e no momento da verificação nenhum processo escutava essa porta (o único Java em execução não tinha o agente JDWP). Falta repetir o passo com a aplicação iniciada com `-agentlib:jdwp`; até lá, a depuração com o editor unificado não tem resultado de escuta.
- **Revisão do Codex (GPT 6.2 Sol, médio).** Oito rodadas. Da 1ª à 7ª houve bloqueantes, todos corrigidos: pausa obsoleta substituindo o documento, F9 na linha errada, diálogo de descarte no fluxo de depuração, busca atravessando repositórios, posição e bloqueio pendentes antes do Monaco ficar pronto, recarga após alteração externa, Ctrl+F4 durante o fechamento do repositório e durante uma abertura, Ctrl+F4 mantido pressionado e Ctrl+G com total de linhas antigo. A 8ª não teve bloqueantes; os dois achados médios (Ctrl+G reentrante e total de linhas desatualizado após salvar) foram corrigidos sem nova rodada. O Gemini Neon não foi acionado.
- **Limite aceito.** Depois de salvar com linhas inseridas ou removidas, as marcas e o Ctrl+L usam os números de linha antigos até a revalidação do incremento 2; o primeiro salvamento avisa isso.
- **Correções após a primeira escuta.** O usuário relatou com NVDA que Home no editor trocava para a aba Build e que os anúncios de Ctrl+L, F5 e demais atalhos não eram falados com o foco no editor.
  - Home e End: a `TabControl` das abas tratava as duas teclas vindas do WebView2 como troca de aba e as consumia. `AbasDoRepositorio` só aplica esse comportamento com o foco no cabeçalho de uma aba (commit `1097a91`). O usuário confirmou Home, End, Ctrl+Home e Ctrl+End.
  - Anúncios: a notificação UIA da janela WPF não é falada com o foco no conteúdo do WebView2. A página ganhou a região `#anuncios` (`aria-live="assertive"`), e o `AnunciadorUia` envia a ela o anúncio quando o editor está com foco (aviso `focoAlterado` da página, zerado também quando o WPF leva o foco a outro controle) e a janela está ativa; caso contrário, usa a notificação UIA. As sugestões continuam pela notificação UIA, para não competir com a leitura nativa do Monaco. O usuário confirmou que os anúncios funcionam.
  - Revisão do Codex (GPT 6.2 Sol, médio): uma rodada para Home e End e duas para os anúncios, sem bloqueantes; os achados (teste de End sem efeito, foco desatualizado ao sair do editor e sugestões enfileiradas) foram corrigidos. Limite: logo depois de entrar no editor, o primeiro anúncio pode seguir pela notificação UIA até a página avisar o foco.

## Próximo incremento antes do Copilot: abertura e pesquisa de arquivos

Decisão do usuário em 7 de dezembro de 2026. Estado: planejado; implementar no editor integrado à aba Código, preservando o trabalho em andamento. Este incremento precede a implementação do chat/Copilot e substitui as propostas anteriores de Ctrl+P como comando de abertura. Os resultados históricos acima conservam o atalho da versão testada.

### Comportamento e critérios de aceite

1. Ctrl+O passa a acionar Abrir arquivo do repositório aberto. Atualizar o tratamento na janela WPF, no editor Monaco e na ponte, além dos rótulos, ajuda e roteiros. O comando não pode abrir o diálogo nativo do navegador/WebView2 nem executar duas vezes. Ctrl+P deixa de ser o atalho de abertura do FADDA; não atribuir a ele outra função neste incremento.
2. Manter a navegação pela árvore Arquivos do repositório já existente, com pastas e arquivos, expansão/recolhimento por setas e Enter para abrir. Alt+1 leva à árvore e Escape retorna ao editor. Reutilizar a árvore atual, sem criar uma segunda implementação.
3. Adicionar ao lado da árvore um botão visível com nome acessível Pesquisar arquivos. Ele abre a busca por nome ou caminho relativo já existente; não é a busca de conteúdo dentro do documento (Ctrl+F). Não depender apenas de um ícone ou tooltip.
4. Recomendação de implementação: Ctrl+O e o botão usam o mesmo fluxo existente de localizar e escolher arquivo do repositório. Esta decisão não amplia o acesso para arquivos externos nem exige um novo diálogo do sistema. Caso o usuário solicite futuramente um seletor de arquivos do Windows, tratar como decisão própria.
5. Botão acessível por Tab, acionável por Enter/Espaço. Ao abrir a pesquisa, foco no campo de busca; ao cancelar, restaurar o foco de origem. Ao confirmar arquivo, foco no editor e um anúncio de abertura. Árvore, seleção e arquivo exibido permanecem coerentes.
6. Abertura pela árvore, pelo atalho ou pelo botão compartilha a proteção Salvar, Descartar e Cancelar. Cancelar ou falhar ao salvar conserva o arquivo atual e o buffer. Reabrir o mesmo arquivo não descarta edições nem reinicia o histórico de desfazer.
7. Sem repositório aberto, não permitir abertura/pesquisa. Com repositório e sem arquivo aberto, os comandos continuam disponíveis. Busca sem resultados e falha de leitura têm mensagens claras. Resultado assíncrono de ambiente fechado ou substituído não abre arquivo nem move foco.
8. Preservar Ctrl+S, Ctrl+F4, sugestões, depuração e demais comandos não alterados por esta decisão. Confirmar que Ctrl+O funciona com foco na árvore, no botão e dentro do Monaco.

### Evidências necessárias

Testes dos comandos compartilhados e proteção contra perda de alterações; verificação de teclado/UI Automation de Ctrl+O e do botão; roteiro de NVDA para navegar na árvore, pesquisar, cancelar, abrir, salvar e trocar arquivo com pendências. Registrar cada resultado separadamente. Nenhuma validação nova foi executada ao registrar este planejamento.

### Evoluções Java após a navegação estrutural

Planejamento solicitado em 7 de dezembro de 2026. Reutilizar o worker e o índice Tree-sitter conforme o [estudo técnico](estudo-navegacao-declaracoes-java.md#reaproveitamento-para-java-e-depuração), sem transformar todas as evoluções em pré-requisito do chat.

| Entrega futura | Escopo e aceite principal |
|---|---|
| J1 — Estrutura acessível | Lista pesquisável de classes e métodos do arquivo e comando para anunciar classe/método sob o cursor. Preservar hierarquia, distinguir sobrecargas, anunciar resultados e restaurar foco ao cancelar. Reutilizar o índice da revisão atual. |
| J2 — Seleção e recolhimento | Selecionar método/bloco e ampliar seleção por estrutura; recolher/expandir regiões. A seleção não modifica texto; cópia/recorte usam os comandos existentes. Validar leitura, foco e expansão com NVDA. |
| J3 — Orientação dos breakpoints | Analisar comentários, imports e package no contexto completo; testar linhas mistas, fonte incompleto, worker indisponível e divergência buffer/disco/JVM. Somente JDI confirma ponto ativo e linha executável. Não reposicionar pontos silenciosamente após edição. |
| J4 — Contexto estrutural do Copilot | Oferecer método/classe atual como trecho selecionável, integrado a C2 do chat. Mostrar o que será enviado e validar a revisão do buffer; não transmitir automaticamente. |
| J5 — Navegação semântica Java | Homologar servidor de linguagem, com Eclipse JDT LS como candidato, começando por Ir para implementações (Ctrl+Alt+B). Definições, usos e renomeação segura são expansões posteriores com aceite próprio. |

J1 depende do índice homologado de Alt+Up/Down; J2 e J3 são incrementos separados sobre essa base; J4 depende também de C2; J5 exige estudo de integração e homologação do servidor. Não instalar dependências globais nem exigir administrador como caminho padrão. Preservar o JDK do projeto e do debug; eventual runtime do servidor deve ser isolado. Validar distribuição com conta sem privilégios e respeitar políticas corporativas.

#### Ctrl+Alt+B — Ir para implementações

O [keymap Windows do IntelliJ](https://www.jetbrains.com/help/idea/reference-keymap-win-default.html) atribui Ctrl+Alt+B a Go to Implementation(s). A [navegação oficial](https://www.jetbrains.com/help/idea/navigating-through-the-source-code.html) prevê seleção quando existem várias implementações. Registrar como entrega J5 futura: **Tree-sitter sozinho não resolve implementações com tipos, herança e dependências**, portanto este atalho não integra o aceite imediato de Alt+Up/Down.

Critérios para J5:

1. Com foco no código Java, Ctrl+Alt+B e comando visível equivalente consultam implementações do símbolo sob o cursor por provedor semântico, sem busca aproximada por nome apresentada como resolução correta. Mapear para a capacidade LSP `textDocument/implementation` quando anunciada pelo servidor homologado.
2. Um destino abre o arquivo e posiciona no símbolo. Vários destinos abrem lista acessível com assinatura, tipo, caminho e módulo quando disponível; Enter navega e Escape cancela restaurando foco e posição. Nenhum destino conserva o cursor e informa o resultado.
3. Diferenciar ausência de implementações, indexação em andamento, servidor indisponível e capacidade não suportada. Não substituir silenciosamente a consulta por pesquisa textual.
4. Sincronizar documentos não salvos com o servidor. Validar repositório, documento, revisão e pedido antes de aplicar respostas; cancelar consultas obsoletas. Troca de arquivo respeita Salvar/Descartar/Cancelar e nunca perde texto.
5. Testar interface com uma e várias implementações, método abstrato, sobrescrita herdada, sobrecargas, nomes iguais em pacotes diferentes, projetos multimódulo e dependências sem fonte disponível. Não prometer abrir fontes de bibliotecas sem política e suporte homologados.
6. Validar conflito de atalhos WPF/Monaco, execução única e operação completa com teclado/NVDA. Navegar não altera o arquivo nem o histórico de desfazer; o resultado não pretende identificar qual implementação está executando na JVM.

Estado de J1–J5: planejado; sem implementação ou validação de NVDA nesta atualização. A decisão não antecipa a instalação de JDT LS nem amplia o incremento imediato.

### Ordem atual

Atualização em 8 de dezembro de 2026: Ctrl+O, árvore/pesquisa e Alt+Up/Down foram integrados no commit `bbeb544`; o aceite no WebView2 real e com NVDA continua pendente. Para a frente da worktree alternativa, o próximo incremento escolhido é **J1 — Estrutura acessível do arquivo Java**, detalhado abaixo. Essa escolha não amplia automaticamente o escopo da outra frente conduzida pelo Claude nem torna J2–J5 pré-requisitos do chat.

#### Próxima entrega da frente alternativa: J1 — Estrutura acessível

Objetivo: encontrar diretamente uma classe, construtor ou método do arquivo aberto e consultar o contexto estrutural do cursor, aproveitando a análise que já sustenta Alt+Up/Down. Não adicionar outro parser, servidor Java, serviço de IA ou instalação global.

Critérios de aceite:

1. Oferecer comando visível **Estrutura do arquivo**, com Ctrl+F12 proposto como atalho. Conferir conflitos WPF/Monaco e teclado/NVDA antes de fechar o atalho; a ação visível permanece acessível por teclado.
2. Abrir uma lista pesquisável de declarações do arquivo Java atual, com nome, tipo, linha e hierarquia de tipos aninhados. Distinguir métodos sobrecarregados pela assinatura; extrair os parâmetros da árvore existente, sem regex ou resolução semântica de tipos. Não anunciar assinatura como nome de tipo resolvido.
3. Ao abrir, colocar foco na pesquisa e selecionar a declaração que contém o cursor quando disponível. Enter navega para o identificador escolhido e devolve o foco ao código; Escape fecha e restaura a posição e seleção originais, sem alterar conteúdo ou histórico de desfazer. Percorrer os resultados não move o cursor do editor.
4. Complementar a consulta de posição existente (Ctrl+L) com a classe e o método/construtor que contêm o cursor. Preservar linha, coluna, estado e breakpoint já informados, em um único anúncio. Fora de método, informar somente o contexto reconhecido; em análise indisponível, manter a consulta de posição funcionando.
5. Reutilizar worker, gramática e dados da revisão atual. Resultados e comandos devem conferir documento, geração e revisão; editar, trocar ou fechar o documento invalida resultados antigos. Não criar uma segunda indexação independente do mesmo buffer.
6. Informar busca sem resultados, linguagem não suportada, análise em andamento e recuperação parcial. O limite atual do provider de símbolos não pode ocultar métodos silenciosamente: indicar truncamento e permitir pesquisa sobre o índice completo no worker, com apresentação limitada dos resultados.
7. Validar classes aninhadas, sobrecargas, construtores, interfaces, records, erro sintático parcial, Unicode, arquivo grande e resposta tardia. Testar teclado e NVDA separadamente dos testes automatizados, inclusive retorno de foco e leitura dos itens.

Preparação: partir de `bbeb544` ou sucessor integrado na principal. A worktree alternativa antiga ainda contém o trabalho anterior; não executar nela a próxima entrega sem reconciliar esse conteúdo com o commit integrado. Preservar alterações existentes e isolar a próxima feature. A homologação pendente de Ctrl+O/Alt+Up/Down deve ser concluída antes de declarar J1 aceito; a implementação de J1 pode avançar isoladamente.

Fora desta entrega: seleção estrutural/recolhimento (J2), mudanças no debug (J3), chat (J4/C) e Ctrl+Alt+B com resolução semântica (J5). Estado de J1: implementado e revisado na worktree isolada; aceite de interface pendente.

#### Execução de J1 na worktree alternativa

Em 8 de dezembro de 2026, a implementação foi iniciada na branch `feature/estrutura-java-acessivel`, worktree `C:\Users\guilh\AppData\Local\Temp\fadda-worktrees\estrutura-java-acessivel`, baseada em `bbeb544`. As alterações em andamento na worktree principal foram preservadas. Não houve commit, integração nem publicação desta entrega.

Implementação: comando visível Estrutura do arquivo e Ctrl+F12; diálogo WPF com pesquisa, assinaturas sintáticas e hierarquia; busca sobre o índice Java inteiro no worker com até 200 itens apresentados e seleção da declaração contendo o cursor; navegação confirmada sem editar o buffer; Ctrl+L com contexto estrutural opcional e consulta básica preservada. Documento, geração, revisão e pedido delimitam respostas assíncronas. Não adiciona parser, serviço Java, instalação global ou privilégio administrativo.

A primeira validação passou em 192 testes do editor e 303 da aplicação (495 no total), com compilação dos projetos envolvidos. Os testes exercitam tipos aninhados, sobrecargas, construtores, interface, record, Unicode, erro parcial, pesquisa além do item 5000, respostas obsoletas, substituição/cancelamento de consultas e nome acessível de item WPF. `node --check` passou para o editor e worker; `git diff --check` não apontou erro. Isso não equivale a teste completo de UI Automation no WebView2 nem a escuta com NVDA.

O checkout limpo expôs conversão automática de finais de linha dos arquivos distribuídos do Tree-sitter pelo Git. A regra `.gitattributes` preserva seus bytes; JavaScript e licenças foram conferidos byte a byte contra `HEAD` e pelos hashes oficiais registrados no manifesto. Não houve atualização de dependência nem edição do conteúdo distribuído.

Revisões desta entrega:

- **Codex, GPT 6.2 Sol, médio**, agente `revisao_estrutura_java`: iniciou a revisão somente leitura e atingiu o limite de uso antes do parecer final. A primeira tentativa ficou pendente, sem aprovação e sem consumo/custo disponibilizado. O mesmo agente retomou posteriormente a revisão, conforme as rodadas abaixo.
- **Claude, `claude-opus-5-5`, médio**, sessão `c47c486f-152f-4644-8a20-6bfa2c3b3727`: revisão complementar somente leitura, com Read/Glob/Grep e sem execução, edição ou delegação. Apontou ajustes de Ctrl+L com foco na busca, fala transitória da pesquisa, Enter durante consulta, explicação do recorte de resultados, retorno de foco em falha, mensagem de nova tentativa, tamanho/comentários das assinaturas, ajuda e testes. Correções delimitadas executadas pelo Claude; build sem erros/avisos, 202 testes do editor e 303 da aplicação aprovados (505). Sessão de correção `08b911db-1f33-451c-9c4a-f3470ef27199`, mesmo modelo e esforço, custo de tabela reportado de US$ 2,4635908. A conferência posterior confirmou UTF-8 válido, integridade dos assets e diff sem erro. A sugestão de ignorar acentos não foi incorporada: J1 exige suporte a Unicode, não mudança da semântica de busca. O custo de tabela reportado pela ferramenta foi US$ 1,8014376, sem equivaler a uma cobrança confirmada da assinatura.

O Sol médio conseguiu retomar e concluir a revisão após o bloqueio inicial. Apontou três achados reproduzidos: retorno de foco já agendado podia atingir outra carga/documento (P2); assinaturas anotadas extensas repetidas na hierarquia podiam exceder os 32 MiB da ponte, mesmo com 200 resultados (P2); corte UTF-16 do contexto podia separar um emoji e fazer o JSON de Ctrl+L ser rejeitado (P3). Correções executadas pelo Claude (`claude-opus-5-5`, médio, sessão `c12b0af8-4ca6-4d19-b70b-f5f5cf361a79`, custo de tabela reportado US$ 2,6660456): vínculo de carga até o Dispatcher, inicialização e mensagem JavaScript; representação limitada antes de atravessar a ponte, mantendo pesquisa completa; cortes seguros de pares UTF-16. Build com zero erros/avisos, 214 testes do editor e 303 da aplicação aprovados (517).

O mesmo Sol confirmou corrigidos os três cenários. No reproducer Java de 199.409 bytes, mediu 59.946 bytes no JSON dos itens e confirmou busca por termo além do corte. Restou P3: abreviação só por prefixo ocultava o parâmetro final diferente de duas sobrecargas longas. O Claude ajustou a assinatura exibida para preservar início e fim, com teste de regressão das sobrecargas e dos dois pontos de corte Unicode. Os 214 testes do editor passaram novamente; a aplicação permaneceu em 303 aprovados, pois o ajuste final não alterou C#. A sessão de correção continuou a mesma; custo de tabela acumulado reportado de US$ 2,9603518 (inclui os US$ 2,6660456 anteriores, não somar novamente). A lista continua sendo uma representação abreviada: diferenças exclusivamente no trecho omitido exigem filtro específico ou consulta na linha do código. Não há resolução semântica nem promessa de exibir integralmente assinaturas arbitrariamente extensas.

A conferência final do mesmo **GPT 6.2 Sol, médio**, confirmou as sobrecargas `String tipo`/`int tipo`, a busca por termos omitidos e 351 posições de caractere suplementar com abreviação válida em UTF-16 e até 200 unidades. O JSON dos 200 itens do reproducer ficou em 59.949 bytes após o corte central. Sem novos achados no ajuste; os achados procedentes desta rodada foram corrigidos e rechecados. Consumo/custo do subagente não disponibilizado.

**Estado final da implementação:** J1 implementado e revisado, com build sem avisos/erros e 517 testes pertinentes aprovados (214 editor + 303 aplicação). Testes automatizados não substituem o aceite do usuário: WebView2 real, percurso por teclado e escuta com NVDA continuam pendentes, assim como medição de desempenho em hierarquias sintáticas extensas. A representação de assinaturas muito longas é abreviada; filtro completo e linha permanecem disponíveis. Sem commit, integração, push ou substituição de publicação. Conforme `AGENTS.md`, o commit da interface aguarda a escuta do usuário.

Roteiro manual pendente:

1. Em Java com métodos sobrecarregados e tipos aninhados, abrir Estrutura pelo botão e Ctrl+F12. Conferir foco inicial na pesquisa e nome/tipo/assinatura/linha/hierarquia dos itens com NVDA.
2. Pesquisar por teclado, usar seta para baixo, Enter e Escape; conferir retorno ao editor, seleção preservada ao cancelar, identificador correto ao confirmar e ausência de edição/operação de desfazer.
3. Digitar e pressionar Enter antes do resultado; conferir retorno acessível sem navegar para item antigo. Em arquivo grande, buscar declaração posterior ao item 5000 e conferir a explicação do recorte.
4. Consultar Ctrl+L no corpo de método, fora dele, na busca interna do Monaco e sem análise Java disponível. Conferir anúncio único, preservando linha/coluna/breakpoint/estado e sem contexto obsoleto.
5. Trocar/fechar documento ou repositório e invalidar consulta durante análise; não aceitar salto, fala ou foco de resultado antigo. Conferir sintaxe parcial, nenhum resultado e arquivo não Java.
6. Repetir Ctrl+O e Alt+Up/Down no WebView2 real e concluir a homologação pendente da base antes do aceite de J1.

**Migração para a worktree principal — 8 de dezembro de 2026.** A pedido do usuário, as mudanças de J1 foram trazidas para a branch `feature/ajustes-versao-inicial`, sobre `c013233` (suporte a Gradle e revisões de reserva). O código entrou por mesclagem de três vias sem conflito; o `MainWindow.xaml` reúne o texto de ajuda do Gradle e as mudanças de J1. A worktree antiga `feature/navegacao-codigo-java` não tinha nada além do já integrado em `bbeb544`. Na principal: build sem avisos, Aplicação 307/307, Editor 214/214 e Infraestrutura 153/153. Publicado em `artefatos\FADDA` como `c013233-estrutura-java`, com o roteiro `docs/roteiros/estrutura-java.html`. Escuta com NVDA pendente; sem commit.

### Complemento do mesmo incremento: navegação entre declarações

Solicitação do usuário em 7 de dezembro de 2026: facilitar a leitura do código com atalhos semelhantes aos do IntelliJ, logo após o ajuste de abertura de arquivos e antes do Copilot. Estado: planejado, sem alteração funcional nesta especificação.

Referência: no keymap Windows do IntelliJ, Alt+Up corresponde a Previous Method e Alt+Down a Next Method. Ir à declaração de um símbolo usado no código é outra operação; este incremento trata de percorrer declarações do arquivo atual. [Keymap oficial](https://www.jetbrains.com/help/idea/reference-keymap-win-default.html), [navegação no fonte](https://www.jetbrains.com/help/idea/navigating-through-the-source-code.html).

#### Escopo e critérios de aceite

1. Alt+Seta para baixo: ir à próxima declaração reconhecida no arquivo aberto. Alt+Seta para cima: ir à declaração anterior. Proposta inicial para Java: métodos e construtores; incluir declarações de tipos (classes, interfaces, enums e records), inclusive tipos aninhados. Não incluir variáveis locais ou cada uso de um símbolo. Essa inclusão de tipos amplia a referência de métodos do IntelliJ e deve aparecer claramente na ajuda.
2. Usar ordem de posição no documento, sem circular do fim para o início. Posicionar no nome da declaração. Se o cursor estiver dentro de um método, Alt+Up alcança o início desse método; repetindo no ponto alcançado, vai à declaração precedente. Alt+Down procura o próximo ponto estritamente posterior. No limite, anunciar que não há declaração anterior/próxima e conservar o cursor.
3. Navegar sobre o buffer atual, inclusive alterações não salvas. Não salvar, recarregar o arquivo, alterar texto, marcar documento como modificado ou criar operação de desfazer ao navegar. Preservar histórico de edição; a seleção pode ser desfeita apenas para posicionar o cursor no destino.
4. O foco permanece no editor. Anunciar uma vez tipo, nome e linha, por exemplo: “Método calcularTotal, linha 48”. Não ler automaticamente o corpo inteiro. Permitir leitura normal por caractere, palavra e linha após o salto.
5. Tratar conflitos com os comandos do Monaco: Alt+Up/Down não podem mover linhas, alterar o arquivo nem disparar comandos duplicados no host. Mapear explicitamente os novos atalhos com foco no texto; preservar as setas dos controles nativos, árvore, listas e campos fora do editor. Não remapear Alt+Left/Right neste incremento.
6. Disponibilizar comandos equivalentes Próxima declaração e Declaração anterior na interface/menu acessível e atualizar a ajuda. Sem arquivo ou sem suporte estrutural para a linguagem, explicar a indisponibilidade, sem executar outro comando como alternativa silenciosa.
7. Uma análise assíncrona só pode mover o cursor se documento, revisão do buffer e pedido de navegação ainda forem válidos. Ao trocar de arquivo, fechar repositório ou editar durante a análise, descartar resultado obsoleto. Pedidos rápidos não podem gerar saltos ou anúncios atrasados fora de ordem.

#### Implementação recomendada e limite técnico

Reutilizar um provedor de símbolos do Monaco quando realmente disponível. Na inspeção local, o módulo Java empacotado oferece regras de linguagem/tokenização e não foi encontrado registro de provedor de símbolos no editor.js. Não presumir que coloração ou sugestões de palavras entreguem estrutura Java. O Monaco separa providers das funções básicas do editor; usar APIs públicas da versão fixada. [Documentação oficial do Monaco](https://github.com/microsoft/monaco-editor#providers).

Decisão técnica após pesquisa e ensaio em 7/12/2026: usar web-tree-sitter 0.27.2 e tree-sitter-java 0.23.5 em WASM local, dentro de Web Worker, com extração estrutural do buffer e revisão validada. O [estudo técnico e resultados](estudo-navegacao-declaracoes-java.md) compara alternativas, registra o ensaio e define a integração e os critérios para homologar no WebView2. O Claude deve partir dessa escolha, não reiniciar a seleção de parser sem evidência de impedimento. Não inventar um parser por expressões regulares para declarar equivalência ao IntelliJ. Não introduzir servidor de linguagem completo ou indexação de todo o projeto apenas para este incremento sem justificar a necessidade.

Navegação semântica para a declaração de um uso em outro arquivo, referências, hierarquia e refatoração ficam fora deste incremento. A entrega local não deve ser apresentada como resolução semântica Java completa. Se a dependência estrutural exigir trabalho maior, dividir em subentregas dentro deste escopo e registrar o bloqueio, sem substituir a funcionalidade por saltos de linha aproximados.

#### Validação

Testar métodos com anotação e assinatura multilinha, construtores, sobrecargas, métodos de interface, tipos aninhados, records, comentários e strings com texto parecido com declaração, lambdas e arquivo temporariamente incompleto. Conferir buffer não salvo, limites do documento, troca de arquivo durante análise e pressionamentos rápidos. Comparar conteúdo e estado modificado antes/depois de Alt+Up/Down para impedir regressão de mover linhas. Verificar com teclado/UI Automation e registrar separadamente a escuta NVDA do nome, tipo e linha. Nenhuma dessas verificações foi executada nesta etapa documental.

A ordem do incremento passa a ser: Ctrl+O → árvore e botão Pesquisar arquivos → navegação estrutural com Alt+Up/Down → revisão e aceite com NVDA → Copilot.


### Correções da revisão na worktree de navegação — 7 de dezembro de 2026

Entrega em andamento na branch `feature/navegacao-codigo-java`, baseada agora em `3164733`. Os commits `5851d8b` e `3164733` da branch de origem foram incorporados por fast-forward com reaplicação das alterações locais, sem conflitos. As mudanças não commitadas do checkout principal não foram incorporadas nem modificadas.

- Corrigidos os testes que impediam a compilação: sequência de chaves na string C# interpolada e import dos tipos de diálogo. Corrigidos também dois cenários inválidos: emoji passou para comentário Java, preservando a verificação de offsets UTF-16, e a confirmação de carga do editor simulado passou a usar a instância correta.
- Respostas de navegação conferem a posição original também para comandos dos botões. Mudanças de cursor, conteúdo e saída de foco cancelam pedidos pendentes. A interação WPF cancela o pedido de foco correspondente; o cancelamento carrega seu identificador para não invalidar um novo atalho.
- O envio ao worker mantém uma mensagem em execução e somente o pedido pendente mais recente por ação. A confirmação de término libera o próximo envio; consultas de símbolos substituídas são concluídas vazias. Sincronizações durante análise são agrupadas e há prazo para reiniciar worker sem resposta. O parser conserva fallback para snapshot quando a sequência incremental não corresponde à árvore.
- Regressões executam a lógica JavaScript real em ambiente Node simulado: cem sincronizações deixam apenas a mais recente pendente; consulta de símbolos substituída é cancelada; resposta de botão após mudança de posição não salta nem foca; cancelamento impede salto; resposta vigente ainda navega. Esses testes não substituem WebView2 real.
- Validação: `dotnet test tests/AuxiliarDesenvolvimento.Editor.Tests --nologo -v minimal`, 183 aprovados; `dotnet test tests/AuxiliarDesenvolvimento.Aplicacao.Tests --nologo -v minimal`, 316 aprovados. O build do aplicativo foi executado como dependência dos testes. `node --check` no editor e `git diff --check` sem erros. Diff revisto quanto a cancelamento, preservação de texto e controle da fila.
- Pendentes: homologação da publicação no WebView2, UI Automation e escuta com NVDA do roteiro `docs/roteiros/abertura-pesquisa-e-declaracoes-java.html`, incluindo botão seguido de mudança de foco e navegação durante análise de arquivo grande. Não houve publicação, commit ou push nesta correção. A revisão independente exigida antes do commit permanece a executar sobre o diff final.


### Correções após o parecer do Claude — 8 de dezembro de 2026

Na revisão via Claude CLI solicitada pelo usuário, o modelo informado pela ferramenta foi `claude-opus-5-5` (configuração herdada; esforço não informado no resultado). A primeira rodada identificou perda de sincronização ao substituir pedidos na fila e risco de foco solicitado pelo JavaScript antes da validação WPF. O Codex corrigiu os achados e solicitou rechecagem somente leitura ao mesmo CLI. A rechecagem não encontrou bloqueantes no diff examinado; confirmou a recuperação com uma tentativa e a transferência do pacote, além de apontar ajustes menores.

Correções finais:

- Pedidos substituídos da mesma revisão preservam a sincronização embutida e a posição na fila, evitando que uma consulta dependente ultrapasse o pacote necessário.
- Navegação com índice desatualizado ou falha de análise invalida o cache e tenta uma vez com snapshot. Uma segunda falha retorna indisponibilidade ao host. Consultas de símbolos distinguem falha de resultado vazio e invalidam o cache quando necessário.
- O JavaScript não solicita foco ao concluir navegação. O WPF exige origem do pedido, documento e identificador vigentes antes de usar o fluxo de foco cancelável. Cancelamentos antigos não afetam pedidos novos ou atalhos.
- O prazo conta apenas durante o processamento da mensagem enviada. Eventos de workers encerrados são ignorados. Falha do worker interrompe recriações automáticas até navegação explícita ou troca de documento. A carga de documento limpa pedidos pendentes antigos; respostas de análise de outro documento não contaminam o novo.
- O protocolo aceita nomes longos de declarações; o anúncio continua limitado a 200 caracteres. O limite global de tamanho da mensagem continua vigente.
- A hipótese de id vazio antes da primeira carga foi conferida no fluxo integrado: `PainelDeCodigo.Conectar` define a superfície, que chama `Esvaziar` e prepara a carga com id `sem-arquivo`. Não foi demonstrada falha nesse fluxo; homologação no WebView2 continua pendente.

Evidências: 184 testes do editor aprovados na execução final, incluindo o caso de nome longo e regressões da ordem da fila, transferência de snapshot, recuperação limitada, cancelamento por origem/id, worker antigo e timeout. Comando: `dotnet test tests/AuxiliarDesenvolvimento.Editor.Tests --nologo -v minimal -- RunConfiguration.MaxCpuCount=1 xUnit.ParallelizeTestCollections=false`. Antes disso uma execução WPF atingiu timeout e manteve a DLL aberta; uma tentativa sobreposta de build falhou por bloqueio do arquivo. A execução presa foi encerrada, e a repetição isolada acima passou. Não tratar as tentativas interrompidas como aprovadas. Build do aplicativo executado como dependência dos testes; sintaxe JavaScript e `git diff --check` conferidos.

A correção da posição na fila, a aceitação de nomes longos e o teste de timeout foram feitos após a rechecagem do Claude e revisados localmente pelo Codex; não atribuir ao Claude aprovação desse delta posterior. O parecer complementar é evidência de revisão dos bloqueios anteriores, não aceite com NVDA nem autorização para commit. UI Automation no WebView2 real, foco após Tab/clique e escuta com NVDA do roteiro permanecem pendentes. Sem publicação, commit ou push nesta rodada.


### Integração e commit unificado — 8 de dezembro de 2026

Por solicitação explícita do usuário, a entrega da worktree `feature/navegacao-codigo-java` foi integrada à worktree principal, na branch `feature/ajustes-versao-inicial`, e unificada com a revisão D6 dos logs: remoção do histórico externo e do seletor de pasta, preservando o último log no repositório. O teste de navegação usa agora o construtor de cadastro com três argumentos, coerente com essa entrega. O pedido explícito de registrar as duas entregas não é evidência de escuta com NVDA.

Revisão final independente do Codex, GPT 6.2 Sol em esforço médio, sobre o índice combinado: corrigida uma corrida no callback WPF entre resultados de atalhos e pedidos de botões, com teste de regressão; corrigido o lockfile npm desatualizado. Na rechecagem, sem achados funcionais pendentes. Respostas de botão canceladas ou obsoletas são recusadas antes de posição, foco e anúncio; resultados de atalhos não consomem pendências de botões.

Validação na worktree principal: Aplicação 303/303; Editor 185/185 (coleções sequenciais); Infraestrutura 152/152. A primeira execução da infraestrutura falhou em 21 testes do atualizador porque o Windows PowerShell filho não encontrava `Get-FileHash`. O cenário foi reproduzido com arquivos fictícios; a repetição passou ao prefixar os diretórios de módulos do Windows PowerShell em `PSModulePath` somente no processo de teste. Nenhuma configuração permanente da máquina nem código do atualizador foi alterado.

`npm ci --ignore-scripts --no-audit --no-fund` passou em diretório temporário limpo usando os manifestos atualizados. O build do aplicativo foi executado pelos testes. O diff próprio não apresenta erros de whitespace; foi preservado um espaço final no arquivo oficial `web-tree-sitter.js`, cujo hash coincide com o manifesto. Não modificar conteúdo de terceiros só para normalizar formatação.

O commit reúne código, dependências locais, testes, documentação e roteiros das duas entregas. O rascunho antigo `mk.txt`, que ainda descreve Ctrl+P e visualizador somente leitura, fica fora. Publicação, push, UI Automation no WebView2 e aceite com NVDA não fazem parte deste registro e continuam pendentes quando aplicáveis.
