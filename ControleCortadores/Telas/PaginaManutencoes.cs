using System.ComponentModel;
using System.Diagnostics;
using ControleCortadores.Dados;
using ControleCortadores.Modelos;
using ControleCortadores.Regras;

namespace ControleCortadores.Telas;

/// <summary>Impressoras em cima, registros de manutenção embaixo.</summary>
[DesignerCategory("Code")]
public sealed class PaginaManutencoes : UserControl
{
    private const string TodasImpressoras = "Todas as impressoras", TodosAnalistas = "Todos os analistas";
    private static readonly string[] Periodos = ["Todo o período", "Últimos 30 dias", "Últimos 90 dias", "Este ano"];

    private readonly Controle _controle;
    private readonly FlowLayoutPanel _impressoras;
    private readonly TextBox _busca = new() { PlaceholderText = "Buscar ID, operador ou observação" };
    private readonly ComboBox _impressora = Ui.Lista([]), _analista = Ui.Lista([]), _periodo = Ui.Lista(Periodos, Periodos[0]);
    private readonly Label _total = Ui.Rotulo("", cor: Ui.TintaFraca);
    private readonly Tabela _tabela = new();
    private readonly Button _editar, _excluir;
    private bool _carregando;

    public PaginaManutencoes(Controle controle)
    {
        _controle = controle;
        Dock = DockStyle.Fill;
        BackColor = Ui.Fundo;

        _impressoras = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true, Margin = new Padding(0) };
        _impressoras.SizeChanged += (_, _) => DistribuirCartoes();

        _editar = Ui.Botao("Editar", Editar);
        _excluir = Ui.Botao("Excluir", Excluir);
        var acoes = Barra(FlowDirection.LeftToRight,
            Ui.Botao("+ Nova manutenção", () => Nova(null), primario: true), _editar, _excluir, Ui.Botao("Exportar para Excel", Exportar));
        foreach (var (c, largura) in new (Control, int)[] { (_busca, 230), (_impressora, 180), (_analista, 145), (_periodo, 140) })
        {
            c.Width = Ui.S(largura);
            c.Margin = new Padding(Ui.S(4), 0, Ui.S(4), 0);
            c.Anchor = AnchorStyles.None;
        }
        _impressora.AccessibleName = "Filtrar por impressora";
        _analista.AccessibleName = "Filtrar por analista";
        _periodo.AccessibleName = "Filtrar por período";
        _total.Anchor = AnchorStyles.None;
        _total.Margin = new Padding(Ui.S(8), 0, 0, 0);
        var filtros = Barra(FlowDirection.LeftToRight, _busca, _impressora, _analista, _periodo, _total);

        _tabela.Coluna("Data", 88, typeof(DateOnly));
        _tabela.Coluna("Impressora", 140);
        _tabela.Coluna("Serviço", 155);
        _tabela.Coluna("ID antigo", 85, negrito: true);
        _tabela.Coluna("Retirado em", 88, typeof(DateOnly));
        _tabela.Coluna("Lâminas do retirado", 132, typeof(ParLaminas));
        _tabela.Coluna("ID novo", 85, negrito: true);
        _tabela.Coluna("Lâminas do instalado", 132, typeof(ParLaminas));
        _tabela.Coluna("Condição", 80);
        _tabela.Coluna("Analista", 75);
        _tabela.Coluna("Operador", 85);
        _tabela.Coluna("Observação", 130, preencher: true);
        _tabela.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) Editar(); };
        _tabela.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.Handled = true; Editar(); } else if (e.KeyCode == Keys.Delete) Excluir(); };
        _tabela.SelectionChanged += (_, _) => _editar.Enabled = _excluir.Enabled = _tabela.Selecionado is not null;
        _tabela.CellToolTipTextNeeded += (_, e) =>
        {
            if (e.RowIndex >= 0 && _tabela[e.ColumnIndex, e.RowIndex].Value is string { Length: > 12 } texto) e.ToolTipText = texto;
        };

        var pagina = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(Ui.S(16), Ui.S(12), Ui.S(16), Ui.S(12)) };
        pagina.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        pagina.RowStyles.Add(new RowStyle(SizeType.Absolute, Ui.S(142)));
        pagina.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        pagina.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        pagina.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        pagina.Controls.Add(_impressoras, 0, 0);
        pagina.Controls.Add(acoes, 0, 1);
        pagina.Controls.Add(filtros, 0, 2);
        pagina.Controls.Add(Moldura(_tabela), 0, 3);
        Controls.Add(pagina);

        _busca.TextChanged += (_, _) => PreencherTabela();
        foreach (var c in new[] { _impressora, _analista, _periodo }) c.SelectedIndexChanged += (_, _) => { if (!_carregando) PreencherTabela(); };
        Atualizar();
    }

    public static FlowLayoutPanel Barra(FlowDirection direcao, params Control[] itens)
    {
        var f = new FlowLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, FlowDirection = direcao, Margin = new Padding(0, Ui.S(4), 0, Ui.S(8))
        };
        itens[0].Margin = itens[0].Margin with { Left = 0 };
        f.Controls.AddRange(itens);
        return f;
    }

    public static Panel Moldura(Control c)
    {
        var p = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Linha, Padding = new Padding(1), Margin = new Padding(0) };
        p.Controls.Add(c);
        return p;
    }

    public void Atualizar()
    {
        var banco = _controle.Banco;
        var estados = LinhaDoTempo.Calcular(banco);

        _impressoras.SuspendLayout();
        foreach (var antigo in _impressoras.Controls.Cast<Control>().ToList()) antigo.Dispose();
        // Impressoras removidas da lista continuam aparecendo enquanto houver cortador nelas.
        var nomes = banco.Impressoras.Union(estados.Values.Where(e => e.Impressora is not null).Select(e => e.Impressora!), StringComparer.OrdinalIgnoreCase);
        foreach (var nome in nomes) _impressoras.Controls.Add(new CartaoImpressora(nome, estados.NaImpressora(nome), () => Nova(nome)));
        DistribuirCartoes();
        _impressoras.ResumeLayout();

        _carregando = true;
        Recarregar(_impressora, TodasImpressoras, banco.Impressoras.Union(banco.Manutencoes.Select(m => m.Impressora)));
        Recarregar(_analista, TodosAnalistas, banco.Analistas.Union(banco.Manutencoes.Select(m => m.Analista)));
        _carregando = false;
        PreencherTabela();

        static void Recarregar(ComboBox c, string todos, IEnumerable<string> itens)
        {
            var atual = c.SelectedItem as string;
            c.Items.Clear();
            c.Items.Add(todos);
            foreach (var i in itens) c.Items.Add(i);
            c.SelectedItem = atual is not null && c.Items.Contains(atual) ? atual : todos;
        }
    }

    /// <summary>Divide a largura entre os cartões; se não couberem, aparece a rolagem.</summary>
    private void DistribuirCartoes()
    {
        int n = _impressoras.Controls.Count, vao = Ui.S(10);
        if (n == 0) return;
        int largura = Math.Max(Ui.S(196), (_impressoras.Width - vao * (n - 1)) / n - 1);
        for (int i = 0; i < n; i++)
        {
            _impressoras.Controls[i].Margin = new Padding(0, 0, i == n - 1 ? 0 : vao, 0);
            _impressoras.Controls[i].Size = new Size(largura, Ui.S(121));
        }
    }

    private List<Manutencao> Filtradas()
    {
        var hoje = DateOnly.FromDateTime(DateTime.Today);
        DateOnly? desde = _periodo.SelectedIndex switch { 1 => hoje.AddDays(-30), 2 => hoje.AddDays(-90), 3 => new DateOnly(hoje.Year, 1, 1), _ => null };
        var busca = _busca.Text.Trim();
        return _controle.Banco.Manutencoes
            .Where(m => _impressora.SelectedIndex <= 0 || m.Impressora == (string)_impressora.SelectedItem!)
            .Where(m => _analista.SelectedIndex <= 0 || m.Analista == (string)_analista.SelectedItem!)
            .Where(m => desde is null || m.DataInstalacao >= desde)
            .Where(m => busca.Length == 0 || new[] { m.IdAntigo, m.IdNovo, m.Operador, m.Observacao }.Any(t => t?.Contains(busca, StringComparison.CurrentCultureIgnoreCase) == true))
            .OrderByDescending(m => m.DataInstalacao).ThenByDescending(m => m.CriadoEm).ToList();
    }

    private void PreencherTabela()
    {
        var lista = Filtradas();
        int todas = _controle.Banco.Manutencoes.Count;
        _total.Text = lista.Count == todas ? $"{todas} {(todas == 1 ? "registro" : "registros")}" : $"{lista.Count} de {todas} registros";
        _tabela.TextoVazio = todas == 0
            ? "Nenhuma manutenção registrada ainda.\nClique em uma impressora ou em \"+ Nova manutenção\" para fazer o primeiro registro."
            : "Nenhum registro corresponde aos filtros.";
        _tabela.Preencher(lista, m => [
            m.DataInstalacao, m.Impressora, $"{m.Servico.Texto()}\n{m.Tipo.Texto()}",
            // Sem troca, o mesmo cortador sai e volta: aparece nas duas colunas.
            m.Servico == ServicoRealizado.TrocaCortador ? m.IdAntigo : m.IdNovo, m.DataRetirada, m.LaminasAntigo,
            m.IdNovo, m.LaminasNovo, m.Condicao?.Texto(), m.Analista, m.Operador, m.Observacao], m => m.Codigo);
        _editar.Enabled = _excluir.Enabled = _tabela.Selecionado is not null;
    }

    private void Nova(string? impressora)
    {
        using var f = new FormManutencao(_controle, impressora: impressora);
        f.ShowDialog(FindForm());
    }

    private void Editar()
    {
        if (_tabela.Selecionado is not Manutencao m) return;
        using var f = new FormManutencao(_controle, m);
        f.ShowDialog(FindForm());
    }

    private void Excluir()
    {
        if (_tabela.Selecionado is not Manutencao m) return;
        if (Ui.Confirmar(this, $"Excluir o registro de {m.DataInstalacao:dd/MM/yyyy} da {m.Impressora}?\n\nA situação dos cortadores será recalculada sem ele."))
            Ui.Tentar(this, () => _controle.ExcluirManutencao(m.Codigo));
    }

    private void Exportar()
    {
        using var d = new SaveFileDialog { Filter = "Planilha do Excel|*.xlsx", FileName = $"Controle de Cortadores {DateTime.Today:yyyy-MM-dd}.xlsx" };
        if (d.ShowDialog(FindForm()) != DialogResult.OK) return;
        try
        {
            PlanilhaExcel.Exportar(d.FileName, Filtradas(), LinhaDoTempo.Calcular(_controle.Banco).Values.OrderBy(e => e.Id));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"Não foi possível gravar a planilha. Se ela estiver aberta no Excel, feche e tente de novo.\n\nDetalhe: {ex.Message}", "Exportar para Excel", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (Ui.Confirmar(this, "Planilha exportada. Abrir agora?"))
            try { Process.Start(new ProcessStartInfo(d.FileName) { UseShellExecute = true }); }
            catch (Win32Exception) { MessageBox.Show(this, $"A planilha foi salva em {d.FileName}, mas não há programa associado para abri-la.", "Exportar para Excel"); }
    }
}
