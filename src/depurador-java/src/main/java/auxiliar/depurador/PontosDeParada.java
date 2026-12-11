package auxiliar.depurador;

import com.sun.jdi.AbsentInformationException;
import com.sun.jdi.Location;
import com.sun.jdi.Method;
import com.sun.jdi.ReferenceType;
import com.sun.jdi.VirtualMachine;
import com.sun.jdi.request.BreakpointRequest;
import com.sun.jdi.request.ClassPrepareRequest;
import com.sun.jdi.request.EventRequest;

import java.util.ArrayList;
import java.util.HashMap;
import java.util.HashSet;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.Objects;
import java.util.Set;

final class PontosDeParada {

    private enum Estado { PENDENTE, ATIVO, INDISPONIVEL }

    private static final class Chave {
        private final String arquivo;
        private final int linha;

        Chave(String arquivo, int linha) {
            this.arquivo = arquivo;
            this.linha = linha;
        }

        String arquivo() {
            return arquivo;
        }

        int linha() {
            return linha;
        }

        @Override
        public boolean equals(Object outro) {
            if (this == outro) {
                return true;
            }
            if (!(outro instanceof Chave)) {
                return false;
            }
            Chave chave = (Chave) outro;
            return linha == chave.linha && Objects.equals(arquivo, chave.arquivo);
        }

        @Override
        public int hashCode() {
            return Objects.hash(arquivo, linha);
        }
    }

    private static final class PontoDeParada {
        private final Chave chave;
        private final List<BreakpointRequest> requisicoes = new ArrayList<>();
        private final Set<ReferenceType> tiposResolvidos = new HashSet<>();
        private Estado estado = Estado.PENDENTE;
        private String classe;
        private String detalhe;
        private boolean emDefinicao = true;

        private PontoDeParada(Chave chave) {
            this.chave = chave;
        }

        private String nomeDoArquivo() {
            return chave.arquivo().substring(chave.arquivo().lastIndexOf('/') + 1);
        }
    }

    private final Canal canal;
    private final Map<Chave, PontoDeParada> pontos = new LinkedHashMap<>();
    private final Map<String, ClassPrepareRequest> observacoes = new HashMap<>();
    private VirtualMachine maquina;

    PontosDeParada(Canal canal) {
        this.canal = canal;
    }

    void conectar(VirtualMachine maquinaConectada) {
        maquina = maquinaConectada;
        pontos.values().forEach(this::resolverNasClassesCarregadas);
    }

    void definir(String arquivo, int linha, String id) {
        if (linha < 1) {
            throw new ComandoInvalidoException("A linha precisa ser maior que zero.");
        }

        Chave chave = new Chave(normalizar(arquivo), linha);
        PontoDeParada ponto = pontos.get(chave);
        if (ponto == null) {
            ponto = new PontoDeParada(chave);
            pontos.put(chave, ponto);
            if (maquina != null) {
                resolverNasClassesCarregadas(ponto);
            }
            ponto.emDefinicao = false;
        }

        anunciar(ponto, id);
    }

    void remover(String arquivo, int linha, String id) {
        Chave chave = new Chave(normalizar(arquivo), linha);
        PontoDeParada ponto = pontos.remove(chave);
        if (ponto != null && maquina != null) {
            maquina.eventRequestManager().deleteEventRequests(ponto.requisicoes);
        }

        canal.enviar(new Mensagem("breakpointRemovido").com("id", id).com("arquivo", chave.arquivo()).com("linha", linha));
    }

    void classePreparada(ReferenceType tipo) {
        for (PontoDeParada ponto : pontos.values()) {
            resolver(ponto, tipo);
        }
    }

    private void resolverNasClassesCarregadas(PontoDeParada ponto) {
        observar(ponto.nomeDoArquivo());
        for (ReferenceType tipo : maquina.allClasses()) {
            if (tipo.isPrepared()) {
                resolver(ponto, tipo);
            }
        }
    }

    private void observar(String nomeDoArquivo) {
        if (observacoes.containsKey(nomeDoArquivo)) {
            return;
        }

        ClassPrepareRequest observacao = maquina.eventRequestManager().createClassPrepareRequest();
        observacao.addSourceNameFilter(nomeDoArquivo);
        observacao.setSuspendPolicy(EventRequest.SUSPEND_EVENT_THREAD);
        observacao.enable();
        observacoes.put(nomeDoArquivo, observacao);
    }

    private void resolver(PontoDeParada ponto, ReferenceType tipo) {
        if (ponto.tiposResolvidos.contains(tipo) || !pertence(tipo, ponto.chave.arquivo())) {
            return;
        }

        ponto.tiposResolvidos.add(tipo);
        List<Location> locais;
        try {
            locais = tipo.locationsOfLine(ponto.chave.linha());
        } catch (AbsentInformationException excecao) {
            if (ponto.estado != Estado.ATIVO) {
                mudarEstado(ponto, Estado.INDISPONIVEL, tipo.name(),
                        "A classe foi compilada sem informação de linhas. Compile com -g.");
            }
            return;
        }

        if (!locais.isEmpty()) {
            Set<Method> metodos = new HashSet<>();
            for (Location local : locais) {
                if (metodos.add(local.method())) {
                    BreakpointRequest requisicao = maquina.eventRequestManager().createBreakpointRequest(local);
                    requisicao.setSuspendPolicy(EventRequest.SUSPEND_EVENT_THREAD);
                    requisicao.enable();
                    ponto.requisicoes.add(requisicao);
                }
            }
            mudarEstado(ponto, Estado.ATIVO, tipo.name(), locais.get(0).method().name());
        } else if (ponto.estado != Estado.ATIVO && linhaDentroDeMetodo(tipo, ponto.chave.linha())) {
            mudarEstado(ponto, Estado.INDISPONIVEL, tipo.name(), "A linha não tem código executável.");
        }
    }

    private void mudarEstado(PontoDeParada ponto, Estado novo, String classe, String detalhe) {
        if (ponto.estado == novo) {
            return;
        }

        ponto.estado = novo;
        ponto.classe = classe;
        ponto.detalhe = detalhe;
        if (!ponto.emDefinicao) {
            anunciar(ponto, null);
        }
    }

    private void anunciar(PontoDeParada ponto, String id) {
        String evento;
        switch (ponto.estado) {
            case PENDENTE:
                evento = "breakpointPendente";
                break;
            case ATIVO:
                evento = "breakpointAtivo";
                break;
            case INDISPONIVEL:
                evento = "breakpointIndisponivel";
                break;
            default:
                throw new IllegalStateException("Estado de breakpoint desconhecido: " + ponto.estado);
        }
        Mensagem mensagem = new Mensagem(evento)
                .com("id", id)
                .com("arquivo", ponto.chave.arquivo())
                .com("linha", ponto.chave.linha())
                .com("classe", ponto.classe);
        if (ponto.estado == Estado.ATIVO) {
            mensagem.com("metodo", ponto.detalhe);
        } else {
            mensagem.com("motivo", ponto.detalhe);
        }
        canal.enviar(mensagem);
    }

    private static boolean pertence(ReferenceType tipo, String arquivo) {
        try {
            List<String> caminhosNaJvm = tipo.sourcePaths(null);
            if (caminhosNaJvm.isEmpty()) {
                return false;
            }

            String esperado = arquivo.toLowerCase(Locale.ROOT);
            String encontrado = caminhosNaJvm.get(0).replace('\\', '/').toLowerCase(Locale.ROOT);
            return esperado.equals(encontrado) || esperado.endsWith("/" + encontrado);
        } catch (AbsentInformationException excecao) {
            return false;
        }
    }

    private static boolean linhaDentroDeMetodo(ReferenceType tipo, int linha) {
        for (Method metodo : tipo.methods()) {
            try {
                List<Location> linhas = metodo.allLineLocations();
                int primeira = linhas.stream().mapToInt(Location::lineNumber).min().orElse(Integer.MAX_VALUE);
                int ultima = linhas.stream().mapToInt(Location::lineNumber).max().orElse(Integer.MIN_VALUE);
                if (linha >= primeira && linha <= ultima) {
                    return true;
                }
            } catch (AbsentInformationException excecao) {
                continue;
            }
        }
        return false;
    }

    private static String normalizar(String arquivo) {
        return arquivo.replace('\\', '/');
    }
}
