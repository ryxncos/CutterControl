using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using ControleCortadores.Modelos;
using ControleCortadores.Regras;

namespace ControleCortadores.Dados;

/// <summary>Exporta para .xlsx sem depender de pacotes externos nem do Excel instalado.</summary>
public static class PlanilhaExcel
{
    private sealed record Aba(string Nome, (string Titulo, double Largura)[] Colunas, List<object?[]> Linhas);

    public static void Exportar(string arquivo, IEnumerable<Manutencao> manutencoes, IEnumerable<EstadoCortador> cortadores)
    {
        var registros = new Aba("Manutenções",
        [
            ("ID ANTIGO", 14), ("RETIRADO", 12), ("FIXA (ANTIGO)", 15), ("MÓVEL (ANTIGO)", 15),
            ("ID NOVO", 14), ("DATA INSTALAÇÃO", 17), ("FIXA (NOVO)", 15), ("MÓVEL (NOVO)", 15),
            ("CONDIÇÃO", 12), ("IMPRESSORA", 24), ("SERVIÇO", 26), ("TIPO", 12), ("ANALISTA", 14), ("OBS.", 48), ("ASSINATURA OPERADOR", 26)
        ], manutencoes.Select(m => new object?[]
        {
            // Sem troca, o mesmo cortador entra e continua: aparece nas duas colunas.
            m.Servico == ServicoRealizado.TrocaCortador ? m.IdAntigo : m.IdNovo, m.DataRetirada, m.LaminasAntigo?.Fixa.Texto(), m.LaminasAntigo?.Movel.Texto(),
            m.IdNovo, m.DataInstalacao, m.LaminasNovo?.Fixa.Texto(), m.LaminasNovo?.Movel.Texto(),
            m.Condicao?.Texto(), m.Impressora, m.Servico.Texto(), m.Tipo.Texto(), m.Analista, m.Observacao, m.Operador
        }).ToList());

        var situacao = new Aba("Cortadores",
        [
            ("ID", 14), ("SITUAÇÃO", 16), ("IMPRESSORA", 24), ("DESDE", 12), ("LÂMINA FIXA", 15), ("LÂMINA MÓVEL", 15), ("INSTALAÇÕES", 13), ("OBS.", 48)
        ], cortadores.Select(e => new object?[]
        {
            e.Id, e.Situacao.Texto(), e.Impressora, e.Desde, e.Laminas.Fixa.Texto(), e.Laminas.Movel.Texto(), e.Instalacoes, e.Cortador.Observacao
        }).ToList());

        Gravar(arquivo, [registros, situacao]);
    }

    private static void Gravar(string arquivo, Aba[] abas)
    {
        using var zip = new ZipArchive(File.Create(arquivo), ZipArchiveMode.Create);
        var numeros = Enumerable.Range(1, abas.Length).ToList();

        Parte(zip, "[Content_Types].xml",
            """<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>"""
            + string.Concat(numeros.Select(n => $"""<Override PartName="/xl/worksheets/sheet{n}.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>""")) + "</Types>");
        Parte(zip, "_rels/.rels",
            """<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>""");
        Parte(zip, "xl/_rels/workbook.xml.rels",
            """<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">"""
            + string.Concat(numeros.Select(n => $"""<Relationship Id="rId{n}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet{n}.xml"/>"""))
            + $"""<Relationship Id="rId{abas.Length + 1}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/></Relationships>""");
        Parte(zip, "xl/workbook.xml",
            """<workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets>"""
            + string.Concat(numeros.Select(n => $"""<sheet name="{abas[n - 1].Nome}" sheetId="{n}" r:id="rId{n}"/>""")) + "</sheets></workbook>");
        // Estilos: 0 = texto, 1 = cabeçalho, 2 = data
        Parte(zip, "xl/styles.xml",
            """<styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><numFmts count="1"><numFmt numFmtId="164" formatCode="dd/mm/yyyy"/></numFmts><fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><color rgb="FFFFFFFF"/><name val="Calibri"/></font></fonts><fills count="3"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill><fill><patternFill patternType="solid"><fgColor rgb="FF0E5A63"/></patternFill></fill></fills><borders count="1"><border><left/><right/><top/><bottom/><diagonal/></border></borders><cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs><cellXfs count="3"><xf applyAlignment="1"><alignment vertical="top" wrapText="1"/></xf><xf fontId="1" fillId="2" applyFont="1" applyFill="1" applyAlignment="1"><alignment vertical="center"/></xf><xf numFmtId="164" applyNumberFormat="1" applyAlignment="1"><alignment horizontal="left" vertical="top"/></xf></cellXfs><cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles></styleSheet>""");
        foreach (int n in numeros) Parte(zip, $"xl/worksheets/sheet{n}.xml", Conteudo(abas[n - 1]));
    }

    private static string Conteudo(Aba aba)
    {
        var x = new StringBuilder("""<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetViews><sheetView workbookViewId="0" showGridLines="1"><pane ySplit="1" topLeftCell="A2" activePane="bottomLeft" state="frozen"/></sheetView></sheetViews><cols>""");
        for (int c = 0; c < aba.Colunas.Length; c++)
            x.Append(CultureInfo.InvariantCulture, $"""<col min="{c + 1}" max="{c + 1}" width="{aba.Colunas[c].Largura}" customWidth="1"/>""");
        x.Append("</cols><sheetData>");
        Linha(x, 1, aba.Colunas.Select(c => (object?)c.Titulo).ToArray(), cabecalho: true);
        for (int l = 0; l < aba.Linhas.Count; l++) Linha(x, l + 2, aba.Linhas[l], cabecalho: false);
        x.Append($"""</sheetData><autoFilter ref="A1:{(char)('A' + aba.Colunas.Length - 1)}{aba.Linhas.Count + 1}"/></worksheet>""");
        return x.ToString();
    }

    private static void Linha(StringBuilder x, int numero, object?[] valores, bool cabecalho)
    {
        x.Append($"""<row r="{numero}">""");
        for (int c = 0; c < valores.Length; c++)
        {
            var celula = $"{(char)('A' + c)}{numero}";
            switch (valores[c])
            {
                case null or "": break;
                case DateOnly d: x.Append($"""<c r="{celula}" s="2"><v>{(int)d.ToDateTime(TimeOnly.MinValue).ToOADate()}</v></c>"""); break;
                case int n: x.Append($"""<c r="{celula}"><v>{n}</v></c>"""); break;
                case var texto: x.Append($"""<c r="{celula}" t="inlineStr" s="{(cabecalho ? 1 : 0)}"><is><t xml:space="preserve">{Escapar(texto.ToString()!)}</t></is></c>"""); break;
            }
        }
        x.Append("</row>");
    }

    private static string Escapar(string texto) =>
        System.Security.SecurityElement.Escape(new string(texto.Where(XmlConvert.IsXmlChar).ToArray()));

    private static void Parte(ZipArchive zip, string nome, string xml)
    {
        using var escritor = new StreamWriter(zip.CreateEntry(nome).Open(), new UTF8Encoding(false));
        escritor.Write("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?>""" + "\n" + xml);
    }
}
