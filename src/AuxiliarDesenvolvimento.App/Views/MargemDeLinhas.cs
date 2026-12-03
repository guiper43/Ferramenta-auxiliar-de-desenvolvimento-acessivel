using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AuxiliarDesenvolvimento.App.Views;

public sealed class MargemDeLinhas : FrameworkElement
{
    public const string SimboloDeBreakpoint = "●";
    public const string SimboloDePausa = "►";

    public static readonly DependencyProperty LinhasComBreakpointProperty = DependencyProperty.Register(
        nameof(LinhasComBreakpoint),
        typeof(IReadOnlySet<int>),
        typeof(MargemDeLinhas),
        new FrameworkPropertyMetadata(new HashSet<int>(), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LinhaPausadaProperty = DependencyProperty.Register(
        nameof(LinhaPausada),
        typeof(int?),
        typeof(MargemDeLinhas),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private TextBox? editor;

    public IReadOnlySet<int> LinhasComBreakpoint
    {
        get => (IReadOnlySet<int>)GetValue(LinhasComBreakpointProperty);
        set => SetValue(LinhasComBreakpointProperty, value);
    }

    public int? LinhaPausada
    {
        get => (int?)GetValue(LinhaPausadaProperty);
        set => SetValue(LinhaPausadaProperty, value);
    }

    public void Acompanhar(TextBox editorAcompanhado)
    {
        editor = editorAcompanhado;
        editor.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, _) => InvalidateVisual()));
        editor.TextChanged += (_, _) => InvalidateVisual();
        editor.SizeChanged += (_, _) => InvalidateVisual();
    }

    protected override void OnRender(DrawingContext desenho)
    {
        desenho.DrawRectangle(SystemColors.ControlBrush, null, new Rect(RenderSize));
        if (editor is null || editor.LineCount <= 0)
        {
            return;
        }

        var primeira = editor.GetFirstVisibleLineIndex();
        if (primeira < 0)
        {
            return;
        }

        var fonte = new Typeface(editor.FontFamily, editor.FontStyle, editor.FontWeight, editor.FontStretch);
        var pixelsPorPonto = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        for (var indice = primeira; indice <= editor.GetLastVisibleLineIndex(); indice++)
        {
            var retangulo = editor.GetRectFromCharacterIndex(editor.GetCharacterIndexFromLineIndex(indice));
            if (retangulo.IsEmpty)
            {
                continue;
            }

            var topo = editor.TranslatePoint(new Point(0, retangulo.Top), this).Y;
            var texto = new FormattedText(Rotulo(indice + 1), CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                fonte, editor.FontSize, SystemColors.ControlTextBrush, pixelsPorPonto);
            desenho.DrawText(texto, new Point(4, topo));
        }
    }

    private string Rotulo(int linha)
    {
        var pausa = LinhaPausada == linha ? SimboloDePausa : " ";
        var breakpoint = LinhasComBreakpoint.Contains(linha) ? SimboloDeBreakpoint : " ";
        return $"{pausa}{breakpoint}{linha,6}";
    }
}
