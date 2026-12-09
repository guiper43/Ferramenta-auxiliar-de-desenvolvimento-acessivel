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

export const LIMITE_DO_TRECHO_EXIBIDO = 200;
export const LIMITE_DO_CONTEXTO = 1000;

export function abreviarTexto(texto, limite) {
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

export function abreviarNoMeio(texto, limite) {
  if (texto.length <= limite) {
    return texto;
  }
  const disponivel = limite - 1;
  let fimDoInicio = Math.ceil(disponivel / 2);
  const ultimoDoInicio = texto.charCodeAt(fimDoInicio - 1);
  if (ultimoDoInicio >= 0xd800 && ultimoDoInicio <= 0xdbff) {
    fimDoInicio -= 1;
  }
  let inicioDoFim = texto.length - (disponivel - Math.ceil(disponivel / 2));
  const primeiroDoFim = texto.charCodeAt(inicioDoFim);
  if (primeiroDoFim >= 0xdc00 && primeiroDoFim <= 0xdfff) {
    inicioDoFim += 1;
  }
  return texto.slice(0, fimDoInicio) + '…' + texto.slice(inicioDoFim);
}

function descreverParametros(no) {
  const parametros = no.childForFieldName('parameters');
  if (!parametros) {
    return no.type === 'compact_constructor_declaration' ? ' (compacto)' : '';
  }
  const texto = parametros.text;
  let semComentarios = '';
  let inicio = 0;
  for (const comentario of parametros.descendantsOfType(['line_comment', 'block_comment'])) {
    semComentarios += texto.slice(inicio, comentario.startIndex - parametros.startIndex) + ' ';
    inicio = comentario.endIndex - parametros.startIndex;
  }
  semComentarios += texto.slice(inicio);
  return semComentarios.replace(/\s+/g, ' ').replace(/^\( /, '(').replace(/ \)$/, ')').replace(/ ,/g, ',');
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
      assinatura: nome + descreverParametros(no),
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

  consultarEstrutura(filtro, offsetCursor, limite = 200) {
    const porId = new Map(this.declaracoes.map(item => [item.id, item]));
    const contendo = this.declaracoes.filter(item => item.inicioIndice <= offsetCursor && offsetCursor < item.fimIndice);
    const atual = contendo.length ? contendo[contendo.length - 1] : null;
    const ancestrais = item => {
      const lista = [];
      let pai = porId.get(item.idPai);
      while (pai) {
        lista.unshift(pai);
        pai = porId.get(pai.idPai);
      }
      return lista;
    };
    const exibir = texto => abreviarTexto(texto, LIMITE_DO_TRECHO_EXIBIDO);
    const termo = String(filtro || '').trim().toLocaleLowerCase('pt-BR');
    const encontrados = this.declaracoes.filter(item =>
      !termo || (item.assinatura + ' ' + ancestrais(item).map(pai => pai.assinatura).join(' > '))
        .toLocaleLowerCase('pt-BR').includes(termo));
    const maximo = Math.max(1, Math.min(200, limite));
    const indiceAtual = encontrados.findIndex(item => item.id === atual?.id);
    const inicio = !termo && indiceAtual >= maximo ? Math.max(0, indiceAtual - Math.floor(maximo / 2)) : 0;
    return {
      itens: encontrados.slice(inicio, inicio + maximo).map(item => ({
        id: item.id, nome: exibir(item.nome), assinatura: abreviarNoMeio(item.assinatura, LIMITE_DO_TRECHO_EXIBIDO),
        tipo: item.rotuloTipo, caminho: exibir(ancestrais(item).map(pai => exibir(pai.assinatura)).join(' > ')),
        linha: item.nomeInicioLinha, coluna: item.nomeInicioColuna
      })),
      total: encontrados.length,
      idAtual: atual?.id || null,
      contexto: abreviarTexto(contendo.map(item => item.rotuloTipo + ' ' + exibir(item.assinatura)).join(', '), LIMITE_DO_CONTEXTO),
      parcial: this.temErroSintatico
    };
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
