using System.ComponentModel;
using ControleCortadores.Modelos;
using ControleCortadores.Regras;

namespace ControleCortadores.Telas;

/// <summary>Cadastro de um cortador, ou correção do ID e da observação.</summary>
[DesignerCategory("Code")]
public sealed class FormCortador : Dialogo
{
    private static readonly SituacaoCortador[] Situacoes = Enum.GetValues<SituacaoCortador>();

    private readonly Controle _controle;
    private readonly Cortador? _existente;
    private readonly TextBox _id, _observacao;
    private readonly ComboBox _situacao, _impressora;
    private readonly ListaStatus _fixa = new() { Status = StatusLamina.NaoAvaliada }, _movel = new() { Status = StatusLamina.NaoAvaliada };

    public FormCortador(Controle controle, Cortador? existente = null)
        : base(existente is null ? "Novo cortador" : "Editar cortador", 460)
    {
        _controle = controle;
        _existente = existente;
        _id = new TextBox { Text = existente?.Id, MaxLength = 30, CharacterCasing = CharacterCasing.Upper };
        _observacao = new TextBox { Text = existente?.Observacao, Multiline = true, Height = Ui.S(58), MaxLength = 1000 };
        _situacao = Ui.Lista(Situacoes.Select(s => s.Texto()), SituacaoCortador.Disponivel.Texto());
        _impressora = Ui.Lista(controle.Banco.Impressoras);

        var dica = existente is null ? null : Ui.Rotulo("Ao corrigir o ID, os registros deste cortador são atualizados junto.", Ui.Pequena, Ui.TintaFraca);
        Conteudo.Controls.Add(Ui.Campo("ID do cortador", _id, dica), 0, 0);
        if (existente is null)
        {
            var g = Ui.Grade(2);
            g.Controls.Add(Ui.Campo("Lâmina fixa", _fixa), 0, 0);
            g.Controls.Add(Ui.Campo("Lâmina móvel", _movel), 1, 0);
            g.Controls.Add(Ui.Campo("Situação hoje", _situacao), 0, 1);
            var campoImpressora = Ui.Campo("Em qual impressora", _impressora);
            campoImpressora.Visible = false;
            g.Controls.Add(campoImpressora, 1, 1);
            _situacao.SelectedIndexChanged += (_, _) => campoImpressora.Visible = EmUso;
            Conteudo.Controls.Add(g, 0, 1);
        }
        Conteudo.Controls.Add(Ui.Campo("Observação", _observacao), 0, 2);
    }

    private bool EmUso => Situacoes[_situacao.SelectedIndex] == SituacaoCortador.EmUso;

    protected override void AoSalvar()
    {
        var c = new Cortador
        {
            Id = _id.Text,
            CadastradoEm = _existente?.CadastradoEm ?? DateOnly.FromDateTime(DateTime.Today),
            SituacaoInicial = Situacoes[_situacao.SelectedIndex],
            ImpressoraInicial = EmUso ? _impressora.SelectedItem as string : null,
            LaminasIniciais = new ParLaminas(_fixa.Status!.Value, _movel.Status!.Value),
            Observacao = _observacao.Text.Trim()
        };
        if (Ui.Tentar(this, () => _controle.SalvarCortador(c, _existente?.Id))) Concluir();
    }
}

/// <summary>Atualiza as lâminas e a situação sem mexer na impressora (ex.: voltou da reforma).</summary>
[DesignerCategory("Code")]
public sealed class FormAvaliacao : Dialogo
{
    private readonly Controle _controle;
    private readonly EstadoCortador _estado;
    private readonly SituacaoCortador[] _situacoes;
    private readonly ComboBox _situacao, _analista;
    private readonly ListaStatus _fixa = new(), _movel = new();
    private readonly DateTimePicker _data = Ui.Data(DateOnly.FromDateTime(DateTime.Today));
    private readonly TextBox _observacao = new() { Multiline = true, Height = Ui.S(58), MaxLength = 1000 };

    public FormAvaliacao(Controle controle, EstadoCortador estado) : base($"Atualizar status do cortador {estado.Id}", 460)
    {
        _controle = controle;
        _estado = estado;
        _situacoes = Enum.GetValues<SituacaoCortador>().Where(s => s != SituacaoCortador.EmUso || estado.Situacao == s).ToArray();
        _situacao = Ui.Lista(_situacoes.Select(s => s.Texto()), estado.Situacao.Texto());
        _analista = Ui.Lista(controle.Banco.Analistas);
        (_fixa.Status, _movel.Status) = (estado.Laminas.Fixa, estado.Laminas.Movel);

        var agora = Ui.Rotulo($"{estado.Resumo} desde {estado.Desde:dd/MM/yyyy}", cor: Ui.TintaFraca);
        agora.Margin = new Padding(Ui.S(6), 0, 0, Ui.S(8));
        var g = Ui.Grade(2);
        g.Controls.Add(Ui.Campo("Lâmina fixa", _fixa), 0, 0);
        g.Controls.Add(Ui.Campo("Lâmina móvel", _movel), 1, 0);
        g.Controls.Add(Ui.Campo("Situação", _situacao), 0, 1);
        g.Controls.Add(Ui.Campo("Data", _data), 1, 1);
        Conteudo.Controls.Add(agora, 0, 0);
        Conteudo.Controls.Add(g, 0, 1);
        Conteudo.Controls.Add(Ui.Campo("Analista", _analista), 0, 2);
        Conteudo.Controls.Add(Ui.Campo("Observação", _observacao), 0, 3);
    }

    protected override void AoSalvar()
    {
        if (_analista.SelectedItem is not string analista)
        {
            MostrarErro("Escolha o analista.");
            return;
        }
        // Uma atualização com data anterior ao último acontecimento não mudaria a situação atual.
        var ultimo = LinhaDoTempo.Historico(_controle.Banco, _estado.Id).Skip(1).LastOrDefault();
        if (ultimo is not null && _data.Dia() < ultimo.Data
            && !Ui.Confirmar(this, $"Este cortador tem um registro mais recente, de {ultimo.Data:dd/MM/yyyy}. A atualização entrará só no histórico e o status atual não mudará.\n\nSalvar assim mesmo?")) return;

        var a = new Avaliacao
        {
            IdCortador = _estado.Id, Data = _data.Dia(), Laminas = new ParLaminas(_fixa.Status!.Value, _movel.Status!.Value),
            Situacao = _situacoes[_situacao.SelectedIndex], Analista = analista, Observacao = _observacao.Text.Trim()
        };
        if (Ui.Tentar(this, () => _controle.RegistrarAvaliacao(a))) Concluir();
    }
}

/// <summary>Tudo o que aconteceu com um cortador, do mais recente ao mais antigo.</summary>
[DesignerCategory("Code")]
public sealed class FormHistorico : Dialogo
{
    private readonly Controle _controle;
    private readonly string _id;
    private readonly Label _resumo = Ui.Rotulo("", cor: Ui.TintaFraca);
    private readonly Tabela _tabela = new();
    private readonly Button _excluir;

    public FormHistorico(Controle controle, string id) : base($"Histórico do cortador {id}", 940, textoSalvar: null)
    {
        _controle = controle;
        _id = id;
        _tabela.Coluna("Data", 90, typeof(DateOnly));
        _tabela.Coluna("O que aconteceu", 250);
        _tabela.Coluna("Lâminas", 150, typeof(ParLaminas));
        _tabela.Coluna("Ficou", 115);
        _tabela.Coluna("Analista", 85);
        _tabela.Coluna("Observação", 160, preencher: true);
        foreach (DataGridViewColumn c in _tabela.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;
        _tabela.CellToolTipTextNeeded += (_, e) => { if (e.RowIndex >= 0) e.ToolTipText = _tabela[e.ColumnIndex, e.RowIndex].Value?.ToString() ?? ""; };

        var moldura = new Panel { Height = Ui.S(380), Dock = DockStyle.Fill, Margin = new Padding(Ui.S(6)), BackColor = Ui.Linha, Padding = new Padding(1) };
        moldura.Controls.Add(_tabela);
        _resumo.Margin = new Padding(Ui.S(6), 0, 0, Ui.S(4));
        _excluir = Ui.Botao("Excluir atualização de status", Excluir);
        _excluir.Anchor = AnchorStyles.Left;
        _excluir.Margin = new Padding(Ui.S(6), 0, 0, 0);

        Conteudo.Controls.Add(_resumo, 0, 0);
        Conteudo.Controls.Add(moldura, 0, 1);
        Conteudo.Controls.Add(_excluir, 0, 2);
        _tabela.SelectionChanged += (_, _) => _excluir.Enabled = _tabela.Selecionado is Evento { CodigoAvaliacao: not null };
        Preencher();
    }

    private void Preencher()
    {
        var eventos = LinhaDoTempo.Historico(_controle.Banco, _id);
        if (LinhaDoTempo.Calcular(_controle.Banco).TryGetValue(_id, out var e))
            _resumo.Text = $"{e.Resumo} desde {e.Desde:dd/MM/yyyy}. Instalado {e.Instalacoes} {(e.Instalacoes == 1 ? "vez" : "vezes")}.";
        eventos.Reverse();
        _tabela.Preencher(eventos, x => [x.Data, x.Descricao, x.Laminas, x.Situacao.Texto(), x.Responsavel, x.Observacao], x => x);
        _excluir.Enabled = false;
    }

    private void Excluir()
    {
        if (_tabela.Selecionado is not Evento { CodigoAvaliacao: { } codigo } ev) return;
        if (!Ui.Confirmar(this, $"Excluir a atualização de status de {ev.Data:dd/MM/yyyy}?")) return;
        if (Ui.Tentar(this, () => _controle.ExcluirAvaliacao(codigo))) Preencher();
    }
}
