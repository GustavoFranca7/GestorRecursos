using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GestorRecursos.Desktop.Servicos;

/// <summary>Monta e grava uma planilha em CSV, do jeito que o Excel brasileiro abre.</summary>
/// <remarks>
/// Duas escolhas decidem se o arquivo abre certo ou vira lixo, e as duas são por causa do
/// Brasil:
///
/// <b>O separador é ponto e vírgula</b>, e não vírgula. Aqui a vírgula é o separador
/// decimal: num arquivo separado por vírgula, "1.234,50" viraria duas colunas.
///
/// <b>O arquivo sai em UTF-8 com BOM.</b> Sem o BOM, o Excel no Windows lê como ANSI e
/// "José" vira "JosÃ©" em toda a planilha.
/// </remarks>
public static class Csv
{
    private const char Separador = ';';

    private static readonly CultureInfo Brasil = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Grava as linhas no caminho escolhido, com cabeçalho na primeira.</summary>
    public static async Task GravarAsync(string caminho, IEnumerable<string?[]> linhas)
    {
        var texto = new StringBuilder();

        foreach (var linha in linhas)
        {
            texto.AppendLine(string.Join(Separador, linha.Select(Escapar)));
        }

        // encoderShouldEmitUTF8Identifier: true é o BOM. É ele que faz o Excel acertar.
        await File.WriteAllTextAsync(caminho, texto.ToString(), new UTF8Encoding(true));
    }

    /// <summary>Número como o Excel brasileiro espera: vírgula decimal, sem símbolo.</summary>
    /// <remarks>
    /// Sem "R$" de propósito: com o símbolo dentro da célula o Excel trata como texto, e
    /// quem exportou para somar uma coluna não consegue somar.
    /// </remarks>
    public static string Dinheiro(decimal valor) => valor.ToString("0.00", Brasil);

    public static string Data(DateTime? data) =>
        data is { } quando ? quando.ToString("dd/MM/yyyy", Brasil) : string.Empty;

    /// <summary>Campo entre aspas quando precisa, com as aspas de dentro dobradas.</summary>
    private static string Escapar(string? campo)
    {
        var texto = campo ?? string.Empty;

        var precisa = texto.Contains(Separador)
                      || texto.Contains('"')
                      || texto.Contains('\n')
                      || texto.Contains('\r');

        return precisa ? $"\"{texto.Replace("\"", "\"\"")}\"" : texto;
    }
}
