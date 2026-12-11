package auxiliar.depurador;

import com.google.gson.JsonParseException;
import com.sun.jdi.Bootstrap;
import com.sun.jdi.IncompatibleThreadStateException;
import com.sun.jdi.InvalidStackFrameException;
import com.sun.jdi.ObjectCollectedException;
import com.sun.jdi.ThreadReference;
import com.sun.jdi.VMDisconnectedException;
import com.sun.jdi.VirtualMachine;
import com.sun.jdi.event.BreakpointEvent;
import com.sun.jdi.event.ClassPrepareEvent;
import com.sun.jdi.event.Event;
import com.sun.jdi.event.EventSet;
import com.sun.jdi.event.StepEvent;
import com.sun.jdi.event.VMDeathEvent;
import com.sun.jdi.event.VMDisconnectEvent;
import com.sun.jdi.event.VMStartEvent;
import com.sun.jdi.request.BreakpointRequest;
import com.sun.jdi.request.EventRequest;
import com.sun.jdi.request.EventRequestManager;
import com.sun.jdi.request.StepRequest;

import java.io.IOException;
import java.net.InetAddress;
import java.net.InetSocketAddress;
import java.net.UnknownHostException;
import java.util.ArrayDeque;
import java.util.Deque;
import java.util.List;
import java.util.Map;
import java.util.stream.Collectors;

final class Sessao {

    private static final int TEMPO_DE_CONEXAO_MS = 5000;
    private static final List<String> CLASSES_IGNORADAS_NO_PASSO = List.of("java.*", "javax.*", "jdk.*", "sun.*", "com.sun.*");

    private static final class Pausa {
        private final ThreadReference thread;
        private final EventSet eventos;
        private final String motivo;
        private final BreakpointRequest breakpoint;
        private final Inspecao inspecao;

        Pausa(ThreadReference thread, EventSet eventos, String motivo, BreakpointRequest breakpoint, Inspecao inspecao) {
            this.thread = thread;
            this.eventos = eventos;
            this.motivo = motivo;
            this.breakpoint = breakpoint;
            this.inspecao = inspecao;
        }

        ThreadReference thread() {
            return thread;
        }

        EventSet eventos() {
            return eventos;
        }

        String motivo() {
            return motivo;
        }

        BreakpointRequest breakpoint() {
            return breakpoint;
        }

        Inspecao inspecao() {
            return inspecao;
        }

        Pausa(ThreadReference thread, EventSet eventos, String motivo, BreakpointRequest breakpoint) {
            this(thread, eventos, motivo, breakpoint, new Inspecao(thread));
        }
    }

    private final Canal canal;
    private final PontosDeParada pontosDeParada;
    private final Deque<Pausa> pausasEmEspera = new ArrayDeque<>();
    private VirtualMachine maquina;
    private Pausa pausa;
    private StepRequest passoAtivo;
    private EventSet inicioRetido;
    private boolean inicioLiberado;
    private boolean encerrada;

    Sessao(Canal canal) {
        this.canal = canal;
        this.pontosDeParada = new PontosDeParada(canal);
    }

    synchronized boolean tratar(String linha) {
        Comando comando;
        try {
            comando = Comando.interpretar(linha);
        } catch (JsonParseException | IllegalStateException excecao) {
            canal.erro(null, null, "Comando inválido: a linha não é um objeto JSON.");
            return true;
        }

        try {
            return executar(comando);
        } catch (ComandoInvalidoException excecao) {
            canal.erro(comando.nome(), comando.id(), excecao.getMessage());
        } catch (VMDisconnectedException excecao) {
            aoDesconectar("A aplicação encerrou a conexão de depuração.");
            canal.erro(comando.nome(), comando.id(), "A sessão de depuração foi encerrada.");
        } catch (IncompatibleThreadStateException | InvalidStackFrameException excecao) {
            canal.erro(comando.nome(), comando.id(), "A thread não está mais suspensa neste ponto.");
        } catch (ObjectCollectedException excecao) {
            canal.erro(comando.nome(), comando.id(), "O objeto foi descartado pela JVM.");
        }
        return true;
    }

    synchronized void encerrar() {
        if (maquina != null && !encerrada) {
            encerrada = true;
            descartarMaquina();
        }
    }

    private boolean executar(Comando comando) throws IncompatibleThreadStateException {
        String nome = comando.nome() == null ? "" : comando.nome();
        String id = comando.id();
        if (encerrada && !nome.equals("desconectar")) {
            throw new ComandoInvalidoException("A sessão de depuração foi encerrada.");
        }

        switch (nome) {
            case "conectar":
                conectar(comando);
                break;
            case "definirBreakpoint":
                pontosDeParada.definir(comando.texto("arquivo"), comando.inteiro("linha"), id);
                break;
            case "removerBreakpoint":
                pontosDeParada.remover(comando.texto("arquivo"), comando.inteiro("linha"), id);
                break;
            case "liberarInicio":
                liberarInicio(id);
                break;
            case "continuar":
                retomar(exigirPausa(), "continuar", id);
                break;
            case "pausar":
                pausar(id);
                break;
            case "passarPor":
                passo(StepRequest.STEP_OVER, id);
                break;
            case "entrar":
                passo(StepRequest.STEP_INTO, id);
                break;
            case "sair":
                passo(StepRequest.STEP_OUT, id);
                break;
            case "obterPilha":
                canal.enviar(new Mensagem("pilha").com("id", id).com("quadros", exigirPausa().inspecao().pilha()));
                break;
            case "obterVariaveis":
                canal.enviar(exigirPausa().inspecao().variaveis(comando.inteiro("quadro")).com("id", id));
                break;
            case "expandirObjeto":
                canal.enviar(exigirPausa().inspecao().expandir(comando.longo("objetoId")).com("id", id));
                break;
            case "desconectar":
                desconectar(id);
                return false;
            default: throw new ComandoInvalidoException("Comando desconhecido: " + nome + ".");
        }
        return true;
    }

    private void conectar(Comando comando) {
        if (maquina != null) {
            throw new ComandoInvalidoException("A sessão já está conectada.");
        }

        String host = comando.texto("host");
        int porta = comando.inteiro("porta");
        if (porta < 1 || porta > 65535) {
            throw new ComandoInvalidoException("A porta precisa estar entre 1 e 65535.");
        }

        InetAddress endereco = enderecoLocal(host);
        ConexaoJdwp conexao;
        VirtualMachine anexada;
        String jvm;
        try {
            conexao = ConexaoJdwp.abrir(new InetSocketAddress(endereco, porta), TEMPO_DE_CONEXAO_MS);
            anexada = Bootstrap.virtualMachineManager().createVirtualMachine(conexao);
            jvm = anexada.name() + " " + anexada.version();
        } catch (IOException | VMDisconnectedException excecao) {
            throw new ComandoInvalidoException("Não foi possível conectar a " + host + ":" + porta
                    + ". Confirme que a aplicação está em execução com -agentlib:jdwp=transport=dt_socket,server=y,address=127.0.0.1:" + porta + ".");
        }

        maquina = anexada;
        pontosDeParada.conectar(maquina);
        if (!conexao.confirmarPronta()) {
            throw new VMDisconnectedException("A conexão de depuração expirou antes de ficar pronta.");
        }

        Thread leitor = new Thread(this::lerEventos, "leitor-de-eventos-jdi");
        leitor.setDaemon(true);
        leitor.start();
        canal.enviar(new Mensagem("conectado").com("id", comando.id()).com("jvm", jvm));
    }

    private static InetAddress enderecoLocal(String host) {
        String recusa = "O endereço " + host + " não é local. A depuração só aceita 127.0.0.1, ::1 ou localhost.";
        boolean literalOuLocalhost = host.equalsIgnoreCase("localhost") || host.matches("[0-9.]+") || host.contains(":");
        if (!literalOuLocalhost) {
            throw new ComandoInvalidoException(recusa);
        }

        try {
            InetAddress endereco = InetAddress.getByName(host);
            if (!endereco.isLoopbackAddress()) {
                throw new ComandoInvalidoException(recusa);
            }
            return endereco;
        } catch (UnknownHostException excecao) {
            throw new ComandoInvalidoException(recusa);
        }
    }

    private void lerEventos() {
        try {
            while (true) {
                tratarEventos(maquina.eventQueue().remove());
            }
        } catch (InterruptedException excecao) {
            Thread.currentThread().interrupt();
        } catch (VMDisconnectedException excecao) {
            aoDesconectarPelaAplicacao();
        }
    }

    private synchronized void tratarEventos(EventSet eventos) {
        Pausa nova = null;
        for (Event evento : eventos) {
            if (evento instanceof VMStartEvent && !inicioLiberado) {
                inicioRetido = eventos;
                return;
            } else if (evento instanceof ClassPrepareEvent) {
                ClassPrepareEvent preparacao = (ClassPrepareEvent) evento;
                pontosDeParada.classePreparada(preparacao.referenceType());
            } else if (evento instanceof BreakpointEvent && !foiRemovido((BreakpointRequest) ((BreakpointEvent) evento).request())) {
                BreakpointEvent parada = (BreakpointEvent) evento;
                nova = new Pausa(parada.thread(), eventos, "breakpoint", (BreakpointRequest) parada.request());
            } else if (evento instanceof StepEvent) {
                StepEvent passo = (StepEvent) evento;
                maquina.eventRequestManager().deleteEventRequest(passo.request());
                if (passo.request().equals(passoAtivo)) {
                    passoAtivo = null;
                    if (nova == null) {
                        nova = new Pausa(passo.thread(), eventos, "passo", null);
                    }
                }
            } else if (evento instanceof VMDeathEvent || evento instanceof VMDisconnectEvent) {
                aoDesconectarPelaAplicacao();
                return;
            }
        }

        if (nova == null) {
            eventos.resume();
        } else if (pausa == null) {
            anunciarPausa(nova, null);
        } else {
            pausasEmEspera.add(nova);
        }
    }

    private void liberarInicio(String id) {
        if (maquina == null) {
            throw new ComandoInvalidoException("A sessão não está conectada.");
        }
        inicioLiberado = true;
        if (inicioRetido != null) {
            EventSet retido = inicioRetido;
            inicioRetido = null;
            retido.resume();
        }
        canal.enviar(new Mensagem("inicioLiberado").com("id", id));
    }

    private Pausa exigirPausa() {
        if (maquina == null) {
            throw new ComandoInvalidoException("A sessão não está conectada.");
        }
        if (pausa == null) {
            throw new ComandoInvalidoException("A aplicação não está pausada.");
        }
        return pausa;
    }

    private boolean anunciarPausa(Pausa nova, String id) {
        Map<String, Object> local;
        try {
            local = Inspecao.descreverLocal(nova.thread().frame(0).location());
        } catch (IncompatibleThreadStateException | InvalidStackFrameException excecao) {
            liberar(nova);
            return false;
        }

        String passoInterrompido = interromperPassoDeOutraThread(nova.thread());
        pausa = nova;
        canal.enviar(new Mensagem("parado")
                .com("id", id)
                .com("motivo", nova.motivo())
                .com("thread", nova.thread().name())
                .com("passoInterrompido", passoInterrompido)
                .com("local", local));
        return true;
    }

    private String interromperPassoDeOutraThread(ThreadReference threadDaPausa) {
        StepRequest emAndamento = passoAtivo;
        if (emAndamento == null) {
            return null;
        }

        passoAtivo = null;
        cancelarPassos(emAndamento.thread());
        return emAndamento.thread().equals(threadDaPausa) ? null : emAndamento.thread().name();
    }

    private void liberar(Pausa descartada) {
        if (descartada.eventos() == null) {
            maquina.resume();
        } else {
            descartada.eventos().resume();
        }
    }

    private void apresentarProximaEmEspera() {
        Pausa proxima;
        while ((proxima = pausasEmEspera.poll()) != null) {
            if (proxima.breakpoint() != null && foiRemovido(proxima.breakpoint())) {
                liberar(proxima);
            } else if (anunciarPausa(proxima, null)) {
                return;
            }
        }
    }

    private boolean foiRemovido(BreakpointRequest breakpoint) {
        return !maquina.eventRequestManager().breakpointRequests().contains(breakpoint);
    }

    private void cancelarPassos(ThreadReference thread) {
        EventRequestManager requisicoes = maquina.eventRequestManager();
        requisicoes.deleteEventRequests(requisicoes.stepRequests().stream()
                .filter(requisicao -> requisicao.thread().equals(thread))
                .collect(Collectors.toList()));
    }

    private void retomar(Pausa atual, String motivoAnunciado, String id) {
        pausa = null;
        liberar(atual);
        canal.enviar(new Mensagem("retomado").com("id", id).com("motivo", motivoAnunciado));
        apresentarProximaEmEspera();
    }

    private void pausar(String id) {
        if (maquina == null) {
            throw new ComandoInvalidoException("A sessão não está conectada.");
        }
        if (pausa != null) {
            throw new ComandoInvalidoException("A aplicação já está pausada.");
        }

        maquina.suspend();
        ThreadReference escolhida = escolherThreadParaPausa();
        if (escolhida == null) {
            maquina.resume();
            throw new ComandoInvalidoException("Nenhuma thread da aplicação tem código em execução para exibir.");
        }
        if (!anunciarPausa(new Pausa(escolhida, null, "pausa", null), id)) {
            throw new ComandoInvalidoException("Não foi possível ler a posição da thread " + escolhida.name() + ". A aplicação continua em execução.");
        }
    }

    private ThreadReference escolherThreadParaPausa() {
        ThreadReference primeiraComCodigo = null;
        ThreadReference primeiraComQuadros = null;
        for (ThreadReference thread : maquina.allThreads()) {
            String classe;
            try {
                if (thread.frameCount() == 0) {
                    continue;
                }
                classe = thread.frame(0).location().declaringType().name();
            } catch (IncompatibleThreadStateException | InvalidStackFrameException | ObjectCollectedException excecao) {
                continue;
            }
            if (thread.name().equals("main")) {
                return thread;
            }
            boolean codigoDaPlataforma = CLASSES_IGNORADAS_NO_PASSO.stream()
                    .anyMatch(padrao -> classe.startsWith(padrao.substring(0, padrao.length() - 1)));
            if (primeiraComCodigo == null && !codigoDaPlataforma) {
                primeiraComCodigo = thread;
            }
            if (primeiraComQuadros == null) {
                primeiraComQuadros = thread;
            }
        }
        return primeiraComCodigo != null ? primeiraComCodigo : primeiraComQuadros;
    }

    private void passo(int profundidade, String id) {
        Pausa atual = exigirPausa();
        cancelarPassos(atual.thread());
        StepRequest passo = maquina.eventRequestManager().createStepRequest(atual.thread(), StepRequest.STEP_LINE, profundidade);
        CLASSES_IGNORADAS_NO_PASSO.forEach(passo::addClassExclusionFilter);
        passo.addCountFilter(1);
        passo.setSuspendPolicy(EventRequest.SUSPEND_EVENT_THREAD);
        passo.enable();
        passoAtivo = passo;
        retomar(atual, "passo", id);
    }

    private void desconectar(String id) {
        if (maquina != null && !encerrada) {
            encerrada = true;
            descartarMaquina();
        }
        canal.enviar(new Mensagem("desconectado").com("id", id).com("motivo", "Depuração encerrada. A aplicação continua em execução."));
    }

    private void descartarMaquina() {
        pausa = null;
        inicioRetido = null;
        passoAtivo = null;
        pausasEmEspera.clear();
        try {
            maquina.dispose();
        } catch (VMDisconnectedException excecao) {
            return;
        }
    }

    private synchronized void aoDesconectarPelaAplicacao() {
        aoDesconectar("A aplicação foi encerrada ou fechou a conexão de depuração.");
    }

    private void aoDesconectar(String motivo) {
        if (encerrada) {
            return;
        }
        encerrada = true;
        pausa = null;
        inicioRetido = null;
        passoAtivo = null;
        pausasEmEspera.clear();
        canal.enviar(new Mensagem("desconectado").com("motivo", motivo));
    }
}
