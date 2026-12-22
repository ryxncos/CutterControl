using ControleCortadores.Modelos;

namespace ControleCortadores.Regras;

/// <summary>Como o cortador está após o último acontecimento registrado.</summary>
public sealed class EstadoCortador
{
    public required Cortador Cortador { get; init; }
    public string Id => Cortador.Id;
    public SituacaoCortador Situacao { get; set; }
    public string? Impressora { get; set; }
    public ParLaminas Laminas { get; set; } = ParLaminas.NaoAvaliado;
    /// <summary>Data em que entrou na situação (e impressora) atual.</summary>
    public DateOnly Desde { get; set; }
    public int Instalacoes { get; set; }

    public string Resumo => Situacao == SituacaoCortador.EmUso ? $"Em uso na {Impressora}" : Situacao.Texto();
}

public sealed record Evento(
    DateOnly Data, string Id, string Descricao, string? Impressora, ParLaminas Laminas,
    SituacaoCortador Situacao, string Responsavel, string Observacao, Guid? CodigoAvaliacao = null);

/// <summary>
/// Refaz a história dos cortadores, em ordem de data, para descobrir a situação de cada um.
/// Como nada é guardado "pronto", editar ou excluir um registro nunca deixa a situação incoerente.
/// </summary>
public static class LinhaDoTempo
{
    /// <param name="antesDe">Considera só o que aconteceu antes deste ponto (data e hora do lançamento).</param>
    /// <param name="ignorar">Código de uma manutenção a desconsiderar (a que está sendo editada).</param>
    public static Dictionary<string, EstadoCortador> Calcular(
        Banco banco, (DateOnly Data, DateTime CriadoEm)? antesDe = null, Guid? ignorar = null, Action<Evento>? aoOcorrer = null)
    {
        var estados = new Dictionary<string, EstadoCortador>(StringComparer.OrdinalIgnoreCase);

        foreach (var c in banco.Cortadores)
        {
            var estado = new EstadoCortador
            {
                Cortador = c,
                Situacao = c.SituacaoInicial,
                Impressora = c.SituacaoInicial == SituacaoCortador.EmUso ? c.ImpressoraInicial : null,
                Laminas = c.LaminasIniciais,
                Desde = c.CadastradoEm
            };
            estados[c.Id] = estado;
            Emitir(estado, c.CadastradoEm, "Cadastro", "", c.Observacao);
        }

        var passos = new List<(DateOnly Data, DateTime CriadoEm, int Ordem, Action Aplicar)>();

        foreach (var m in banco.Manutencoes)
        {
            if (m.Codigo == ignorar) continue;
            if (m.Servico == ServicoRealizado.TrocaCortador && m.IdAntigo is not null)
                passos.Add((m.DataRetirada ?? m.DataInstalacao, m.CriadoEm, 0, () => Retirar(m)));
            if (m.IdNovo is not null)
                passos.Add((m.DataInstalacao, m.CriadoEm, 1, () => Instalar(m)));
        }
        foreach (var a in banco.Avaliacoes)
            passos.Add((a.Data, a.CriadoEm, 0, () => Avaliar(a)));

        foreach (var p in passos.OrderBy(p => p.Data).ThenBy(p => p.CriadoEm).ThenBy(p => p.Ordem))
        {
            if (antesDe is { } corte && (p.Data > corte.Data || (p.Data == corte.Data && p.CriadoEm >= corte.CriadoEm)))
                break;
            p.Aplicar();
        }
        return estados;

        void Retirar(Manutencao m)
        {
            if (!estados.TryGetValue(m.IdAntigo!, out var e)) return;
            var data = m.DataRetirada ?? m.DataInstalacao;
            e.Laminas = m.LaminasAntigo ?? e.Laminas;
            Mudar(e, m.DestinoAntigo, null, data);
            Emitir(e, data, $"Retirado da {m.Impressora}", m.Analista, m.Observacao, m.Impressora);
        }

        void Instalar(Manutencao m)
        {
            if (!estados.TryGetValue(m.IdNovo!, out var e)) return;

            // Uma impressora só tem um cortador: quem constava nela sai, mesmo sem registro de retirada.
            foreach (var outro in estados.Values.Where(o => o != e && o.Situacao == SituacaoCortador.EmUso
                         && string.Equals(o.Impressora, m.Impressora, StringComparison.OrdinalIgnoreCase)).ToList())
            {
                Mudar(outro, SituacaoCortador.EmManutencao, null, m.DataInstalacao);
                Emitir(outro, m.DataInstalacao, $"Substituído pelo {e.Id} (retirada não registrada)", m.Analista, "", m.Impressora);
            }

            e.Laminas = m.LaminasNovo ?? e.Laminas;
            Mudar(e, SituacaoCortador.EmUso, m.Impressora, m.DataInstalacao);
            bool troca = m.Servico == ServicoRealizado.TrocaCortador;
            if (troca) e.Instalacoes++;
            Emitir(e, m.DataInstalacao, troca ? $"Instalado na {m.Impressora}" : m.Servico.Texto(), m.Analista, m.Observacao);
        }

        void Avaliar(Avaliacao a)
        {
            if (!estados.TryGetValue(a.IdCortador, out var e)) return;
            e.Laminas = a.Laminas;
            // "Em uso" numa avaliação significa apenas "continua onde está".
            if (a.Situacao != SituacaoCortador.EmUso) Mudar(e, a.Situacao, null, a.Data);
            Emitir(e, a.Data, "Atualização de status", a.Analista, a.Observacao, codigo: a.Codigo);
        }

        void Mudar(EstadoCortador e, SituacaoCortador situacao, string? impressora, DateOnly data)
        {
            if (e.Situacao != situacao || !string.Equals(e.Impressora, impressora, StringComparison.OrdinalIgnoreCase)) e.Desde = data;
            e.Situacao = situacao;
            e.Impressora = impressora;
        }

        void Emitir(EstadoCortador e, DateOnly data, string descricao, string responsavel, string obs, string? impressora = null, Guid? codigo = null)
            => aoOcorrer?.Invoke(new Evento(data, e.Id, descricao, impressora ?? e.Impressora, e.Laminas, e.Situacao, responsavel, obs, codigo));
    }

    public static List<Evento> Historico(Banco banco, string id)
    {
        var lista = new List<Evento>();
        Calcular(banco, aoOcorrer: ev => { if (string.Equals(ev.Id, id, StringComparison.OrdinalIgnoreCase)) lista.Add(ev); });
        return lista;
    }

    public static EstadoCortador? NaImpressora(this Dictionary<string, EstadoCortador> estados, string impressora) =>
        estados.Values.Where(e => e.Situacao == SituacaoCortador.EmUso && string.Equals(e.Impressora, impressora, StringComparison.OrdinalIgnoreCase))
                      .OrderByDescending(e => e.Desde).FirstOrDefault();
}
