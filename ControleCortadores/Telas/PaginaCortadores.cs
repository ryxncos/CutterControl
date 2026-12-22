using System.ComponentModel;
using ControleCortadores.Modelos;
using ControleCortadores.Regras;

namespace ControleCortadores.Telas;

/// <summary>Todos os cortadores, com a situação e o status das lâminas de cada um.</summary>
[DesignerCategory("Code")]
public sealed class PaginaCortadores : UserControl
{
    private static readonly SituacaoCortador?[] Filtros = [null, SituacaoCortador.Disponivel, SituacaoCortador.EmUso, SituacaoCortador.EmManutencao, SituacaoCortador.Descartado];

    private readonly Controle _controle;
    private readonly TextBox _busca = new() { PlaceholderText = "Buscar ID ou impressora", Width = Ui.S(210), Anchor = AnchorStyles.None };
    private readonly List<RadioButton> _filtros = [];
    private readonly CheckBox _atencao;
    private readonly Tabela _tabela = new();
    private readonly Button[] _porCortador;

    public PaginaCortadores(Controle controle)
    {
        _controle = controle;
        Dock = DockStyle.Fill;
        BackColor = Ui.Fundo;

        _porCortador = [Ui.Botao("Atualizar status", Avaliar), Ui.Botao("Histórico", Historico), Ui.Botao("Editar", Editar), Ui.Botao("Excluir", Excluir)];
        var acoes = PaginaManutencoes.Barra(FlowDirection.LeftToRight, [Ui.Botao("+ Novo cortador", Novo, primario: true), .. _porCortador]);

        foreach (var _ in Filtros)
        {
            var r = new RadioButton
            {
                Appearance = Appearance.Button, AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = Ui.Superficie, Cursor = Cursors.Hand,
                Padding = new Padding(Ui.S(6), Ui.S(2), Ui.S(6), Ui.S(2)), Margin = new Padding(0, 0, Ui.S(6), 0), Anchor = AnchorStyles.None
            };
            r.FlatAppearance.BorderColor = Ui.Linha;
            r.FlatAppearance.CheckedBackColor = Ui.DestaqueClaro;
            r.CheckedChanged += (_, _) => { if (r.Checked) PreencherTabela(); };
            _filtros.Add(r);
        }
        _filtros[0].Checked = true;
        _atencao = new CheckBox { Text = "Só com lâmina desgastada ou danificada", AutoSize = true, Anchor = AnchorStyles.None, Margin = new Padding(Ui.S(10), 0, 0, 0) };
        _atencao.CheckedChanged += (_, _) => PreencherTabela();
        _busca.TextChanged += (_, _) => PreencherTabela();
        _busca.Margin = new Padding(Ui.S(4), 0, Ui.S(12), 0);
        var filtros = PaginaManutencoes.Barra(FlowDirection.LeftToRight, [_busca, .. _filtros, _atencao]);

        _tabela.Coluna("ID", 120, negrito: true);
        _tabela.Coluna("Lâminas", 170, typeof(ParLaminas));
        _tabela.Coluna("Situação", 130);
        _tabela.Coluna("Impressora", 190);
        _tabela.Coluna("Desde", 100, typeof(DateOnly));
        _tabela.Coluna("Instalações", 95, typeof(int));
        _tabela.Coluna("Observação", 200, preencher: true);
        _tabela.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) Historico(); };
        _tabela.SelectionChanged += (_, _) => AjustarBotoes();

        var pagina = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(Ui.S(16), Ui.S(12), Ui.S(16), Ui.S(12)) };
        pagina.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        pagina.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        pagina.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        pagina.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        pagina.Controls.Add(acoes, 0, 0);
        pagina.Controls.Add(filtros, 0, 1);
        pagina.Controls.Add(PaginaManutencoes.Moldura(_tabela), 0, 2);
        Controls.Add(pagina);
        PreencherTabela();
    }

    private EstadoCortador? Selecionado => _tabela.Selecionado as EstadoCortador;

    public void PreencherTabela()
    {
        if (_tabela.ColumnCount == 0) return;
        var todos = LinhaDoTempo.Calcular(_controle.Banco).Values.ToList();
        for (int i = 0; i < Filtros.Length; i++)
            _filtros[i].Text = Filtros[i] is { } s ? $"{s.Texto()} ({todos.Count(e => e.Situacao == s)})" : $"Todos ({todos.Count})";

        var filtro = Filtros[_filtros.FindIndex(r => r.Checked)];
        var busca = _busca.Text.Trim();
        var lista = todos
            .Where(e => filtro is null || e.Situacao == filtro)
            .Where(e => !_atencao.Checked || (e.Laminas.PrecisaAtencao && e.Situacao != SituacaoCortador.Descartado))
            .Where(e => busca.Length == 0 || e.Id.Contains(busca, StringComparison.CurrentCultureIgnoreCase) || e.Impressora?.Contains(busca, StringComparison.CurrentCultureIgnoreCase) == true)
            .OrderBy(e => e.Id).ToList();

        _tabela.TextoVazio = todos.Count == 0
            ? "Nenhum cortador cadastrado ainda.\nCadastre aqui os IDs que você colocou nos cortadores, ou digite um ID novo direto no registro de manutenção."
            : "Nenhum cortador corresponde aos filtros.";
        _tabela.Preencher(lista, e => [e.Id, e.Laminas, e.Situacao.Texto(), e.Impressora, e.Desde, e.Instalacoes, e.Cortador.Observacao], e => e.Id);
        AjustarBotoes();
    }

    private void AjustarBotoes()
    {
        foreach (var b in _porCortador) b.Enabled = Selecionado is not null;
    }

    private void Novo() => Abrir(new FormCortador(_controle));
    private void Avaliar() { if (Selecionado is { } e) Abrir(new FormAvaliacao(_controle, e)); }
    private void Historico() { if (Selecionado is { } e) Abrir(new FormHistorico(_controle, e.Id)); }
    private void Editar() { if (Selecionado is { } e) Abrir(new FormCortador(_controle, e.Cortador)); }

    private void Excluir()
    {
        if (Selecionado is { } e && Ui.Confirmar(this, $"Excluir o cortador {e.Id} do cadastro?"))
            Ui.Tentar(this, () => _controle.ExcluirCortador(e.Id));
    }

    private void Abrir(Form f)
    {
        using (f) f.ShowDialog(FindForm());
    }
}
