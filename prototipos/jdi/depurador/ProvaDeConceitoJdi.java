import com.sun.jdi.AbsentInformationException;
import com.sun.jdi.Bootstrap;
import com.sun.jdi.Location;
import com.sun.jdi.ObjectReference;
import com.sun.jdi.ReferenceType;
import com.sun.jdi.StackFrame;
import com.sun.jdi.ThreadReference;
import com.sun.jdi.Value;
import com.sun.jdi.VMDisconnectedException;
import com.sun.jdi.VirtualMachine;
import com.sun.jdi.connect.AttachingConnector;
import com.sun.jdi.connect.Connector;
import com.sun.jdi.event.BreakpointEvent;
import com.sun.jdi.event.ClassPrepareEvent;
import com.sun.jdi.event.Event;
import com.sun.jdi.event.EventSet;
import com.sun.jdi.event.StepEvent;
import com.sun.jdi.event.VMDisconnectEvent;
import com.sun.jdi.request.BreakpointRequest;
import com.sun.jdi.request.ClassPrepareRequest;
import com.sun.jdi.request.EventRequest;
import com.sun.jdi.request.EventRequestManager;
import com.sun.jdi.request.StepRequest;

import java.net.InetAddress;
import java.util.ArrayList;
import java.util.List;
import java.util.Map;
import java.util.concurrent.TimeUnit;

public class ProvaDeConceitoJdi {

    private final VirtualMachine maquinaVirtual;
    private final String arquivoFonte;
    private final List<Integer> linhasPendentes;

    private ProvaDeConceitoJdi(VirtualMachine maquinaVirtual, String arquivoFonte, List<Integer> linhas) {
        this.maquinaVirtual = maquinaVirtual;
        this.arquivoFonte = arquivoFonte;
        this.linhasPendentes = new ArrayList<>(linhas);
    }

    public static void main(String[] args) throws Exception {
        String host = args[0];
        int porta = Integer.parseInt(args[1]);
        String arquivoFonte = args[2];
        List<Integer> linhas = new ArrayList<>();
        for (int indice = 3; indice < args.length; indice++) {
            linhas.add(Integer.parseInt(args[indice]));
        }

        InetAddress endereco = InetAddress.getByName(host);
        if (!endereco.isLoopbackAddress()) {
            System.out.println("recusado: " + host + " nao e um endereco de loopback");
            return;
        }

        long inicio = System.nanoTime();
        VirtualMachine maquinaVirtual = conectar(endereco.getHostAddress(), porta);
        try {
            System.out.printf("conectado: %s %s em %d ms%n", maquinaVirtual.name(), maquinaVirtual.version(),
                    TimeUnit.NANOSECONDS.toMillis(System.nanoTime() - inicio));
            new ProvaDeConceitoJdi(maquinaVirtual, arquivoFonte, linhas).executar();
        } catch (VMDisconnectedException excecao) {
            System.out.println("jvm desconectada");
        } finally {
            try {
                maquinaVirtual.dispose();
                System.out.println("desconectado; a aplicacao continua em execucao");
            } catch (VMDisconnectedException excecao) {
            }
        }
    }

    private static VirtualMachine conectar(String host, int porta) throws Exception {
        AttachingConnector conector = Bootstrap.virtualMachineManager().attachingConnectors().stream()
                .filter(candidato -> candidato.transport().name().equals("dt_socket"))
                .findFirst()
                .orElseThrow();
        Map<String, Connector.Argument> argumentos = conector.defaultArguments();
        argumentos.get("hostname").setValue(host);
        argumentos.get("port").setValue(String.valueOf(porta));
        argumentos.get("timeout").setValue("5000");
        return conector.attach(argumentos);
    }

    private void executar() throws Exception {
        EventRequestManager requisicoes = maquinaVirtual.eventRequestManager();
        ClassPrepareRequest preparacao = requisicoes.createClassPrepareRequest();
        preparacao.addSourceNameFilter(arquivoFonte);
        preparacao.enable();

        for (ReferenceType tipo : maquinaVirtual.allClasses()) {
            if (tipo.isPrepared() && pertenceAoArquivo(tipo)) {
                resolverBreakpoints(tipo);
            }
        }
        for (int linha : linhasPendentes) {
            System.out.printf("breakpoint pendente: %s:%d aguardando carregamento da classe%n", arquivoFonte, linha);
        }
        boolean emExecucao = true;
        int passosRestantes = 1;
        while (emExecucao) {
            EventSet eventos = maquinaVirtual.eventQueue().remove(30000);
            if (eventos == null) {
                System.out.println("tempo esgotado aguardando eventos");
                break;
            }
            for (Event evento : eventos) {
                if (evento instanceof ClassPrepareEvent preparada) {
                    resolverBreakpoints(preparada.referenceType());
                } else if (evento instanceof BreakpointEvent parada) {
                    long inicio = System.nanoTime();
                    inspecionar("parado no breakpoint", parada.thread());
                    System.out.printf("inspecao completa em %d ms%n", TimeUnit.NANOSECONDS.toMillis(System.nanoTime() - inicio));
                    passarPor(parada.thread());
                } else if (evento instanceof StepEvent passo) {
                    requisicoes.deleteEventRequest(passo.request());
                    inspecionarQuadroAtual("apos passar por cima", passo.thread());
                    passosRestantes--;
                    if (passosRestantes == 0) {
                        emExecucao = false;
                    }
                } else if (evento instanceof VMDisconnectEvent) {
                    System.out.println("jvm desconectada");
                    return;
                }
            }
            eventos.resume();
        }
    }

    private boolean pertenceAoArquivo(ReferenceType tipo) {
        try {
            return tipo.sourceName().equals(arquivoFonte);
        } catch (AbsentInformationException excecao) {
            return false;
        }
    }

    private void resolverBreakpoints(ReferenceType tipo) throws AbsentInformationException {
        List<Location> todasAsLinhas;
        try {
            todasAsLinhas = tipo.allLineLocations();
        } catch (AbsentInformationException excecao) {
            System.out.printf("sem informacao de linhas em %s%n", tipo.name());
            return;
        }
        if (todasAsLinhas.isEmpty()) {
            return;
        }
        int primeiraLinha = todasAsLinhas.stream().mapToInt(Location::lineNumber).min().orElseThrow();
        int ultimaLinha = todasAsLinhas.stream().mapToInt(Location::lineNumber).max().orElseThrow();
        for (Integer linha : List.copyOf(linhasPendentes)) {
            List<Location> locais = tipo.locationsOfLine(linha);
            if (!locais.isEmpty()) {
                BreakpointRequest breakpoint = maquinaVirtual.eventRequestManager().createBreakpointRequest(locais.get(0));
                breakpoint.setSuspendPolicy(EventRequest.SUSPEND_EVENT_THREAD);
                breakpoint.enable();
                linhasPendentes.remove(linha);
                System.out.printf("breakpoint ativo: %s:%d em %s.%s%n", arquivoFonte, linha, tipo.name(), locais.get(0).method().name());
            } else if (linha >= primeiraLinha && linha <= ultimaLinha) {
                linhasPendentes.remove(linha);
                System.out.printf("breakpoint indisponivel: %s:%d nao tem codigo executavel em %s%n", arquivoFonte, linha, tipo.name());
            }
        }
    }

    private void inspecionar(String situacao, ThreadReference thread) throws Exception {
        inspecionarQuadroAtual(situacao, thread);
        System.out.println("pilha de chamadas:");
        List<StackFrame> quadros = thread.frames();
        for (int indice = 0; indice < quadros.size(); indice++) {
            Location local = quadros.get(indice).location();
            System.out.printf("  %d %s.%s %s:%d%n", indice, local.declaringType().name(), local.method().name(),
                    caminhoFonte(local), local.lineNumber());
        }
        if (quadros.size() > 1) {
            System.out.println("variaveis do quadro 1 apos selecionar o quadro:");
            imprimirVariaveis(quadros.get(1));
        }

        StackFrame quadroAtual = quadros.get(0);
        try {
            var variavel = quadroAtual.visibleVariableByName("apolice");
            if (variavel != null && quadroAtual.getValue(variavel) instanceof ObjectReference apolice) {
                System.out.println("campos de apolice expandidos sob demanda:");
                apolice.referenceType().allFields().forEach(campo ->
                        System.out.printf("  %s = %s%n", campo.name(), descrever(apolice.getValue(campo))));
            }
        } catch (AbsentInformationException excecao) {
            return;
        }
    }

    private void inspecionarQuadroAtual(String situacao, ThreadReference thread) throws Exception {
        Location local = thread.frame(0).location();
        System.out.printf("%s: arquivo %s, linha %d, metodo %s, thread %s%n", situacao, caminhoFonte(local),
                local.lineNumber(), local.method().name(), thread.name());
        System.out.println("variaveis do quadro 0:");
        imprimirVariaveis(thread.frame(0));
    }

    private void imprimirVariaveis(StackFrame quadro) {
        ObjectReference objetoAtual = quadro.thisObject();
        if (objetoAtual != null) {
            System.out.printf("  this = %s%n", descrever(objetoAtual));
        }
        try {
            for (var variavel : quadro.visibleVariables()) {
                System.out.printf("  %s : %s = %s%n", variavel.name(), variavel.typeName(), descrever(quadro.getValue(variavel)));
            }
        } catch (AbsentInformationException excecao) {
            System.out.println("  variaveis locais indisponiveis: sem informacao de depuracao");
        }
    }

    private void passarPor(ThreadReference thread) {
        StepRequest passo = maquinaVirtual.eventRequestManager()
                .createStepRequest(thread, StepRequest.STEP_LINE, StepRequest.STEP_OVER);
        passo.addCountFilter(1);
        passo.enable();
    }

    private static String caminhoFonte(Location local) {
        try {
            return local.sourcePath();
        } catch (AbsentInformationException excecao) {
            return "(sem informacao de fonte)";
        }
    }

    private static String descrever(Value valor) {
        if (valor == null) {
            return "null";
        }
        if (valor instanceof ObjectReference objeto && !(valor instanceof com.sun.jdi.StringReference)) {
            return objeto.referenceType().name() + " (id " + objeto.uniqueID() + ")";
        }
        return valor.toString();
    }
}
