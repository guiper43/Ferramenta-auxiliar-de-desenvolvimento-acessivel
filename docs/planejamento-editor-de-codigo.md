# Planejamento do editor de código acessível

Estudo e proposta de implementação registrados em 5 de dezembro de 2026, a pedido do usuário. Estado atualizado em 6 de dezembro de 2026: componentes do experimento E0 migrados para os projetos principais; integração funcional e validação com NVDA pendentes. Consulte o [registro da migração e revisão](prototipo-editor-acessivel.md). O Claude implementará; o Codex acompanha especificação e revisão. Não confundir este editor com a escolha de um ContextPath existente: são entregas independentes.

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
