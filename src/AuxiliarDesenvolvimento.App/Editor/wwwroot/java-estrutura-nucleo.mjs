import { Parser, Language } from './tree-sitter/web-tree-sitter.js';

export const ROTULOS_POR_TIPO = Object.freeze({
  class_declaration: 'Classe',
  interface_declaration: 'Interface',
  enum_declaration: 'Enum',
  record_declaration: 'Record',
  annotation_type_declaration: 'Anotação',
  constructor_declaration: 'Construtor',
  compact_constructor_declaration: 'Construtor',
  method_declaration: 'Método'
});

export const TIPOS_DECLARACAO_JAVA = Object.freeze(Object.keys(ROTULOS_POR_TIPO));

export function calcularPosicaoFinal(inicio, texto) {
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

export function converterMudancaMonaco(mudanca) {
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

function temAncestralComErro(no) {
  let atual = no.parent;
  while (atual) {
    if (atual.type === 'ERROR' || atual.isError) {
      return true;
    }
    atual = atual.parent;
  }
  return false;
}

function extrairDeclaracoes(arvore) {
  if (!arvore || !arvore.rootNode) {
    return { declaracoes: [], temErroSintatico: false };
  }
  const candidatos = arvore.rootNode.descendantsOfType(TIPOS_DECLARACAO_JAVA);
  const mapaIdPorNo = new Map();
  const extraidas = [];
  let proximoId = 1;

  for (let i = 0; i < candidatos.length; i += 1) {
    const no = candidatos[i];
    if (!no || no.isMissing || no.isError || temAncestralComErro(no)) {
      continue;
    }
    const identificador = no.childForFieldName('name');
    if (!identificador || !identificador.isNamed || identificador.isMissing || identificador.isError || identificador.hasError) {
      continue;
    }
    if (typeof identificador.startIndex !== 'number'
      || typeof identificador.endIndex !== 'number'
      || identificador.endIndex <= identificador.startIndex) {
      continue;
    }
    const nome = typeof identificador.text === 'string' ? identificador.text.trim() : '';
    if (!nome) {
      continue;
    }

    let idPai = null;
    let ancestral = no.parent;
    while (ancestral) {
      if (mapaIdPorNo.has(ancestral.id)) {
        idPai = mapaIdPorNo.get(ancestral.id);
        break;
      }
      ancestral = ancestral.parent;
    }

    const id = proximoId;
    proximoId += 1;
    mapaIdPorNo.set(no.id, id);

    extraidas.push({
      id: id,
      idPai: idPai,
      tipoNo: no.type,
      rotuloTipo: ROTULOS_POR_TIPO[no.type],
      nome: nome,
      inicioIndice: no.startIndex,
      fimIndice: no.endIndex,
      inicioLinha: no.startPosition.row + 1,
      inicioColuna: no.startPosition.column + 1,
      fimLinha: no.endPosition.row + 1,
      fimColuna: no.endPosition.column + 1,
      nomeInicioIndice: identificador.startIndex,
      nomeFimIndice: identificador.endIndex,
      nomeInicioLinha: identificador.startPosition.row + 1,
      nomeInicioColuna: identificador.startPosition.column + 1,
      nomeFimLinha: identificador.endPosition.row + 1,
      nomeFimColuna: identificador.endPosition.column + 1
    });
  }

  extraidas.sort(function (a, b) {
    if (a.nomeInicioIndice !== b.nomeInicioIndice) {
      return a.nomeInicioIndice - b.nomeInicioIndice;
    }
    return a.inicioIndice - b.inicioIndice;
  });

  return {
    declaracoes: extraidas,
    temErroSintatico: Boolean(arvore.rootNode.hasError)
  };
}

function lotesConectados(versaoBase, versaoAlvo, lotes) {
  if (!Array.isArray(lotes) || lotes.length === 0) {
    return false;
  }
  let esperada = versaoBase;
  for (let i = 0; i < lotes.length; i += 1) {
    const lote = lotes[i];
    if (!lote || lote.deVersao !== esperada || typeof lote.paraVersao !== 'number' || !Array.isArray(lote.edicoes)) {
      return false;
    }
    esperada = lote.paraVersao;
  }
  return esperada === versaoAlvo;
}

function ordenarEdicoesDescendente(edicoes) {
  return edicoes.slice().sort(function (a, b) {
    if (b.startIndex !== a.startIndex) {
      return b.startIndex - a.startIndex;
    }
    return b.oldEndIndex - a.oldEndIndex;
  });
}

export class AnalisadorEstruturalJava {
  constructor(opcoes = {}) {
    this.urlRuntimeWasm = opcoes.urlRuntimeWasm || new URL('./tree-sitter/web-tree-sitter.wasm', import.meta.url).href;
    this.urlGramaticaJavaWasm = opcoes.urlGramaticaJavaWasm || new URL('./tree-sitter/tree-sitter-java.wasm', import.meta.url);
    this.promessaInicializacao = null;
    this.linguagemJava = null;
    this.parser = null;
    this.arvore = null;
    this.idDocumento = '';
    this.geracao = 0;
    this.versao = 0;
    this.declaracoes = [];
    this.temErroSintatico = false;
  }

  async inicializar() {
    if (!this.promessaInicializacao) {
      this.promessaInicializacao = (async () => {
        const urlRuntime = this.urlRuntimeWasm;
        await Parser.init({
          locateFile: function () {
            return urlRuntime;
          }
        });
        this.linguagemJava = await Language.load(this.urlGramaticaJavaWasm);
        this.parser = new Parser();
        this.parser.setLanguage(this.linguagemJava);
      })();
      this.promessaInicializacao.catch(() => {
        this.promessaInicializacao = null;
      });
    }
    await this.promessaInicializacao;
  }

  limparDocumento(geracao = 0) {
    if (this.arvore) {
      this.arvore.delete();
      this.arvore = null;
    }
    if (this.parser) {
      this.parser.reset();
    }
    this.idDocumento = '';
    this.geracao = geracao;
    this.versao = 0;
    this.declaracoes = [];
    this.temErroSintatico = false;
  }

  encerrar() {
    this.limparDocumento(0);
    if (this.parser) {
      this.parser.delete();
      this.parser = null;
    }
  }

  async sincronizar(dados) {
    await this.inicializar();
    const idDocumento = typeof dados.idDocumento === 'string' ? dados.idDocumento : '';
    const geracao = typeof dados.geracao === 'number' ? dados.geracao : 0;
    const versao = typeof dados.versao === 'number' ? dados.versao : 0;
    const texto = typeof dados.texto === 'string' ? dados.texto : '';
    const lotes = dados.lotesDeEdicao;

    if (this.arvore && this.idDocumento === idDocumento && this.geracao === geracao && this.versao === versao) {
      return {
        totalDeclaracoes: this.declaracoes.length,
        temErroSintatico: this.temErroSintatico
      };
    }

    let novaArvore = null;
    const podeIncremental = Boolean(
      this.arvore
      && this.idDocumento === idDocumento
      && this.geracao === geracao
      && !dados.forcarSnapshot
      && lotesConectados(this.versao, versao, lotes)
    );

    if (podeIncremental) {
      try {
        for (let i = 0; i < lotes.length; i += 1) {
          const ordenadas = ordenarEdicoesDescendente(lotes[i].edicoes);
          for (let j = 0; j < ordenadas.length; j += 1) {
            this.arvore.edit(ordenadas[j]);
          }
        }
        novaArvore = this.parser.parse(texto, this.arvore);
      } catch {
        novaArvore = null;
      } finally {
        if (this.arvore) {
          this.arvore.delete();
          this.arvore = null;
        }
      }
    } else if (this.arvore) {
      this.arvore.delete();
      this.arvore = null;
    }

    if (!novaArvore) {
      this.parser.reset();
      novaArvore = this.parser.parse(texto);
    }

    this.arvore = novaArvore;
    this.idDocumento = idDocumento;
    this.geracao = geracao;
    this.versao = versao;
    const extraido = extrairDeclaracoes(novaArvore);
    this.declaracoes = extraido.declaracoes;
    this.temErroSintatico = extraido.temErroSintatico;

    return {
      totalDeclaracoes: this.declaracoes.length,
      temErroSintatico: this.temErroSintatico
    };
  }

  consultarVizinho(direcao, offsetCursor) {
    if (this.declaracoes.length === 0) {
      return {
        situacao: this.temErroSintatico ? 'semDeclaracoesComErro' : 'semDeclaracoes',
        alvo: null
      };
    }

    const offset = typeof offsetCursor === 'number' && offsetCursor >= 0 ? offsetCursor : 0;
    if (direcao === 'proxima') {
      for (let i = 0; i < this.declaracoes.length; i += 1) {
        if (this.declaracoes[i].nomeInicioIndice > offset) {
          return { situacao: 'encontrada', alvo: this.declaracoes[i] };
        }
      }
      return { situacao: 'semProxima', alvo: null };
    }

    for (let i = this.declaracoes.length - 1; i >= 0; i -= 1) {
      if (this.declaracoes[i].nomeInicioIndice < offset) {
        return { situacao: 'encontrada', alvo: this.declaracoes[i] };
      }
    }
    return { situacao: 'semAnterior', alvo: null };
  }

  obterSimbolos(limite = 5000) {
    const maximo = typeof limite === 'number' && limite > 0 ? Math.min(limite, this.declaracoes.length) : this.declaracoes.length;
    return {
      simbolos: this.declaracoes.slice(0, maximo),
      truncado: this.declaracoes.length > maximo,
      total: this.declaracoes.length
    };
  }
}
