namespace GestorRecursos.Core.Models;

/// <summary>Um prazo de protocolo ainda em aberto, com o contexto de quem é e do quê.</summary>
/// <remarks>
/// A linha é a <b>instância</b>, não o cliente. Na lista de clientes um cliente com três
/// recursos vale uma linha e mostra o prazo mais próximo; aqui cada prazo aparece sozinho,
/// porque o que se protocola é a peça, não a pessoa.
/// </remarks>
public class PrazoDoDia
{
    public int InstanciaId { get; set; }
    public int ClienteId { get; set; }
    public string ClienteNome { get; set; } = string.Empty;
    public string ClienteWhatsapp { get; set; } = string.Empty;

    /// <summary>A data que não pode ser perdida.</summary>
    public DateTime Prazo { get; set; }

    /// <summary>AUTUACAO, JARI ou CETRAN, como o banco guarda.</summary>
    public string Fase { get; set; } = string.Empty;

    public string Servico { get; set; } = string.Empty;

    /// <summary>Para onde a peça vai. Nulo quando ainda não foi definido.</summary>
    public string? Orgao { get; set; }

    /// <summary>De onde o recurso nasceu: o AIT da multa ou o nº do processo da CNH.</summary>
    public string? Origem { get; set; }

    /// <summary>Placa do veículo, quando o recurso é de multa.</summary>
    public string? Placa { get; set; }

    /// <summary>Dias até o prazo. Negativo é prazo vencido.</summary>
    public int Dias => (Prazo.Date - DateTime.Today).Days;
}

/// <summary>Uma contratação com saldo a receber, para a cobrança da manhã (RF-38).</summary>
public class CobrancaDoDia
{
    public int ContratacaoId { get; set; }
    public int ClienteId { get; set; }
    public string ClienteNome { get; set; } = string.Empty;
    public string ClienteWhatsapp { get; set; } = string.Empty;
    public DateTime DataContratacao { get; set; }
    public decimal ValorFinal { get; set; }
    public decimal TotalPago { get; set; }
    public decimal EmAberto { get; set; }

    /// <summary>Quantos dias desde que fechou o serviço. É o que ordena a lista.</summary>
    public int Dias { get; set; }

    /// <summary>Já pagou parte: a cobrança é do que falta, e a tela precisa dizer isso.</summary>
    public bool Parcial => TotalPago > 0;
}

/// <summary>O que o painel mostra ao abrir: os prazos e as cobranças, numa ida ao banco.</summary>
/// <remarks>
/// As duas listas vêm juntas porque são lidas juntas, sempre. Duas chamadas separadas
/// custariam duas conexões à nuvem para pintar a mesma tela.
/// </remarks>
public class VisaoDoDia
{
    public IReadOnlyList<PrazoDoDia> Prazos { get; set; } = [];
    public IReadOnlyList<CobrancaDoDia> Cobrancas { get; set; } = [];

    /// <summary>Os números do mês, com o mês anterior ao lado (RF-45, RF-49, RF-50).</summary>
    public ComparacaoDoMes Mes { get; set; } = new();

    public int Vencidos => Prazos.Count(p => p.Dias < 0);
    public int Hoje => Prazos.Count(p => p.Dias == 0);

    /// <summary>Vence de hoje até sete dias. Inclui o "hoje" de propósito: é a carga da semana.</summary>
    public int NaSemana => Prazos.Count(p => p.Dias is >= 0 and <= 7);

    public decimal TotalEmAberto => Cobrancas.Sum(c => c.EmAberto);
}

/// <summary>O que o mês movimentou até agora: o que entrou e o que foi fechado.</summary>
/// <remarks>
/// <b>Entrou</b> é pagamento recebido; <b>fechado</b> é contratação assinada. São números
/// diferentes de propósito: serviço fechado em outubro e pago em novembro entra num mês e
/// aparece no outro, e somar os dois como se fossem a mesma coisa esconderia justamente
/// essa defasagem, que é o que o escritório sente no caixa.
/// </remarks>
public class NumerosDoMes
{
    /// <summary>Primeiro dia do mês a que estes números se referem.</summary>
    public DateTime Mes { get; set; }

    /// <summary>Último dia contado, inclusive. No mês corrente é hoje.</summary>
    public DateTime Ate { get; set; }

    /// <summary>Soma dos pagamentos recebidos no período (RF-45).</summary>
    public decimal Entrou { get; set; }

    /// <summary>Contratações fechadas no período (RF-49).</summary>
    public int Fechados { get; set; }

    public decimal ValorFechado { get; set; }
}

/// <summary>O mês corrente ao lado do anterior, no mesmo trecho de dias (RF-50).</summary>
/// <remarks>
/// A comparação é de 1 até hoje contra 1 até o mesmo dia do mês passado, e não contra o
/// mês passado inteiro. No dia 5 isso seria sempre uma queda de 80% e o número não diria
/// nada — a tela estaria comparando cinco dias com trinta e um.
///
/// Quando o mês anterior é mais curto que o trecho corrido (31 de março contra fevereiro),
/// o corte para no fim dele: compara-se o que existiu.
/// </remarks>
public class ComparacaoDoMes
{
    public NumerosDoMes Agora { get; set; } = new();
    public NumerosDoMes Anterior { get; set; } = new();

    public decimal DiferencaEntrou => Agora.Entrou - Anterior.Entrou;
    public int DiferencaFechados => Agora.Fechados - Anterior.Fechados;

    /// <summary>Variação do que entrou, em pontos percentuais. Nula quando não havia base.</summary>
    /// <remarks>Mês anterior zerado não dá percentual: toda variação seria infinita.</remarks>
    public decimal? VariacaoEntrou => Anterior.Entrou == 0
        ? null
        : (Agora.Entrou - Anterior.Entrou) / Anterior.Entrou * 100m;
}
