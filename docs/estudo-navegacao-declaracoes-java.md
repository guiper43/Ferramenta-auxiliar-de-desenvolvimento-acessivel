# FADDA — Escolha técnica para navegação entre declarações Java

Pesquisa e ensaio em 7 de dezembro de 2026. Escopo: decidir como implementar Alt+Up/Down no arquivo atual, dentro do incremento Ctrl+O/árvore/pesquisa, antes do Copilot. Não houve alteração de código de produção, dependências do projeto, autenticação ou execução de código do usuário.

## Recomendação

Usar **web-tree-sitter 0.27.2 + tree-sitter-java 0.23.5**, com os módulos WebAssembly oficiais empacotados localmente, em um **Web Worker do editor Monaco**. São versões candidatas verificadas nesta pesquisa e executadas juntas no ensaio; homologar WebView2 e distribuição antes da entrega. Não usar `latest` no projeto.

A recomendação é específica para navegação estrutural no buffer Java. Não é uma escolha de servidor de linguagem para toda a IDE. O Tree-sitter produz a estrutura necessária sem consultar Maven/Gradle, resolver classpath, chamar IA ou executar o fonte. A análise permanece junto do buffer, sem enviar todo o arquivo à ponte C# a cada tecla.

## Alternativas comparadas

| Alternativa | Vantagens | Custo para este incremento | Decisão |
|---|---|---|---|
| Tree-sitter Java em WASM | Estrutura sintática local, recuperação de erros, análise incremental; roda no ambiente web do editor | Empacotar runtime/gramática, worker e sincronização de revisões | **Escolhida para implementação**, apoiada pelo ensaio abaixo |
| JavaParser em processo Java | AST Java consolidada; recuperação de erros documentada | Nova dependência Java e protocolo de análise do buffer; sem reaproveitamento incremental demonstrado neste estudo | Alternativa se WASM falhar no ambiente corporativo; não acoplar à conexão de debug |
| JavacTask.parse do JDK | API do compilador já disponível com JDK; devolve árvores | Serviço Java, envio do buffer e análise por tarefa; versão da sintaxe ligada ao JDK | Alternativa sem nova biblioteca, mas com maior integração de processos |
| Eclipse JDT Language Server | Símbolos e navegação semântica, diagnósticos, Maven/Gradle e outras funções | Servidor LSP, projeto/workspace, sincronização de documentos e runtime adicional | Reservar para futura navegação entre arquivos e inteligência Java |
| Regex/coloração Monarch | Pouca infraestrutura aparente | Falsos positivos em comentários, strings, assinaturas e Java incompleto | Rejeitada como base da navegação |

Tree-sitter é voltado à atualização incremental de árvores durante edição. JavaParser documenta recuperação, mas isso não garante recuperação de toda forma de fonte incompleto. JDT LS declara, na documentação atual consultada, Java 25 mínimo para executar o servidor; o auxiliar atual do FADDA compila para Java 21. Essa exigência precisa ser revalidada na versão escolhida, e não alterada globalmente só para navegar entre métodos. JavacTask distingue parse de análise e geração: uma alternativa por javac não precisaria compilar/executar o projeto. [Tree-sitter](https://tree-sitter.github.io/tree-sitter/), [JavaParser](https://javaparser.org/parse-error-recovery/), [JDT LS](https://github.com/eclipse-jdtls/eclipse.jdt.ls), [JavacTask JDK 21](https://docs.oracle.com/en/java/javase/21/docs/api/jdk.compiler/com/sun/source/util/JavacTask.html).

## Pacotes, origem e distribuição

Foram consultados os metadados oficiais npm de [web-tree-sitter](https://registry.npmjs.org/web-tree-sitter/0.27.2) e [tree-sitter-java](https://registry.npmjs.org/tree-sitter-java/0.23.5). Ambos informam licença MIT e repositórios da organização tree-sitter. Os dois tarballs foram baixados em diretório temporário e seus SHA-512 conferidos contra `dist.integrity`. Isso confirma correspondência ao registro, não constitui auditoria de segurança completa.

O tarball Java **já contém `tree-sitter-java.wasm`**. Portanto, para essa versão, não é necessário instalar compilador C/Emscripten nem executar `node-gyp-build` na máquina do usuário. O pacote declara um script install nativo; a preparação deve usar instalação com scripts desabilitados e copiar somente os recursos web necessários. [Binding web oficial](https://github.com/tree-sitter/tree-sitter/blob/master/lib/binding_web/README.md), [gramática Java](https://github.com/tree-sitter/tree-sitter-java).

Tamanhos observados no ensaio: runtime WASM 210.688 bytes; gramática WASM 414.641 bytes; loader CommonJS usado no teste Node 167.510 bytes. O total desses três é 792.839 bytes, sem licenças. Isso **não é medição do pacote final WebView2**: nele deve ser escolhido o loader web/ESM apropriado, não copiado o CJS do ensaio. Sem CDN, download em tempo de uso ou cópia de todo node_modules.

Empacotar sob wwwroot com licenças, versões e hashes; validar que o fluxo de publicação inclui JS, os dois WASM e o worker. Testar carregamento offline pela origem virtual existente, MIME e CSP. Não abrir rede nem desabilitar a CSP para viabilizar o carregamento; verificar as exigências WebAssembly da versão WebView2 usada. Node e ferramentas de build não serão requisitos do usuário final.

## Ensaio executado e seus limites

Ambiente: Windows, Node v24.22.3, loader oficial web-tree-sitter em Node, gramática WASM do pacote oficial. Sem npm install, sem scripts lifecycle e sem alteração no repositório. O ensaio usa Parser.init, Language.load, Parser.parse e extração dos campos name dos nós declarativos; valida nomes e posições com assertions.

| Caso sintético | Resultado observado |
|---|---|
| Classe, construtor e dois métodos sobrecarregados | Quatro declarações encontradas na ordem esperada |
| Anotação e assinatura multilinha; falsa declaração em string e comentário | Somente a classe e o método real encontrados |
| Record, construtor compacto, classe interna, interface, enum e annotation type | Nove declarações esperadas encontradas |
| Método com `int x = ;` entre dois métodos válidos | Erro sintático detectado; os três métodos e a classe permaneceram identificáveis |
| Emoji antes de método chamado ação | Índices e coluna corresponderam às unidades UTF-16 da string JavaScript |
| CRLF e tabulação antes do nome | Linha e offset conferidos contra o texto |
| Lambda no corpo de método | Lambda não virou uma declaração de método extra |
| Inserção de comentário com emoji antes do segundo método, usando tree.edit e reparse | Posição nova do método conferida |
| Fonte sintético de 4.194.251 bytes com muitos métodos repetidos | 91.180 declarações; parse + enumeração em aproximadamente 2.461 ms |

Os sete casos básicos, a edição incremental e o caso grande completaram sem falha. Os tempos dos casos pequenos variaram aproximadamente entre 0,19 e 6,74 ms, numa única execução, incluindo aquecimento no primeiro caso. Não são benchmark comparativo nem garantia de latência. O exemplo grande é artificial e de alta densidade; ele justifica worker e controle de volume, não um limite universal.

Ainda não testados: execução no WebView2 real, NVDA, consumo de memória, colagem com várias alterações simultâneas, toda a sintaxe preview Java, escapes Unicode do fonte Java, arquivos profundamente aninhados e distribuição em máquina limpa. Não generalizar o sucesso com um erro no corpo para todo código incompleto.

## Integração proposta

1. Criar módulo de análise Java no lado web, carregado sob demanda para documento Java. Um worker é dono de Parser, Language, Tree e índice do documento atual. Não criar infraestrutura genérica para todas as linguagens.
2. Na abertura, enviar snapshot do buffer e identificadores do documento/geração/revisão. Analisar no worker e manter declarações ordenadas. No lado Monaco, registrar um DocumentSymbolProvider público que reutiliza esse índice, permitindo aproveitar posteriormente a lista de símbolos sem outro parser.
3. Para mudanças, usar os eventos de conteúdo do modelo. Aplicar tree.edit e reparse com a árvore anterior. Ordenar alterações do mesmo evento de forma coerente com os offsets da versão antiga; uma aplicação em ordem descendente é candidata, a demonstrar por teste. Se houver salto de revisão, evento perdido, reload ou mudança de EOL não reconciliável, descartar a árvore e enviar snapshot novo. Nunca aplicar patch à versão errada.
4. Começar com debounce curto, proposto em 150 ms, para análise durante digitação. Alt+Up/Down pede resultado da revisão atual imediatamente; enquanto estiver desatualizado, anunciar análise em andamento uma vez, sem saltar para posição antiga. Manter apenas o pedido de navegação mais recente e não criar fila crescente de snapshots.
5. Preferir consulta de vizinho no worker para o atalho: retornar só declaração alvo e estado. Não transportar 91 mil símbolos pela ponte C# nem reconstruir uma lista WPF inteira a cada edição. O provider de símbolos pode carregar o índice sob demanda, com cancelamento e limites explícitos de apresentação.
6. Antes de mover o cursor, validar documento, geração, model.getVersionId, pedido e posição do cursor que originou a navegação. Digitação, clique ou outro comando que mude a posição invalida um salto pendente. Posicionar/revelar pelo Monaco e enviar ao host apenas o anúncio tipado (nome, tipo, linha, revisão e pedido).
7. O host revalida a sessão do repositório e o documento no callback UI. Anúncio NVDA único, sem abrir diálogo modal no callback do WebView2. Nunca marcar o buffer como modificado por navegação.
8. Ao fechar/trocar modelo, liberar Tree/Parser e cancelar pedidos; Language pode ser reutilizada enquanto o worker existir. Reiniciar worker após falha ou timeout controlado, sem derrubar o editor. Resultado antigo não será fallback. Não manter referências a nós da árvore descartada.

Essa arquitetura é uma proposta própria do FADDA, apoiada no ensaio. O README do Monaco estabelece que providers implementam recursos de linguagem e que a API pública versionada está em monaco.d.ts; usar essa superfície em vez de serviços internos do editor. [Monaco](https://github.com/microsoft/monaco-editor#providers).

## Declarações e posições

A gramática consultada expõe name em method_declaration, constructor_declaration, compact_constructor_declaration, class_declaration, interface_declaration, enum_declaration, record_declaration e annotation_type_declaration. Usar a lista explicitamente, com nome extraído do campo, não de pesquisa textual. [Tipos da gramática](https://github.com/tree-sitter/tree-sitter-java/blob/master/src/node-types.json).

Para cada entrada, guardar tipo, nome, intervalo total e intervalo do identificador; tipos aninhados conservam a hierarquia. Sobrecarregados têm posição própria. Não incluir chamadas, lambdas, parâmetros ou variáveis locais. A extração pode ser por query nomeada ou travessia dos tipos; não implementar outra gramática.

Escolher somente identificador real, não vazio e não marcado MISSING. Um erro no corpo não exige descartar todo o método: excluir regiões que tornem a declaração/nome ambíguos, sem rejeitar o arquivo inteiro por hasError. Em recuperação parcial, informar a limitação e não criar destinos inventados. Descendentes de regiões ERROR precisam de política conservadora e fixtures específicas.

No binding web ensaiado, os índices/colunas corresponderam a UTF-16; a API C do Tree-sitter usa outras convenções de offsets. Não multiplicar/dividir por dois por analogia com outro binding. Converter offset para posição preferencialmente por model.getPositionAt; validar CRLF, tabs, emoji, pares substitutos e edições multilinha. Monaco usa linhas/colunas iniciando em 1; pontos Tree-sitter iniciam em 0. Conferir a versão fixada antes de codificar o contrato.

Navegação mantém a proposta do plano: pontos ordenados pelo nome, anterior/próximo estritamente antes/depois do cursor. No corpo, Alt+Up alcança o início do método atual quando ele é o ponto anterior mais próximo. Não há volta circular. Limite ou ausência de estrutura informa a situação e conserva o cursor. Alt+Up/Down devem sobrescrever de forma explícita o comportamento de mover linhas do editor apenas com foco no código.

## Reaproveitamento para Java e depuração

Análise complementar em 7 de dezembro de 2026, baseada no checkout e nas APIs oficiais. **Manter a escolha do Tree-sitter**: o índice estrutural pode atender outras funções locais além de Alt+Up/Down. As possibilidades abaixo são planejamento, não funcionalidades entregues nem ampliação do aceite deste incremento.

| Possibilidade | Como aproveitar | Limite |
|---|---|---|
| Lista acessível de classes e métodos do arquivo | Reutilizar hierarquia, nomes e posições no DocumentSymbolProvider; pesquisar símbolos por nome | Pesquisa do arquivo atual; índice do repositório exige trabalho adicional |
| Anunciar onde estou no código | Consultar o tipo e método que contêm o cursor e anunciar sob comando no NVDA | Contexto sintático; não é o frame em execução |
| Selecionar método ou bloco e ampliar seleção | Usar intervalos dos nós e seus ancestrais | Copiar/recortar usam os comandos existentes; navegação sozinha não altera texto |
| Recolher e expandir métodos | Gerar intervalos estruturais para um FoldingRangeProvider | Exige validação de foco, leitura NVDA e retorno à região recolhida |
| Selecionar contexto para o futuro Copilot | Oferecer método/classe atual como trecho explícito, com revisão do buffer | Parser não envia dados nem autoriza transmissão; mostrar o contexto selecionado |
| Melhorar orientação ao marcar breakpoint | Distinguir comentário, import e package pelo contexto do arquivo, informar método envolvente | Não afirmar que a linha é executável nem ativar breakpoint com base na árvore |

Esses usos são propostas de integração próprias, derivadas da árvore incremental descrita pelo [Tree-sitter](https://tree-sitter.github.io/tree-sitter/) e dos [providers públicos do Monaco](https://github.com/microsoft/monaco-editor#providers). Não são recursos prontos adicionados apenas por instalar a gramática. Reutilizar o worker e a revisão do documento; evitar um parser por recurso. Campos e outros nós podem ser incluídos no provider futuro sem alterar silenciosamente o conjunto de destinos de Alt+Up/Down.

### Relação com o debug existente

O checkout usa três responsabilidades distintas:

- `src/AuxiliarDesenvolvimento.Aplicacao/Codigo/PontosDeParada.cs` guarda repositório, arquivo e linha.
- `src/AuxiliarDesenvolvimento.Aplicacao/Depuracao/LocalizacaoDoFonte.cs` resolve caminhos e ambiguidades e contém `RegrasDeBreakpoint.MotivoDeRecusa`, hoje baseada no texto isolado da linha para branco, comentário, package e import.
- `src/depurador-java/src/main/java/auxiliar/depurador/PontosDeParada.java` observa classes carregadas/preparadas, consulta `locationsOfLine`, cria requisições JDI e informa ponto pendente, ativo ou indisponível. Trata ausência de informações de linhas e compara caminhos informados pela JVM.

Uma melhoria concreta futura é substituir a heurística de comentário por análise contextual. Uma linha no meio de comentário multilinha pode não começar com `*`; uma linha que começa com `/* ... */` pode também conter código depois do fechamento. O parser ajuda a distinguir esses casos. A recusa deve exigir que toda a região relevante da linha seja seguramente não executável; uma linha mista ou árvore incompleta não autoriza rejeição categórica. Se o worker estiver indisponível ou atrasado, informar a limitação e conservar a validação pela JVM, sem bloquear todo o debug.

**A autoridade sobre locais executáveis permanece no JDI.** A API [ReferenceType](https://docs.oracle.com/en/java/javase/21/docs/api/jdk.jdi/com/sun/jdi/ReferenceType.html) fornece localizações de linhas do tipo carregado e pode não ter informações de depuração. A árvore do fonte não conhece bytecode, classloader, otimizações, código gerado nem o conteúdo efetivamente carregado. Tree-sitter não substitui JDWP/JDI, inspeção de variáveis, pilha, suspensão, passos ou avaliação de expressões.

Não derivar automaticamente nomes binários de classes locais/anônimas a partir dos nomes sintáticos. Ler package e tipos pode ajudar a apresentar candidatos futuramente, mas não resolve sozinho fontes duplicados em módulos nem autoriza substituir a resolução de caminhos existente.

Preservar a distinção entre **buffer editado, arquivo salvo e classe carregada na JVM**. Após editar/salvar, não deslocar nem reativar silenciosamente breakpoints por causa dos novos intervalos do parser. Não apresentar o método sob o cursor como método em execução. A integração deve preservar os avisos de divergência e a proteção de texto modificado já previstos no editor; Hot Code Replace é outra funcionalidade.

### Recursos que exigem outra camada

Ir à definição real entre arquivos, encontrar usos com resolução de tipos, renomear com segurança, completar membros considerando herança/dependências, organizar imports e diagnósticos de compilação precisam de análise semântica. Reservar **Eclipse JDT LS** como candidato para essa evolução, conforme os recursos documentados no [projeto oficial](https://github.com/eclipse-jdtls/eclipse.jdt.ls). Uma busca por nomes na árvore não equivale a esses recursos. Formatação também exige um formatador; o parser não a entrega sozinho.

A arquitetura evolutiva fica: Tree-sitter para estrutura do buffer; JDT LS opcional para semântica do projeto; JDI existente para execução. Não instalar JDT LS neste incremento. Se ele for adotado depois, definir qual provider responde por cada recurso para evitar diagnósticos, listas e anúncios duplicados.

### Ordem e critérios para evoluir

1. Entregar Ctrl+O, árvore/pesquisa e Alt+Up/Down com o worker e aceite já definidos.
2. Priorizar lista de símbolos e consulta acessível do método atual, reutilizando o índice; depois seleção estrutural e recolhimento, mediante aceite NVDA.
3. Tratar a melhoria de orientação dos breakpoints em incremento próprio: testar comentário multilinha, comentário seguido de código, arquivo incompleto, classe ainda não carregada, ausência de informações de linhas, fontes ambíguos e divergência entre buffer/disco/JVM. O estado ativo só pode vir do depurador.
4. Introduzir inteligência semântica apenas quando houver requisito concreto entre arquivos; medir custo de memória, inicialização e configuração de projetos reais.

Manter o requisito de privilégios mínimos: os recursos JS/WASM acompanham o aplicativo e não exigem instalação global de Node, compilador ou serviço. A homologação deve usar conta Windows sem administrador. Isso não dispensa o runtime WebView2 do aplicativo nem contorna políticas corporativas. Para a evolução a instalador único com atualização por usuário, planejar instalação e dados em locais graváveis pelo usuário, verificação de autenticidade dos pacotes e recuperação de atualização interrompida; a ferramenta de empacotamento ainda precisa de estudo próprio. Um futuro runtime Java do servidor de linguagem deve ser isolado do JDK usado pelo projeto e pelo debug.

Esta análise foi documental e por leitura do código; não foram executados novos testes de debug ou NVDA e não houve alteração de código de produção.

## Divisão fechada para o Claude

- **N1 — Dependência e worker local:** fixar os dois pacotes, copiar somente os recursos web/licenças, homologar loading offline, memória e recuperação de falha no WebView2.
- **N2 — Estrutura Java:** extrair tipos escolhidos; aplicar revisão/incremental; converter posições e ignorar respostas obsoletas. Reproduzir os casos deste estudo, acrescentando alterações simultâneas, código incompleto e timeout.
- **N3 — Navegação e acessibilidade:** Alt+Up/Down, comandos equivalentes, retorno de limite e anúncio tipado; provar que texto, estado modificado e desfazer não mudam. Integrar ao mesmo incremento de Ctrl+O e pesquisa.
- **N4 — Aceite:** validar no FADDA com arquivo real e NVDA. Medir responsividade do editor durante análise de 4 MiB, não apenas tempo do parser. Só concluir após testes de distribuição e de callbacks tardios.

Metas propostas: salto com índice atualizado em até 100 ms; análise nunca bloqueia digitação/leitura; no caso grande, progresso acessível e cancelamento sem perda de texto. Os números são metas para homologação, não resultados já medidos no FADDA.

A escolha técnica deixa de estar aberta entre parsers: a implementação deve partir de Tree-sitter WASM. Se o teste WebView2 ou uma limitação concreta da gramática impedir o aceite, registrar a evidência e reavaliar JavaParser/JavacTask, sem adicionar automaticamente as três alternativas. JDT LS fica para uma feature de resolução semântica entre arquivos.
