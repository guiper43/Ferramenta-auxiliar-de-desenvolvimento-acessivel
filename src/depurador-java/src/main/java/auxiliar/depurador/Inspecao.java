package auxiliar.depurador;

import com.sun.jdi.AbsentInformationException;
import com.sun.jdi.ArrayReference;
import com.sun.jdi.ByteValue;
import com.sun.jdi.CharValue;
import com.sun.jdi.ClassType;
import com.sun.jdi.Field;
import com.sun.jdi.IncompatibleThreadStateException;
import com.sun.jdi.LocalVariable;
import com.sun.jdi.Location;
import com.sun.jdi.ObjectReference;
import com.sun.jdi.PrimitiveValue;
import com.sun.jdi.StackFrame;
import com.sun.jdi.StringReference;
import com.sun.jdi.ThreadReference;
import com.sun.jdi.Value;

import java.nio.ByteOrder;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.Set;

final class Inspecao {

    static final int MAXIMO_DE_ELEMENTOS = 100;
    private static final int MAXIMO_DE_CARACTERES = 200;
    private static final byte CODIFICACAO_UTF16 = 1;
    private static final Set<String> TIPOS_EMBRULHADOS = Set.of(
            "java.lang.Integer", "java.lang.Long", "java.lang.Short", "java.lang.Byte", "java.lang.Double",
            "java.lang.Float", "java.lang.Boolean", "java.lang.Character");

    private final ThreadReference thread;
    private final Map<Long, ObjectReference> objetos = new HashMap<>();

    Inspecao(ThreadReference thread) {
        this.thread = thread;
    }

    static Map<String, Object> descreverLocal(Location local) {
        Map<String, Object> campos = new LinkedHashMap<>();
        campos.put("classe", local.declaringType().name());
        campos.put("metodo", local.method().name());
        campos.put("arquivo", caminhoDoFonte(local));
        campos.put("linha", local.lineNumber());
        return campos;
    }

    List<Map<String, Object>> pilha() throws IncompatibleThreadStateException {
        List<Map<String, Object>> quadros = new ArrayList<>();
        List<StackFrame> frames = thread.frames();
        for (int indice = 0; indice < frames.size(); indice++) {
            Map<String, Object> quadro = new LinkedHashMap<>();
            quadro.put("indice", indice);
            quadro.putAll(descreverLocal(frames.get(indice).location()));
            quadros.add(quadro);
        }
        return quadros;
    }

    Mensagem variaveis(int indiceDoQuadro) throws IncompatibleThreadStateException {
        if (indiceDoQuadro < 0 || indiceDoQuadro >= thread.frameCount()) {
            throw new ComandoInvalidoException("O quadro " + indiceDoQuadro + " não existe na pilha atual.");
        }

        StackFrame quadro = thread.frame(indiceDoQuadro);
        List<Map<String, Object>> variaveis = new ArrayList<>();
        ObjectReference objetoAtual = quadro.thisObject();
        if (objetoAtual != null) {
            variaveis.add(descrever("this", objetoAtual.referenceType().name(), objetoAtual));
        }

        boolean informacaoLocalAusente = false;
        try {
            List<LocalVariable> locais = quadro.visibleVariables();
            Map<LocalVariable, Value> valores = quadro.getValues(locais);
            for (LocalVariable variavel : locais) {
                variaveis.add(descrever(variavel.name(), variavel.typeName(), valores.get(variavel)));
            }
        } catch (AbsentInformationException excecao) {
            informacaoLocalAusente = true;
        }

        return new Mensagem("variaveis")
                .com("quadro", indiceDoQuadro)
                .com("variaveis", variaveis)
                .com("informacaoLocalAusente", informacaoLocalAusente);
    }

    Mensagem expandir(long objetoId) {
        ObjectReference objeto = objetos.get(objetoId);
        if (objeto == null) {
            throw new ComandoInvalidoException("O objeto " + objetoId + " não pertence à pausa atual.");
        }

        List<Map<String, Object>> campos = new ArrayList<>();
        Mensagem mensagem = new Mensagem("objeto").com("objetoId", objetoId).com("tipo", objeto.referenceType().name());
        if (objeto instanceof ArrayReference) {
            ArrayReference vetor = (ArrayReference) objeto;
            int exibidos = Math.min(vetor.length(), MAXIMO_DE_ELEMENTOS);
            List<Value> valores = vetor.getValues(0, exibidos);
            for (int indice = 0; indice < exibidos; indice++) {
                campos.add(descrever("[" + indice + "]", vetor.referenceType().name().replaceFirst("\\[\\]$", ""), valores.get(indice)));
            }
            mensagem.com("tamanho", vetor.length());
        } else {
            for (Field campo : objeto.referenceType().allFields()) {
                if (!campo.isStatic()) {
                    campos.add(descrever(campo.name(), campo.typeName(), objeto.getValue(campo)));
                }
            }
        }
        return mensagem.com("campos", campos);
    }

    private Map<String, Object> descrever(String nome, String tipo, Value valor) {
        Map<String, Object> descricao = new LinkedHashMap<>();
        descricao.put("nome", nome);
        descricao.put("tipo", tipo);
        descricao.put("valor", resumir(valor));
        if (expansivel(valor)) {
            ObjectReference objeto = (ObjectReference) valor;
            objetos.put(objeto.uniqueID(), objeto);
            descricao.put("objetoId", objeto.uniqueID());
        }
        return descricao;
    }

    private static boolean expansivel(Value valor) {
        if (valor instanceof ArrayReference) {
            ArrayReference vetor = (ArrayReference) valor;
            return vetor.length() > 0;
        }
        return valor instanceof ObjectReference
                && !(valor instanceof StringReference)
                && !TIPOS_EMBRULHADOS.contains(((ObjectReference) valor).referenceType().name());
    }

    private static String resumir(Value valor) {
        if (valor == null) {
            return "null";
        }
        if (valor instanceof StringReference) {
            StringReference texto = (StringReference) valor;
            return resumirTexto(texto);
        }
        if (valor instanceof CharValue) {
            CharValue caractere = (CharValue) valor;
            return "'" + comSubstitutosIsoladosVisiveis(String.valueOf(caractere.value())) + "'";
        }
        if (valor instanceof PrimitiveValue) {
            PrimitiveValue primitivo = (PrimitiveValue) valor;
            return primitivo.toString();
        }
        if (valor instanceof ArrayReference) {
            ArrayReference vetor = (ArrayReference) valor;
            String tipo = vetor.referenceType().name();
            return tipo.substring(0, tipo.length() - 1) + vetor.length() + "]";
        }

        ObjectReference objeto = (ObjectReference) valor;
        String tipo = objeto.referenceType().name();
        if (TIPOS_EMBRULHADOS.contains(tipo)) {
            return resumir(objeto.getValue(objeto.referenceType().fieldByName("value")));
        }
        if (objeto.referenceType() instanceof ClassType && ehEnum((ClassType) objeto.referenceType())) {
            Field nome = objeto.referenceType().fieldByName("name");
            Value constante = nome == null ? null : objeto.getValue(nome);
            if (constante instanceof StringReference) {
                return ((StringReference) constante).value();
            }
        }
        return tipo.substring(tipo.lastIndexOf('.') + 1) + " (id " + objeto.uniqueID() + ")";
    }

    private static String resumirTexto(StringReference texto) {
        Field campoValor = texto.referenceType().fieldByName("value");
        Field campoCodificacao = texto.referenceType().fieldByName("coder");
        boolean layoutCompacto = campoValor != null && campoCodificacao != null
                && campoValor.typeName().equals("byte[]") && campoCodificacao.typeName().equals("byte");
        if (!layoutCompacto) {
            return entreAspas(texto.value());
        }

        ArrayReference bytes = (ArrayReference) texto.getValue(campoValor);
        int bytesPorCaractere = ((ByteValue) texto.getValue(campoCodificacao)).value() == CODIFICACAO_UTF16 ? 2 : 1;
        int totalDeCaracteres = bytes.length() / bytesPorCaractere;
        int caracteresLidos = Math.min(totalDeCaracteres, MAXIMO_DE_CARACTERES + 1);
        List<Value> valores = caracteresLidos == 0 ? List.of() : bytes.getValues(0, caracteresLidos * bytesPorCaractere);

        StringBuilder inicio = new StringBuilder(caracteresLidos);
        for (int indice = 0; indice < caracteresLidos; indice++) {
            inicio.append(bytesPorCaractere == 1
                    ? (char) (byteDe(valores, indice) & 0xff)
                    : unidadeUtf16(byteDe(valores, 2 * indice), byteDe(valores, 2 * indice + 1)));
        }
        return entreAspas(inicio.toString());
    }

    private static String entreAspas(String conteudo) {
        if (conteudo.length() <= MAXIMO_DE_CARACTERES) {
            return "\"" + comSubstitutosIsoladosVisiveis(conteudo) + "\"";
        }
        boolean parPartidoNoLimite = Character.isHighSurrogate(conteudo.charAt(MAXIMO_DE_CARACTERES - 1))
                && Character.isLowSurrogate(conteudo.charAt(MAXIMO_DE_CARACTERES));
        String inicio = conteudo.substring(0, parPartidoNoLimite ? MAXIMO_DE_CARACTERES - 1 : MAXIMO_DE_CARACTERES);
        return "\"" + comSubstitutosIsoladosVisiveis(inicio) + "…\"";
    }

    private static String comSubstitutosIsoladosVisiveis(String texto) {
        StringBuilder resultado = new StringBuilder(texto.length());
        for (int indice = 0; indice < texto.length(); indice++) {
            char atual = texto.charAt(indice);
            boolean parCompleto = Character.isHighSurrogate(atual)
                    && indice + 1 < texto.length()
                    && Character.isLowSurrogate(texto.charAt(indice + 1));
            if (parCompleto) {
                resultado.append(atual).append(texto.charAt(++indice));
            } else if (Character.isSurrogate(atual)) {
                resultado.append(String.format("\\u%04X", (int) atual));
            } else {
                resultado.append(atual);
            }
        }
        return resultado.toString();
    }

    private static byte byteDe(List<Value> valores, int indice) {
        return ((ByteValue) valores.get(indice)).value();
    }

    private static char unidadeUtf16(byte primeiro, byte segundo) {
        int baixo = ByteOrder.nativeOrder() == ByteOrder.LITTLE_ENDIAN ? primeiro & 0xff : segundo & 0xff;
        int alto = ByteOrder.nativeOrder() == ByteOrder.LITTLE_ENDIAN ? segundo & 0xff : primeiro & 0xff;
        return (char) ((alto << 8) | baixo);
    }

    private static boolean ehEnum(ClassType classe) {
        for (ClassType atual = classe; atual != null; atual = atual.superclass()) {
            if (atual.isEnum()) {
                return true;
            }
        }
        return false;
    }

    private static String caminhoDoFonte(Location local) {
        try {
            return local.sourcePath().replace('\\', '/');
        } catch (AbsentInformationException excecao) {
            return null;
        }
    }
}
