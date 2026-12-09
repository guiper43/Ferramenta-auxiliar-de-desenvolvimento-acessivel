(function () {
  'use strict';

  const baseUrl = 'https://editor.prototipo.local/monaco/vs';
  const urlWorkerJava = 'https://editor.prototipo.local/java-estrutura.worker.js';
  const debounceAnaliseJavaMs = 150;
  const atrasoAnuncioAnaliseMs = 250;
  const prazoRespostaWorkerMs = 10000;
  const limiteLotesIncrementais = 128;
  const limiteSimbolosProvider = 5000;

  let editor = null;
  let idDocumentoAtual = '';
  let linguagemAtual = 'plaintext';
  let geracaoDocumento = 0;
  let versaoInicialId = 0;
  let revisaoAtual = 1;
  let tabMoveFoco = true;
  let ignorarEventoAlteracao = false;
  let temporizadorAlteracao = null;
  let quadroDeMedicao = null;
  let documentoSomenteLeitura = false;
  let edicaoBloqueada = false;
  let substituicaoAntesDoBloqueio = false;
  let focoAntesDoBloqueio = null;
  let janelaDeSugestoes = null;
  let instrucaoDeSugestaoPendente = true;
  let ultimaSugestaoAnunciada = '';
  let temporizadorDeSugestao = null;
  let marcasDoHost = { linhas: [], linhaPausada: null };
  let decoracoesDasMarcas = null;
  let anuncioAlternado = false;

  let workerJava = null;
  let mensagemJavaEmAndamento = false;
  let mensagensJavaPendentes = [];
  let prazoMensagemJava = null;
  let sincronizacaoJavaEmAndamento = false;
  let sincronizacaoJavaPendente = false;
  let workerJavaFalhou = false;
  let ultimaVersaoModeloVista = 0;
  let versaoEnviadaAoWorker = 0;
  let exigeSnapshotCompleto = true;
  let lotesEdicaoPendentes = [];
  let temporizadorSincronizacaoJava = null;
  let temporizadorAnuncioAnalise = null;
  let sequenciaConsultaWorker = 0;
  let pedidoNavegacaoAtivo = null;
  let chaveUltimoAnuncioAnalise = '';
  const consultasSimbolosPendentes = new Map();
  const consultasEstruturaPendentes = new Map();
  let estruturaExibida = null;
  let sequenciaLocalizacao = 0;
  let cargaDoHost = null;
  const limiteDoContexto = 1000;

  function abreviarTexto(texto, limite) {
    if (texto.length <= limite) {
      return texto;
    }
    let corte = limite - 1;
    const ultimo = texto.charCodeAt(corte - 1);
    if (ultimo >= 0xd800 && ultimo <= 0xdbff) {
      corte -= 1;
    }
    return texto.slice(0, corte) + '…';
  }

  function anunciar(texto) {
    const regiao = document.getElementById('anuncios');
    if (!regiao || typeof texto !== 'string' || !texto) {
      return;
    }
    anuncioAlternado = !anuncioAlternado;
    regiao.textContent = anuncioAlternado ? texto : texto + '\u00a0';
  }

  function enviarParaHost(payload) {
    if (window.chrome && window.chrome.webview) {
      window.chrome.webview.postMessage(payload);
    }
  }

  function obterEstadoPosicao() {
    if (!editor) {
      return { linha: 1, coluna: 1, tamanhoSelecao: 0, totalLinhas: 1, textoLinha: '' };
    }
    const model = editor.getModel();
    const posicao = editor.getPosition() || { lineNumber: 1, column: 1 };
    const selecao = editor.getSelection();
    const tamanhoSelecao = selecao && model ? model.getValueInRange(selecao).length : 0;
    const totalLinhas = model ? model.getLineCount() : 1;
    const textoLinha = model ? model.getLineContent(posicao.lineNumber) : '';
    return {
      linha: posicao.lineNumber,
      coluna: posicao.column,
      tamanhoSelecao: tamanhoSelecao,
      totalLinhas: totalLinhas,
      textoLinha: textoLinha
    };
  }

  function notificarPosicao() {
    if (!editor) {
      return;
    }
    const estado = obterEstadoPosicao();
    enviarParaHost({
      tipo: 'posicaoAlterada',
      idDocumento: idDocumentoAtual,
      linha: estado.linha,
      coluna: estado.coluna,
      tamanhoSelecao: estado.tamanhoSelecao,
      totalLinhas: estado.totalLinhas,
      textoLinha: estado.textoLinha
    });
  }

  function notificarConteudo() {
    if (!editor) {
      return;
    }
    const model = editor.getModel();
    if (!model) {
      return;
    }
    const estado = obterEstadoPosicao();
    revisaoAtual += 1;
    const versao = model.getAlternativeVersionId();
    const modificado = versao !== versaoInicialId;
    const comprimentoEmCaracteres = model.getValueLength();
    enviarParaHost({
      tipo: 'conteudoAlterado',
      idDocumento: idDocumentoAtual,
      revisao: revisaoAtual,
      versao: versao,
      modificado: modificado,
      comprimentoEmCaracteres: comprimentoEmCaracteres,
      linha: estado.linha,
      coluna: estado.coluna,
      tamanhoSelecao: estado.tamanhoSelecao,
      totalLinhas: estado.totalLinhas
    });
  }

  function comprimentoDoModelo() {
    const model = editor ? editor.getModel() : null;
    return model ? model.getValueLength() : 0;
  }

  function cancelarMedicaoDeEdicao() {
    if (quadroDeMedicao !== null) {
      cancelAnimationFrame(quadroDeMedicao);
      quadroDeMedicao = null;
    }
  }

  function medirEdicaoAteOProximoQuadro() {
    if (quadroDeMedicao !== null || document.hidden) {
      return;
    }
    const inicio = performance.now();
    const idDocumentoMedido = idDocumentoAtual;
    quadroDeMedicao = requestAnimationFrame(function () {
      quadroDeMedicao = null;
      enviarParaHost({
        tipo: 'metricaRegistrada',
        idDocumento: idDocumentoMedido,
        operacao: 'Edição até o próximo quadro do navegador',
        duracaoMs: performance.now() - inicio,
        comprimentoEmCaracteres: comprimentoDoModelo()
      });
    });
  }

  function calcularPosicaoFinal(inicio, texto) {
    let linha = inicio.row;
    let coluna = inicio.column;
    for (let i = 0; i < texto.length; i += 1) {
      const codigo = texto.charCodeAt(i);
      if (codigo === 13) {
        if (i + 1 < texto.length && texto.charCodeAt(i + 1) === 10) {
          i += 1;
        }
        linha += 1;
        coluna = 0;
      } else if (codigo === 10) {
        linha += 1;
        coluna = 0;
      } else {
        coluna += 1;
      }
    }
    return { row: linha, column: coluna };
  }

  function converterMudancaMonaco(mudanca) {
    const startPosition = {
      row: mudanca.range.startLineNumber - 1,
      column: mudanca.range.startColumn - 1
    };
    const oldEndPosition = {
      row: mudanca.range.endLineNumber - 1,
      column: mudanca.range.endColumn - 1
    };
    const texto = typeof mudanca.text === 'string' ? mudanca.text : '';
    return {
      startIndex: mudanca.rangeOffset,
      oldEndIndex: mudanca.rangeOffset + mudanca.rangeLength,
      newEndIndex: mudanca.rangeOffset + texto.length,
      startPosition: startPosition,
      oldEndPosition: oldEndPosition,
      newEndPosition: calcularPosicaoFinal(startPosition, texto)
    };
  }

  function cancelarNavegacaoJava() {
    pedidoNavegacaoAtivo = null;
    limparTemporizadoresNavegacaoJava();
  }

  function limparTemporizadoresNavegacaoJava() {
    if (temporizadorAnuncioAnalise !== null) {
      clearTimeout(temporizadorAnuncioAnalise);
      temporizadorAnuncioAnalise = null;
    }
  }

  function limparTemporizadorSincronizacaoJava() {
    if (temporizadorSincronizacaoJava !== null) {
      clearTimeout(temporizadorSincronizacaoJava);
      temporizadorSincronizacaoJava = null;
    }
  }

  function encerrarConsultasSimbolosPendentes() {
    consultasEstruturaPendentes.forEach(consulta => consulta.resolver(null));
    consultasEstruturaPendentes.clear();
    estruturaExibida = null;
    consultasSimbolosPendentes.forEach(function (consulta) {
      consulta.resolver([]);
    });
    consultasSimbolosPendentes.clear();
  }

  function cancelarOperacoesJavaPendentes() {
    limparTemporizadorSincronizacaoJava();
    limparTemporizadoresNavegacaoJava();
    pedidoNavegacaoAtivo = null;
    chaveUltimoAnuncioAnalise = '';
    lotesEdicaoPendentes = [];
    encerrarConsultasSimbolosPendentes();
    mensagensJavaPendentes = [];
    sincronizacaoJavaEmAndamento = false;
    sincronizacaoJavaPendente = false;
    workerJavaFalhou = false;
  }

  function reiniciarWorkerJava(notificarFalhaNavegacao) {
    clearTimeout(prazoMensagemJava);
    prazoMensagemJava = null;
    mensagemJavaEmAndamento = false;
    mensagensJavaPendentes = [];
    const pendente = pedidoNavegacaoAtivo;
    limparTemporizadoresNavegacaoJava();
    pedidoNavegacaoAtivo = null;
    encerrarConsultasSimbolosPendentes();
    if (workerJava) {
      try {
        workerJava.terminate();
      } catch {
      }
      workerJava = null;
    }
    sincronizacaoJavaEmAndamento = false;
    sincronizacaoJavaPendente = false;
    versaoEnviadaAoWorker = 0;
    exigeSnapshotCompleto = true;
    lotesEdicaoPendentes = [];

    if (notificarFalhaNavegacao && pendente && pendente.idDocumento === idDocumentoAtual && pendente.geracao === geracaoDocumento) {
      const model = editor ? editor.getModel() : null;
      enviarParaHost({
        tipo: 'navegacaoDeclaracao',
        idDocumento: idDocumentoAtual,
        versao: model ? model.getAlternativeVersionId() : 1,
        revisao: pendente.versao,
        pedido: pendente.pedidoAoHost,
        origemAtalho: pendente.origemAtalho,
        situacao: 'indisponivel'
      });
    }
  }

  function invalidarIndiceJava() {
    versaoEnviadaAoWorker = 0;
    exigeSnapshotCompleto = true;
    lotesEdicaoPendentes = [];
  }

  function tratarMensagemDoWorkerJava(evento) {
    if (evento.target !== workerJava) {
      return;
    }
    const dados = evento.data;
    if (!dados || typeof dados.tipo !== 'string') {
      return;
    }

    if (dados.tipo === 'mensagemConcluida') {
      mensagemJavaEmAndamento = false;
      clearTimeout(prazoMensagemJava);
      prazoMensagemJava = null;
      const proxima = mensagensJavaPendentes.shift();
      if (proxima) {
        enviarAoWorkerJava(proxima);
      }
      return;
    }

    if (dados.tipo === 'indiceAtualizado' || dados.tipo === 'erroWorker') {
      if (dados.idDocumento !== idDocumentoAtual || dados.geracao !== geracaoDocumento) {
        return;
      }
      sincronizacaoJavaEmAndamento = false;
      if (sincronizacaoJavaPendente) {
        sincronizacaoJavaPendente = false;
        agendarSincronizacaoJava();
      }
    }

    if (dados.tipo === 'erroWorker') {
      invalidarIndiceJava();
      return;
    }

    if (dados.tipo === 'resultadoEstrutura') {
      const consulta = consultasEstruturaPendentes.get(dados.idConsulta);
      if (!consulta) { return; }
      const model = editor ? editor.getModel() : null;
      const vigente = model && dados.idDocumento === idDocumentoAtual
        && dados.geracao === geracaoDocumento && dados.versao === model.getVersionId();
      if (dados.situacao === 'desatualizado' || dados.situacao === 'indisponivel') {
        invalidarIndiceJava();
      }
      consulta.resolver(vigente && dados.situacao === 'pronta' ? dados : null);
      return;
    }

    if (dados.tipo === 'resultadoSimbolos') {
      const consulta = consultasSimbolosPendentes.get(dados.idConsulta);
      if (!consulta) {
        return;
      }
      consultasSimbolosPendentes.delete(dados.idConsulta);
      if (dados.idDocumento !== idDocumentoAtual || dados.geracao !== geracaoDocumento) {
        consulta.resolver([]);
        return;
      }
      const model = editor ? editor.getModel() : null;
      if (!model || model.getVersionId() !== dados.versao) {
        consulta.resolver([]);
        return;
      }
      if (dados.situacao === 'desatualizado' || dados.situacao === 'indisponivel') {
        invalidarIndiceJava();
      }
      consulta.resolver(converterParaSimbolosMonaco(Array.isArray(dados.simbolos) ? dados.simbolos : []));
      return;
    }

    if (dados.tipo !== 'resultadoNavegacao') {
      return;
    }

    if (!pedidoNavegacaoAtivo || pedidoNavegacaoAtivo.idConsulta !== dados.idConsulta) {
      return;
    }

    const concluido = pedidoNavegacaoAtivo;
    pedidoNavegacaoAtivo = null;
    limparTemporizadoresNavegacaoJava();

    if (dados.idDocumento !== idDocumentoAtual || dados.geracao !== geracaoDocumento) {
      return;
    }

    const model = editor ? editor.getModel() : null;
    if (!model || model.getVersionId() !== dados.versao || concluido.versao !== dados.versao) {
      return;
    }

    {
      const posicaoAtual = editor.getPosition() || { lineNumber: 1, column: 1 };
      if (model.getOffsetAt(posicaoAtual) !== concluido.offsetOrigem) {
        return;
      }
    }

    if (dados.situacao === 'desatualizado' || dados.situacao === 'indisponivel') {
      invalidarIndiceJava();
      if (!concluido.tentativa) {
        solicitarNavegacaoDeclaracao(concluido.direcao, concluido.origemAtalho,
          concluido.focarAoEncontrar, concluido.pedidoAoHost, 1);
        return;
      }
      dados.situacao = 'indisponivel';
    }

    if (dados.situacao === 'encontrada' && dados.alvo && typeof dados.alvo.nomeInicioIndice === 'number') {
      const destino = model.getPositionAt(dados.alvo.nomeInicioIndice);
      editor.setPosition(destino);
      editor.revealPositionInCenterIfOutsideViewport(destino);
      enviarParaHost({
        tipo: 'navegacaoDeclaracao',
        idDocumento: idDocumentoAtual,
        versao: model.getAlternativeVersionId(),
        revisao: dados.versao,
        pedido: concluido.pedidoAoHost,
        origemAtalho: concluido.origemAtalho,
        situacao: 'encontrada',
        tipoDeclaracao: dados.alvo.rotuloTipo,
        nomeDeclaracao: dados.alvo.nome,
        linha: destino.lineNumber,
        coluna: destino.column
      });
      return;
    }

    enviarParaHost({
      tipo: 'navegacaoDeclaracao',
      idDocumento: idDocumentoAtual,
      versao: model.getAlternativeVersionId(),
      revisao: dados.versao,
      pedido: concluido.pedidoAoHost,
      origemAtalho: concluido.origemAtalho,
      situacao: typeof dados.situacao === 'string' ? dados.situacao : 'indisponivel'
    });
  }

  function enviarAoWorkerJava(mensagem) {
    const worker = garantirWorkerJava();
    if (!worker) {
      return;
    }
    if (mensagemJavaEmAndamento) {
      const substituida = mensagensJavaPendentes.find(item => item.acao === mensagem.acao);
      if (substituida && !mensagem.sincronizacao && substituida.sincronizacao
        && substituida.idDocumento === mensagem.idDocumento
        && substituida.geracao === mensagem.geracao
        && substituida.versao === mensagem.versao) {
        mensagem.sincronizacao = substituida.sincronizacao;
      }
      if (substituida && consultasEstruturaPendentes.has(substituida.idConsulta)) {
        consultasEstruturaPendentes.get(substituida.idConsulta).resolver(null);
      }
      if (substituida && substituida.acao === 'simbolos') {
        const consulta = consultasSimbolosPendentes.get(substituida.idConsulta);
        if (consulta) {
          consulta.resolver([]);
        }
      }
      if (substituida) {
        mensagensJavaPendentes[mensagensJavaPendentes.indexOf(substituida)] = mensagem;
      } else {
        mensagensJavaPendentes.push(mensagem);
      }
      return;
    }
    mensagemJavaEmAndamento = true;
    prazoMensagemJava = setTimeout(function () {
      workerJavaFalhou = true;
      reiniciarWorkerJava(true);
    }, prazoRespostaWorkerMs);
    worker.postMessage(mensagem);
  }

  function garantirWorkerJava(tentarNovamente = false) {
    if (tentarNovamente) {
      workerJavaFalhou = false;
    }
    if (workerJavaFalhou) {
      return null;
    }
    if (workerJava) {
      return workerJava;
    }
    try {
      const criado = new Worker(urlWorkerJava, { type: 'module' });
      criado.addEventListener('message', tratarMensagemDoWorkerJava);
      criado.addEventListener('error', function () {
        if (criado !== workerJava) { return; }
        workerJavaFalhou = true;
        reiniciarWorkerJava(true);
      });
      criado.addEventListener('messageerror', function () {
        if (criado !== workerJava) { return; }
        workerJavaFalhou = true;
        reiniciarWorkerJava(true);
      });
      workerJava = criado;
      workerJavaFalhou = false;
      return criado;
    } catch {
      workerJavaFalhou = true;
      return null;
    }
  }

  function consumirPacoteSincronizacao(model) {
    if (!model || linguagemAtual !== 'java' || !idDocumentoAtual || idDocumentoAtual === 'sem-arquivo') {
      return null;
    }
    limparTemporizadorSincronizacaoJava();
    const versaoModelo = model.getVersionId();
    if (!exigeSnapshotCompleto && versaoEnviadaAoWorker === versaoModelo && lotesEdicaoPendentes.length === 0) {
      return null;
    }
    const usarSnapshot = exigeSnapshotCompleto || versaoEnviadaAoWorker === 0;
    const lotes = usarSnapshot ? null : lotesEdicaoPendentes.slice();
    lotesEdicaoPendentes = [];
    exigeSnapshotCompleto = false;
    versaoEnviadaAoWorker = versaoModelo;
    return {
      acao: 'sincronizar',
      idDocumento: idDocumentoAtual,
      geracao: geracaoDocumento,
      versao: versaoModelo,
      texto: model.getValue(),
      forcarSnapshot: usarSnapshot,
      lotesDeEdicao: lotes
    };
  }

  function sincronizarJavaAgora() {
    if (sincronizacaoJavaEmAndamento) {
      sincronizacaoJavaPendente = true;
      return;
    }
    const model = editor ? editor.getModel() : null;
    if (!model || linguagemAtual !== 'java') {
      return;
    }
    const worker = garantirWorkerJava();
    if (!worker) {
      return;
    }
    const pacote = consumirPacoteSincronizacao(model);
    if (pacote) {
      sincronizacaoJavaEmAndamento = true;
      enviarAoWorkerJava(pacote);
    }
  }

  function agendarSincronizacaoJava() {
    limparTemporizadorSincronizacaoJava();
    temporizadorSincronizacaoJava = setTimeout(function () {
      temporizadorSincronizacaoJava = null;
      sincronizarJavaAgora();
    }, debounceAnaliseJavaMs);
  }

  function solicitarNavegacaoDeclaracao(direcao, origemAtalho, focarAoEncontrar, pedidoDoHost, tentativa = 0) {
    const model = editor ? editor.getModel() : null;
    const idConsulta = ++sequenciaConsultaWorker;
    const pedidoAoHost = typeof pedidoDoHost === 'number' && pedidoDoHost >= 1 ? pedidoDoHost : idConsulta;

    if (!model || !idDocumentoAtual || idDocumentoAtual === 'sem-arquivo') {
      enviarParaHost({
        tipo: 'navegacaoDeclaracao',
        idDocumento: idDocumentoAtual || 'sem-arquivo',
        versao: model ? model.getAlternativeVersionId() : 1,
        revisao: model ? model.getVersionId() : 1,
        pedido: pedidoAoHost,
        origemAtalho: origemAtalho === true,
        situacao: 'indisponivel'
      });
      return;
    }

    if (linguagemAtual !== 'java') {
      enviarParaHost({
        tipo: 'navegacaoDeclaracao',
        idDocumento: idDocumentoAtual,
        versao: model.getAlternativeVersionId(),
        revisao: model.getVersionId(),
        pedido: pedidoAoHost,
        origemAtalho: origemAtalho === true,
        situacao: 'linguagemNaoSuportada'
      });
      return;
    }

    const worker = garantirWorkerJava(true);
    if (!worker || workerJavaFalhou) {
      enviarParaHost({
        tipo: 'navegacaoDeclaracao',
        idDocumento: idDocumentoAtual,
        versao: model.getAlternativeVersionId(),
        revisao: model.getVersionId(),
        pedido: pedidoAoHost,
        origemAtalho: origemAtalho === true,
        situacao: 'indisponivel'
      });
      return;
    }

    limparTemporizadoresNavegacaoJava();
    const versaoModelo = model.getVersionId();
    const posicaoAtual = editor.getPosition() || { lineNumber: 1, column: 1 };
    const offsetOrigem = model.getOffsetAt(posicaoAtual);
    const sincronizacao = consumirPacoteSincronizacao(model);

    pedidoNavegacaoAtivo = {
      idConsulta: idConsulta,
      tentativa: tentativa,
      pedidoAoHost: pedidoAoHost,
      idDocumento: idDocumentoAtual,
      geracao: geracaoDocumento,
      versao: versaoModelo,
      offsetOrigem: offsetOrigem,
      direcao: direcao === 'anterior' ? 'anterior' : 'proxima',
      origemAtalho: origemAtalho === true,
      focarAoEncontrar: focarAoEncontrar === true
    };

    const chaveAnuncio = idDocumentoAtual + ':' + geracaoDocumento + ':' + versaoModelo;
    temporizadorAnuncioAnalise = setTimeout(function () {
      temporizadorAnuncioAnalise = null;
      if (!pedidoNavegacaoAtivo
        || pedidoNavegacaoAtivo.idConsulta !== idConsulta
        || chaveUltimoAnuncioAnalise === chaveAnuncio) {
        return;
      }
      const modeloVigente = editor ? editor.getModel() : null;
      if (!modeloVigente || modeloVigente.getVersionId() !== versaoModelo) {
        return;
      }
      chaveUltimoAnuncioAnalise = chaveAnuncio;
      enviarParaHost({
        tipo: 'navegacaoDeclaracao',
        idDocumento: idDocumentoAtual,
        versao: modeloVigente.getAlternativeVersionId(),
        revisao: versaoModelo,
        pedido: pedidoAoHost,
        origemAtalho: origemAtalho === true,
        situacao: 'analisando'
      });
    }, atrasoAnuncioAnaliseMs);

    enviarAoWorkerJava({
      acao: 'navegar',
      idConsulta: idConsulta,
      idDocumento: idDocumentoAtual,
      geracao: geracaoDocumento,
      versao: versaoModelo,
      direcao: pedidoNavegacaoAtivo.direcao,
      offsetOrigem: offsetOrigem,
      sincronizacao: sincronizacao
    });
  }

  function mapearSymbolKindMonaco(tipoNo) {
    const tipos = monaco.languages.SymbolKind;
    switch (tipoNo) {
      case 'class_declaration':
        return tipos.Class;
      case 'interface_declaration':
      case 'annotation_type_declaration':
        return tipos.Interface;
      case 'enum_declaration':
        return tipos.Enum;
      case 'record_declaration':
        return tipos.Struct;
      case 'constructor_declaration':
      case 'compact_constructor_declaration':
        return tipos.Constructor;
      default:
        return tipos.Method;
    }
  }

  function converterParaSimbolosMonaco(declaracoes) {
    const mapa = new Map();
    const raizes = [];

    for (let i = 0; i < declaracoes.length; i += 1) {
      const item = declaracoes[i];
      const simbolo = {
        name: item.nome,
        detail: item.rotuloTipo,
        kind: mapearSymbolKindMonaco(item.tipoNo),
        tags: [],
        range: new monaco.Range(item.inicioLinha, item.inicioColuna, item.fimLinha, item.fimColuna),
        selectionRange: new monaco.Range(item.nomeInicioLinha, item.nomeInicioColuna, item.nomeFimLinha, item.nomeFimColuna),
        children: []
      };
      mapa.set(item.id, simbolo);
      if (item.idPai !== null && mapa.has(item.idPai)) {
        mapa.get(item.idPai).children.push(simbolo);
      } else {
        raizes.push(simbolo);
      }
    }

    return raizes;
  }

  function registrarProvedorDeSimbolosJava() {
    monaco.languages.registerDocumentSymbolProvider('java', {
      provideDocumentSymbols: function (model, token) {
        if (!editor || editor.getModel() !== model || linguagemAtual !== 'java' || !idDocumentoAtual || idDocumentoAtual === 'sem-arquivo') {
          return Promise.resolve([]);
        }
        const worker = garantirWorkerJava();
        if (!worker) {
          return Promise.resolve([]);
        }
        const idConsulta = ++sequenciaConsultaWorker;
        const versaoModelo = model.getVersionId();
        const sincronizacao = consumirPacoteSincronizacao(model);

        return new Promise(function (resolve) {
          let encerrada = false;
          function finalizar(simbolos) {
            if (encerrada) {
              return;
            }
            encerrada = true;
            consultasSimbolosPendentes.delete(idConsulta);
            resolve(simbolos);
          }

          consultasSimbolosPendentes.set(idConsulta, { resolver: finalizar });
          if (token && typeof token.onCancellationRequested === 'function') {
            token.onCancellationRequested(function () {
              finalizar([]);
            });
          }

          enviarAoWorkerJava({
            acao: 'simbolos',
            idConsulta: idConsulta,
            idDocumento: idDocumentoAtual,
            geracao: geracaoDocumento,
            versao: versaoModelo,
            limite: limiteSimbolosProvider,
            sincronizacao: sincronizacao
          });
        });
      }
    });
  }

  function rotuloDaSugestao(item) {
    const rotulo = item && item.completion ? item.completion.label : '';
    if (typeof rotulo === 'string') {
      return rotulo;
    }
    return rotulo && typeof rotulo.label === 'string' ? rotulo.label : '';
  }

  function detalheDaSugestao(item) {
    const detalhe = item && item.completion ? item.completion.detail : '';
    return typeof detalhe === 'string' ? detalhe : '';
  }

  function cancelarAnuncioDeSugestao() {
    if (temporizadorDeSugestao !== null) {
      clearTimeout(temporizadorDeSugestao);
      temporizadorDeSugestao = null;
    }
  }

  function sugestaoFocadaAtual() {
    return janelaDeSugestoes ? janelaDeSugestoes.getFocusedItem() : undefined;
  }

  function anunciarSugestaoFocada(evento) {
    cancelarAnuncioDeSugestao();
    const rotulo = rotuloDaSugestao(evento.item);
    const total = evento.model && evento.model.items ? evento.model.items.length : 0;
    const posicao = evento.index + 1;
    const chave = JSON.stringify([rotulo, detalheDaSugestao(evento.item), posicao, total]);
    if (!rotulo || total < 1 || chave === ultimaSugestaoAnunciada || edicaoBloqueada) {
      return;
    }
    const detalhe = detalheDaSugestao(evento.item);
    const idDocumentoDaSugestao = idDocumentoAtual;
    temporizadorDeSugestao = setTimeout(function () {
      temporizadorDeSugestao = null;
      const atual = sugestaoFocadaAtual();
      if (!atual || atual.item !== evento.item || edicaoBloqueada || idDocumentoDaSugestao !== idDocumentoAtual) {
        return;
      }
      ultimaSugestaoAnunciada = chave;
      enviarParaHost({
        tipo: 'sugestaoFocada',
        idDocumento: idDocumentoAtual,
        texto: rotulo,
        detalhe: detalhe,
        posicao: posicao,
        total: total,
        comInstrucao: instrucaoDeSugestaoPendente
      });
      instrucaoDeSugestaoPendente = false;
    }, 150);
  }

  function fecharSugestoes() {
    cancelarAnuncioDeSugestao();
    if (editor) {
      editor.trigger('host', 'hideSuggestWidget', null);
    }
  }

  function acompanharSugestoes() {
    const controlador = editor.getContribution('editor.contrib.suggestController');
    if (!controlador || !controlador.widget) {
      return;
    }
    janelaDeSugestoes = controlador.widget.value;
    janelaDeSugestoes.onDidHide(function () {
      instrucaoDeSugestaoPendente = true;
      ultimaSugestaoAnunciada = '';
      cancelarAnuncioDeSugestao();
    });
    janelaDeSugestoes.onDidFocus(anunciarSugestaoFocada);
    controlador.onWillInsertSuggestItem(function (evento) {
      cancelarAnuncioDeSugestao();
      const rotulo = rotuloDaSugestao(evento.item);
      if (rotulo) {
        enviarParaHost({ tipo: 'sugestaoAceita', idDocumento: idDocumentoAtual, texto: rotulo });
      }
    });
  }

  function aplicarModoTab(novoValor, notificarHost) {
    tabMoveFoco = Boolean(novoValor);
    if (editor) {
      editor.updateOptions({ tabFocusMode: tabMoveFoco });
    }
    if (notificarHost) {
      enviarParaHost({
        tipo: 'modoTabAlterado',
        tabMoveFoco: tabMoveFoco
      });
    }
  }

  function carregarDocumento(mensagem) {
    if (!editor) {
      return;
    }
    cancelarMedicaoDeEdicao();
    cancelarOperacoesJavaPendentes();
    const inicio = performance.now();
    geracaoDocumento += 1;
    idDocumentoAtual = mensagem.idDocumento || '';
    cargaDoHost = typeof mensagem.carga === 'number' ? mensagem.carga : null;
    const textoCarregado = typeof mensagem.texto === 'string' ? mensagem.texto : '';
    revisaoAtual = 1;
    const linguagem = mensagem.linguagem || 'plaintext';
    linguagemAtual = linguagem;
    if (temporizadorAlteracao !== null) {
      clearTimeout(temporizadorAlteracao);
      temporizadorAlteracao = null;
    }
    documentoSomenteLeitura = mensagem.somenteLeitura === true;
    edicaoBloqueada = false;
    substituicaoAntesDoBloqueio = false;
    focoAntesDoBloqueio = null;
    editor.updateOptions({
      readOnly: documentoSomenteLeitura,
      ariaLabel: typeof mensagem.rotulo === 'string' && mensagem.rotulo ? mensagem.rotulo : 'Editor de código'
    });

    ignorarEventoAlteracao = true;
    try {
      const modeloAnterior = editor.getModel();
      const novoModelo = monaco.editor.createModel(textoCarregado, linguagem);
      versaoInicialId = novoModelo.getAlternativeVersionId();
      ultimaVersaoModeloVista = novoModelo.getVersionId();
      versaoEnviadaAoWorker = 0;
      exigeSnapshotCompleto = true;
      editor.setModel(novoModelo);
      if (modeloAnterior) {
        modeloAnterior.dispose();
      }
      decoracoesDasMarcas = null;
      aplicarMarcas();
      editor.setPosition({ lineNumber: 1, column: 1 });
      editor.revealLine(1);
    } finally {
      ignorarEventoAlteracao = false;
    }

    if (linguagem === 'java' && idDocumentoAtual && idDocumentoAtual !== 'sem-arquivo') {
      sincronizarJavaAgora();
    } else if (workerJava) {
      enviarAoWorkerJava({ acao: 'limpar', geracao: geracaoDocumento });
    }

    if (typeof mensagem.tabMoveFoco === 'boolean') {
      aplicarModoTab(mensagem.tabMoveFoco, false);
    }

    const duracao = performance.now() - inicio;
    enviarParaHost({
      tipo: 'metricaRegistrada',
      idDocumento: idDocumentoAtual,
      operacao: 'Abertura de documento',
      duracaoMs: duracao,
      comprimentoEmCaracteres: comprimentoDoModelo()
    });
    enviarParaHost({
      tipo: 'documentoCarregado',
      idDocumento: idDocumentoAtual,
      versao: versaoInicialId
    });
    notificarPosicao();
  }

  function enviarTextoAtual(mensagem) {
    const model = editor ? editor.getModel() : null;
    if (!model || typeof mensagem.pedido !== 'number') {
      return;
    }
    enviarParaHost({
      tipo: 'textoAtual',
      idDocumento: idDocumentoAtual,
      pedido: mensagem.pedido,
      versao: model.getAlternativeVersionId(),
      texto: model.getValue()
    });
  }

  function estadoDaBusca() {
    const controlador = editor ? editor.getContribution('editor.contrib.findController') : null;
    return controlador && typeof controlador.getState === 'function' ? controlador.getState() : null;
  }

  function aplicarBloqueio(bloquear) {
    if (!editor) {
      return;
    }
    const busca = estadoDaBusca();
    if (bloquear && !edicaoBloqueada) {
      substituicaoAntesDoBloqueio = Boolean(busca && busca.isRevealed && busca.isReplaceRevealed);
      focoAntesDoBloqueio = substituicaoAntesDoBloqueio ? document.activeElement : null;
    }
    edicaoBloqueada = bloquear;
    if (bloquear) {
      fecharSugestoes();
    }
    editor.updateOptions({ readOnly: documentoSomenteLeitura || edicaoBloqueada });
    if (!bloquear && substituicaoAntesDoBloqueio && busca && !documentoSomenteLeitura) {
      busca.change({ isReplaceRevealed: true }, false);
      const focoAnterior = focoAntesDoBloqueio;
      const focoNoDesbloqueio = document.hasFocus() ? document.activeElement : null;
      requestAnimationFrame(function () {
        if (focoAnterior && focoAnterior.isConnected && focoNoDesbloqueio && document.hasFocus()
          && document.activeElement === focoNoDesbloqueio && focoNoDesbloqueio !== focoAnterior) {
          focoAnterior.focus();
        }
      });
    }
    if (!bloquear) {
      substituicaoAntesDoBloqueio = false;
      focoAntesDoBloqueio = null;
    }
  }

  function aplicarMarcas() {
    const model = editor ? editor.getModel() : null;
    if (!model) {
      return;
    }
    const total = model.getLineCount();
    const decoracoes = [];
    const textoSalvo = model.getAlternativeVersionId() === versaoInicialId;
    const linhasVisiveis = textoSalvo ? marcasDoHost.linhas : [];
    linhasVisiveis.forEach(function (linha) {
      if (linha >= 1 && linha <= total) {
        decoracoes.push({
          range: new monaco.Range(linha, 1, linha, 1),
          options: { isWholeLine: true, glyphMarginClassName: 'marca-breakpoint' }
        });
      }
    });
    const pausada = marcasDoHost.linhaPausada;
    if (textoSalvo && typeof pausada === 'number' && pausada >= 1 && pausada <= total) {
      decoracoes.push({
        range: new monaco.Range(pausada, 1, pausada, 1),
        options: { isWholeLine: true, className: 'linha-pausada', glyphMarginClassName: 'marca-pausa' }
      });
    }
    if (decoracoesDasMarcas) {
      decoracoesDasMarcas.set(decoracoes);
    } else {
      decoracoesDasMarcas = editor.createDecorationsCollection(decoracoes);
    }
  }

  function definirMarcas(mensagem) {
    marcasDoHost = {
      linhas: Array.isArray(mensagem.linhas) ? mensagem.linhas.filter(function (linha) { return typeof linha === 'number'; }) : [],
      linhaPausada: typeof mensagem.linha === 'number' ? mensagem.linha : null
    };
    aplicarMarcas();
  }

  function marcarSalvo(mensagem) {
    if (mensagem.idDocumento === idDocumentoAtual && typeof mensagem.versao === 'number') {
      versaoInicialId = mensagem.versao;
      aplicarMarcas();
    }
  }

  function consultarEstruturaJava(acao, filtro, prazo = prazoRespostaWorkerMs) {
    const model = editor ? editor.getModel() : null;
    if (!model || linguagemAtual !== 'java' || !garantirWorkerJava(true)) {
      return Promise.resolve(null);
    }
    const idConsulta = ++sequenciaConsultaWorker;
    return new Promise(resolve => {
      const temporizador = setTimeout(() => concluir(null), prazo);
      function concluir(resultado) {
        clearTimeout(temporizador);
        consultasEstruturaPendentes.delete(idConsulta);
        resolve(resultado);
      }
      consultasEstruturaPendentes.set(idConsulta, { resolver: concluir });
      enviarAoWorkerJava({ acao, idConsulta, idDocumento: idDocumentoAtual,
        geracao: geracaoDocumento, versao: model.getVersionId(), filtro,
        offsetOrigem: model.getOffsetAt(editor.getPosition()),
        sincronizacao: consumirPacoteSincronizacao(model) });
    });
  }

  async function enviarEstrutura(mensagem) {
    if (mensagem.idDocumento !== idDocumentoAtual) { return; }
    const geracao = geracaoDocumento;
    const model = editor ? editor.getModel() : null;
    const revisao = model ? model.getVersionId() : 1;
    const versao = model ? model.getAlternativeVersionId() : 1;
    const resultado = await consultarEstruturaJava('estrutura', mensagem.texto);
    if (geracao !== geracaoDocumento || !model || model !== editor.getModel()) { return; }
    const pronta = resultado && revisao === model.getVersionId();
    estruturaExibida = pronta ? { ...resultado, pedido: mensagem.pedido } : null;
    enviarParaHost({ tipo: 'estruturaJava', idDocumento: idDocumentoAtual,
      pedido: mensagem.pedido, versao, revisao, geracao,
      situacao: linguagemAtual !== 'java' ? 'linguagemNaoSuportada' : pronta ? 'pronta' : 'indisponivel',
      itens: pronta ? resultado.itens : [], total: pronta ? resultado.total : 0,
      idAtual: pronta ? resultado.idAtual : null, parcial: pronta && resultado.parcial });
  }

  function irParaDeclaracao(mensagem) {
    const model = editor ? editor.getModel() : null;
    if (!model || mensagem.idDocumento !== idDocumentoAtual) { return; }
    const vigente = estruturaExibida && estruturaExibida.pedido === mensagem.consulta
      && estruturaExibida.geracao === geracaoDocumento && estruturaExibida.versao === model.getVersionId();
    const alvo = vigente ? estruturaExibida.itens.find(item => item.id === mensagem.idDeclaracao) : null;
    if (alvo) {
      const destino = { lineNumber: alvo.linha, column: alvo.coluna };
      editor.setPosition(destino);
      editor.revealPositionInCenterIfOutsideViewport(destino);
    }
    enviarParaHost({ tipo: 'navegacaoDeclaracao', idDocumento: idDocumentoAtual,
      versao: model.getAlternativeVersionId(), revisao: model.getVersionId(),
      pedido: mensagem.pedido, origemAtalho: false,
      situacao: alvo ? 'encontrada' : 'indisponivel',
      tipoDeclaracao: alvo?.tipo, nomeDeclaracao: alvo?.assinatura,
      linha: alvo?.linha, coluna: alvo?.coluna });
  }

  async function informarLocalizacao(mensagem) {
    const pedido = ++sequenciaLocalizacao;
    const model = editor.getModel();
    const geracao = geracaoDocumento;
    const revisao = model.getVersionId();
    const selecao = JSON.stringify(editor.getSelection());
    const idDocumento = idDocumentoAtual;
    const resultado = await consultarEstruturaJava('contexto', '', 1000);
    if (pedido !== sequenciaLocalizacao || geracao !== geracaoDocumento || idDocumento !== idDocumentoAtual
      || model !== editor.getModel() || !editor.hasWidgetFocus()) { return; }
    const inalterada = revisao === model.getVersionId() && selecao === JSON.stringify(editor.getSelection());
    if (!inalterada) {
      Object.assign(mensagem, obterEstadoPosicao(), { versao: model.getAlternativeVersionId() });
    }
    mensagem.contexto = inalterada && resultado && typeof resultado.contexto === 'string'
      ? abreviarTexto(resultado.contexto, limiteDoContexto) : null;
    enviarParaHost(mensagem);
  }

  function atalho(nome, tecla, codigoDom, ctrl, shift, alt) {
    return { nome: nome, tecla: tecla, codigoDom: codigoDom, ctrl: ctrl, shift: shift, alt: alt };
  }

  const atalhosReservados = [
    atalho('Ctrl+S', 'KeyS', 'KeyS', true, false, false),
    atalho('Ctrl+O', 'KeyO', 'KeyO', true, false, false),
    atalho('Ctrl+G', 'KeyG', 'KeyG', true, false, false),
    atalho('Ctrl+F12', 'F12', 'F12', true, false, false),
    atalho('Ctrl+L', 'KeyL', 'KeyL', true, false, false),
    atalho('Ctrl+J', 'KeyJ', 'KeyJ', true, false, false),
    atalho('Ctrl+F4', 'F4', 'F4', true, false, false),
    atalho('Ctrl+Shift+W', 'KeyW', 'KeyW', true, true, false),
    atalho('Ctrl+Shift+E', 'KeyE', 'KeyE', true, true, false),
    atalho('Alt+1', 'Digit1', 'Digit1', false, false, true),
    atalho('Alt+2', 'Digit2', 'Digit2', false, false, true),
    atalho('Alt+3', 'Digit3', 'Digit3', false, false, true),
    atalho('Alt+4', 'Digit4', 'Digit4', false, false, true),
    atalho('Alt+M', 'KeyM', 'KeyM', false, false, true),
    atalho('Ctrl+Tab', 'Tab', 'Tab', true, false, false),
    atalho('Ctrl+Shift+Tab', 'Tab', 'Tab', true, true, false),
    atalho('F5', 'F5', 'F5', false, false, false),
    atalho('Shift+F5', 'F5', 'F5', false, true, false),
    atalho('F6', 'F6', 'F6', false, false, false),
    atalho('F9', 'F9', 'F9', false, false, false),
    atalho('F10', 'F10', 'F10', false, false, false),
    atalho('F11', 'F11', 'F11', false, false, false),
    atalho('Shift+F11', 'F11', 'F11', false, true, false),
    atalho('Shift+F9', 'F9', 'F9', false, true, false),
    atalho('Shift+F10', 'F10', 'F10', false, true, false),
    atalho('Ctrl+F2', 'F2', 'F2', true, false, false)
  ];

  function dispararAtalhoReservado(nomeAtalho) {
    const mensagemDoAtalho = { tipo: 'atalhoReservado', atalho: nomeAtalho };
    if ((nomeAtalho === 'F9' || nomeAtalho === 'Ctrl+L') && editor) {
      const estado = obterEstadoPosicao();
      const modelo = editor.getModel();
      Object.assign(mensagemDoAtalho, estado, {
        idDocumento: idDocumentoAtual,
        versao: modelo ? modelo.getAlternativeVersionId() : null
      });
    }
    if (nomeAtalho === 'Ctrl+L' && editor && editor.getModel()) {
      informarLocalizacao(mensagemDoAtalho);
    } else {
      enviarParaHost(mensagemDoAtalho);
    }
  }

  function executarAcao(acao) {
    if (!editor) {
      return;
    }
    switch (acao) {
      case 'desfazer':
        editor.trigger('host', 'undo', null);
        break;
      case 'refazer':
        editor.trigger('host', 'redo', null);
        break;
      case 'indentar':
        editor.trigger('host', 'editor.action.indentLines', null);
        break;
      case 'desindentar':
        editor.trigger('host', 'editor.action.outdentLines', null);
        break;
      case 'consultarPosicao':
        notificarPosicao();
        break;
      default:
        break;
    }
  }

  function tratarMensagemDoHost(evento) {
    const mensagem = evento.data;
    if (!mensagem || typeof mensagem.tipo !== 'string') {
      return;
    }
    switch (mensagem.tipo) {
      case 'carregarDocumento':
        carregarDocumento(mensagem);
        break;
      case 'definirModoTab':
        aplicarModoTab(mensagem.tabMoveFoco, true);
        break;
      case 'irParaLinha':
        if (editor && typeof mensagem.linha === 'number') {
          const model = editor.getModel();
          if (typeof mensagem.idDocumento === 'string') {
            const versaoEsperada = typeof mensagem.versao === 'number' ? mensagem.versao : versaoInicialId;
            if (!model || mensagem.idDocumento !== idDocumentoAtual || model.getAlternativeVersionId() !== versaoEsperada) {
              break;
            }
          }
          const maximo = model ? model.getLineCount() : 1;
          const alvo = Math.max(1, Math.min(mensagem.linha, maximo));
          editor.setPosition({ lineNumber: alvo, column: 1 });
          editor.revealLineInCenter(alvo);
          if (mensagem.focar !== false) {
            editor.focus();
          }
          notificarPosicao();
        }
        break;
      case 'cancelarNavegacaoDeclaracao':
        if (pedidoNavegacaoAtivo && !pedidoNavegacaoAtivo.origemAtalho
          && pedidoNavegacaoAtivo.pedidoAoHost === mensagem.pedido) {
          cancelarNavegacaoJava();
        }
        break;
      case 'consultarEstruturaJava':
        enviarEstrutura(mensagem);
        break;
      case 'irParaDeclaracao':
        irParaDeclaracao(mensagem);
        break;
      case 'navegarDeclaracao':
        if (typeof mensagem.idDocumento === 'string' && mensagem.idDocumento !== idDocumentoAtual) {
          break;
        }
        solicitarNavegacaoDeclaracao(
          mensagem.direcao === 'anterior' ? 'anterior' : 'proxima',
          false,
          mensagem.focar === true,
          mensagem.pedido
        );
        break;
      case 'focarEditor':
        if (typeof mensagem.carga === 'number'
          && (mensagem.carga !== cargaDoHost || mensagem.idDocumento !== idDocumentoAtual)) {
          break;
        }
        if (editor) {
          editor.focus();
        }
        break;
      case 'abrirBusca':
        if (editor) {
          const acaoBusca = mensagem.substituir
            ? 'editor.action.startFindReplaceAction'
            : 'actions.find';
          editor.focus();
          editor.trigger('host', acaoBusca, null);
        }
        break;
      case 'executarAcao':
        executarAcao(mensagem.acao);
        break;
      case 'solicitarTexto':
        enviarTextoAtual(mensagem);
        break;
      case 'marcarSalvo':
        marcarSalvo(mensagem);
        break;
      case 'definirMarcas':
        definirMarcas(mensagem);
        break;
      case 'bloquearEdicao':
        aplicarBloqueio(mensagem.somenteLeitura === true);
        break;
      case 'anunciar':
        anunciar(mensagem.texto);
        break;
      default:
        break;
    }
  }

  window.addEventListener('keydown', function (eventoDom) {
    if (eventoDom.defaultPrevented || eventoDom.metaKey) {
      return;
    }
    const reservado = atalhosReservados.find(function (item) {
      return eventoDom.code === item.codigoDom
        && eventoDom.ctrlKey === item.ctrl
        && eventoDom.shiftKey === item.shift
        && eventoDom.altKey === item.alt;
    });
    if (!reservado) {
      return;
    }
    eventoDom.preventDefault();
    eventoDom.stopPropagation();
    if (!eventoDom.repeat) {
      dispararAtalhoReservado(reservado.nome);
    }
  });

  require.config({ paths: { vs: baseUrl } });
  require(['vs/editor/editor.main'], function () {
    const inicioCriacao = performance.now();
    const container = document.getElementById('container');

    editor = monaco.editor.create(container, {
      value: '',
      language: 'java',
      theme: 'vs',
      accessibilitySupport: 'on',
      ariaLabel: 'Editor de código',
      automaticLayout: true,
      fontFamily: 'Consolas, monospace',
      fontSize: 16,
      wordWrap: 'off',
      minimap: { enabled: false },
      glyphMargin: true,
      tabFocusMode: true,
      renderWhitespace: 'selection',
      detectIndentation: false,
      insertSpaces: true,
      tabSize: 4
    });

    registrarProvedorDeSimbolosJava();
    acompanharSugestoes();

    editor.onDidChangeModelContent(function (eventoAlteracao) {
      if (ignorarEventoAlteracao) {
        return;
      }
      cancelarNavegacaoJava();
      const model = editor.getModel();
      if (model) {
        const versaoAnterior = ultimaVersaoModeloVista;
        const versaoNova = model.getVersionId();
        ultimaVersaoModeloVista = versaoNova;

        if (linguagemAtual === 'java' && idDocumentoAtual && idDocumentoAtual !== 'sem-arquivo') {
          if (eventoAlteracao && eventoAlteracao.isFlush) {
            exigeSnapshotCompleto = true;
            lotesEdicaoPendentes = [];
          } else if (!exigeSnapshotCompleto && eventoAlteracao && Array.isArray(eventoAlteracao.changes)) {
            if (lotesEdicaoPendentes.length >= limiteLotesIncrementais) {
              exigeSnapshotCompleto = true;
              lotesEdicaoPendentes = [];
            } else {
              lotesEdicaoPendentes.push({
                deVersao: versaoAnterior,
                paraVersao: versaoNova,
                edicoes: eventoAlteracao.changes.map(converterMudancaMonaco)
              });
            }
          }
          agendarSincronizacaoJava();
        }
      }

      medirEdicaoAteOProximoQuadro();
      aplicarMarcas();
      if (temporizadorAlteracao !== null) {
        clearTimeout(temporizadorAlteracao);
      }
      temporizadorAlteracao = setTimeout(function () {
        temporizadorAlteracao = null;
        notificarConteudo();
      }, 60);
    });

    editor.onDidFocusEditorWidget(function () {
      enviarParaHost({ tipo: 'focoAlterado', focado: true });
    });

    editor.onDidBlurEditorWidget(function () {
      cancelarNavegacaoJava();
      enviarParaHost({ tipo: 'focoAlterado', focado: false });
    });

    editor.onDidChangeCursorSelection(function () {
      cancelarNavegacaoJava();
      if (!ignorarEventoAlteracao) {
        notificarPosicao();
      }
    });

    editor.onKeyDown(function (eventoTecla) {
      const ctrl = eventoTecla.ctrlKey && !eventoTecla.altKey && !eventoTecla.metaKey;
      const semModificadores = !eventoTecla.ctrlKey && !eventoTecla.altKey && !eventoTecla.metaKey;
      const somenteAlt = eventoTecla.altKey && !eventoTecla.ctrlKey && !eventoTecla.shiftKey && !eventoTecla.metaKey;

      if (somenteAlt && (eventoTecla.keyCode === monaco.KeyCode.UpArrow || eventoTecla.keyCode === monaco.KeyCode.DownArrow)) {
        eventoTecla.preventDefault();
        eventoTecla.stopPropagation();
        if (eventoTecla.browserEvent && eventoTecla.browserEvent.repeat) {
          return;
        }
        solicitarNavegacaoDeclaracao(
          eventoTecla.keyCode === monaco.KeyCode.UpArrow ? 'anterior' : 'proxima',
          true,
          false,
          null
        );
        return;
      }

      if (ctrl && !eventoTecla.shiftKey && eventoTecla.keyCode === monaco.KeyCode.KeyM) {
        eventoTecla.preventDefault();
        eventoTecla.stopPropagation();
        aplicarModoTab(!tabMoveFoco, true);
        return;
      }

      if (semModificadores && tabMoveFoco && !(!eventoTecla.shiftKey && sugestaoFocadaAtual()) && eventoTecla.keyCode === monaco.KeyCode.Tab) {
        eventoTecla.preventDefault();
        eventoTecla.stopPropagation();
        enviarParaHost({
          tipo: 'saidaDeFocoSolicitada',
          atalho: eventoTecla.shiftKey ? 'Shift+Tab' : 'Tab'
        });
        return;
      }

      const reservado = atalhosReservados.find(function (item) {
        return eventoTecla.keyCode === monaco.KeyCode[item.tecla]
          && eventoTecla.ctrlKey === item.ctrl
          && eventoTecla.shiftKey === item.shift
          && eventoTecla.altKey === item.alt
          && !eventoTecla.metaKey;
      });
      if (reservado) {
        eventoTecla.preventDefault();
        eventoTecla.stopPropagation();
        if (eventoTecla.browserEvent && eventoTecla.browserEvent.repeat) {
          return;
        }
        dispararAtalhoReservado(reservado.nome);
      }
    });

    if (window.chrome && window.chrome.webview) {
      window.chrome.webview.addEventListener('message', tratarMensagemDoHost);
    }

    document.addEventListener('visibilitychange', function () {
      if (document.hidden) {
        cancelarMedicaoDeEdicao();
      }
    });

    enviarParaHost({
      tipo: 'metricaRegistrada',
      operacao: 'Inicialização do Monaco',
      duracaoMs: performance.now() - inicioCriacao
    });

    enviarParaHost({
      tipo: 'editorPronto',
      tabMoveFoco: tabMoveFoco,
      versaoMonaco: '0.58.0'
    });
  });
})();
