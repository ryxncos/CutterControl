using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using ControleCortadores.Modelos;
using ControleCortadores.Regras;

namespace ControleCortadores.Dados;

/// <summary>
/// Guarda tudo em um arquivo cortadores.json, que pode ficar numa pasta de rede.
/// Cada gravação trava o arquivo, relê o conteúdo mais recente, aplica a mudança e só então grava.
/// Assim, dois computadores salvando ao mesmo tempo não apagam o trabalho um do outro.
/// </summary>
public sealed class Repositorio
{
    public const string NomeArquivo = "cortadores.json";
    private const int BackupsGuardados = 60;

    private static readonly JsonSerializerOptions Opcoes = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    private DateTime _gravadoEm;

    public string Pasta { get; }
    public string Arquivo => Path.Combine(Pasta, NomeArquivo);
    public Banco Banco { get; private set; }

    /// <summary>Disparado quando os dados mudam, aqui ou em outro computador.</summary>
    public event Action? Alterado;

    private Repositorio(string pasta)
    {
        Pasta = pasta;
        Banco = Ler();
    }

    public static bool ExisteEm(string pasta) => File.Exists(Path.Combine(pasta, NomeArquivo));

    /// <summary>Abre os dados de uma pasta. Se o arquivo não existir, dá erro em vez de começar vazio sem avisar.</summary>
    public static Repositorio Abrir(string pasta)
    {
        if (!ExisteEm(pasta)) throw new FileNotFoundException($"O arquivo {NomeArquivo} não foi encontrado em {pasta}.");
        return new Repositorio(pasta);
    }

    /// <summary>Cria o arquivo na pasta (vazio ou com uma cópia dos dados atuais) e abre.</summary>
    public static Repositorio Criar(string pasta, Banco? dados = null)
    {
        Directory.CreateDirectory(pasta);
        if (!ExisteEm(pasta)) Gravar(pasta, dados ?? Banco.Inicial());
        return new Repositorio(pasta);
    }

    public void Alterar(Action<Banco> mudanca)
    {
        using (Travar())
        {
            var banco = Ler();
            mudanca(banco);
            FazerBackupDoDia();
            Gravar(Pasta, banco);
            _gravadoEm = File.GetLastWriteTimeUtc(Arquivo);
            Banco = banco;
        }
        Alterado?.Invoke();
    }

    /// <summary>Outro computador gravou no arquivo? Pode demorar se a rede cair; chame fora da tela.</summary>
    public bool MudouNoDisco() => File.Exists(Arquivo) && File.GetLastWriteTimeUtc(Arquivo) != _gravadoEm;

    public void Recarregar()
    {
        Banco = Ler();
        Alterado?.Invoke();
    }

    private Banco Ler() => Insistir(() =>
    {
        var gravadoEm = File.GetLastWriteTimeUtc(Arquivo);
        using var fluxo = new FileStream(Arquivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        try
        {
            var banco = JsonSerializer.Deserialize<Banco>(fluxo, Opcoes) ?? throw new JsonException();
            _gravadoEm = gravadoEm;
            return banco;
        }
        catch (JsonException)
        {
            throw new RegraException($"O arquivo {Arquivo} está danificado e não pôde ser lido. Há cópias diárias na pasta Backups, ao lado dele: basta copiar a mais recente e renomear para {NomeArquivo}.");
        }
    });

    private static void Gravar(string pasta, Banco banco)
    {
        var destino = Path.Combine(pasta, NomeArquivo);
        var temporario = destino + ".tmp";
        using (var fluxo = new FileStream(temporario, FileMode.Create, FileAccess.Write))
        {
            JsonSerializer.Serialize(fluxo, banco, Opcoes);
            fluxo.Flush(flushToDisk: true);
        }
        Insistir(() => { File.Move(temporario, destino, overwrite: true); return true; });
    }

    private FileStream Travar() => Insistir(() =>
        new FileStream(Path.Combine(Pasta, "cortadores.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose));

    /// <summary>Tenta por até 5 segundos, para esperar outro computador terminar de gravar.</summary>
    private static T Insistir<T>(Func<T> acao)
    {
        var limite = DateTime.UtcNow.AddSeconds(5);
        while (true)
        {
            try { return acao(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && ex is not (FileNotFoundException or DirectoryNotFoundException) && DateTime.UtcNow < limite)
            {
                Thread.Sleep(100);
            }
        }
    }

    private void FazerBackupDoDia()
    {
        try
        {
            var pasta = Directory.CreateDirectory(Path.Combine(Pasta, "Backups"));
            var copia = Path.Combine(pasta.FullName, $"cortadores_{DateTime.Today:yyyy-MM-dd}.json");
            if (File.Exists(copia)) return;
            File.Copy(Arquivo, copia);
            foreach (var antigo in pasta.GetFiles("cortadores_*.json").OrderByDescending(f => f.Name).Skip(BackupsGuardados)) antigo.Delete();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Falha no backup não deve impedir o registro da manutenção.
        }
    }
}
