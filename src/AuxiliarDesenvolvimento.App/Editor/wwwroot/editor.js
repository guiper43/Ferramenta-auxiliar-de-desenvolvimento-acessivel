(function () {
  'use strict';

  const baseUrl = 'https://editor.prototipo.local/monaco/vs';
  let editor = null;
  let idDocumentoAtual = '';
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
    const inicio = performance.now();
    idDocumentoAtual = mensagem.idDocumento || '';
    const textoCarregado = typeof mensagem.texto === 'string' ? mensagem.texto : '';
    revisaoAtual = 1;
    const linguagem = mensagem.linguagem || 'plaintext';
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
      editor.setModel(novoModelo);
      if (modeloAnterior) {
        modeloAnterior.dispose();
      }
      editor.setPosition({ lineNumber: 1, column: 1 });
      editor.revealLine(1);
    } finally {
      ignorarEventoAlteracao = false;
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

  function marcarSalvo(mensagem) {
    if (mensagem.idDocumento === idDocumentoAtual && typeof mensagem.versao === 'number') {
      versaoInicialId = mensagem.versao;
    }
  }

  const atalhosDeDepuracao = [
    { tecla: 'F5', shift: false, nome: 'F5' },
    { tecla: 'F5', shift: true, nome: 'Shift+F5' },
    { tecla: 'F6', shift: false, nome: 'F6' },
    { tecla: 'F10', shift: false, nome: 'F10' },
    { tecla: 'F11', shift: false, nome: 'F11' },
    { tecla: 'F11', shift: true, nome: 'Shift+F11' }
  ];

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
          const maximo = model ? model.getLineCount() : 1;
          const alvo = Math.max(1, Math.min(mensagem.linha, maximo));
          editor.setPosition({ lineNumber: alvo, column: 1 });
          editor.revealLineInCenter(alvo);
          editor.focus();
          notificarPosicao();
        }
        break;
      case 'focarEditor':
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
      case 'bloquearEdicao':
        aplicarBloqueio(mensagem.somenteLeitura === true);
        break;
      default:
        break;
    }
  }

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
      tabFocusMode: true,
      renderWhitespace: 'selection',
      detectIndentation: false,
      insertSpaces: true,
      tabSize: 4
    });

    acompanharSugestoes();

    editor.onDidChangeModelContent(function () {
      if (ignorarEventoAlteracao) {
        return;
      }
      medirEdicaoAteOProximoQuadro();
      if (temporizadorAlteracao !== null) {
        clearTimeout(temporizadorAlteracao);
      }
      temporizadorAlteracao = setTimeout(function () {
        temporizadorAlteracao = null;
        notificarConteudo();
      }, 60);
    });

    editor.onDidChangeCursorSelection(function () {
      if (!ignorarEventoAlteracao) {
        notificarPosicao();
      }
    });

    editor.onKeyDown(function (eventoTecla) {
      const ctrl = eventoTecla.ctrlKey && !eventoTecla.altKey && !eventoTecla.metaKey;
      const semModificadores = !eventoTecla.ctrlKey && !eventoTecla.altKey && !eventoTecla.metaKey;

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

      if (ctrl && !eventoTecla.shiftKey && eventoTecla.keyCode === monaco.KeyCode.KeyS) {
        eventoTecla.preventDefault();
        eventoTecla.stopPropagation();
        enviarParaHost({ tipo: 'atalhoReservado', atalho: 'Ctrl+S' });
        return;
      }

      if (ctrl && !eventoTecla.shiftKey && eventoTecla.keyCode === monaco.KeyCode.KeyP) {
        eventoTecla.preventDefault();
        eventoTecla.stopPropagation();
        enviarParaHost({ tipo: 'atalhoReservado', atalho: 'Ctrl+P' });
        return;
      }

      if (ctrl && !eventoTecla.shiftKey && eventoTecla.keyCode === monaco.KeyCode.KeyG) {
        eventoTecla.preventDefault();
        eventoTecla.stopPropagation();
        enviarParaHost({ tipo: 'atalhoReservado', atalho: 'Ctrl+G' });
        return;
      }

      if (ctrl && !eventoTecla.shiftKey && eventoTecla.keyCode === monaco.KeyCode.KeyL) {
        eventoTecla.preventDefault();
        eventoTecla.stopPropagation();
        enviarParaHost({ tipo: 'atalhoReservado', atalho: 'Ctrl+L' });
        return;
      }

      if (ctrl && !eventoTecla.shiftKey && eventoTecla.keyCode === monaco.KeyCode.KeyJ) {
        eventoTecla.preventDefault();
        eventoTecla.stopPropagation();
        enviarParaHost({ tipo: 'atalhoReservado', atalho: 'Ctrl+J' });
        return;
      }

      if (!eventoTecla.ctrlKey && !eventoTecla.altKey && !eventoTecla.metaKey) {
        const reservado = atalhosDeDepuracao.find(function (atalho) {
          return eventoTecla.keyCode === monaco.KeyCode[atalho.tecla] && eventoTecla.shiftKey === atalho.shift;
        });
        if (reservado) {
          eventoTecla.preventDefault();
          eventoTecla.stopPropagation();
          enviarParaHost({ tipo: 'atalhoReservado', atalho: reservado.nome });
          return;
        }
      }

      if (ctrl && eventoTecla.keyCode === monaco.KeyCode.Tab) {
        eventoTecla.preventDefault();
        eventoTecla.stopPropagation();
        enviarParaHost({
          tipo: 'atalhoReservado',
          atalho: eventoTecla.shiftKey ? 'Ctrl+Shift+Tab' : 'Ctrl+Tab'
        });
        return;
      }

      if (semModificadores && !eventoTecla.shiftKey && eventoTecla.keyCode === monaco.KeyCode.F9) {
        eventoTecla.preventDefault();
        eventoTecla.stopPropagation();
        enviarParaHost({ tipo: 'atalhoReservado', atalho: 'F9' });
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
