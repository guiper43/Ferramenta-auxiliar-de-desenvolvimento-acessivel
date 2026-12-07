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
  let marcasDoHost = { linhas: [], linhaPausada: null };
  let decoracoesDasMarcas = null;

  let anuncioAlternado = false;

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
      decoracoesDasMarcas = null;
      aplicarMarcas();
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

  function atalho(nome, tecla, ctrl, shift, alt) {
    return { nome: nome, tecla: tecla, ctrl: ctrl, shift: shift, alt: alt };
  }

  const atalhosReservados = [
    atalho('Ctrl+S', 'KeyS', true, false, false),
    atalho('Ctrl+P', 'KeyP', true, false, false),
    atalho('Ctrl+G', 'KeyG', true, false, false),
    atalho('Ctrl+L', 'KeyL', true, false, false),
    atalho('Ctrl+J', 'KeyJ', true, false, false),
    atalho('Ctrl+F4', 'F4', true, false, false),
    atalho('Ctrl+Shift+W', 'KeyW', true, true, false),
    atalho('Ctrl+Shift+E', 'KeyE', true, true, false),
    atalho('Alt+1', 'Digit1', false, false, true),
    atalho('Ctrl+Tab', 'Tab', true, false, false),
    atalho('Ctrl+Shift+Tab', 'Tab', true, true, false),
    atalho('F5', 'F5', false, false, false),
    atalho('Shift+F5', 'F5', false, true, false),
    atalho('F6', 'F6', false, false, false),
    atalho('F9', 'F9', false, false, false),
    atalho('F10', 'F10', false, false, false),
    atalho('F11', 'F11', false, false, false),
    atalho('Shift+F11', 'F11', false, true, false),
    atalho('Shift+F9', 'F9', false, true, false),
    atalho('Shift+F10', 'F10', false, true, false),
    atalho('Ctrl+F2', 'F2', true, false, false)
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

    acompanharSugestoes();

    editor.onDidChangeModelContent(function () {
      if (ignorarEventoAlteracao) {
        return;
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
      enviarParaHost({ tipo: 'focoAlterado', focado: false });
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

      const reservado = atalhosReservados.find(function (atalho) {
        return eventoTecla.keyCode === monaco.KeyCode[atalho.tecla]
          && eventoTecla.ctrlKey === atalho.ctrl
          && eventoTecla.shiftKey === atalho.shift
          && eventoTecla.altKey === atalho.alt
          && !eventoTecla.metaKey;
      });
      if (reservado) {
        eventoTecla.preventDefault();
        eventoTecla.stopPropagation();
        if (eventoTecla.browserEvent && eventoTecla.browserEvent.repeat) {
          return;
        }
        const mensagemDoAtalho = { tipo: 'atalhoReservado', atalho: reservado.nome };
        if (reservado.nome === 'F9' || reservado.nome === 'Ctrl+L') {
          const estado = obterEstadoPosicao();
          const modelo = editor.getModel();
          Object.assign(mensagemDoAtalho, estado, {
            idDocumento: idDocumentoAtual,
            versao: modelo ? modelo.getAlternativeVersionId() : null
          });
        }
        enviarParaHost(mensagemDoAtalho);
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
