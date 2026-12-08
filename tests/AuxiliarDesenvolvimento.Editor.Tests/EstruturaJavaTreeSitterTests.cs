using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AuxiliarDesenvolvimento.Editor.Tests;

public sealed class EstruturaJavaTreeSitterTests
{
    private static string PastaWwwroot => Path.Combine(AppContext.BaseDirectory, "wwwroot");

    [Fact]
    public void EmpacotaArquivosWasmLicencasEManifestoComHashesConferidos()
    {
        var pastaTreeSitter = Path.Combine(PastaWwwroot, "tree-sitter");
        Assert.True(Directory.Exists(pastaTreeSitter));
        Assert.True(File.Exists(Path.Combine(PastaWwwroot, "java-estrutura-nucleo.mjs")));
        Assert.True(File.Exists(Path.Combine(PastaWwwroot, "java-estrutura.worker.js")));

        var caminhoManifesto = Path.Combine(pastaTreeSitter, "manifesto-versoes.json");
        Assert.True(File.Exists(caminhoManifesto));

        using var manifesto = JsonDocument.Parse(File.ReadAllText(caminhoManifesto, Encoding.UTF8));
        var pacotes = manifesto.RootElement.GetProperty("pacotes").EnumerateArray().ToList();
        Assert.Equal(2, pacotes.Count);

        foreach (var pacote in pacotes)
        {
            Assert.Equal("MIT", pacote.GetProperty("licenca").GetString());
            foreach (var arquivo in pacote.GetProperty("arquivos").EnumerateArray())
            {
                var nome = arquivo.GetProperty("nome").GetString()!;
                var bytesEsperados = arquivo.GetProperty("bytes").GetInt64();
                var hashEsperado = arquivo.GetProperty("sha256").GetString()!;
                var caminho = Path.Combine(pastaTreeSitter, nome);
                Assert.True(File.Exists(caminho), $"Arquivo empacotado ausente: {caminho}");

                var conteudo = File.ReadAllBytes(caminho);
                Assert.Equal(bytesEsperados, conteudo.LongLength);
                var hashAtual = Convert.ToHexStringLower(SHA256.HashData(conteudo));
                Assert.Equal(hashEsperado, hashAtual);
            }
        }
    }

    [Fact]
    public async Task AnalisadorEstruturalJavaExtraiNavegaEAplicaEdicoesIncrementaisOffline()
    {
        var scriptTemporario = Path.Combine(Path.GetTempPath(), $"fadda-teste-tree-sitter-{Guid.NewGuid():N}.mjs");
        var urlModulo = new Uri(Path.Combine(PastaWwwroot, "java-estrutura-nucleo.mjs")).AbsoluteUri;

        var script = $$"""
import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
const codigoEditor = fs.readFileSync(new URL('./editor.js', '{{urlModulo}}'), 'utf8');
const inicioEditor = codigoEditor.slice(0, codigoEditor.indexOf('  require.config('));
const mensagensHost = [];
const temporizadores = [];
vm.runInNewContext(inicioEditor + `
const enviadas = [];
workerJava = { postMessage: mensagem => enviadas.push(mensagem) };
enviarAoWorkerJava({ acao: 'sincronizar', versao: 1 });
for (let versao = 2; versao <= 100; versao++) {
  enviarAoWorkerJava({ acao: 'sincronizar', versao: versao });
}
assert.equal(enviadas.length, 1);
assert.equal(mensagensJavaPendentes.length, 1);
tratarMensagemDoWorkerJava({ target: workerJava, data: { tipo: 'mensagemConcluida' } });
assert.equal(enviadas.length, 2);
assert.equal(enviadas[1].versao, 100);
let canceladas = 0;
consultasSimbolosPendentes.set(1, { resolver: () => canceladas++ });
enviarAoWorkerJava({ acao: 'simbolos', idConsulta: 1 });
enviarAoWorkerJava({ acao: 'simbolos', idConsulta: 2 });
assert.equal(canceladas, 1);
let posicao = 5;
let saltos = 0;
let focos = 0;
const modelo = { getValue: () => 'class A {}', getVersionId: () => 1, getOffsetAt: () => posicao, getPositionAt: () => ({ lineNumber: 2, column: 1 }), getAlternativeVersionId: () => 1 };
editor = { getModel: () => modelo, getPosition: () => ({ lineNumber: 1, column: 6 }), setPosition: () => saltos++, revealPositionInCenterIfOutsideViewport: () => {}, focus: () => focos++ };
idDocumentoAtual = 'doc';
geracaoDocumento = 1;
const pedido = { idConsulta: 1, versao: 1, offsetOrigem: 0, origemAtalho: false, focarAoEncontrar: true };
const resultado = { target: workerJava, data: { tipo: 'resultadoNavegacao', idConsulta: 1, idDocumento: 'doc', geracao: 1, versao: 1, situacao: 'encontrada', alvo: { nomeInicioIndice: 10 } } };
pedidoNavegacaoAtivo = pedido;
tratarMensagemDoWorkerJava(resultado);
assert.equal(saltos, 0);
assert.equal(focos, 0);
posicao = 0;
pedidoNavegacaoAtivo = pedido;
cancelarNavegacaoJava();
tratarMensagemDoWorkerJava(resultado);
assert.equal(saltos, 0);
pedidoNavegacaoAtivo = pedido;
tratarMensagemDoWorkerJava(resultado);
assert.equal(saltos, 1);
assert.equal(focos, 0);

mensagensJavaPendentes = [];
mensagemJavaEmAndamento = true;
const pacote = { idDocumento: 'doc', geracao: 1, versao: 1, texto: 'class A {}', forcarSnapshot: true };
enviarAoWorkerJava({ acao: 'navegar', idDocumento: 'doc', geracao: 1, versao: 1, idConsulta: 10, sincronizacao: pacote });
enviarAoWorkerJava({ acao: 'simbolos', idDocumento: 'doc', geracao: 1, versao: 1, idConsulta: 9, sincronizacao: null });
enviarAoWorkerJava({ acao: 'navegar', idDocumento: 'doc', geracao: 1, versao: 1, idConsulta: 11, sincronizacao: null });
assert.equal(mensagensJavaPendentes.length, 2);
assert.equal(mensagensJavaPendentes[0].acao, 'navegar');
assert.equal(mensagensJavaPendentes[1].acao, 'simbolos');
assert.equal(mensagensJavaPendentes[0].sincronizacao, pacote);
enviarAoWorkerJava({ acao: 'simbolos', idDocumento: 'doc', geracao: 1, versao: 1, idConsulta: 12, sincronizacao: pacote });
enviarAoWorkerJava({ acao: 'simbolos', idDocumento: 'doc', geracao: 1, versao: 1, idConsulta: 13, sincronizacao: null });
assert.equal(mensagensJavaPendentes[1].sincronizacao, pacote);
const totalEnviadas = enviadas.length;
tratarMensagemDoWorkerJava({ target: {}, data: { tipo: 'mensagemConcluida' } });
assert.equal(enviadas.length, totalEnviadas);
assert.equal(mensagemJavaEmAndamento, true);
assert.equal(mensagensJavaPendentes.length, 2);
linguagemAtual = 'java';
mensagensJavaPendentes = [];
pedidoNavegacaoAtivo = { ...pedido, pedidoAoHost: 20, direcao: 'proxima', tentativa: 0 };
tratarMensagemDoWorkerJava({ target: workerJava, data: { ...resultado.data, situacao: 'desatualizado' } });
assert.equal(pedidoNavegacaoAtivo.tentativa, 1);
assert.equal(mensagensJavaPendentes[0].sincronizacao.forcarSnapshot, true);
const repeticao = pedidoNavegacaoAtivo;
tratarMensagemDoWorkerJava({ target: workerJava, data: { ...resultado.data, idConsulta: repeticao.idConsulta, situacao: 'indisponivel' } });
assert.equal(pedidoNavegacaoAtivo, null);
assert.equal(exigeSnapshotCompleto, true);
assert.equal(versaoEnviadaAoWorker, 0);
assert.equal(mensagensHost.at(-1).situacao, 'indisponivel');
let simbolosConcluidos = false;
consultasSimbolosPendentes.set(30, { resolver: () => simbolosConcluidos = true });
exigeSnapshotCompleto = false;
tratarMensagemDoWorkerJava({ target: workerJava, data: { tipo: 'resultadoSimbolos', idConsulta: 30, idDocumento: 'doc', geracao: 1, versao: 1, situacao: 'indisponivel', simbolos: [] } });
assert.equal(simbolosConcluidos, true);
assert.equal(exigeSnapshotCompleto, true);
pedidoNavegacaoAtivo = { ...pedido, origemAtalho: true, pedidoAoHost: 20 };
tratarMensagemDoHost({ data: { tipo: 'cancelarNavegacaoDeclaracao', pedido: 20 } });
assert.notEqual(pedidoNavegacaoAtivo, null);
pedidoNavegacaoAtivo = { ...pedido, origemAtalho: false, pedidoAoHost: 21 };
tratarMensagemDoHost({ data: { tipo: 'cancelarNavegacaoDeclaracao', pedido: 20 } });
assert.notEqual(pedidoNavegacaoAtivo, null);
tratarMensagemDoHost({ data: { tipo: 'cancelarNavegacaoDeclaracao', pedido: 21 } });
assert.equal(pedidoNavegacaoAtivo, null);
cancelarOperacoesJavaPendentes();
assert.equal(mensagensJavaPendentes.length, 0);
assert.equal(consultasSimbolosPendentes.size, 0);
workerJavaFalhou = true;
assert.equal(garantirWorkerJava(), null);
assert.equal(garantirWorkerJava(true), workerJava);
const workerAnterior = workerJava;
workerAnterior.terminate = () => {};
temporizadores[prazoMensagemJava]();
assert.equal(workerJava, null);
assert.equal(workerJavaFalhou, true);
assert.equal(mensagemJavaEmAndamento, false);
workerJavaFalhou = false;
workerJava = { postMessage: mensagem => enviadas.push(mensagem) };
enviarAoWorkerJava({ acao: 'sincronizar', versao: 2 });
tratarMensagemDoWorkerJava({ target: workerAnterior, data: { tipo: 'mensagemConcluida' } });
assert.equal(mensagemJavaEmAndamento, true);
})();`, { assert, mensagensHost, temporizadores, window: { addEventListener() {}, chrome: { webview: { addEventListener() {}, postMessage(mensagem) { mensagensHost.push(mensagem); } } } }, setTimeout: callback => { temporizadores.push(callback); return temporizadores.length - 1; }, clearTimeout(id) { temporizadores[id] = null; }, document: { getElementById: () => null } });

import { AnalisadorEstruturalJava, abreviarNoMeio, abreviarTexto, converterMudancaMonaco } from '{{urlModulo}}';

const analisador = new AnalisadorEstruturalJava();

await analisador.sincronizar({
  idDocumento: 'doc-1',
  geracao: 1,
  versao: 1,
  texto: 'class Pedido { Pedido() {} void calcular() {} void calcular(int x) {} }',
  forcarSnapshot: true
});
assert.deepEqual(
  analisador.obterSimbolos().simbolos.map(s => [s.rotuloTipo, s.nome]),
  [['Classe', 'Pedido'], ['Construtor', 'Pedido'], ['Método', 'calcular'], ['Método', 'calcular']]
);

await analisador.sincronizar({
  idDocumento: 'doc-2',
  geracao: 2,
  versao: 1,
  texto: 'class Pedido {\n  @Override\n  public String\n  toString() {\n    return "void falso() {}";\n  }\n  /* void mentira() {} */\n  // class Comentada {}\n}',
  forcarSnapshot: true
});
assert.deepEqual(analisador.obterSimbolos().simbolos.map(s => s.nome), ['Pedido', 'toString']);

await analisador.sincronizar({
  idDocumento: 'doc-3',
  geracao: 3,
  versao: 1,
  texto: 'record Pedido(int valor) { Pedido { } class Interna { void rodar() {} } } interface Servico { void executar(); } enum Situacao { ATIVO; void agir() {} } @interface Marca {}',
  forcarSnapshot: true
});
const simbolosTipos = analisador.obterSimbolos().simbolos;
assert.deepEqual(
  simbolosTipos.map(s => [s.rotuloTipo, s.nome]),
  [
    ['Record', 'Pedido'],
    ['Construtor', 'Pedido'],
    ['Classe', 'Interna'],
    ['Método', 'rodar'],
    ['Interface', 'Servico'],
    ['Método', 'executar'],
    ['Enum', 'Situacao'],
    ['Método', 'agir'],
    ['Anotação', 'Marca']
  ]
);
const idInterna = simbolosTipos.find(s => s.nome === 'Interna').id;
assert.equal(simbolosTipos.find(s => s.nome === 'rodar').idPai, idInterna);

await analisador.sincronizar({
  idDocumento: 'doc-4',
  geracao: 4,
  versao: 1,
  texto: 'class Pedido { void primeiro() {} void quebrado() { int x = ; } void ultimo() {} }',
  forcarSnapshot: true
});
assert.deepEqual(analisador.obterSimbolos().simbolos.map(s => s.nome), ['Pedido', 'primeiro', 'quebrado', 'ultimo']);

const textoUnicode = 'class A {\r\n\t/* 😀 ação */\r\n\tvoid ação() {\r\n\t\tRunnable r = () -> { System.out.println("x"); };\r\n\t}\r\n\tvoid seguinte() {}\r\n}';
await analisador.sincronizar({
  idDocumento: 'doc-5',
  geracao: 5,
  versao: 1,
  texto: textoUnicode,
  forcarSnapshot: true
});
const simbolosUnicode = analisador.obterSimbolos().simbolos;
assert.deepEqual(simbolosUnicode.map(s => s.nome), ['A', 'ação', 'seguinte']);
assert.equal(simbolosUnicode[1].nomeInicioIndice, textoUnicode.indexOf('ação()'));

const dentroDoMetodo = textoUnicode.indexOf('Runnable');
const recuoAoMetodoAtual = analisador.consultarVizinho('anterior', dentroDoMetodo);
assert.equal(recuoAoMetodoAtual.situacao, 'encontrada');
assert.equal(recuoAoMetodoAtual.alvo.nome, 'ação');

const recuoAClasse = analisador.consultarVizinho('anterior', recuoAoMetodoAtual.alvo.nomeInicioIndice);
assert.equal(recuoAClasse.situacao, 'encontrada');
assert.equal(recuoAClasse.alvo.nome, 'A');

const limiteInicial = analisador.consultarVizinho('anterior', recuoAClasse.alvo.nomeInicioIndice);
assert.equal(limiteInicial.situacao, 'semAnterior');

const avancoSeguinte = analisador.consultarVizinho('proxima', recuoAoMetodoAtual.alvo.nomeInicioIndice);
assert.equal(avancoSeguinte.situacao, 'encontrada');
assert.equal(avancoSeguinte.alvo.nome, 'seguinte');

const limiteFinal = analisador.consultarVizinho('proxima', avancoSeguinte.alvo.nomeInicioIndice);
assert.equal(limiteFinal.situacao, 'semProxima');

const baseIncremental = 'class A {\n  void um() {}\n  void dois() {}\n}';
await analisador.sincronizar({
  idDocumento: 'doc-6',
  geracao: 6,
  versao: 1,
  texto: baseIncremental,
  forcarSnapshot: true
});
const offsetUm = baseIncremental.indexOf('um');
const offsetDois = baseIncremental.indexOf('dois');
const edicaoSimultanea = [
  converterMudancaMonaco({
    rangeOffset: offsetUm,
    rangeLength: 2,
    range: { startLineNumber: 2, startColumn: 8, endLineNumber: 2, endColumn: 10 },
    text: 'primeiro/*😀*/'
  }),
  converterMudancaMonaco({
    rangeOffset: offsetDois,
    rangeLength: 4,
    range: { startLineNumber: 3, startColumn: 8, endLineNumber: 3, endColumn: 12 },
    text: 'segundo'
  })
];
const textoEditado = 'class A {\n  void primeiro/*😀*/() {}\n  void segundo() {}\n}';
await analisador.sincronizar({
  idDocumento: 'doc-6',
  geracao: 6,
  versao: 2,
  texto: textoEditado,
  forcarSnapshot: false,
  lotesDeEdicao: [{ deVersao: 1, paraVersao: 2, edicoes: edicaoSimultanea }]
});
const aposSimultanea = analisador.obterSimbolos().simbolos;
assert.deepEqual(aposSimultanea.map(s => s.nome), ['A', 'primeiro', 'segundo']);
assert.equal(aposSimultanea[2].nomeInicioIndice, textoEditado.indexOf('segundo'));

const textoComSalto = 'class A {\n  void recuperadoAposSalto() {}\n}';
await analisador.sincronizar({
  idDocumento: 'doc-6',
  geracao: 6,
  versao: 9,
  texto: textoComSalto,
  forcarSnapshot: false,
  lotesDeEdicao: [{ deVersao: 8, paraVersao: 9, edicoes: [] }]
});
assert.deepEqual(analisador.obterSimbolos().simbolos.map(s => s.nome), ['A', 'recuperadoAposSalto']);

await analisador.sincronizar({
  idDocumento: 'doc-vazio',
  geracao: 7,
  versao: 1,
  texto: 'package br.exemplo;\n',
  forcarSnapshot: true
});
assert.equal(analisador.consultarVizinho('proxima', 0).situacao, 'semDeclaracoes');

await analisador.sincronizar({
  idDocumento: 'doc-quebrado',
  geracao: 8,
  versao: 1,
  texto: '{'.repeat(3) + ' @@@',
  forcarSnapshot: true
});
assert.equal(analisador.consultarVizinho('proxima', 0).situacao, 'semDeclaracoesComErro');

const fonteEstrutura = 'class A { A(int x) {} void ação(int n) {} void ação(String n) {} class B { void interno() { int x = 1; } } } interface I { void executar(); } record R(int n) { R { } }';
await analisador.sincronizar({ idDocumento: 'estrutura', geracao: 10, versao: 1, texto: fonteEstrutura, forcarSnapshot: true });
const estrutura = analisador.consultarEstrutura('', fonteEstrutura.indexOf('int x = 1'));
assert.equal(estrutura.itens.find(item => item.id === estrutura.idAtual).assinatura, 'interno()');
assert.equal(estrutura.itens.find(item => item.assinatura === 'interno()').caminho, 'A > B');
assert.equal(estrutura.contexto, 'Classe A, Classe B, Método interno()');
assert.deepEqual(analisador.consultarEstrutura('ação', 0).itens.map(item => item.assinatura), ['ação(int n)', 'ação(String n)']);
assert.ok(estrutura.itens.some(item => item.assinatura === 'A(int x)' && item.tipo === 'Construtor'));
assert.ok(estrutura.itens.some(item => item.assinatura === 'R (compacto)' && item.tipo === 'Construtor'));
assert.ok(estrutura.itens.some(item => item.assinatura === 'executar()' && item.caminho === 'I'));
assert.equal(analisador.consultarEstrutura('', fonteEstrutura.indexOf(' A(')).contexto, 'Classe A');
assert.equal(analisador.consultarEstrutura('inexistente', 0).total, 0);
const muitos = 'class Muitos {' + Array.from({ length: 6000 }, (_, i) => 'void m' + i + '() {}').join('\n') + '}';
await analisador.sincronizar({ idDocumento: 'muitos', geracao: 11, versao: 1, texto: muitos, forcarSnapshot: true });
const todos = analisador.consultarEstrutura('', muitos.indexOf('m5999'));
assert.equal(todos.total, 6001);
assert.ok(todos.itens.length <= 200);
assert.ok(todos.itens.some(item => item.id === todos.idAtual));
assert.equal(analisador.consultarEstrutura('m5999', 0).itens[0].assinatura, 'm5999()');
await analisador.sincronizar({ idDocumento: 'erro', geracao: 12, versao: 1, texto: 'class A { void bom() {} void ruim() { int x = ; } }', forcarSnapshot: true });
assert.equal(analisador.consultarEstrutura('', 0).parcial, true);
assert.ok(analisador.consultarEstrutura('bom', 0).itens.length > 0);
const fonteComentada = 'class C {\n  void linha(int a, // primeiro\n      String b) {}\n  void bloco(/* antes */ @Nome("x") final int ação /* depois */, long c) {}\n  void longo(' + Array.from({ length: 40 }, (_, i) => 'int parametro' + i).join(', ') + ') {}\n}';
await analisador.sincronizar({ idDocumento: 'comentada', geracao: 13, versao: 1, texto: fonteComentada, forcarSnapshot: true });
const comentada = analisador.consultarEstrutura('', 0).itens;
assert.equal(comentada.find(item => item.nome === 'linha').assinatura, 'linha(int a, String b)');
assert.equal(comentada.find(item => item.nome === 'bloco').assinatura, 'bloco(@Nome("x") final int ação, long c)');
const longo = comentada.find(item => item.nome === 'longo');
assert.equal(longo.assinatura.length, 200);
assert.ok(longo.assinatura.startsWith('longo(int parametro0, '));
assert.ok(longo.assinatura.endsWith('int parametro39)'));
assert.ok(longo.assinatura.includes('…'));
assert.ok(!longo.assinatura.includes('parametro20,'));
assert.equal(analisador.consultarEstrutura('parametro20,', 0).itens[0].nome, 'longo');
assert.equal(analisador.consultarEstrutura('parametro39', 0).itens[0].nome, 'longo');

const parametrosComuns = 'List<Pedido> pedidosDoPeriodoSelecionado, LocalDate dataInicialDoPeriodoDeApuracao, LocalDate dataFinalDoPeriodoDeApuracao, '
  + 'BigDecimal percentualDeDescontoNegociado, Set<Cliente> clientesElegiveisParaCampanha, Map<String, Regra> regrasFiscaisPorEstado, Currency moedaDeReferencia';
const fonteSobrecargas = 'class Calculadora {\n  void calcular(' + parametrosComuns + ', String tipo) {}\n  void calcular(' + parametrosComuns + ', int tipo) {}\n}';
await analisador.sincronizar({ idDocumento: 'sobrecargas', geracao: 16, versao: 1, texto: fonteSobrecargas, forcarSnapshot: true });
const sobrecargas = analisador.consultarEstrutura('calcular', 0).itens;
assert.equal(sobrecargas.length, 2);
assert.ok(sobrecargas.every(item => item.assinatura.length <= 200 && item.assinatura.startsWith('calcular(List<Pedido> ') && item.assinatura.includes('…')));
assert.ok(sobrecargas[0].assinatura.endsWith('Currency moedaDeReferencia, String tipo)'));
assert.ok(sobrecargas[1].assinatura.endsWith('Currency moedaDeReferencia, int tipo)'));
assert.notEqual(sobrecargas[0].assinatura, sobrecargas[1].assinatura);
assert.ok(!sobrecargas[0].assinatura.includes('clientesElegiveisParaCampanha'));
assert.equal(analisador.consultarEstrutura('clientesElegiveisParaCampanha', 0).total, 2);

assert.equal(abreviarNoMeio('a'.repeat(200), 200), 'a'.repeat(200));
for (let posicao = 95; posicao <= 105; posicao++) {
  const noInicio = abreviarNoMeio('a'.repeat(posicao) + '😀' + 'b'.repeat(300), 200);
  assert.ok(noInicio.isWellFormed() && noInicio.length <= 200 && noInicio.endsWith('b') && noInicio.includes('…'), 'Início com emoji em ' + posicao);
  const noFim = abreviarNoMeio('a'.repeat(300) + '😀' + 'b'.repeat(posicao), 200);
  assert.ok(noFim.isWellFormed() && noFim.length <= 200 && noFim.startsWith('a') && noFim.includes('…'), 'Fim com emoji a ' + posicao + ' do final');
  assert.deepEqual(JSON.parse(JSON.stringify({ noInicio, noFim })), { noInicio, noFim });
}
assert.ok(!analisador.consultarEstrutura('primeiro', 0).itens.length);

assert.equal(abreviarTexto('a'.repeat(200), 200), 'a'.repeat(200));
for (const [inicioEmoji, limite] of [[198, 200], [199, 200], [998, 1000], [999, 1000]]) {
  const abreviado = abreviarTexto('a'.repeat(inicioEmoji) + '😀' + 'b'.repeat(limite), limite);
  assert.ok(abreviado.isWellFormed(), 'Corte em ' + inicioEmoji + ' deixou surrogate isolado.');
  assert.ok(abreviado.length <= limite);
  assert.ok(abreviado.endsWith('…'));
  assert.deepEqual(JSON.parse(JSON.stringify({ abreviado })).abreviado, abreviado);
}
const fonteAstral = 'class Astral {\n  void m(@A("' + 'x'.repeat(192) + '😀😀") int p) {}\n}';
await analisador.sincronizar({ idDocumento: 'astral', geracao: 14, versao: 1, texto: fonteAstral, forcarSnapshot: true });
const astral = analisador.consultarEstrutura('', fonteAstral.indexOf('int p'));
const metodoAstral = astral.itens.find(item => item.nome === 'm');
assert.ok(metodoAstral.assinatura.isWellFormed() && metodoAstral.assinatura.length <= 200);
assert.ok(metodoAstral.assinatura.startsWith('m(@A("xxx') && metodoAstral.assinatura.endsWith('😀😀") int p)'));
assert.ok(astral.contexto.isWellFormed());
assert.equal(analisador.consultarEstrutura('😀😀', 0).itens[0].nome, 'm');

const valoresAnotados = Array.from({ length: 360 }, (_, i) => '"' + ('v' + i + '_').padEnd(538, 'x') + '"').join(', ');
const fonteAnotada = 'class Externa {\n  void externo(@Rotulos({' + valoresAnotados + '}) int valor) {\n    class Local {\n'
  + Array.from({ length: 200 }, (_, i) => '      void local' + i + '() {}').join('\n') + '\n    }\n  }\n}\n';
const bytesAnotada = Buffer.byteLength(fonteAnotada);
assert.ok(bytesAnotada > 190000 && bytesAnotada < 210000, 'Fonte anotada com ' + bytesAnotada + ' bytes.');
await analisador.sincronizar({ idDocumento: 'anotada', geracao: 15, versao: 1, texto: fonteAnotada, forcarSnapshot: true });
const anotada = analisador.consultarEstrutura('', fonteAnotada.indexOf('local150'));
assert.equal(anotada.parcial, false);
assert.equal(anotada.total, 203);
assert.equal(anotada.itens.length, 200);
assert.ok(anotada.itens.every(item => item.assinatura.length <= 200 && item.caminho.length <= 200 && item.nome.length <= 200));
const local150 = anotada.itens.find(item => item.nome === 'local150');
assert.equal(local150.id, anotada.idAtual);
assert.ok(local150.caminho.startsWith('Externa > externo(@Rotulos({"v0_'));
assert.ok(local150.caminho.endsWith('…'));
assert.ok(anotada.contexto.length <= 1000 && anotada.contexto.startsWith('Classe Externa, Método externo('));
assert.ok(anotada.contexto.endsWith('Método local150()'));
const bytesMensagem = Buffer.byteLength(JSON.stringify({ tipo: 'estruturaJava', idDocumento: 'anotada', pedido: 1, versao: 1, revisao: 1,
  situacao: 'pronta', itens: anotada.itens, total: anotada.total, idAtual: anotada.idAtual, parcial: anotada.parcial }));
assert.ok(bytesMensagem < 200000, 'Mensagem da estrutura com ' + bytesMensagem + ' bytes.');
const aposCorte = analisador.consultarEstrutura('v359_', 0);
assert.equal(aposCorte.total, 202);
assert.equal(aposCorte.itens[0].nome, 'externo');
assert.ok(!aposCorte.itens[0].assinatura.includes('v359_'));
assert.equal(aposCorte.itens.length, 200);
assert.equal(aposCorte.itens.at(-1).nome, 'local197');

await vm.runInNewContext(inicioEditor + `
return (async () => {
  const enviadas = [];
  const mensagens = [];
  let versao = 1;
  let offset = 10;
  let saltos = 0;
  let focos = 0;
  let focoNoTexto = true;
  let focoNoWidget = true;
  const model = { getVersionId: () => versao, getAlternativeVersionId: () => versao,
    getValue: () => 'class A {}', getOffsetAt: () => offset, getValueInRange: () => '',
    getLineCount: () => 1, getLineContent: () => 'class A {}' };
  editor = { getModel: () => model, getPosition: () => ({ lineNumber: 1, column: offset }),
    getSelection: () => ({ startLineNumber: 1, startColumn: offset }),
    hasTextFocus: () => focoNoTexto, hasWidgetFocus: () => focoNoWidget,
    setPosition: () => saltos++, revealPositionInCenterIfOutsideViewport: () => {}, focus: () => focos++ };
  enviarParaHost = mensagem => mensagens.push(mensagem);
  workerJava = { postMessage: mensagem => enviadas.push(mensagem) };
  idDocumentoAtual = 'arquivo'; linguagemAtual = 'java'; geracaoDocumento = 1;
  const consulta = consultarEstruturaJava('estrutura', 'A');
  const pedido = enviadas[0];
  assert.equal(pedido.sincronizacao.texto, 'class A {}');
  versao = 2;
  tratarMensagemDoWorkerJava({ target: workerJava, data: { tipo: 'resultadoEstrutura',
    idConsulta: pedido.idConsulta, idDocumento: 'arquivo', geracao: 1, versao: 1, situacao: 'pronta', itens: [] } });
  assert.equal(await consulta, null);
  tratarMensagemDoWorkerJava({ target: workerJava, data: { tipo: 'mensagemConcluida' } });
  const segunda = consultarEstruturaJava('estrutura', 'A');
  const pedido2 = enviadas[1];
  const itens = [{ id: 1, assinatura: 'A', tipo: 'Classe', linha: 1, coluna: 7 }];
  tratarMensagemDoWorkerJava({ target: workerJava, data: { tipo: 'resultadoEstrutura',
    idConsulta: pedido2.idConsulta, idDocumento: 'arquivo', geracao: 1, versao: 2, situacao: 'pronta', itens } });
  const resultado = await segunda;
  estruturaExibida = { ...resultado, pedido: 100 };
  irParaDeclaracao({ idDocumento: 'arquivo', consulta: 99, idDeclaracao: 1, pedido: 5 });
  assert.equal(saltos, 0);
  irParaDeclaracao({ idDocumento: 'arquivo', consulta: 100, idDeclaracao: 1, pedido: 6 });
  assert.equal(saltos, 1);
  assert.equal(focos, 0);
  versao++;
  irParaDeclaracao({ idDocumento: 'arquivo', consulta: 100, idDeclaracao: 1, pedido: 7 });
  assert.equal(saltos, 1);
  const anterior = consultarEstruturaJava('estrutura', 'primeiro');
  const posterior = consultarEstruturaJava('estrutura', 'segundo');
  assert.equal(await anterior, null);
  cancelarOperacoesJavaPendentes();
  assert.equal(await posterior, null);
  assert.equal(consultasEstruturaPendentes.size, 0);
  assert.equal(estruturaExibida, null);
  assert.ok(atalhosReservados.some(item => item.nome === 'Ctrl+F12'));
  const resolvedores = [];
  consultarEstruturaJava = () => new Promise(resolver => resolvedores.push(resolver));
  const esvaziarFila = () => new Promise(resolver => setTimeout(resolver, 0));
  const localizacoes = () => mensagens.filter(item => item.atalho === 'Ctrl+L');
  focoNoTexto = false;
  dispararAtalhoReservado('Ctrl+L');
  resolvedores.shift()({ contexto: 'Classe A, Método executar()' });
  await esvaziarFila();
  assert.equal(localizacoes().length, 1);
  assert.equal(localizacoes().at(-1).contexto, 'Classe A, Método executar()');
  assert.equal(localizacoes().at(-1).coluna, offset);
  dispararAtalhoReservado('Ctrl+L');
  offset++;
  resolvedores.shift()({ contexto: 'obsoleto' });
  await esvaziarFila();
  assert.equal(localizacoes().length, 2);
  assert.equal(localizacoes().at(-1).contexto, null);
  assert.equal(localizacoes().at(-1).coluna, offset);
  dispararAtalhoReservado('Ctrl+L');
  versao++;
  resolvedores.shift()({ contexto: 'obsoleto' });
  await esvaziarFila();
  assert.equal(localizacoes().length, 3);
  assert.equal(localizacoes().at(-1).contexto, null);
  assert.equal(localizacoes().at(-1).versao, versao);
  dispararAtalhoReservado('Ctrl+L');
  geracaoDocumento++;
  resolvedores.shift()({ contexto: 'outro documento' });
  await esvaziarFila();
  assert.equal(localizacoes().length, 3);
  dispararAtalhoReservado('Ctrl+L');
  focoNoWidget = false;
  resolvedores.shift()({ contexto: 'sem foco' });
  await esvaziarFila();
  assert.equal(localizacoes().length, 3);
  focoNoWidget = true;
  dispararAtalhoReservado('Ctrl+L');
  dispararAtalhoReservado('Ctrl+L');
  const [primeiroPedido, segundoPedido] = resolvedores.splice(0);
  segundoPedido({ contexto: 'Classe A' });
  primeiroPedido({ contexto: 'cancelado' });
  await esvaziarFila();
  assert.equal(localizacoes().length, 4);
  assert.equal(localizacoes().at(-1).contexto, 'Classe A');
  dispararAtalhoReservado('Ctrl+L');
  resolvedores.shift()(null);
  await esvaziarFila();
  assert.equal(localizacoes().length, 5);
  assert.equal(localizacoes().at(-1).contexto, null);
  for (const inicioEmoji of [998, 999]) {
    dispararAtalhoReservado('Ctrl+L');
    resolvedores.shift()({ contexto: 'a'.repeat(inicioEmoji) + '😀' + 'b'.repeat(50) });
    await esvaziarFila();
    const contextoAstral = localizacoes().at(-1).contexto;
    assert.ok(contextoAstral.isWellFormed());
    assert.ok(contextoAstral.length <= 1000);
    assert.ok(contextoAstral.endsWith('…'));
  }
  assert.equal(localizacoes().length, 7);
  dispararAtalhoReservado('Ctrl+L');
  resolvedores.shift()({ contexto: 'Classe A 😀' });
  await esvaziarFila();
  assert.equal(localizacoes().at(-1).contexto, 'Classe A 😀');

  const focosAntes = focos;
  cargaDoHost = 4;
  tratarMensagemDoHost({ data: { tipo: 'focarEditor', idDocumento: 'arquivo', carga: 3 } });
  tratarMensagemDoHost({ data: { tipo: 'focarEditor', idDocumento: 'outro', carga: 4 } });
  assert.equal(focos, focosAntes);
  tratarMensagemDoHost({ data: { tipo: 'focarEditor', idDocumento: 'arquivo', carga: 4 } });
  assert.equal(focos, focosAntes + 1);
  tratarMensagemDoHost({ data: { tipo: 'focarEditor' } });
  assert.equal(focos, focosAntes + 2);
  cargaDoHost = null;
  tratarMensagemDoHost({ data: { tipo: 'focarEditor', idDocumento: 'arquivo', carga: 4 } });
  assert.equal(focos, focosAntes + 2);
})();
})();`, { assert, setTimeout, clearTimeout, window: { addEventListener() {} }, document: {} });

const linhaRepetida = '  void executar() { String t = "ação"; }\n';
const repeticoes = Math.floor((4 * 1024 * 1024 - 40) / Buffer.byteLength(linhaRepetida));
const grande = 'class Grande {\n' + linhaRepetida.repeat(repeticoes) + '}\n';
await analisador.sincronizar({
  idDocumento: 'doc-grande',
  geracao: 9,
  versao: 1,
  texto: grande,
  forcarSnapshot: true
});
const truncado = analisador.obterSimbolos(100);
assert.equal(truncado.simbolos.length, 100);
assert.equal(truncado.truncado, true);
assert.ok(truncado.total > 50000);
const inicioSalto = performance.now();
const vizinhoGrande = analisador.consultarVizinho('proxima', 20);
const duracaoSalto = performance.now() - inicioSalto;
assert.equal(vizinhoGrande.situacao, 'encontrada');
assert.ok(duracaoSalto < 50, `Salto demorou ${duracaoSalto} ms`);

analisador.encerrar();
console.log('ESTRUTURA_JAVA_OK');
""";

        await File.WriteAllTextAsync(scriptTemporario, script, new UTF8Encoding(false));
        try
        {
            using var processo = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "node",
                    Arguments = $"\"{scriptTemporario}\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                },
            };

            processo.Start();
            var saida = await processo.StandardOutput.ReadToEndAsync();
            var erro = await processo.StandardError.ReadToEndAsync();
            await processo.WaitForExitAsync();

            Assert.True(processo.ExitCode == 0, $"Node terminou com código {processo.ExitCode}. Erro: {erro}");
            Assert.Contains("ESTRUTURA_JAVA_OK", saida, StringComparison.Ordinal);
        }
        finally
        {
            if (File.Exists(scriptTemporario))
            {
                File.Delete(scriptTemporario);
            }
        }
    }
}
