import { AnalisadorEstruturalJava } from './java-estrutura-nucleo.mjs';

const analisador = new AnalisadorEstruturalJava();
let fila = Promise.resolve();

function processar(mensagem) {
  fila = fila.then(async () => {
    if (!mensagem || typeof mensagem.acao !== 'string') {
      return;
    }

    switch (mensagem.acao) {
      case 'limpar':
        analisador.limparDocumento(typeof mensagem.geracao === 'number' ? mensagem.geracao : 0);
        break;

      case 'sincronizar':
        try {
          const resumo = await analisador.sincronizar(mensagem);
          self.postMessage({
            tipo: 'indiceAtualizado',
            idDocumento: analisador.idDocumento,
            geracao: analisador.geracao,
            versao: analisador.versao,
            totalDeclaracoes: resumo.totalDeclaracoes,
            temErroSintatico: resumo.temErroSintatico
          });
        } catch (erro) {
          self.postMessage({
            tipo: 'erroWorker',
            idDocumento: mensagem.idDocumento || '',
            geracao: mensagem.geracao || 0,
            versao: mensagem.versao || 0,
            motivo: erro && erro.message ? erro.message : 'Falha ao analisar arquivo Java.'
          });
        }
        break;

      case 'navegar':
        try {
          if (mensagem.sincronizacao) {
            await analisador.sincronizar(mensagem.sincronizacao);
          }
          if (analisador.idDocumento !== mensagem.idDocumento
            || analisador.geracao !== mensagem.geracao
            || analisador.versao !== mensagem.versao) {
            self.postMessage({
              tipo: 'resultadoNavegacao',
              idConsulta: mensagem.idConsulta,
              idDocumento: mensagem.idDocumento,
              geracao: mensagem.geracao,
              versao: mensagem.versao,
              situacao: 'desatualizado',
              alvo: null
            });
            return;
          }
          const resultado = analisador.consultarVizinho(mensagem.direcao, mensagem.offsetOrigem);
          self.postMessage({
            tipo: 'resultadoNavegacao',
            idConsulta: mensagem.idConsulta,
            idDocumento: mensagem.idDocumento,
            geracao: mensagem.geracao,
            versao: mensagem.versao,
            situacao: resultado.situacao,
            alvo: resultado.alvo
          });
        } catch {
          self.postMessage({
            tipo: 'resultadoNavegacao',
            idConsulta: mensagem.idConsulta,
            idDocumento: mensagem.idDocumento,
            geracao: mensagem.geracao,
            versao: mensagem.versao,
            situacao: 'indisponivel',
            alvo: null
          });
        }
        break;

      case 'estrutura':
      case 'contexto':
        try {
          if (mensagem.sincronizacao) {
            await analisador.sincronizar(mensagem.sincronizacao);
          }
          const vigente = analisador.idDocumento === mensagem.idDocumento
            && analisador.geracao === mensagem.geracao && analisador.versao === mensagem.versao;
          self.postMessage({
            tipo: 'resultadoEstrutura', idConsulta: mensagem.idConsulta,
            idDocumento: mensagem.idDocumento, geracao: mensagem.geracao, versao: mensagem.versao,
            situacao: vigente ? 'pronta' : 'desatualizado',
            ...(vigente ? analisador.consultarEstrutura(mensagem.filtro, mensagem.offsetOrigem) : {})
          });
        } catch {
          self.postMessage({ tipo: 'resultadoEstrutura', idConsulta: mensagem.idConsulta, situacao: 'indisponivel' });
        }
        break;

      case 'simbolos':
        try {
          if (mensagem.sincronizacao) {
            await analisador.sincronizar(mensagem.sincronizacao);
          }
          if (analisador.idDocumento !== mensagem.idDocumento
            || analisador.geracao !== mensagem.geracao
            || analisador.versao !== mensagem.versao) {
            self.postMessage({
              tipo: 'resultadoSimbolos',
              idConsulta: mensagem.idConsulta,
              idDocumento: mensagem.idDocumento,
              geracao: mensagem.geracao,
              versao: mensagem.versao,
              situacao: 'desatualizado',
              simbolos: []
            });
            return;
          }
          const lista = analisador.obterSimbolos(mensagem.limite);
          self.postMessage({
            tipo: 'resultadoSimbolos',
            idConsulta: mensagem.idConsulta,
            idDocumento: mensagem.idDocumento,
            geracao: mensagem.geracao,
            versao: mensagem.versao,
            simbolos: lista.simbolos,
            truncado: lista.truncado,
            total: lista.total
          });
        } catch {
          self.postMessage({
            tipo: 'resultadoSimbolos',
            idConsulta: mensagem.idConsulta,
            idDocumento: mensagem.idDocumento,
            geracao: mensagem.geracao,
            versao: mensagem.versao,
            situacao: 'indisponivel',
            simbolos: []
          });
        }
        break;

      default:
        break;
    }
  }).catch(() => {}).finally(() => {
    self.postMessage({ tipo: 'mensagemConcluida' });
  });
}

self.addEventListener('message', function (evento) {
  processar(evento.data);
});
