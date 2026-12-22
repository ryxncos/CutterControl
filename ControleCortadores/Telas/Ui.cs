using System.ComponentModel;
using System.Drawing.Drawing2D;
using ControleCortadores.Modelos;
using ControleCortadores.Regras;

namespace ControleCortadores.Telas;

/// <summary>Cores, fontes e pequenos construtores usados por todas as telas.</summary>
public static class Ui
{
    public static readonly Color Destaque = Color.FromArgb(17, 22, 172);
    /// <summary>Botão primário sob o mouse.</summary>
    public static readonly Color DestaqueEscuro = Color.FromArgb(13, 17, 138);
    /// <summary>Aba aberta no cabeçalho.</summary>
    public static readonly Color DestaqueAtivo = Color.FromArgb(9, 12, 104);
    public static readonly Color DestaqueClaro = Color.FromArgb(222, 236, 238);
    public static readonly Color Fundo = Color.FromArgb(241, 244, 245);
    public static readonly Color Superficie = Color.White;
    public static readonly Color Tinta = Color.FromArgb(28, 41, 48);
    public static readonly Color TintaFraca = Color.FromArgb(91, 104, 112);
    public static readonly Color Linha = Color.FromArgb(214, 220, 224);
    public static readonly Color Erro = Color.FromArgb(178, 42, 35);

    private static readonly float Fator = LerFator();

    public static readonly Font Normal = new("Segoe UI", 9.75f);
    public static readonly Font Negrito = new("Segoe UI", 9.75f, FontStyle.Bold);
    public static readonly Font Pequena = new("Segoe UI", 8.75f);
    public static readonly Font Titulo = new("Segoe UI", 13f, FontStyle.Bold);
    public static readonly Font Codigo = new("Segoe UI", 16f, FontStyle.Bold);

    /// <summary>Converte uma medida para a escala do Windows (100%, 125%, 150%...).</summary>
    public static int S(int medida) => (int)Math.Round(medida * Fator);

    private static float LerFator()
    {
        using var g = Graphics.FromHwnd(IntPtr.Zero);
        return g.DpiX / 96f;
    }

    public static Color Cor(StatusLamina s) => s switch
    {
        StatusLamina.Nova => Color.FromArgb(22, 116, 68),
        StatusLamina.Boa => Color.FromArgb(82, 121, 28),
        StatusLamina.Reformada => Color.FromArgb(38, 100, 172),
        StatusLamina.Desgastada => Color.FromArgb(166, 92, 0),
        StatusLamina.Danificada => Color.FromArgb(184, 44, 36),
        _ => Color.FromArgb(104, 116, 124)
    };

    public static Button Botao(string texto, Action aoClicar, bool primario = false)
    {
        var b = new Button
        {
            Text = texto,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlatStyle = FlatStyle.Flat,
            Padding = new Padding(S(10), S(4), S(10), S(4)),
            Margin = new Padding(S(4), 0, S(4), 0),
            BackColor = primario ? Destaque : Superficie,
            ForeColor = primario ? Color.White : Tinta,
            Font = primario ? Negrito : Normal,
            Cursor = Cursors.Hand,
            Anchor = AnchorStyles.None
        };
        b.FlatAppearance.BorderColor = primario ? Destaque : Linha;
        b.FlatAppearance.MouseOverBackColor = primario ? DestaqueEscuro : Fundo;
        b.Click += (_, _) => aoClicar();
        return b;
    }

    public static Label Rotulo(string texto, Font? fonte = null, Color? cor = null) => new()
    {
        Text = texto, AutoSize = true, Font = fonte ?? Normal, ForeColor = cor ?? Tinta, Margin = new Padding(0)
    };

    /// <summary>Rótulo em cima, controle embaixo e, se houver, uma dica no rodapé.</summary>
    public static Control Campo(string rotulo, Control controle, Label? dica = null)
    {
        var t = new TableLayoutPanel
        {
            ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Margin = new Padding(S(6), S(4), S(6), S(6))
        };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var r = Rotulo(rotulo, Pequena, TintaFraca);
        r.Margin = new Padding(0, 0, 0, S(3));
        controle.Dock = DockStyle.Fill;
        controle.Margin = new Padding(0);
        controle.AccessibleName = rotulo;
        t.Controls.Add(r, 0, 0);
        t.Controls.Add(controle, 0, 1);
        if (dica is not null)
        {
            dica.Margin = new Padding(0, S(3), 0, 0);
            t.Controls.Add(dica, 0, 2);
        }
        return t;
    }

    public static TableLayoutPanel Grade(int colunas)
    {
        var t = new TableLayoutPanel
        {
            ColumnCount = colunas, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top, Margin = new Padding(0)
        };
        for (int i = 0; i < colunas; i++) t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / colunas));
        return t;
    }

    public static ComboBox Lista(IEnumerable<string> itens, string? selecionado = null)
    {
        var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (var i in itens) c.Items.Add(i);
        // Um registro antigo pode citar um nome que já saiu da lista.
        if (!string.IsNullOrEmpty(selecionado) && !c.Items.Contains(selecionado)) c.Items.Add(selecionado);
        c.SelectedItem = selecionado;
        return c;
    }

    public static DateTimePicker Data(DateOnly valor) => new()
    {
        Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy", Value = valor.ToDateTime(TimeOnly.MinValue)
    };

    public static DateOnly Dia(this DateTimePicker d) => DateOnly.FromDateTime(d.Value);

    /// <summary>Executa uma operação e mostra o erro, se houver. Devolve true se deu certo.</summary>
    public static bool Tentar(IWin32Window dono, Action acao)
    {
        try
        {
            acao();
            return true;
        }
        catch (RegraException ex)
        {
            MessageBox.Show(dono, ex.Message, "Controle de Cortadores", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(dono, $"Nada foi gravado, porque não foi possível acessar o arquivo de dados. Verifique a rede e a permissão na pasta.\n\nDetalhe: {ex.Message}",
                "Controle de Cortadores", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        return false;
    }

    public static bool Confirmar(IWin32Window dono, string pergunta) =>
        MessageBox.Show(dono, pergunta, "Controle de Cortadores", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

    /// <summary>Desenha o par de lâminas frente a frente, cada uma na cor do seu status.</summary>
    public static void DesenharLaminas(Graphics g, Rectangle area, ParLaminas par)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int vao = S(3), altura = (area.Height - vao) / 2, bisel = S(9);
        var cima = new Rectangle(area.X, area.Y, area.Width, altura);
        var baixo = new Rectangle(area.X, area.Bottom - altura, area.Width, altura);

        Lamina(cima, "Fixa", par.Fixa, [new(cima.X, cima.Y), new(cima.Right, cima.Y), new(cima.Right - bisel, cima.Bottom), new(cima.X, cima.Bottom)]);
        Lamina(baixo, "Móvel", par.Movel, [new(baixo.X, baixo.Y), new(baixo.Right - bisel, baixo.Y), new(baixo.Right, baixo.Bottom), new(baixo.X, baixo.Bottom)]);

        void Lamina(Rectangle r, string nome, StatusLamina status, Point[] contorno)
        {
            using var pincel = new SolidBrush(Cor(status));
            g.FillPolygon(pincel, contorno);
            var nomeArea = new Rectangle(r.X + S(8), r.Y, S(48), r.Height);
            TextRenderer.DrawText(g, nome, Pequena, nomeArea, Color.White, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, status.Texto(), Pequena, new Rectangle(nomeArea.Right, r.Y, r.Right - nomeArea.Right - bisel, r.Height),
                Color.White, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }
    }
}

/// <summary>Lista de status de lâmina, com a cor ao lado de cada opção.</summary>
[DesignerCategory("Code")]
public sealed class ListaStatus : ComboBox
{
    public ListaStatus()
    {
        DropDownStyle = ComboBoxStyle.DropDownList;
        DrawMode = DrawMode.OwnerDrawFixed;
        ItemHeight = Ui.S(19);
        foreach (var s in Enum.GetValues<StatusLamina>()) Items.Add(s);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public StatusLamina? Status
    {
        get => SelectedItem as StatusLamina?;
        set { if (value is null) SelectedIndex = -1; else SelectedItem = value.Value; }
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        e.DrawBackground();
        if (e.Index < 0) return;
        var s = (StatusLamina)Items[e.Index]!;
        int lado = Ui.S(10);
        using (var p = new SolidBrush(Ui.Cor(s)))
            e.Graphics.FillRectangle(p, e.Bounds.X + Ui.S(4), e.Bounds.Y + (e.Bounds.Height - lado) / 2, lado, lado);
        var texto = new Rectangle(e.Bounds.X + Ui.S(20), e.Bounds.Y, e.Bounds.Width - Ui.S(20), e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, s.Texto(), Font, texto, e.ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        e.DrawFocusRectangle();
    }
}

/// <summary>Tabela padrão do sistema, com desenho próprio para as colunas de lâminas.</summary>
[DesignerCategory("Code")]
public sealed class Tabela : DataGridView
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string TextoVazio { get; set; } = "";

    public Tabela()
    {
        DoubleBuffered = true;
        Dock = DockStyle.Fill;
        Margin = new Padding(0);
        ReadOnly = true;
        MultiSelect = false;
        AllowUserToAddRows = AllowUserToDeleteRows = AllowUserToResizeRows = false;
        RowHeadersVisible = false;
        SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        BackgroundColor = Ui.Superficie;
        BorderStyle = BorderStyle.None;
        CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        GridColor = Color.FromArgb(230, 234, 236);
        EnableHeadersVisualStyles = false;
        ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        ColumnHeadersHeight = Ui.S(36);
        RowTemplate.Height = Ui.S(44);
        ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Ui.Fundo, ForeColor = Ui.TintaFraca, SelectionBackColor = Ui.Fundo, SelectionForeColor = Ui.TintaFraca,
            Font = Ui.Pequena, Padding = new Padding(Ui.S(4), 0, 0, 0), Alignment = DataGridViewContentAlignment.MiddleLeft, WrapMode = DataGridViewTriState.False
        };
        DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Ui.Superficie, ForeColor = Ui.Tinta, SelectionBackColor = Ui.DestaqueClaro, SelectionForeColor = Ui.Tinta,
            Font = Ui.Normal, Padding = new Padding(Ui.S(4), 0, 0, 0)
        };
    }

    public DataGridViewColumn Coluna(string titulo, int largura, Type? tipo = null, bool preencher = false, bool negrito = false)
    {
        var c = new DataGridViewTextBoxColumn
        {
            HeaderText = titulo, ValueType = tipo ?? typeof(string), SortMode = DataGridViewColumnSortMode.Automatic,
            MinimumWidth = Ui.S(largura), Width = Ui.S(largura),
            AutoSizeMode = preencher ? DataGridViewAutoSizeColumnMode.Fill : DataGridViewAutoSizeColumnMode.None
        };
        if (c.ValueType == typeof(string)) c.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        if (tipo == typeof(DateOnly)) c.DefaultCellStyle.Format = "dd/MM/yyyy";
        if (negrito) c.DefaultCellStyle.Font = Ui.Negrito;
        Columns.Add(c);
        return c;
    }

    /// <summary>Troca as linhas mantendo a ordenação, a seleção e a rolagem.</summary>
    public void Preencher<T>(IEnumerable<T> itens, Func<T, object?[]> valores, Func<T, object> chave)
    {
        var selecionada = Selecionado is T atual ? chave(atual) : null;
        int rolagem = FirstDisplayedScrollingRowIndex;
        var (coluna, ordem) = (SortedColumn, SortOrder);

        SuspendLayout();
        Rows.Clear();
        foreach (var item in itens)
        {
            int i = Rows.Add(valores(item)!);
            Rows[i].Tag = item;
        }
        if (coluna is not null && ordem != SortOrder.None)
            Sort(coluna, ordem == SortOrder.Ascending ? ListSortDirection.Ascending : ListSortDirection.Descending);

        ClearSelection();
        foreach (DataGridViewRow linha in Rows)
        {
            if (selecionada is null || !chave((T)linha.Tag!).Equals(selecionada)) continue;
            CurrentCell = linha.Cells[0];
            linha.Selected = true;
            break;
        }
        if (rolagem >= 0 && rolagem < RowCount) FirstDisplayedScrollingRowIndex = rolagem;
        ResumeLayout();
        Invalidate();
    }

    public object? Selecionado => SelectedRows.Count > 0 ? SelectedRows[0].Tag : null;

    protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex >= 0 && e.Value is ParLaminas par && e.Graphics is { } g)
        {
            e.PaintBackground(e.CellBounds, e.State.HasFlag(DataGridViewElementStates.Selected));
            int altura = Ui.S(18), topo = e.CellBounds.Y + (e.CellBounds.Height - 2 * altura) / 2;
            Lamina(g, e.CellBounds, topo, altura, "Fixa", par.Fixa);
            Lamina(g, e.CellBounds, topo + altura, altura, "Móvel", par.Movel);
            e.Handled = true;
        }
        base.OnCellPainting(e);
    }

    private static void Lamina(Graphics g, Rectangle celula, int y, int altura, string nome, StatusLamina status)
    {
        var barra = new Rectangle(celula.X + Ui.S(6), y + Ui.S(3), Ui.S(5), altura - Ui.S(5));
        using (var p = new SolidBrush(Ui.Cor(status))) g.FillRectangle(p, barra);
        const TextFormatFlags formato = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
        TextRenderer.DrawText(g, nome, Ui.Pequena, new Rectangle(barra.Right + Ui.S(6), y, Ui.S(42), altura), Ui.TintaFraca, formato);
        int x = barra.Right + Ui.S(48);
        TextRenderer.DrawText(g, status.Texto(), Ui.Pequena, new Rectangle(x, y, celula.Right - x, altura),
            status == StatusLamina.NaoAvaliada ? Ui.TintaFraca : Ui.Cor(status), formato);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (RowCount > 0 || TextoVazio.Length == 0) return;
        var area = new Rectangle(Ui.S(20), ColumnHeadersHeight, Width - Ui.S(40), Math.Min(Height - ColumnHeadersHeight, Ui.S(160)));
        TextRenderer.DrawText(e.Graphics, TextoVazio, Ui.Normal, area, Ui.TintaFraca,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
    }
}

/// <summary>Base das janelas de cadastro: conteúdo no meio, mensagem de erro e botões embaixo.</summary>
[DesignerCategory("Code")]
public class Dialogo : Form
{
    protected readonly TableLayoutPanel Conteudo;
    private readonly Label _erro = Ui.Rotulo("", cor: Ui.Erro);
    private readonly FlowLayoutPanel _botoes;

    protected Dialogo(string titulo, int largura, string? textoSalvar = "Salvar")
    {
        Text = titulo;
        Font = Ui.Normal;
        ForeColor = Ui.Tinta;
        BackColor = Ui.Fundo;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var externo = new TableLayoutPanel
        {
            ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(Ui.S(14)), Location = Point.Empty
        };
        externo.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Ui.S(largura)));

        Conteudo = Ui.Grade(1);
        _erro.MaximumSize = new Size(Ui.S(largura - 12), 0);
        _erro.Margin = new Padding(Ui.S(6), Ui.S(8), 0, 0);
        _erro.Visible = false;

        _botoes = new FlowLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, Margin = new Padding(0, Ui.S(12), 0, 0)
        };
        var cancelar = Ui.Botao(textoSalvar is null ? "Fechar" : "Cancelar", Close);
        CancelButton = cancelar;
        if (textoSalvar is not null)
        {
            var salvar = Ui.Botao(textoSalvar, AoSalvar, primario: true);
            _botoes.Controls.Add(salvar);
            AcceptButton = salvar;
        }
        _botoes.Controls.Add(cancelar);

        externo.Controls.Add(Conteudo, 0, 0);
        externo.Controls.Add(_erro, 0, 1);
        externo.Controls.Add(_botoes, 0, 2);
        Controls.Add(externo);
    }

    protected virtual void AoSalvar() { }

    /// <summary>Mostra o motivo de não ter salvado, sem fechar a janela.</summary>
    protected void MostrarErro(string? mensagem)
    {
        _erro.Text = mensagem ?? "";
        _erro.Visible = mensagem is not null;
    }

    protected void Concluir()
    {
        DialogResult = DialogResult.OK;
        Close();
    }
}

/// <summary>Painel branco com título, usado para agrupar campos.</summary>
[DesignerCategory("Code")]
public sealed class Cartao : TableLayoutPanel
{
    private readonly Label _titulo;

    public Cartao(string titulo)
    {
        ColumnCount = 2;
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Dock = DockStyle.Fill;
        BackColor = Ui.Superficie;
        Padding = new Padding(Ui.S(8), Ui.S(10), Ui.S(8), Ui.S(8));
        Margin = new Padding(Ui.S(6));
        _titulo = Ui.Rotulo(titulo, Ui.Negrito);
        _titulo.Margin = new Padding(Ui.S(6), 0, 0, Ui.S(4));
        Controls.Add(_titulo, 0, 0);
        SetColumnSpan(_titulo, 2);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Titulo { set => _titulo.Text = value; }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var caneta = new Pen(Ui.Linha);
        e.Graphics.DrawRectangle(caneta, 0, 0, Width - 1, Height - 1);
    }
}
