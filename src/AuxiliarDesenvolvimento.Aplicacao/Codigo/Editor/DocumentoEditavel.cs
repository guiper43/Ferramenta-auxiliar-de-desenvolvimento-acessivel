namespace AuxiliarDesenvolvimento.Aplicacao.Codigo.Editor;

public sealed class DocumentoEditavel(Guid idDoRepositorio, string caminhoRelativo, string local, FormatoDoArquivo formato, ImpressaoDoConteudo impressao)
{
    public Guid IdDoRepositorio { get; } = idDoRepositorio;

    public string CaminhoRelativo { get; } = caminhoRelativo;

    public string Nome => Path.GetFileName(CaminhoRelativo);

    public string Local { get; } = local;

    public FormatoDoArquivo Formato { get; } = formato;

    public ImpressaoDoConteudo ImpressaoSalva { get; private set; } = impressao;

    public int VersaoSalva { get; private set; }

    public int VersaoAtual { get; private set; }

    public bool Salvando { get; private set; }

    public string? UltimaFalha { get; private set; }

    public bool Editavel => Formato.Editavel;

    public bool Modificado => VersaoAtual != VersaoSalva;

    public string DescricaoDoEstado => this switch
    {
        { Editavel: false } => $"Somente leitura. {Formato.MotivoSomenteLeitura}",
        { Salvando: true } => "Salvando",
        { Modificado: true, UltimaFalha: { } falha } => $"Modificado, não salvo. {falha}",
        { Modificado: true } => "Modificado, não salvo",
        _ => "Sem alterações",
    };

    public void MarcarCarregado(int versao)
    {
        VersaoSalva = versao;
        VersaoAtual = versao;
        UltimaFalha = null;
    }

    public void RegistrarVersao(int versao) => VersaoAtual = versao;

    internal void IniciarSalvamento()
    {
        Salvando = true;
        UltimaFalha = null;
    }

    internal void ConcluirSalvamento(int versaoGravada, ImpressaoDoConteudo impressaoGravada)
    {
        Salvando = false;
        VersaoSalva = versaoGravada;
        ImpressaoSalva = impressaoGravada;
        UltimaFalha = null;
    }

    internal void FalharSalvamento(string motivo)
    {
        Salvando = false;
        UltimaFalha = motivo;
    }
}

public sealed record DocumentoAberto(DocumentoEditavel Documento, string Texto);

public sealed record ResultadoDoSalvamento(SituacaoDoSalvamento Situacao, string Mensagem)
{
    public bool Sucesso => Situacao is SituacaoDoSalvamento.Gravado or SituacaoDoSalvamento.SemAlteracoes;
}
