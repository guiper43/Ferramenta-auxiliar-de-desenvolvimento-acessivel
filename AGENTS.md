# Instruções do repositório

1. Use a identidade Git configurada pelo usuário para os commits. Nunca registre o assistente como coautor, inclusive em trailers `Co-authored-by`.
2. Avalie criticamente as soluções propostas pelo usuário. Quando identificar um problema ou uma alternativa mais simples, explique o motivo com base no contexto do projeto.
3. Prefira a solução mais simples que atenda aos requisitos. Evite abstrações e dependências desnecessárias.
4. Nunca adicione comentários ao código-fonte. Use nomes claros e uma estrutura que torne o comportamento compreensível.
5. Aplique os princípios SOLID e as práticas de Clean Code ao entregar código. Mantenha responsabilidades claras e preserve a simplicidade da solução.
6. Use Conventional Commits com descrições em português, como `config(main): adiciona documentação inicial`. Use `feature/<descricao>` para funcionalidades e `fix/<descricao>` para correções, como `feature/cadastro-de-repositorios` e `fix/foco-apos-build`.
7. Nomeie em português os elementos do código que representam conceitos do domínio. Use inglês para elementos técnicos e siga as convenções da linguagem e das bibliotecas.

## Contexto do projeto

- Antes de implementar ou revisar uma mudança, consulte o [índice da memória do projeto](docs/memoria-do-projeto/indice.md) e leia as entradas relacionadas à tarefa.
- Quando o usuário disser “vamos atualizar” ou pedir para atualizar a revisão, a memória ou o índice, execute o [fechamento da atualização](docs/revisao-conjunta.md#fechamento-da-atualização) para a entrega atual ou para o escopo informado.
- Use a [especificação funcional e técnica](docs/especificacao-auxiliar-desenvolvimento.md) como referência de requisitos, arquitetura e critérios de aceite.
- Trate a operação por teclado e NVDA como requisito da interface. Registre o resultado da validação com o leitor de tela separadamente dos testes automatizados.
- Antes de editar, confira a branch, o estado do Git e o diff. Preserve mudanças do usuário e inclua no commit apenas arquivos ou trechos da entrega.
- Ao alterar código, execute o build e os testes pertinentes disponíveis no checkout e revise o diff com a skill `code-reviewer`.

## Colaboração e entrega para uso

- No fluxo acordado com o usuário, o Claude implementa o código e o Codex auxilia na documentação, especificação e revisão. O Codex não altera diretamente o código; segue o fluxo de revisão conjunta com o Claude.
- A cada fase entregue, mantenha um único local fixo para a instalação de uso do usuário. Não obrigue o usuário a procurar o executável em pastas com nomes de fase ou versão. Pacotes de publicação e históricos podem continuar versionados, separados da instalação de uso.
- Atualize a instalação fixa pelo fluxo de atualização que preserva os cadastros, as configurações e o script de sincronização conforme as regras do projeto. Não apague nem sobrescreva indiscriminadamente a pasta em uso. O caminho definitivo ainda deve ser combinado com o usuário.
- Antes dos ajustes da versão inicial após a fase 6, consulte as [decisões de interface e uso](docs/decisoes-pos-fase6.md), distinguindo requisitos confirmados de detalhes pendentes.

## Skills compartilhadas

- As skills canônicas ficam em `.agents/skills`: `code-reviewer`, `desktop-accessible-ui`, `sdd` e `novidades`. Leia a skill correspondente quando a tarefa se enquadrar na descrição.
- `CLAUDE.md` importa estas regras. As entradas em `.claude/skills` apontam para o conteúdo canônico. Mantenha as regras compartilhadas neste arquivo e o conteúdo de cada skill em uma única fonte.
