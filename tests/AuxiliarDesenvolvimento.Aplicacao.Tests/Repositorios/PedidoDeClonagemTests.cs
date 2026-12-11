using AuxiliarDesenvolvimento.Aplicacao.Repositorios;

namespace AuxiliarDesenvolvimento.Aplicacao.Tests.Repositorios;

public sealed class PedidoDeClonagemTests
{
    [Theory]
    [InlineData("https://github.com/empresa/projeto.git")]
    [InlineData("ssh://git@servidor:2222/equipe/projeto.git")]
    [InlineData("git@servidor:equipe/projeto.git")]
    [InlineData(@"C:\repositorios\origem com espaços")]
    public void AceitaEnderecosDeClonagemSemInterpretarComoComando(string endereco)
    {
        var resultado = PedidoDeClonagem.Criar(" " + endereco + " ", @"C:\repositorios\novo projeto");
        Assert.True(resultado.Sucesso, resultado.Mensagem);
        Assert.Equal(endereco, resultado.Valor!.Endereco);
    }

    [Theory]
    [InlineData("")]
    [InlineData("--upload-pack=programa")]
    [InlineData("ext::programa argumento")]
    [InlineData("http://servidor/projeto.git")]
    [InlineData("git://servidor/projeto.git")]
    [InlineData("file:///C:/repositorios/projeto.git")]
    [InlineData("https://usuario:senha@servidor/projeto.git")]
    [InlineData("https://token@servidor/projeto.git")]
    [InlineData("ssh://git:senha@servidor/projeto.git")]
    [InlineData("usuario:senha@servidor:equipe/projeto.git")]
    [InlineData("https://servidor/projeto?token=segredo")]
    [InlineData("https://servidor/projeto#fragmento")]
    [InlineData("endereco\ncomando")]
    public void RecusaEnderecoInvalidoOuComCredenciais(string endereco)
    {
        Assert.False(PedidoDeClonagem.Criar(endereco, @"C:\repositorios\novo").Sucesso);
    }

    [Theory]
    [InlineData("")]
    [InlineData("relativo")]
    [InlineData(@"C:\")]
    [InlineData(@"C:\repositorios\novo:arquivo")]
    public void RecusaDestinoInvalido(string destino)
    {
        Assert.False(PedidoDeClonagem.Criar("https://servidor/projeto.git", destino).Sucesso);
    }
}
