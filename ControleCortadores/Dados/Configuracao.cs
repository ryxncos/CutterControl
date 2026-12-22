using System.Text.Json;

namespace ControleCortadores.Dados;

/// <summary>
/// Lembra em qual pasta estão os dados. Fica ao lado do .exe, para valer para todos os usuários do PC
/// (ou da rede, se o .exe estiver no servidor). Se não puder gravar ali, usa o perfil do usuário.
/// </summary>
public sealed class Configuracao
{
    public string? PastaDados { get; set; }

    private static readonly string AoLadoDoExe = Path.Combine(AppContext.BaseDirectory, "configuracao.json");
    private static readonly string NoPerfil = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ControleCortadores", "configuracao.json");

    public static string PastaPadrao => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "ControleCortadores");

    public static Configuracao Ler()
    {
        // A do perfil só existe quando não foi possível gravar ao lado do .exe; por isso ela vem primeiro.
        foreach (var arquivo in new[] { NoPerfil, AoLadoDoExe })
        {
            try
            {
                if (File.Exists(arquivo) && JsonSerializer.Deserialize<Configuracao>(File.ReadAllText(arquivo)) is { PastaDados: not null } c) return c;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        }
        return new Configuracao();
    }

    public void Gravar()
    {
        var texto = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
        try
        {
            File.WriteAllText(AoLadoDoExe, texto);
            if (File.Exists(NoPerfil)) File.Delete(NoPerfil);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(NoPerfil)!);
            File.WriteAllText(NoPerfil, texto);
        }
    }
}
