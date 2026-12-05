# Contexto para retomar o trabalho

Resumo para continuar o desenvolvimento em outra máquina ou numa sessão nova de agente. Atualizado em 5 de dezembro de 2026 com as decisões para a versão inicial após a fase 6; o estado de implementação abaixo continua sendo o dos itens 1 e 2 da fase 6.

## Decisões mais recentes

Antes de continuar, leia as [decisões após a fase 6](decisoes-pos-fase6.md). O usuário quer ajustar as funções existentes antes da integração à `main`: seleção Maven/Gradle, navegação dentro de um repositório, ContextPath existente, logs de build por repositório e instalação de uso com caminho fixo. Executar aplicação fica para uma feature futura. O Claude implementa e o Codex auxilia na documentação, especificação e revisão, sem alterar diretamente o código.

O usuário informou ter testado a fase 6 em máquina limpa. Os resultados detalhados e a escuta do atualizador com NVDA ainda precisam ser registrados; as pendências abaixo são o histórico anterior e não significam que o teste não ocorreu. O roteiro usa pastas por versão para teste, mas as próximas entregas de uso devem atualizar um local fixo, conforme `AGENTS.md`.

## Onde está o código

As fases são entregues em branches encadeadas. Nenhuma delas foi integrada à `main` ainda:

| Branch | Conteúdo |
| --- | --- |
| `main` | Fases 0 a 2, menu de build, documentação da revisão conjunta e este arquivo. |
| `feature/visualizador-de-codigo` | Fase 3: aba Código. |
| `feature/depurador-java` | Fase 4: processo auxiliar Java com JDI. |
| `feature/sessao-de-debug` | Fase 5: aba Debug. |
| `feature/distribuicao-portatil` | Fase 6, itens 1 e 2: publicação portátil e atualização. É a branch atual de trabalho e contém todas as anteriores. |

Para continuar, clone o repositório e use a branch da fase 6:

```powershell
git clone https://github.com/guiper43/Ferramenta-auxiliar-de-desenvolvimento-acessivel.git
```

```powershell
git switch feature/distribuicao-portatil
```

O registro completo de cada fase, com decisões, achados de revisão e validações, está em `docs/plano-de-implementacao.md` dessa branch. Na `main`, o plano ainda não tem as fases 3 a 6.

## Como trabalhamos

- As regras estão em `AGENTS.md` e `CLAUDE.md`: commits em Conventional Commits em português, sem o assistente como coautor; nomes do domínio em português; nenhum comentário no código; a solução mais simples que atenda aos requisitos.
- Toda feature ou correção passa pela revisão adversarial do Codex antes do commit, em rodadas até não restarem achados procedentes. O fluxo, inclusive o comando, está em `docs/revisao-conjunta.md`. Cada achado é avaliado antes de ser aplicado, e os recusados ou aceitos como limite são justificados no plano.
- A memória técnica do projeto fica em `docs/memoria-do-projeto/indice.md`. O pedido "vamos atualizar" aciona o fechamento descrito em `docs/revisao-conjunta.md`.
- O usuário é cego e trabalha com o NVDA. Prefere o aplicativo desktop do Claude ao CLI interativo, cuja tela o NVDA não lê bem. Comandos devem ser executados pelo agente de forma não interativa sempre que possível, e as respostas devem ser texto simples, sem depender de layout visual.
- A escuta com NVDA é feita pelo usuário e registrada separadamente dos testes automatizados. O roteiro é entregue como página HTML acessível e preenchível, com resultado por passo (Funcionou, Falhou ou Não testado), campo de observação e botão para copiar o resultado e colar no chat.

## Requisitos da máquina

- Windows com o SDK .NET 10 e um JDK 21 com `JAVA_HOME` configurado. O Maven do auxiliar Java vem pelo Maven Wrapper.
- Git e o OneDrive configurado na conta, para o cadastro e a sincronização.
- Para a revisão: o Claude Code com o plugin `codex@openai-codex` e a CLI `codex` autenticada.

Build e testes:

```powershell
dotnet build AuxiliarDesenvolvimento.slnx -c Release
```

```powershell
dotnet test AuxiliarDesenvolvimento.slnx -c Release
```

Na última execução passaram 147 testes de aplicação e 81 de infraestrutura, com o build sem avisos.

## O que foi feito na fase 6

Detalhes em `docs/plano-de-implementacao.md`, seção Resultados da fase 6.

- `distribuicao\publicar.ps1` gera `artefatos\AuxiliarDesenvolvimento-<versão>` e o zip, com o aplicativo self-contained, o JAR do depurador, o script de sincronização, `atualizar.cmd`, `atualizar.ps1`, `LEIA-ME.txt`, `versao.txt` e `manifesto.txt`. Recusa uma pasta de saída que já exista.
- `atualizar.cmd`, aberto na pasta extraída da nova versão, atualiza a pasta em uso no lugar, preservando `dados`, removendo só os arquivos que saíram do manifesto e mantendo o script de sincronização mais novo. Antes de alterar qualquer coisa, valida o pacote, a pasta, os processos abertos e os caminhos.
- Decisões do usuário: atualização por script incluído no pacote; o script de sincronização mais novo prevalece; o JDK continua vindo de `JAVA_HOME` ou do `PATH`.
- A revisão do Codex teve sete rodadas. Ficaram dois pontos justificados no plano: a perda da troca do script depois de duas falhas de E/S seguidas e a assinatura dos scripts sob uma GPO `AllSigned`.

## Próximos passos

1. **Escuta com NVDA da fase 6.** O roteiro está em `docs/roteiros/escuta-fase6.html`. Prepare as pastas antes:
   1. Gere uma versão base com `.\distribuicao\publicar.ps1 -Versao base`.
   2. Copie `artefatos\AuxiliarDesenvolvimento-base` para `artefatos\escuta-fase6\em uso`, abra o aplicativo dessa pasta e cadastre ao menos um repositório, para que exista `dados`.
   3. Gere a nova versão com `.\distribuicao\publicar.ps1 -Versao escuta-fase6`.
   4. Siga os 7 passos do roteiro e registre o resultado no plano, separado dos testes automatizados.
2. **Item 3 da fase 6.** Executar os critérios de aceite da especificação numa máquina limpa a partir do zip: cadastro portátil, build e ContextPath e debug acessível.
3. **Pontos em aberto.** Verificar com `Get-ExecutionPolicy -List` se as máquinas da equipe têm política de execução por GPO. Se houver `AllSigned` ou modo de linguagem restrito, a sincronização e o atualizador precisarão de scripts assinados.
4. **Integração.** Decidir com o usuário como as branches das fases 3 a 6 chegam à `main`.
