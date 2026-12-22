using System.ComponentModel;
using ControleCortadores.Dados;
using ControleCortadores.Regras;

namespace ControleCortadores.Telas;

[DesignerCategory("Code")]
public sealed class FormPrincipal : Form
{
    private readonly Configuracao _configuracao;
    private readonly Panel _corpo = new() { Dock = DockStyle.Fill };
    private readonly Label _rodape = new() { Dock = DockStyle.Bottom, TextAlign = ContentAlignment.MiddleLeft, Font = Ui.Pequena, ForeColor = Ui.TintaFraca, BackColor = Ui.Superficie };
    private readonly Button _abaManutencoes, _abaCortadores;
    private readonly System.Windows.Forms.Timer _relogio = new() { Interval = 10_000 };

    private Controle _controle;
    private PaginaManutencoes _manutencoes = null!;
    private PaginaCortadores _cortadores = null!;
    private bool _verificando;

    public FormPrincipal(Repositorio repositorio, Configuracao configuracao)
    {
        _configuracao = configuracao;
        _controle = new Controle(repositorio);

        Text = "Controle de Cortadores";
        Font = Ui.Normal;
        ForeColor = Ui.Tinta;
        BackColor = Ui.Fundo;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterScreen;
        var tela = Screen.PrimaryScreen!.WorkingArea;
        Size = new Size(Math.Min(Ui.S(1440), tela.Width), Math.Min(Ui.S(820), tela.Height));
        MinimumSize = new Size(Math.Min(Ui.S(960), tela.Width), Math.Min(Ui.S(560), tela.Height));
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

        _abaManutencoes = Aba("Manutenções", () => Mostrar(_manutencoes));
        _abaCortadores = Aba("Cortadores", () => Mostrar(_cortadores));
        var titulo = Ui.Rotulo("Controle de Cortadores", Ui.Titulo, Color.White);
        titulo.Anchor = AnchorStyles.Left;
        titulo.Margin = new Padding(Ui.S(16), 0, Ui.S(28), 0);
        var configuracoes = Aba("Configurações", AbrirConfiguracoes);
        configuracoes.Margin = new Padding(0, 0, Ui.S(12), 0);

        var topo = new TableLayoutPanel { Dock = DockStyle.Top, Height = Ui.S(52), BackColor = Ui.Destaque, ColumnCount = 5, RowCount = 1 };
        for (int i = 0; i < 5; i++) topo.ColumnStyles.Add(i == 3 ? new ColumnStyle(SizeType.Percent, 100) : new ColumnStyle(SizeType.AutoSize));
        topo.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        topo.Controls.Add(titulo, 0, 0);
        topo.Controls.Add(_abaManutencoes, 1, 0);
        topo.Controls.Add(_abaCortadores, 2, 0);
        topo.Controls.Add(configuracoes, 4, 0);

        _rodape.Height = Ui.S(26);
        _rodape.Padding = new Padding(Ui.S(14), 0, 0, 0);
        Controls.Add(_corpo);
        Controls.Add(_rodape);
        Controls.Add(topo);

        Usar(repositorio);
        _relogio.Tick += async (_, _) => await VerificarOutrosComputadores();
        _relogio.Start();
    }

    private static Button Aba(string texto, Action aoClicar)
    {
        var b = Ui.Botao(texto, aoClicar, primario: true);
        b.Dock = DockStyle.Fill;
        b.Margin = new Padding(0);
        b.FlatAppearance.BorderSize = 0;
        b.Padding = new Padding(Ui.S(12), 0, Ui.S(12), 0);
        return b;
    }

    private void Usar(Repositorio repositorio)
    {
        _controle.Repositorio.Alterado -= AoAlterar;
        _controle = new Controle(repositorio);
        repositorio.Alterado += AoAlterar;
        foreach (var c in _corpo.Controls.Cast<Control>().ToList()) c.Dispose();
        _manutencoes = new PaginaManutencoes(_controle);
        _cortadores = new PaginaCortadores(_controle);
        _corpo.Controls.Add(_manutencoes);
        _corpo.Controls.Add(_cortadores);
        Mostrar(_manutencoes);
        MostrarSituacao(null);
    }

    private void Mostrar(Control pagina)
    {
        pagina.BringToFront();
        _manutencoes.Visible = pagina == _manutencoes;
        _cortadores.Visible = pagina == _cortadores;
        _abaManutencoes.BackColor = pagina == _manutencoes ? Color.FromArgb(7, 54, 60) : Ui.Destaque;
        _abaCortadores.BackColor = pagina == _cortadores ? Color.FromArgb(7, 54, 60) : Ui.Destaque;
    }

    private void AoAlterar()
    {
        _manutencoes.Atualizar();
        _cortadores.PreencherTabela();
    }

    private void MostrarSituacao(string? problema)
    {
        _rodape.Text = problema ?? $"Dados em {_controle.Repositorio.Arquivo}";
        _rodape.ForeColor = problema is null ? Ui.TintaFraca : Ui.Erro;
    }

    /// <summary>A cada 10 segundos busca o que outros computadores gravaram.</summary>
    private async Task VerificarOutrosComputadores()
    {
        if (_verificando || OwnedForms.Length > 0) return;
        _verificando = true;
        var repositorio = _controle.Repositorio;
        try
        {
            var (acessivel, mudou) = await Task.Run(() => (File.Exists(repositorio.Arquivo), repositorio.MudouNoDisco()));
            if (IsDisposed || repositorio != _controle.Repositorio || OwnedForms.Length > 0) return;
            if (mudou) repositorio.Recarregar();
            MostrarSituacao(acessivel ? null : $"Sem acesso a {repositorio.Arquivo}. Verifique a rede; a tela mostra os últimos dados lidos.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or RegraException)
        {
            MostrarSituacao(ex.Message);
        }
        finally
        {
            _verificando = false;
        }
    }

    private void AbrirConfiguracoes()
    {
        using var f = new FormConfiguracoes(_controle);
        f.ShowDialog(this);
        if (f.NovaPasta is not { } pasta) return;
        Ui.Tentar(this, () =>
        {
            var novo = Repositorio.Criar(pasta, _controle.Banco);
            _configuracao.PastaDados = pasta;
            _configuracao.Gravar();
            Usar(novo);
        });
    }
}
