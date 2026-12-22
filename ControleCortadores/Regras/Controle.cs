using ControleCortadores.Dados;
using ControleCortadores.Modelos;

namespace ControleCortadores.Regras;

/// <summary>Erro que deve ser mostrado ao usuário do jeito que está escrito.</summary>
public sealed class RegraException(string mensagem) : Exception(mensagem);

/// <summary>Operações do sistema. Toda gravação passa por aqui.</summary>
public sealed class Controle(Repositorio repositorio)
{
    public Repositorio Repositorio { get; } = repositorio;
    public Banco Banco => Repositorio.Banco;

    /// <summary>Padroniza o ID digitado: sem espaços sobrando e em maiúsculas (4ad0266 = 4AD0266).</summary>
    public static string? NormalizarId(string? texto)
    {
        var id = string.Join(' ', (texto ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
        return id.Length == 0 ? null : id;
    }

    // ---------- Manutenções ----------

    /// <summary>Devolve o primeiro problema que impede a gravação, ou null se estiver tudo certo.</summary>
    public static string? Validar(Banco banco, Manutencao m)
    {
        var hoje = DateOnly.FromDateTime(DateTime.Today);
        bool troca = m.Servico == ServicoRealizado.TrocaCortador;

        if (string.IsNullOrWhiteSpace(m.Impressora)) return "Escolha a impressora.";
        if (m.DataInstalacao > hoje) return troca ? "A data de instalação está no futuro." : "A data do serviço está no futuro.";
        if (m.IdNovo is not null && m.LaminasNovo is null) return "Informe o status das duas lâminas.";
        var semAnalista = string.IsNullOrWhiteSpace(m.Analista) ? "Escolha o analista." : null;
        if (!troca) return semAnalista;

        if (m.IdNovo is null) return "Informe o ID novo.";
        if (m.Condicao is null) return "Informe a condição do cortador instalado.";
        if (m.IdAntigo is not null)
        {
            if (m.IdAntigo == m.IdNovo) return "O ID antigo e o ID novo são iguais. Se não houve troca, mude o serviço realizado.";
            if (m.LaminasAntigo is null) return "Informe o status das duas lâminas do cortador retirado.";
            if (m.DataRetirada is null) return "Informe a data de retirada.";
            if (m.DataRetirada > m.DataInstalacao) return "A data de instalação é anterior à data de retirada.";
        }
        var antes = LinhaDoTempo.Calcular(banco, (m.DataInstalacao, m.CriadoEm), m.Codigo);
        if (antes.TryGetValue(m.IdNovo, out var e) && e.Situacao == SituacaoCortador.Descartado)
            return $"O cortador {m.IdNovo} consta como descartado. Se ele voltou a ser usado, atualize o status dele antes.";
        return semAnalista;
    }

    /// <summary>Pontos que não impedem a gravação, mas que vale o analista conferir.</summary>
    public static List<string> Avisos(Banco banco, Manutencao m)
    {
        var avisos = new List<string>();
        var antes = LinhaDoTempo.Calcular(banco, (m.DataInstalacao, m.CriadoEm), m.Codigo);
        var naImpressora = antes.NaImpressora(m.Impressora);
        bool troca = m.Servico == ServicoRealizado.TrocaCortador;

        if (m.IdNovo is not null && antes.TryGetValue(m.IdNovo, out var novo) && novo.Situacao == SituacaoCortador.EmUso
            && !string.Equals(novo.Impressora, m.Impressora, StringComparison.OrdinalIgnoreCase))
            avisos.Add($"O cortador {novo.Id} consta em uso na {novo.Impressora}. Ele passará a constar na {m.Impressora}.");

        var saindo = troca ? m.IdAntigo : m.IdNovo;
        if (naImpressora is not null && naImpressora.Id != saindo && (troca || m.IdNovo is not null))
        {
            if (naImpressora.Id == m.IdNovo) avisos.Add($"O cortador {naImpressora.Id} já consta instalado na {m.Impressora}.");
            else avisos.Add($"Na {m.Impressora} consta o cortador {naImpressora.Id}. Ele será marcado como retirado, em manutenção.");
        }

        if (troca && m.LaminasNovo is { PrecisaAtencao: true })
            avisos.Add($"O cortador {m.IdNovo} está sendo instalado com lâmina desgastada ou danificada.");

        var novos = new[] { m.IdAntigo, m.IdNovo }.Where(id => id is not null && !antes.ContainsKey(id)).ToList();
        if (novos.Count > 0)
            avisos.Add(novos.Count == 1 ? $"O ID {novos[0]} ainda não existe e será cadastrado." : $"Os IDs {novos[0]} e {novos[1]} ainda não existem e serão cadastrados.");
        return avisos;
    }

    public void SalvarManutencao(Manutencao m) => Repositorio.Alterar(banco =>
    {
        if (Validar(banco, m) is { } erro) throw new RegraException(erro);

        int i = banco.Manutencoes.FindIndex(x => x.Codigo == m.Codigo);
        if (i >= 0 && banco.Manutencoes[i].AlteradoEm != m.AlteradoEm)
            throw new RegraException("Este registro foi alterado em outro computador enquanto você editava. Feche, abra de novo e refaça a alteração.");

        foreach (var (id, data) in new[] { (m.IdAntigo, m.DataRetirada ?? m.DataInstalacao), (m.IdNovo, m.DataInstalacao) })
            if (id is not null && banco.Cortadores.All(c => c.Id != id))
                banco.Cortadores.Add(new Cortador { Id = id, CadastradoEm = data });

        m.AlteradoEm = DateTime.Now;
        if (i >= 0) banco.Manutencoes[i] = m; else banco.Manutencoes.Add(m);
    });

    public void ExcluirManutencao(Guid codigo) => Repositorio.Alterar(b => b.Manutencoes.RemoveAll(m => m.Codigo == codigo));

    // ---------- Cortadores ----------

    /// <param name="idOriginal">null para cadastrar; o ID atual para editar (trocar o ID corrige também os registros).</param>
    public void SalvarCortador(Cortador c, string? idOriginal) => Repositorio.Alterar(banco =>
    {
        c.Id = NormalizarId(c.Id) ?? throw new RegraException("Informe o ID do cortador.");
        if (c.SituacaoInicial == SituacaoCortador.EmUso && string.IsNullOrWhiteSpace(c.ImpressoraInicial))
            throw new RegraException("Informe em qual impressora o cortador está.");
        if (c.Id != idOriginal && banco.Cortadores.Any(x => x.Id == c.Id))
            throw new RegraException($"Já existe um cortador com o ID {c.Id}.");

        if (idOriginal is null)
        {
            if (c.SituacaoInicial == SituacaoCortador.EmUso
                && LinhaDoTempo.Calcular(banco).NaImpressora(c.ImpressoraInicial!) is { } ocupante)
                throw new RegraException($"Na {c.ImpressoraInicial} já consta o cortador {ocupante.Id}. Para trocar, registre uma manutenção.");
            banco.Cortadores.Add(c);
            return;
        }

        var atual = banco.Cortadores.FirstOrDefault(x => x.Id == idOriginal)
                    ?? throw new RegraException("Este cortador foi excluído em outro computador.");
        atual.Observacao = c.Observacao;
        if (c.Id == idOriginal) return;
        atual.Id = c.Id;
        foreach (var m in banco.Manutencoes)
        {
            if (m.IdAntigo == idOriginal) m.IdAntigo = c.Id;
            if (m.IdNovo == idOriginal) m.IdNovo = c.Id;
        }
        foreach (var a in banco.Avaliacoes.Where(a => a.IdCortador == idOriginal)) a.IdCortador = c.Id;
    });

    public void ExcluirCortador(string id) => Repositorio.Alterar(banco =>
    {
        if (banco.Manutencoes.Any(m => m.IdAntigo == id || m.IdNovo == id))
            throw new RegraException($"O cortador {id} aparece em manutenções registradas e não pode ser excluído. Se ele saiu de circulação, marque como descartado.");
        banco.Cortadores.RemoveAll(c => c.Id == id);
        banco.Avaliacoes.RemoveAll(a => a.IdCortador == id);
    });

    public void RegistrarAvaliacao(Avaliacao a) => Repositorio.Alterar(banco =>
    {
        if (string.IsNullOrWhiteSpace(a.Analista)) throw new RegraException("Escolha o analista.");
        if (a.Data > DateOnly.FromDateTime(DateTime.Today)) throw new RegraException("A data está no futuro.");
        if (banco.Cortadores.All(c => c.Id != a.IdCortador)) throw new RegraException("Este cortador foi excluído em outro computador.");
        banco.Avaliacoes.Add(a);
    });

    public void ExcluirAvaliacao(Guid codigo) => Repositorio.Alterar(b => b.Avaliacoes.RemoveAll(a => a.Codigo == codigo));

    // ---------- Listas ----------

    public void AdicionarImpressora(string nome) => Repositorio.Alterar(b => Adicionar(b.Impressoras, nome));
    public void AdicionarAnalista(string nome) => Repositorio.Alterar(b => Adicionar(b.Analistas, nome));

    public void RenomearImpressora(string de, string para) => Repositorio.Alterar(b =>
    {
        para = Renomear(b.Impressoras, de, para);
        foreach (var m in b.Manutencoes.Where(m => m.Impressora == de)) m.Impressora = para;
        foreach (var c in b.Cortadores.Where(c => c.ImpressoraInicial == de)) c.ImpressoraInicial = para;
    });

    public void RenomearAnalista(string de, string para) => Repositorio.Alterar(b =>
    {
        para = Renomear(b.Analistas, de, para);
        foreach (var m in b.Manutencoes.Where(m => m.Analista == de)) m.Analista = para;
        foreach (var a in b.Avaliacoes.Where(a => a.Analista == de)) a.Analista = para;
    });

    /// <summary>Tira da lista de opções. Os registros antigos continuam com o nome.</summary>
    public void RemoverImpressora(string nome) => Repositorio.Alterar(b =>
    {
        if (LinhaDoTempo.Calcular(b).NaImpressora(nome) is { } e)
            throw new RegraException($"O cortador {e.Id} consta em uso na {nome}. Atualize o status dele antes de remover a impressora.");
        b.Impressoras.Remove(nome);
    });

    public void RemoverAnalista(string nome) => Repositorio.Alterar(b => b.Analistas.Remove(nome));

    private static void Adicionar(List<string> lista, string nome) => lista.Add(NomeLivre(lista, nome, null));

    private static string Renomear(List<string> lista, string de, string para)
    {
        para = NomeLivre(lista, para, de);
        int i = lista.IndexOf(de);
        if (i < 0) throw new RegraException($"\"{de}\" não está mais na lista.");
        return lista[i] = para;
    }

    private static string NomeLivre(List<string> lista, string nome, string? exceto)
    {
        nome = nome.Trim();
        if (nome.Length == 0) throw new RegraException("Digite um nome.");
        if (lista.Any(x => x != exceto && string.Equals(x, nome, StringComparison.CurrentCultureIgnoreCase)))
            throw new RegraException($"\"{nome}\" já está na lista.");
        return nome;
    }
}
