using System.Text.Json.Serialization;

namespace ControleCortadores.Modelos;

public enum StatusLamina { NaoAvaliada, Nova, Boa, Reformada, Desgastada, Danificada }

public enum SituacaoCortador { Disponivel, EmUso, EmManutencao, Descartado }

public enum TipoManutencao { Preventiva, Corretiva }

public enum ServicoRealizado { TrocaCortador, LimpezaLubrificacao, Reparo }

public enum CondicaoCortador { Novo, Reformado, Usado }

/// <summary>Status das duas lâminas de um cortador. A ordenação considera a pior das duas.</summary>
public sealed record ParLaminas(StatusLamina Fixa, StatusLamina Movel) : IComparable<ParLaminas>, IComparable
{
    public static readonly ParLaminas NaoAvaliado = new(StatusLamina.NaoAvaliada, StatusLamina.NaoAvaliada);

    [JsonIgnore]
    public bool PrecisaAtencao => Fixa >= StatusLamina.Desgastada || Movel >= StatusLamina.Desgastada;

    public override string ToString() => $"Fixa: {Fixa.Texto()}  |  Móvel: {Movel.Texto()}";

    public int CompareTo(ParLaminas? outro)
    {
        if (outro is null) return 1;
        int pior = Math.Max((int)Fixa, (int)Movel).CompareTo(Math.Max((int)outro.Fixa, (int)outro.Movel));
        return pior != 0 ? pior : ((int)Fixa + (int)Movel).CompareTo((int)outro.Fixa + (int)outro.Movel);
    }

    public int CompareTo(object? obj) => CompareTo(obj as ParLaminas);
}

/// <summary>Cadastro do cortador. A situação atual não fica aqui: ela é calculada a partir dos registros.</summary>
public sealed class Cortador
{
    public string Id { get; set; } = "";
    public DateOnly CadastradoEm { get; set; }
    public SituacaoCortador SituacaoInicial { get; set; } = SituacaoCortador.Disponivel;
    public string? ImpressoraInicial { get; set; }
    public ParLaminas LaminasIniciais { get; set; } = ParLaminas.NaoAvaliado;
    public string Observacao { get; set; } = "";
}

/// <summary>
/// Uma linha do antigo planilhamento.
/// Em serviços sem troca só o lado "novo" é preenchido: é o cortador que continua na impressora.
/// </summary>
public sealed class Manutencao
{
    public Guid Codigo { get; set; } = Guid.NewGuid();
    public DateTime CriadoEm { get; set; } = DateTime.Now;
    public DateTime AlteradoEm { get; set; } = DateTime.Now;

    public string Impressora { get; set; } = "";
    public ServicoRealizado Servico { get; set; }
    public TipoManutencao Tipo { get; set; }

    public string? IdAntigo { get; set; }
    public DateOnly? DataRetirada { get; set; }
    public ParLaminas? LaminasAntigo { get; set; }
    public SituacaoCortador DestinoAntigo { get; set; } = SituacaoCortador.EmManutencao;

    public string? IdNovo { get; set; }
    public DateOnly DataInstalacao { get; set; }
    public ParLaminas? LaminasNovo { get; set; }
    public CondicaoCortador? Condicao { get; set; }

    public string Analista { get; set; } = "";
    public string Operador { get; set; } = "";
    public string Observacao { get; set; } = "";
}

/// <summary>Atualização de lâminas ou situação feita fora da impressora (ex.: cortador voltou da reforma).</summary>
public sealed class Avaliacao
{
    public Guid Codigo { get; set; } = Guid.NewGuid();
    public DateTime CriadoEm { get; set; } = DateTime.Now;
    public string IdCortador { get; set; } = "";
    public DateOnly Data { get; set; }
    public ParLaminas Laminas { get; set; } = ParLaminas.NaoAvaliado;
    public SituacaoCortador Situacao { get; set; }
    public string Analista { get; set; } = "";
    public string Observacao { get; set; } = "";
}

/// <summary>Tudo o que é gravado no arquivo cortadores.json.</summary>
public sealed class Banco
{
    public int Versao { get; set; } = 1;
    public List<string> Impressoras { get; set; } = [];
    public List<string> Analistas { get; set; } = [];
    public List<Cortador> Cortadores { get; set; } = [];
    public List<Manutencao> Manutencoes { get; set; } = [];
    public List<Avaliacao> Avaliacoes { get; set; } = [];

    /// <summary>Banco vazio: só as listas de impressoras e analistas vêm preenchidas.</summary>
    public static Banco Inicial() => new()
    {
        Impressoras = ["TSC 748", "TSC 924", "TSC 934", "TSC 1729", "TSC Miúdos Supervisão"],
        Analistas = ["João", "Hendrix", "Ryan", "Wander"]
    };
}

/// <summary>Textos exibidos na tela para cada opção.</summary>
public static class Textos
{
    public static string Texto(this StatusLamina s) => s switch
    {
        StatusLamina.NaoAvaliada => "Não avaliada",
        _ => s.ToString()
    };

    public static string Texto(this SituacaoCortador s) => s switch
    {
        SituacaoCortador.Disponivel => "Disponível",
        SituacaoCortador.EmUso => "Em uso",
        SituacaoCortador.EmManutencao => "Em manutenção",
        _ => "Descartado"
    };

    public static string Texto(this TipoManutencao t) => t.ToString();

    public static string Texto(this ServicoRealizado s) => s switch
    {
        ServicoRealizado.TrocaCortador => "Troca do cortador",
        ServicoRealizado.LimpezaLubrificacao => "Limpeza e lubrificação",
        _ => "Reparo de peça/lâmina"
    };

    public static string Texto(this CondicaoCortador c) => c.ToString();
}
