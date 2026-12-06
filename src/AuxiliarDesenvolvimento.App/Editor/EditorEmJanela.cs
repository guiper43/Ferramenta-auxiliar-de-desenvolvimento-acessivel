using AuxiliarDesenvolvimento.Aplicacao.Repositorios;
using AuxiliarDesenvolvimento.App.Servicos;
using AuxiliarDesenvolvimento.App.ViewModels;

namespace AuxiliarDesenvolvimento.App.Editor;

public interface IEditorEmJanela
{
    Task AbrirAsync(Repositorio repositorio, AmbienteDoRepositorio ambiente, string? caminhoRelativo);

    Task<bool> FecharAsync();
}

public sealed class EditorEmJanela(Func<EditorDeArquivoViewModel> criarEditor, IDialogos dialogos) : IEditorEmJanela
{
    private JanelaDoEditorDeArquivos? janela;
    private EditorDeArquivoViewModel? editor;
    private AmbienteDoRepositorio? ambienteDoEditor;

    public async Task AbrirAsync(Repositorio repositorio, AmbienteDoRepositorio ambiente, string? caminhoRelativo)
    {
        if (janela is not null && !ReferenceEquals(ambienteDoEditor, ambiente) && !await FecharAsync())
        {
            return;
        }

        var (janelaAberta, editorAberto) = janela is not null && editor is not null ? (janela, editor) : Criar(repositorio, ambiente);
        janelaAberta.Activate();

        if (caminhoRelativo is null)
        {
            if (editorAberto.CaminhoAberto is null)
            {
                await editorAberto.BuscarArquivoAsync();
            }
            else
            {
                editorAberto.Informar($"{editorAberto.Estado} Janela do editor ativada.");
            }

            return;
        }

        if (string.Equals(editorAberto.CaminhoAberto, caminhoRelativo, StringComparison.Ordinal))
        {
            editorAberto.Informar($"{editorAberto.Estado} O arquivo já estava aberto no editor.");
            janelaAberta.Painel.FocarEditor();
            return;
        }

        await editorAberto.AbrirAsync(caminhoRelativo);
    }

    public async Task<bool> FecharAsync()
    {
        if (janela is not { } janelaAberta || editor is not { } editorAberto)
        {
            return true;
        }

        if (!await editorAberto.FecharAsync())
        {
            janelaAberta.Activate();
            return false;
        }

        janelaAberta.FecharSemPerguntar();
        return true;
    }

    private (JanelaDoEditorDeArquivos, EditorDeArquivoViewModel) Criar(Repositorio repositorio, AmbienteDoRepositorio ambiente)
    {
        var novoEditor = criarEditor();
        var novaJanela = new JanelaDoEditorDeArquivos(novoEditor, dialogos);
        novoEditor.Conectar(novaJanela, repositorio, ambiente);
        novaJanela.Closed += (_, _) =>
        {
            if (ReferenceEquals(janela, novaJanela))
            {
                janela = null;
                editor = null;
                ambienteDoEditor = null;
            }
        };
        janela = novaJanela;
        editor = novoEditor;
        ambienteDoEditor = ambiente;
        novaJanela.Show();
        return (novaJanela, novoEditor);
    }
}
