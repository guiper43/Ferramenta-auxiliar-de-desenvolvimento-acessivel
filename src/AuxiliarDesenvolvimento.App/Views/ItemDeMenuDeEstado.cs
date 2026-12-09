using System.Windows;
using System.Windows.Controls;

namespace AuxiliarDesenvolvimento.App.Views;

public sealed class ItemDeMenuDeEstado : MenuItem
{
    public static readonly DependencyProperty RotuloParadoProperty = Registrar(nameof(RotuloParado), typeof(string), null);

    public static readonly DependencyProperty RotuloEmExecucaoProperty = Registrar(nameof(RotuloEmExecucao), typeof(string), null);

    public static readonly DependencyProperty AtalhoParadoProperty = Registrar(nameof(AtalhoParado), typeof(string), null);

    public static readonly DependencyProperty AtalhoEmExecucaoProperty = Registrar(nameof(AtalhoEmExecucao), typeof(string), null);

    public static readonly DependencyProperty EmExecucaoProperty = Registrar(nameof(EmExecucao), typeof(bool), false);

    public string? RotuloParado
    {
        get => (string?)GetValue(RotuloParadoProperty);
        set => SetValue(RotuloParadoProperty, value);
    }

    public string? RotuloEmExecucao
    {
        get => (string?)GetValue(RotuloEmExecucaoProperty);
        set => SetValue(RotuloEmExecucaoProperty, value);
    }

    public string? AtalhoParado
    {
        get => (string?)GetValue(AtalhoParadoProperty);
        set => SetValue(AtalhoParadoProperty, value);
    }

    public string? AtalhoEmExecucao
    {
        get => (string?)GetValue(AtalhoEmExecucaoProperty);
        set => SetValue(AtalhoEmExecucaoProperty, value);
    }

    public bool EmExecucao
    {
        get => (bool)GetValue(EmExecucaoProperty);
        set => SetValue(EmExecucaoProperty, value);
    }

    private static DependencyProperty Registrar(string nome, Type tipo, object? padrao) =>
        DependencyProperty.Register(nome, tipo, typeof(ItemDeMenuDeEstado),
            new PropertyMetadata(padrao, (item, _) => ((ItemDeMenuDeEstado)item).AtualizarRotulo()));

    private void AtualizarRotulo()
    {
        var parar = EmExecucao && !string.IsNullOrWhiteSpace(RotuloEmExecucao);
        Header = parar ? RotuloEmExecucao : RotuloParado;
        InputGestureText = (parar ? AtalhoEmExecucao : AtalhoParado) ?? string.Empty;
    }
}
