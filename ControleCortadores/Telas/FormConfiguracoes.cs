using System.ComponentModel;
using ControleCortadores.Dados;
using ControleCortadores.Regras;

namespace ControleCortadores.Telas;

/// <summary>Listas de impressoras e analistas, e local dos dados.</summary>
[DesignerCategory("Code")]
public sealed class FormConfiguracoes : Dialogo
{
    private readonly Controle _controle;

    /// <summary>Preenchida quando o usuário troca a pasta dos dados.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string? NovaPasta { get; private set; }

    public FormConfiguracoes(Controle controle) : base("Configurações", 720, textoSalvar: null)
    {
        _controle = controle;

        var listas = Ui.Grade(2);
        listas.Controls.Add(Lista("Impressoras", "impressora", () => controle.Banco.Impressoras,
            controle.AdicionarImpressora, controle.RenomearImpressora, controle.RemoverImpressora), 0, 0);
        listas.Controls.Add(Lista("Analistas", "analista", () => controle.Banco.Analistas,
            controle.AdicionarAnalista, controle.RenomearAnalista, controle.RemoverAnalista), 1, 0);

        var dados = new Cartao("Onde os dados ficam guardados");
        var pasta = new TextBox { Text = controle.Repositorio.Pasta, ReadOnly = true, Dock = DockStyle.Fill, Margin = new Padding(Ui.S(6)) };
        var explicacao = Ui.Rotulo("Para todos os analistas verem os mesmos registros, escolha uma pasta do servidor com permissão de gravação.", Ui.Pequena, Ui.TintaFraca);
        explicacao.MaximumSize = new Size(Ui.S(680), 0);
        explicacao.Margin = new Padding(Ui.S(6), 0, 0, Ui.S(6));
        var trocar = Ui.Botao("Trocar pasta...", TrocarPasta);
        trocar.Anchor = AnchorStyles.Left;
        trocar.Margin = new Padding(Ui.S(6), Ui.S(2), 0, Ui.S(4));
        dados.Controls.Add(pasta, 0, 1);
        dados.SetColumnSpan(pasta, 2);
        dados.Controls.Add(explicacao, 0, 2);
        dados.SetColumnSpan(explicacao, 2);
        dados.Controls.Add(trocar, 0, 3);

        Conteudo.Controls.Add(listas, 0, 0);
        Conteudo.Controls.Add(dados, 0, 1);
    }

    private Cartao Lista(string titulo, string item, Func<List<string>> ler, Action<string> adicionar, Action<string, string> renomear, Action<string> remover)
    {
        var cartao = new Cartao(titulo);
        var lista = new ListBox { Height = Ui.S(170), Dock = DockStyle.Fill, IntegralHeight = false, Margin = new Padding(Ui.S(6)), AccessibleName = titulo };
        void Recarregar()
        {
            lista.Items.Clear();
            foreach (var x in ler()) lista.Items.Add(x);
        }
        var botoes = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Margin = new Padding(Ui.S(2), 0, 0, 0), WrapContents = false };
        var bRenomear = Ui.Botao("Renomear", () =>
        {
            if (lista.SelectedItem is string de && FormTexto.Pedir(this, $"Renomear {item}", "Novo nome", de) is { } para && para != de
                && Ui.Tentar(this, () => renomear(de, para))) Recarregar();
        });
        var bRemover = Ui.Botao("Remover", () =>
        {
            if (lista.SelectedItem is string nome && Ui.Confirmar(this, $"Remover \"{nome}\" da lista?\n\nOs registros já feitos continuam com esse nome.")
                && Ui.Tentar(this, () => remover(nome))) Recarregar();
        });
        botoes.Controls.Add(Ui.Botao("Adicionar", () =>
        {
            if (FormTexto.Pedir(this, titulo, $"Nome d{(item == "impressora" ? "a impressora" : "o analista")}") is { } nome && Ui.Tentar(this, () => adicionar(nome))) Recarregar();
        }));
        botoes.Controls.Add(bRenomear);
        botoes.Controls.Add(bRemover);

        cartao.Controls.Add(lista, 0, 1);
        cartao.SetColumnSpan(lista, 2);
        cartao.Controls.Add(botoes, 0, 2);
        cartao.SetColumnSpan(botoes, 2);
        Recarregar();
        return cartao;
    }

    private void TrocarPasta()
    {
        if (EscolherPasta(this, _controle.Repositorio.Pasta) is not { } pasta || pasta == _controle.Repositorio.Pasta) return;
        if (Repositorio.ExisteEm(pasta))
        {
            if (!Ui.Confirmar(this, $"Já existem dados nessa pasta:\n{pasta}\n\nO sistema passará a usar esses dados. Os que estão abertos agora continuam guardados na pasta atual, mas deixam de aparecer. Continuar?")) return;
        }
        else if (!Ui.Confirmar(this, $"Copiar os dados atuais para esta pasta e passar a usá-la?\n\n{pasta}")) return;

        NovaPasta = pasta;
        Concluir();
    }

    public static string? EscolherPasta(IWin32Window? dono, string inicial)
    {
        using var d = new FolderBrowserDialog { Description = "Escolha a pasta dos dados do Controle de Cortadores", UseDescriptionForTitle = true, SelectedPath = inicial };
        return d.ShowDialog(dono) == DialogResult.OK ? d.SelectedPath : null;
    }
}

[DesignerCategory("Code")]
public sealed class FormTexto : Dialogo
{
    private readonly TextBox _texto = new() { MaxLength = 60 };

    private FormTexto(string titulo, string rotulo, string valor) : base(titulo, 340)
    {
        _texto.Text = valor;
        _texto.SelectAll();
        Conteudo.Controls.Add(Ui.Campo(rotulo, _texto), 0, 0);
    }

    protected override void AoSalvar() => Concluir();

    public static string? Pedir(IWin32Window dono, string titulo, string rotulo, string valor = "")
    {
        using var f = new FormTexto(titulo, rotulo, valor);
        return f.ShowDialog(dono) == DialogResult.OK ? f._texto.Text.Trim() : null;
    }
}
