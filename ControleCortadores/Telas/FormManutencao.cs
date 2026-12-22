using System.ComponentModel;
using ControleCortadores.Modelos;
using ControleCortadores.Regras;

namespace ControleCortadores.Telas;

/// <summary>Registro de manutenção: o que era uma linha da planilha.</summary>
[DesignerCategory("Code")]
public sealed class FormManutencao : Dialogo
{
    private readonly Controle _controle;
    private readonly Manutencao _m;
    private readonly bool _edicao;
    private readonly Dictionary<string, EstadoCortador> _estados;

    private readonly ComboBox _impressora, _servico, _tipo, _destino, _condicao, _analista;
    private readonly ComboBox _idAntigo, _idNovo;
    private readonly DateTimePicker _retirada, _instalacao;
    private readonly ListaStatus _fixaAntigo = new(), _movelAntigo = new(), _fixaNovo = new(), _movelNovo = new();
    private readonly Label _dicaAntigo = Dica(), _dicaNovo = Dica();
    private readonly TextBox _operador, _observacao;
    private readonly Cartao _cartaoAntigo, _cartaoNovo;
    private readonly Control _campoCondicao;
    private readonly TableLayoutPanel _lados;
    private StatusLamina? _ultimaSugestao;

    private static readonly SituacaoCortador[] Destinos = [SituacaoCortador.EmManutencao, SituacaoCortador.Disponivel, SituacaoCortador.Descartado];

    public FormManutencao(Controle controle, Manutencao? existente = null, string? impressora = null)
        : base(existente is null ? "Nova manutenção" : "Editar manutenção", 800)
    {
        _controle = controle;
        _edicao = existente is not null;
        _m = existente ?? new Manutencao { DataInstalacao = DateOnly.FromDateTime(DateTime.Today), Impressora = impressora ?? "" };
        _estados = LinhaDoTempo.Calcular(controle.Banco, ignorar: existente?.Codigo);

        _impressora = Ui.Lista(controle.Banco.Impressoras, _m.Impressora);
        _servico = Opcoes(Enum.GetValues<ServicoRealizado>().Select(x => x.Texto()), (int)_m.Servico);
        _tipo = Opcoes(Enum.GetValues<TipoManutencao>().Select(x => x.Texto()), (int)_m.Tipo);
        _destino = Opcoes(Destinos.Select(x => x.Texto()), Array.IndexOf(Destinos, _m.DestinoAntigo));
        _condicao = Opcoes(Enum.GetValues<CondicaoCortador>().Select(x => x.Texto()), _m.Condicao is { } c ? (int)c : -1);
        _analista = Ui.Lista(controle.Banco.Analistas, _m.Analista);
        _idAntigo = ListaDeIds(e => e.Situacao == SituacaoCortador.EmUso, _m.IdAntigo);
        _idNovo = ListaDeIds(e => e.Situacao == SituacaoCortador.Disponivel, _m.IdNovo);
        _retirada = Ui.Data(_m.DataRetirada ?? _m.DataInstalacao);
        _instalacao = Ui.Data(_m.DataInstalacao);
        _operador = new TextBox { Text = _m.Operador, MaxLength = 80 };
        _observacao = new TextBox { Text = _m.Observacao, Multiline = true, Height = Ui.S(58), ScrollBars = ScrollBars.Vertical, MaxLength = 1000 };
        (_fixaAntigo.Status, _movelAntigo.Status) = (_m.LaminasAntigo?.Fixa, _m.LaminasAntigo?.Movel);
        (_fixaNovo.Status, _movelNovo.Status) = (_m.LaminasNovo?.Fixa, _m.LaminasNovo?.Movel);

        var topo = Ui.Grade(3);
        topo.Controls.Add(Ui.Campo("Impressora", _impressora), 0, 0);
        topo.Controls.Add(Ui.Campo("Serviço realizado", _servico), 1, 0);
        topo.Controls.Add(Ui.Campo("Tipo de manutenção", _tipo), 2, 0);

        _cartaoAntigo = new Cartao("Cortador retirado");
        Adicionar(_cartaoAntigo, 1, Ui.Campo("ID antigo", _idAntigo, _dicaAntigo), Ui.Campo("Retirado em", _retirada));
        Adicionar(_cartaoAntigo, 2, Ui.Campo("Lâmina fixa", _fixaAntigo), Ui.Campo("Lâmina móvel", _movelAntigo));
        Adicionar(_cartaoAntigo, 3, Ui.Campo("Vai para", _destino), null);

        _cartaoNovo = new Cartao("Cortador instalado");
        Adicionar(_cartaoNovo, 1, Ui.Campo("ID novo", _idNovo, _dicaNovo), Ui.Campo("Instalado em", _instalacao));
        Adicionar(_cartaoNovo, 2, Ui.Campo("Lâmina fixa", _fixaNovo), Ui.Campo("Lâmina móvel", _movelNovo));
        _campoCondicao = Ui.Campo("Condição", _condicao);
        Adicionar(_cartaoNovo, 3, _campoCondicao, null);

        _lados = Ui.Grade(2);
        _lados.Controls.Add(_cartaoAntigo, 0, 0);
        _lados.Controls.Add(_cartaoNovo, 1, 0);

        var pessoas = Ui.Grade(2);
        pessoas.Controls.Add(Ui.Campo("Analista", _analista), 0, 0);
        pessoas.Controls.Add(Ui.Campo("Operador que acompanhou (opcional)", _operador), 1, 0);

        Conteudo.Controls.Add(topo, 0, 0);
        Conteudo.Controls.Add(_lados, 0, 1);
        Conteudo.Controls.Add(pessoas, 0, 2);
        Conteudo.Controls.Add(Ui.Campo("Observação", _observacao), 0, 3);

        AjustarAoServico();
        AtualizarDicas();
        if (!_edicao) SugerirCortadorDaImpressora();

        _servico.SelectedIndexChanged += (_, _) => { AjustarAoServico(); SugerirCortadorDaImpressora(); };
        _impressora.SelectedIndexChanged += (_, _) => SugerirCortadorDaImpressora();
        _idAntigo.TextChanged += (_, _) => AtualizarDicas();
        _idNovo.TextChanged += (_, _) => { AtualizarDicas(); PuxarStatusDoNovo(); };
        _condicao.SelectedIndexChanged += (_, _) => SugerirStatusPelaCondicao();
    }

    private bool Troca => _servico.SelectedIndex == (int)ServicoRealizado.TrocaCortador;

    /// <summary>Altura fixa, para a janela não mudar de tamanho quando a dica aparece.</summary>
    private static Label Dica() => new()
    {
        AutoSize = false, AutoEllipsis = true, Height = Ui.S(18), Dock = DockStyle.Fill, Font = Ui.Pequena, ForeColor = Ui.TintaFraca
    };

    private static ComboBox Opcoes(IEnumerable<string> textos, int indice)
    {
        var c = Ui.Lista(textos);
        c.SelectedIndex = indice;
        return c;
    }

    /// <summary>Lista em que também se pode digitar. Os cortadores mais prováveis vêm primeiro.</summary>
    private ComboBox ListaDeIds(Func<EstadoCortador, bool> provavel, string? atual)
    {
        var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, MaxLength = 30, AutoCompleteMode = AutoCompleteMode.SuggestAppend, AutoCompleteSource = AutoCompleteSource.ListItems };
        foreach (var e in _estados.Values.Where(e => e.Situacao != SituacaoCortador.Descartado).OrderByDescending(provavel).ThenBy(e => e.Id)) c.Items.Add(e.Id);
        c.Text = atual ?? "";
        return c;
    }

    private static void Adicionar(TableLayoutPanel t, int linha, Control esquerda, Control? direita)
    {
        t.Controls.Add(esquerda, 0, linha);
        if (direita is not null) t.Controls.Add(direita, 1, linha);
    }

    private void AjustarAoServico()
    {
        _lados.SuspendLayout();
        _cartaoAntigo.Visible = Troca;
        _lados.ColumnStyles[0] = Troca ? new ColumnStyle(SizeType.Percent, 50) : new ColumnStyle(SizeType.Absolute, 0);
        _lados.ColumnStyles[1] = new ColumnStyle(SizeType.Percent, Troca ? 50 : 100);
        _cartaoNovo.Titulo = Troca ? "Cortador instalado" : "Cortador que está na impressora";
        ((TableLayoutPanel)_idNovo.Parent!).Controls[0].Text = Troca ? "ID novo" : "ID do cortador";
        ((TableLayoutPanel)_instalacao.Parent!).Controls[0].Text = Troca ? "Instalado em" : "Data do serviço";
        _campoCondicao.Visible = Troca;
        _lados.ResumeLayout();
    }

    /// <summary>Ao escolher a impressora, já preenche o cortador que consta nela.</summary>
    private void SugerirCortadorDaImpressora()
    {
        if (_edicao || _impressora.SelectedItem is not string impressora) return;
        var id = _estados.NaImpressora(impressora)?.Id ?? "";
        if (Troca)
        {
            _idAntigo.Text = id;
            if (_idNovo.Text == id) _idNovo.Text = "";
        }
        else _idNovo.Text = id;
    }

    private EstadoCortador? Estado(ComboBox campo) =>
        Controle.NormalizarId(campo.Text) is { } id && _estados.TryGetValue(id, out var e) ? e : null;

    private void AtualizarDicas()
    {
        Mostrar(_dicaAntigo, _idAntigo);
        Mostrar(_dicaNovo, _idNovo);

        void Mostrar(Label dica, ComboBox campo)
        {
            var e = Estado(campo);
            dica.Text = e is not null ? e.Resumo
                : Controle.NormalizarId(campo.Text) is null ? ""
                : "Ainda não cadastrado";
            dica.ForeColor = e?.Situacao == SituacaoCortador.Descartado ? Ui.Erro : Ui.TintaFraca;
        }
    }

    /// <summary>Traz o último status conhecido das lâminas de quem está sendo instalado.</summary>
    private void PuxarStatusDoNovo()
    {
        if (_edicao) return;
        var laminas = Estado(_idNovo)?.Laminas;
        (_fixaNovo.Status, _movelNovo.Status) = (laminas?.Fixa, laminas?.Movel);
        _ultimaSugestao = null;
        SugerirStatusPelaCondicao();
    }

    /// <summary>Novo sugere lâminas novas; Reformado, reformadas. Não mexe no que o analista escolheu.</summary>
    private void SugerirStatusPelaCondicao()
    {
        if (!Troca || _condicao.SelectedIndex < 0) return;
        StatusLamina? sugestao = (CondicaoCortador)_condicao.SelectedIndex switch
        {
            CondicaoCortador.Novo => StatusLamina.Nova,
            CondicaoCortador.Reformado => StatusLamina.Reformada,
            _ => null
        };
        foreach (var lista in new[] { _fixaNovo, _movelNovo })
            if (lista.Status is null or StatusLamina.NaoAvaliada || lista.Status == _ultimaSugestao) lista.Status = sugestao;
        _ultimaSugestao = sugestao;
    }

    private static ParLaminas? Par(ListaStatus fixa, ListaStatus movel) =>
        fixa.Status is { } f && movel.Status is { } m ? new ParLaminas(f, m) : null;

    protected override void AoSalvar()
    {
        var idAntigo = Troca ? Controle.NormalizarId(_idAntigo.Text) : null;
        var idNovo = Controle.NormalizarId(_idNovo.Text);
        var m = new Manutencao
        {
            Codigo = _m.Codigo,
            CriadoEm = _edicao ? _m.CriadoEm : DateTime.Now,
            AlteradoEm = _m.AlteradoEm,
            Impressora = _impressora.SelectedItem as string ?? "",
            Servico = (ServicoRealizado)_servico.SelectedIndex,
            Tipo = (TipoManutencao)_tipo.SelectedIndex,
            IdAntigo = idAntigo,
            DataRetirada = idAntigo is null ? null : _retirada.Dia(),
            LaminasAntigo = idAntigo is null ? null : Par(_fixaAntigo, _movelAntigo),
            DestinoAntigo = Destinos[_destino.SelectedIndex],
            IdNovo = idNovo,
            DataInstalacao = _instalacao.Dia(),
            LaminasNovo = idNovo is null ? null : Par(_fixaNovo, _movelNovo),
            Condicao = Troca && _condicao.SelectedIndex >= 0 ? (CondicaoCortador)_condicao.SelectedIndex : null,
            Analista = _analista.SelectedItem as string ?? "",
            Operador = _operador.Text.Trim(),
            Observacao = _observacao.Text.Trim()
        };

        var erro = Controle.Validar(_controle.Banco, m);
        MostrarErro(erro);
        if (erro is not null) return;

        var avisos = Controle.Avisos(_controle.Banco, m);
        if (avisos.Count > 0 && !Ui.Confirmar(this, "Confira antes de salvar:\n\n• " + string.Join("\n\n• ", avisos) + "\n\nSalvar assim mesmo?")) return;

        if (Ui.Tentar(this, () => _controle.SalvarManutencao(m))) Concluir();
    }
}
