using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Visualizador;

public sealed class MargemDeLinhas : FrameworkElement
{
    private TextBox? editor;

    public ISet<int> LinhasComBreakpoint { get; } = new HashSet<int>();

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

        var primeiraLinha = editor.GetFirstVisibleLineIndex();
        var ultimaLinha = editor.GetLastVisibleLineIndex();
        if (primeiraLinha < 0)
        {
            return;
        }

        var fonte = new Typeface(editor.FontFamily, editor.FontStyle, editor.FontWeight, editor.FontStretch);
        var pixelsPorPonto = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        for (var indice = primeiraLinha; indice <= ultimaLinha; indice++)
        {
            var retangulo = editor.GetRectFromCharacterIndex(editor.GetCharacterIndexFromLineIndex(indice));
            if (retangulo.IsEmpty)
            {
                continue;
            }

            var topo = editor.TranslatePoint(new Point(0, retangulo.Top), this).Y;
            var numero = indice + 1;
            var marcador = LinhasComBreakpoint.Contains(numero) ? "●" : " ";
            var texto = new FormattedText($"{marcador}{numero,6}", CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                fonte, editor.FontSize, SystemColors.ControlTextBrush, pixelsPorPonto);
            desenho.DrawText(texto, new Point(4, topo));
        }
    }
}
