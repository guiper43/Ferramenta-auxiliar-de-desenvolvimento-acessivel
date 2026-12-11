# Contexto para retomar o trabalho

Resumo para continuar o desenvolvimento em outra máquina ou numa sessão nova de agente. Atualizado em 6 de dezembro de 2026, ao fim do incremento 6 dos ajustes pós-fase 6.

## Onde está o código

As fases são entregues em branches encadeadas. Nenhuma delas foi integrada à `main` ainda:

| Branch | Conteúdo |
| --- | --- |
| `main` | Fases 0 a 2, menu de build, documentação da revisão conjunta e este arquivo. |
| `feature/visualizador-de-codigo` | Fase 3: aba Código. |
| `feature/depurador-java` | Fase 4: processo auxiliar Java com JDI. |
| `feature/sessao-de-debug` | Fase 5: aba Debug. |
| `feature/distribuicao-portatil` | Fase 6, itens 1 e 2: publicação portátil e atualização. Contém todas as anteriores. |
| `feature/ajustes-versao-inicial` | Ajustes pós-fase 6: incrementos 1 a 6 e a renomeação para FADDA. É a branch atual de trabalho e contém todas as anteriores. |

Para continuar, clone o repositório e use a branch dos ajustes:

```powershell
git clone https://github.com/guiper43/Ferramenta-auxiliar-de-desenvolvimento-acessivel.git
```

```powershell
git switch feature/ajustes-versao-inicial
```

O registro completo de cada fase, com decisões, achados de revisão e validações, está em `docs/plano-de-implementacao.md` dessa branch. Os ajustes pós-fase 6 ficam em `docs/plano-ajustes-pos-fase6.md`. Na `main`, o plano ainda não tem as fases 3 a 6.

## Como trabalhamos

- As regras estão em `AGENTS.md` e `CLAUDE.md`: commits em Conventional Commits em português, sem o assistente como coautor; nomes do domínio em português; nenhum comentário no código; a solução mais simples que atenda aos requisitos.
- Toda feature ou correção passa pela revisão adversarial do Codex antes do commit, em rodadas até não restarem achados procedentes. A coordenação, com a escolha de modelos e esforços, está na skill `.agents/skills/revisao-multi-ia/SKILL.md`, e o fluxo documental em `docs/revisao-conjunta.md`. Cada achado é avaliado antes de ser aplicado, e os recusados ou aceitos como limite são justificados no plano.
- A memória técnica do projeto fica em `docs/memoria-do-projeto/indice.md`. O pedido "vamos atualizar" aciona o fechamento descrito em `docs/revisao-conjunta.md`.
- O usuário é cego e trabalha com o NVDA. Prefere o aplicativo desktop do Claude ao CLI interativo, cuja tela o NVDA não lê bem. Comandos devem ser executados pelo agente de forma não interativa sempre que possível, e as respostas devem ser texto simples, sem depender de layout visual.
- A escuta com NVDA é feita pelo usuário e registrada separadamente dos testes automatizados. O roteiro é entregue como página HTML acessível e preenchível, com resultado por passo (Funcionou, Falhou ou Não testado), campo de observação e botão para copiar o resultado e colar no chat.
- Quando algo depende de decisão ou teste do usuário, o agente segue com a recomendação, publica a versão com `.\distribuicao\publicar.ps1 -Versao <incremento>` e coloca o roteiro ao lado da pasta publicada, como `artefatos\FADDA-<incremento>-roteiro-de-teste.html` (antes da renomeação, `AuxiliarDesenvolvimento-<incremento>`), com cópia em `docs/roteiros/`. Dentro da pasta ele faria o `atualizar.cmd` recusar o pacote, porque não está no manifesto. O usuário testa as versões depois e pede correções de interface uma a uma.

## Requisitos da máquina

- Windows com o SDK .NET 10 e um JDK 11 ou superior indicado por `JAVA_HOME` ou disponível no `PATH`. O Maven do auxiliar Java vem pelo Maven Wrapper.
- Git e o OneDrive configurado na conta, para o cadastro e a sincronização.
- Para a revisão: o Claude Code com o plugin `codex@openai-codex` e a CLI `codex` autenticada.

Build e testes:

```powershell
dotnet build AuxiliarDesenvolvimento.slnx -c Release
```

```powershell
dotnet test AuxiliarDesenvolvimento.slnx -c Release
```

Na última execução passaram 168 testes de aplicação e 82 de infraestrutura, com o build sem avisos. Falha `GitCliTests.RetornaNuloParaPastaForaDeRepositorioOuInexistente` quando a pasta temporária fica dentro de um repositório Git, como na pasta do usuário desta máquina. É uma falha do ambiente.

Nesta máquina, o build e os testes exigem remover antes a variável do processo: `Remove-Item Env:NoDefaultCurrentDirectoryInExePath`.

## O que foi feito na fase 6

Detalhes em `docs/plano-de-implementacao.md`, seção Resultados da fase 6.

- `distribuicao\publicar.ps1` gera `artefatos\FADDA-<versão>` e o zip, com o `FADDA.exe` self-contained, o JAR do depurador, o script de sincronização, `atualizar.cmd`, `atualizar.ps1`, `LEIA-ME.txt`, `versao.txt` e `manifesto.txt`. Recusa uma pasta de saída que já exista.
- `atualizar.cmd`, aberto na pasta extraída da nova versão, atualiza a pasta em uso no lugar, preservando `dados`, removendo só os arquivos que saíram do manifesto e mantendo o script de sincronização mais novo. Antes de alterar qualquer coisa, valida o pacote, a pasta, os processos abertos e os caminhos. Com Enter sem caminho, usa a pasta padrão `%LOCALAPPDATA%\Programs\FADDA` (D7 e D8). Reconhece a pasta com o `AuxiliarDesenvolvimento.App.exe` das versões anteriores e remove os arquivos do nome antigo.
- Decisões do usuário: atualização por script incluído no pacote; o script de sincronização mais novo prevalece; o JDK continua vindo de `JAVA_HOME` ou do `PATH`.
- A revisão do Codex teve sete rodadas. Ficaram dois pontos justificados no plano: a perda da troca do script depois de duas falhas de E/S seguidas e a assinatura dos scripts sob uma GPO `AllSigned`.

## O que foi feito nos ajustes pós-fase 6

Detalhes em `docs/plano-ajustes-pos-fase6.md`.

- Incremento 1, commit `44804f5`: caixa Ferramenta de build, botões com o comando real em inglês, ajuda em português, Cancelar build só durante o build e anúncio de início no clique. Versão de teste em `artefatos\AuxiliarDesenvolvimento-incremento1-build`.
- Incremento 2: lista de repositórios como entrada, ambiente do repositório aberto com abas nativas, Ctrl+Shift+W para fechar e confirmação do que será cancelado. O fechamento cancela e aguarda as operações e a depuração. Versão de teste em `artefatos\AuxiliarDesenvolvimento-incremento2-navegacao`.
- Incremento 3, commit `7c59e40`: “Usar ContextPath existente” no cadastro e no diálogo Configurar ContextPath, cadastro no formato 2 com a cópia `repositorios.v1.json`, validação do destino contra outros cadastros e contra o registro de dono do script. Versão de teste em `artefatos\AuxiliarDesenvolvimento-incremento3-contextpath`.
- Incremento 4: instalação de uso na pasta padrão `%LOCALAPPDATA%\Programs\AuxiliarDesenvolvimento`, sem instalador novo. O `atualizar.cmd` usa essa pasta quando o usuário só pressiona Enter, e o `LEIA-ME` explica a primeira instalação e a mudança única de uma instalação existente. Versão de teste em `artefatos\AuxiliarDesenvolvimento-incremento4-instalacao-fixa`, commit `5e72eb9`.
- Renomeação: o aplicativo passa a se chamar Ferramenta auxiliar de desenvolvimento acessível, sigla FADDA (D8). `FADDA.exe`, pasta padrão `%LOCALAPPDATA%\Programs\FADDA`, pacotes `FADDA-<versão>`; projetos e namespaces mantidos. Commit `b2994dc`. Versão de teste em `artefatos\FADDA-renomeacao`.
- Incremento 5: ao fim de cada build, a FADDA substitui `copilot-build-evidence\latest-gradle-build.txt` no repositório, que o script de sincronização leva ao Copilot (D6). Desde 7 de dezembro de 2026 não há histórico nem pasta de logs a escolher. Commit `8e45a12`. Versão de teste em `artefatos\FADDA-incremento5-logs`.
- Incremento 6, pedido antes da integração à `main`: árvore Arquivos do repositório na aba Código, como a janela Project do IntelliJ, com Alt+1, Enter e Escape (D9). Commit `b685870`. Versão de teste em `artefatos\FADDA-incremento6-arvore-de-arquivos-2`.
- Incremento 7: Ctrl+F4 fecha o arquivo da aba Código; Cancelar sincronização só aparece durante a sincronização, como Cancelar build; Abrir, Localizar e Remover cadastro ficam desabilitados sem repositório selecionado (D10). Commit `c6b6bc4`. Versão de teste em `artefatos\FADDA-incremento7-fechar-arquivo-e-botoes`.
- Em 6 de dezembro de 2026, o usuário confirmou testes com NVDA das versões antigas já incorporadas. Isso não abrange o editor novo; seus testes manuais continuam pendentes.

## Próximos passos

0. **Ajustes pós-fase 6.** Escuta com NVDA dos incrementos 1 a 4 e da renomeação pelos roteiros publicados, com a confirmação de D5, D7 e D8, aplicadas pela recomendação. Mudança única da instalação em uso para a pasta padrão `Programs\FADDA`, com a versão da renomeação. Escuta do incremento 5 (logs de build), com a confirmação de D6. Escuta do incremento 6 (árvore de arquivos), com a confirmação de D9.

1. **Escuta com NVDA da fase 6.** O roteiro está em `docs/roteiros/escuta-fase6.html`. Prepare as pastas antes:
   1. Gere uma versão base com `.\distribuicao\publicar.ps1 -Versao base`.
   2. Copie `artefatos\FADDA-base` para `artefatos\escuta-fase6\em uso`, abra o aplicativo dessa pasta e cadastre ao menos um repositório, para que exista `dados`.
   3. Gere a nova versão com `.\distribuicao\publicar.ps1 -Versao escuta-fase6`.
   4. Siga os 7 passos do roteiro e registre o resultado no plano, separado dos testes automatizados.
2. **Item 3 da fase 6.** Executar os critérios de aceite da especificação numa máquina limpa a partir do zip: cadastro portátil, build e ContextPath e debug acessível.
3. **Pontos em aberto.** Verificar com `Get-ExecutionPolicy -List` se as máquinas da equipe têm política de execução por GPO. Se houver `AllSigned` ou modo de linguagem restrito, a sincronização e o atualizador precisarão de scripts assinados.
4. **Integração.** Decidir com o usuário como as branches das fases 3 a 6 chegam à `main`.

## Editor de código planejado

O usuário solicitou planejar edição e salvamento na aba Código reaproveitando componentes existentes. Consulte o [planejamento do editor acessível](planejamento-editor-de-codigo.md) antes de implementar. A feature está documentada, com escolha técnica condicionada a protótipo e NVDA; não foi implementada nem incluída automaticamente na versão inicial de trabalho.

## Chat com Copilot planejado

O [estudo do chat com Copilot SDK](estudo-chat-copilot-sdk.md), de 5 de dezembro de 2026, registra pesquisa oficial e etapas C0 a C5. O usuário possui Microsoft 365 Copilot corporativo e uma assinatura pessoal, ainda sem SKU confirmado. A reserva corporativa pelo runtime é candidata a protótipo; Graph beta, Copilot Studio e Foundry têm requisitos e cobranças próprios. Não houve autenticação, execução do SDK ou consumo de créditos na pesquisa. Consultar o estudo antes de implementar e revalidar licenças e APIs.

## Continuidade do editor após migração

Em 6 de dezembro de 2026, os componentes do experimento foram incorporados aos projetos principais em src, com testes na solução atual. Consultar [migração, caminhos atuais e revisão](prototipo-editor-acessivel.md). Não substituir automaticamente o visualizador: a ativação funcional, as três correções da revisão e o aceite NVDA continuam pendentes. A worktree de origem permanece preservada.

## Limpeza das publicações anteriores à identificação FADDA

Em 6 de dezembro de 2026, o usuário confirmou que as versões antigas incorporadas já foram testadas com NVDA. Removidas de artefatos as cinco publicações AuxiliarDesenvolvimento (incrementos 1 a 4 e v0.1.0-7-g0749e30-dirty) e seus zips. Dados da publicação antiga e cópias dos roteiros foram preservados em artefatos/dados-preservados-versoes-antigas, com integridade conferida. As referências anteriores a essas publicações são históricas. A confirmação do usuário não constitui aceite do editor novo ainda não integrado. A limpeza foi concluída também para os pacotes FADDA superados: permanece apenas a publicação do incremento 7. Os nomes internos dos projetos permanecem. Consulte [reorganização para a main](reorganizacao-do-repositorio.md).
