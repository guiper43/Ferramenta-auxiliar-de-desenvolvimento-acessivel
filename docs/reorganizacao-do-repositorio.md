# Reorganização do FADDA para integração à main

Registro de 6 de dezembro de 2026 na branch feature/ajustes-versao-inicial. Esta reorganização prepara a entrega para integração futura; não representa merge na main nem conclusão do editor.

- Removidos os fontes dos protótipos antigos de visualizador e JDI, já substituídos pelo aplicativo atual. O histórico Git mantém esses fontes.
- Componentes do editor incorporados aos projetos principais em src e seus testes incluídos na solução. Não há outro executável nem substituição automática do visualizador.
- Identificação do produto ajustada para FADDA — Ferramenta Auxiliar de Desenvolvimento Acessível. Projetos e namespaces AuxiliarDesenvolvimento seguem o padrão interno vigente do Claude.
- Removidas localmente as cinco publicações AuxiliarDesenvolvimento e as publicações FADDA-renomeacao, incremento5 e as duas do incremento6, com seus ZIPs. Mantida a publicação mais recente, FADDA-incremento7-fechar-arquivo-e-botoes, seu ZIP e roteiro.
- Dados e roteiros das publicações removidas foram preservados em artefatos/dados-preservados-versoes-antigas, com cópias conferidas por SHA256. Não importar esses dados automaticamente sobre a instalação atual.
- artefatos é ignorado pelo Git: o commit registra a política e a limpeza realizada nesta máquina, não remove pacotes em outras máquinas. A publicação do incremento 7 continua sendo o pacote anterior à migração estrutural do editor; não foi gerado um novo pacote nesta reorganização.

## Validação

O usuário confirmou que as versões antigas incorporadas já tiveram testes com NVDA. Essa confirmação não equivale à validação do editor novo, ainda sem integração funcional.

Build da solução sem avisos ou erros; 42 testes do editor e 231 da aplicação aprovados nas verificações da migração. O build e os 42 testes do editor foram repetidos após o ajuste da identificação FADDA. A suíte de Infraestrutura teve falhas observadas anteriormente, não foi declarada aprovada e não foi repetida nesta reorganização.

A revisão da migração conferiu referências, namespaces, XAML, empacotamento e preservação do visualizador atual. Os três achados funcionais do experimento permanecem documentados em prototipo-editor-acessivel.md; corrigir antes de disponibilizar o editor ao usuário. Não considerar E0 encerrada.

## Próxima entrega pelo Claude

Analisar os componentes e o planejamento. Primeiro implementar edição e salvamento de arquivos reais em uma janela separada dentro do FADDA; posteriormente integrar ao visualizador atual. Reaproveitar os componentes e preservar árvore, depuração, atalhos e proteção contra perda de dados. Validar teclado e NVDA separadamente dos testes automatizados.
