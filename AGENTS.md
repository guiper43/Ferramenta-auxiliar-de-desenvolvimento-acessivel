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


## Colaboração entre agentes

- Claude implementa o código e executa build e testes. O Codex auxilia na especificação, documentação e revisão, sem alterar diretamente o código neste fluxo.
- Antes de iniciar ou retomar uma entrega, após trocar de branch e antes de revisão ou commit, leia a skill [revisao-multi-ia](.agents/skills/revisao-multi-ia/SKILL.md). Inclua essa leitura no contexto de cada agente delegado; revisores executam apenas a etapa recebida, sem delegação recursiva.
- Toda feature ou correção de código exige revisão do Codex antes do commit. A sequência é Sol médio, Gemini Neon sob necessidade e Astra estável mais atual disponível em médio para questões persistentes, conforme os critérios da skill. Um achado corrigível não exige escalonamento automático.
- Se houver impedimento técnico, informe o usuário e registre a revisão como pendente no plano. Outro modelo não elimina essa pendência. Nenhum parecer substitui o aceite do usuário com NVDA.
- Use `code-reviewer` para os critérios técnicos e a skill de coordenação para chamadas, independência, correções e escalonamento. Preserve o trabalho em andamento e identifique os pareceres.

## Substituição de versões locais

- Manter uma única publicação atual do FADDA para uso e testes, em destino de nome fixo. Depois que a nova versão passar pelas validações pertinentes e pelo aceite do usuário com NVDA quando houver mudança de interface, ela substitui a anterior. Não acumular pastas, executáveis ou arquivos compactados de publicações antigas por fase ou incremento.
- Durante a validação da candidata, conservar a última versão aprovada para recuperação. Após a aprovação e a substituição bem-sucedida, remover as publicações locais anteriores que foram substituídas, incluindo cópias e pacotes temporários gerados para essa entrega. Não considerar apenas build ou testes automatizados como aceite de NVDA.
- Antes de substituir ou remover uma publicação, identificar e preservar dados, configurações, logs e evidências de teste do usuário; conferir os caminhos absolutos e limitar a limpeza às publicações geradas do FADDA. Não apagar repositórios, worktrees, código-fonte ou arquivos externos como parte dessa regra. Se houver aplicativo em execução ou falha na atualização, preservar a versão funcional e informar o impedimento.
- Registrar a versão atual e os resultados das validações nos documentos existentes, mantendo o histórico em Git e na documentação, sem depender de pastas antigas de executáveis. Não manter backups permanentes de publicações substituídas, salvo solicitação explícita do usuário.

## Skills compartilhadas

- As skills canônicas ficam em `.agents/skills`: `code-reviewer`, `desktop-accessible-ui`, `sdd`, `novidades` e `revisao-multi-ia`. Leia a skill correspondente quando a tarefa se enquadrar na descrição.
- `CLAUDE.md` importa estas regras. As entradas em `.claude/skills` apontam para o conteúdo canônico. Mantenha as regras compartilhadas neste arquivo e o conteúdo de cada skill em uma única fonte.
