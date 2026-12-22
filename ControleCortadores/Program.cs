using System.Globalization;
using ControleCortadores.Dados;
using ControleCortadores.Regras;
using ControleCortadores.Telas;

namespace ControleCortadores;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = new CultureInfo("pt-BR");
        ApplicationConfiguration.Initialize();
        Application.ThreadException += (_, e) => MessageBox.Show(
            $"Ocorreu um erro inesperado. Os dados já gravados não foram afetados.\n\n{e.Exception}", "Controle de Cortadores", MessageBoxButtons.OK, MessageBoxIcon.Error);

        var configuracao = Configuracao.Ler();
        if (AbrirDados(configuracao) is { } repositorio) Application.Run(new FormPrincipal(repositorio, configuracao));
    }

    /// <summary>Se a pasta configurada não abrir, pergunta o que fazer em vez de começar um arquivo vazio.</summary>
    private static Repositorio? AbrirDados(Configuracao configuracao)
    {
        while (true)
        {
            try
            {
                return configuracao.PastaDados is { } pasta ? Repositorio.Abrir(pasta) : Repositorio.Criar(Configuracao.PastaPadrao);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or RegraException)
            {
                var tentar = new TaskDialogButton("Tentar de novo");
                var escolher = new TaskDialogButton("Escolher outra pasta");
                var sair = new TaskDialogButton("Sair");
                var resposta = TaskDialog.ShowDialog(new TaskDialogPage
                {
                    Caption = "Controle de Cortadores", Heading = "Não foi possível abrir os dados", Text = ex.Message,
                    Icon = TaskDialogIcon.Warning, Buttons = { tentar, escolher, sair }, DefaultButton = tentar
                });
                if (resposta == tentar) continue;
                if (resposta != escolher) return null;
                if (FormConfiguracoes.EscolherPasta(null, configuracao.PastaDados ?? Configuracao.PastaPadrao) is not { } nova) continue;
                try
                {
                    if (!Repositorio.ExisteEm(nova)
                        && MessageBox.Show($"Não há dados em {nova}.\n\nComeçar um controle novo, vazio, nessa pasta?", "Controle de Cortadores", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) continue;
                    var repositorio = Repositorio.Criar(nova);
                    configuracao.PastaDados = nova;
                    configuracao.Gravar();
                    return repositorio;
                }
                catch (Exception erro) when (erro is IOException or UnauthorizedAccessException or RegraException)
                {
                    MessageBox.Show(erro.Message, "Controle de Cortadores", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }
    }
}
