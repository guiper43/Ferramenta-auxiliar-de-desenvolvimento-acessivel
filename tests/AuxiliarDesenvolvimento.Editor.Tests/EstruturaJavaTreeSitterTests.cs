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

import { AnalisadorEstruturalJava, converterMudancaMonaco } from '{{urlModulo}}';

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
