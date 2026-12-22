using System.ComponentModel;
using ControleCortadores.Regras;

namespace ControleCortadores.Telas;

/// <summary>Mostra qual cortador está na impressora agora e como estão as lâminas dele.</summary>
[DesignerCategory("Code")]
public sealed class CartaoImpressora : Control
{
    private readonly string _impressora;
    private readonly EstadoCortador? _estado;
    private bool _mouseEmCima;

    public CartaoImpressora(string impressora, EstadoCortador? estado, Action aoClicar)
    {
        _impressora = impressora;
        _estado = estado;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleRole = AccessibleRole.PushButton;
        AccessibleName = estado is null ? $"{impressora}, sem cortador registrado" : $"{impressora}, cortador {estado.Id}";
        Click += (_, _) => aoClicar();
        KeyDown += (_, e) => { if (e.KeyCode is Keys.Enter or Keys.Space) aoClicar(); };
        GotFocus += (_, _) => Invalidate();
        LostFocus += (_, _) => Invalidate();
        MouseEnter += (_, _) => { _mouseEmCima = true; Invalidate(); };
        MouseLeave += (_, _) => { _mouseEmCima = false; Invalidate(); };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Ui.Superficie);
        using (var caneta = new Pen(Focused || _mouseEmCima ? Ui.Destaque : Ui.Linha, Focused ? 2 : 1))
            g.DrawRectangle(caneta, Focused ? 1 : 0, Focused ? 1 : 0, Width - (Focused ? 2 : 1), Height - (Focused ? 2 : 1));

        int m = Ui.S(12), largura = Width - 2 * m;
        const TextFormatFlags formato = TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;
        TextRenderer.DrawText(g, _impressora, Ui.Pequena, new Rectangle(m, Ui.S(8), largura, Ui.S(18)), Ui.TintaFraca, formato);

        if (_estado is null)
        {
            TextRenderer.DrawText(g, "Sem cortador registrado", Ui.Normal, new Rectangle(m, Ui.S(28), largura, Ui.S(28)), Ui.TintaFraca, formato);
            return;
        }

        int dias = DateOnly.FromDateTime(DateTime.Today).DayNumber - _estado.Desde.DayNumber;
        var tempo = dias switch { <= 0 => "desde hoje", 1 => "há 1 dia", _ => $"há {dias} dias" };
        int larguraTempo = TextRenderer.MeasureText(g, tempo, Ui.Pequena, Size.Empty, TextFormatFlags.NoPadding).Width;
        TextRenderer.DrawText(g, _estado.Id, Ui.Codigo, new Rectangle(m, Ui.S(26), largura - larguraTempo - Ui.S(6), Ui.S(32)), Ui.Tinta, formato);
        TextRenderer.DrawText(g, tempo, Ui.Pequena, new Rectangle(Width - m - larguraTempo, Ui.S(29), larguraTempo, Ui.S(28)), Ui.TintaFraca, TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter);
        Ui.DesenharLaminas(g, new Rectangle(m, Ui.S(64), largura, Ui.S(45)), _estado.Laminas);
    }
}
