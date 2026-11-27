using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GestorRecursos.Core.Data;
using GestorRecursos.Core.Models;

namespace GestorRecursos.Desktop.ViewModels;

/// <summary>Que parte dos prazos abertos a lista mostra.</summary>
public enum FiltroPrazos
{
    /// <summary>De hoje a sete dias. O vencido tem aba própria e não entra aqui.</summary>
    Semana,

    /// <summary>Só os que já passaram da data.</summary>
    Vencidos,

    Todos
}

/// <summary>As duas perguntas do painel, separadas por aba.</summary>
/// <remarks>
/// <b>Prazos</b> cobra ação e se abre de manhã; <b>Métricas</b> é consulta, e se olha
/// quando se quer olhar. Na mesma tela, os números do mês roubavam altura das duas listas
/// — que são o motivo de o painel existir.
/// </remarks>
public enum AbaDoPainel
{
    Prazos,
    Metricas
}

/// <summary>A visão do dia: o que vence e quem está devendo (RF-38, RF-48, RNF-13).</summary>
/// <remarks>
/// É a primeira tela do sistema porque responde à pergunta da segunda de manhã. Antes
/// dela, saber o que vencia na semana exigia abrir cliente por cliente — e com 60 a 70
/// recursos por mês isso não se faz, então a planilha continuava viva ao lado do sistema.
///
/// Duas listas, e não gráficos: a RNF-13 pede formato de planilha, que é o que ela já lê.
/// </remarks>
public partial class DashboardViewModel : ViewModelBase
{
    private readonly PainelDAO _painel = new();
    private readonly Action<int>? _aoAbrirCliente;

    /// <summary>Todos os prazos abertos. As abas filtram esta lista sem voltar ao banco.</summary>
    private IReadOnlyList<PrazoDoDia> _todosOsPrazos = [];

    public ObservableCollection<LinhaPrazoViewModel> Prazos { get; } = [];
    public ObservableCollection<LinhaCobrancaViewModel> Cobrancas { get; } = [];

    public DashboardViewModel(Action<int>? aoAbrirCliente = null)
    {
        _aoAbrirCliente = aoAbrirCliente;

        // No preview do Rider não há banco nem wallet: a tela abriria com erro de conexão.
        if (!Design.IsDesignMode)
        {
            CarregarCommand.Execute(null);
        }
    }

    [ObservableProperty]
    public partial AbaDoPainel Aba { get; set; } = AbaDoPainel.Prazos;

    public bool AbaPrazos => Aba == AbaDoPainel.Prazos;
    public bool AbaMetricas => Aba == AbaDoPainel.Metricas;

    [ObservableProperty]
    public partial FiltroPrazos Filtro { get; set; } = FiltroPrazos.Semana;

    [ObservableProperty]
    public partial bool Carregando { get; set; }

    [ObservableProperty]
    public partial string? Erro { get; set; }

    [ObservableProperty]
    public partial int Vencidos { get; set; }

    [ObservableProperty]
    public partial int Hoje { get; set; }

    [ObservableProperty]
    public partial int NaSemana { get; set; }

    [ObservableProperty]
    public partial int QuantasCobrancas { get; set; }

    [ObservableProperty]
    public partial string TotalEmAberto { get; set; } = Formato.Dinheiro(0);

    // ---------------------------------------------------------------------
    // Os números do mês (RF-45, RF-49, RF-50)
    // ---------------------------------------------------------------------

    /// <summary>A faixa do mês só existe quando a carga deu certo.</summary>
    [ObservableProperty]
    public partial bool TemNumerosDoMes { get; set; }

    /// <summary>"O mês · novembro".</summary>
    [ObservableProperty]
    public partial string TituloDoMes { get; set; } = string.Empty;

    /// <summary>Contra o que a variação está sendo medida. Sem isso o "▲ 12%" não se explica.</summary>
    [ObservableProperty]
    public partial string ComparadoCom { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Entrou { get; set; } = Formato.Dinheiro(0);

    [ObservableProperty]
    public partial string VariacaoEntrou { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string CorDaVariacaoEntrou { get; set; } = "TextoApagado";

    [ObservableProperty]
    public partial string ValorFechado { get; set; } = Formato.Dinheiro(0);

    /// <summary>"9 serviços fechados".</summary>
    [ObservableProperty]
    public partial string Fechados { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string VariacaoFechados { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string CorDaVariacaoFechados { get; set; } = "TextoApagado";

    // Os mesmos números do mês anterior, para a comparação lado a lado (RF-50)
    [ObservableProperty]
    public partial string NomeDoMes { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string NomeDoMesAnterior { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string EntrouAnterior { get; set; } = Formato.Dinheiro(0);

    [ObservableProperty]
    public partial string ValorFechadoAnterior { get; set; } = Formato.Dinheiro(0);

    /// <summary>Só a contagem, para a linha da tabela. O cartão usa o texto por extenso.</summary>
    [ObservableProperty]
    public partial string FechadosNumero { get; set; } = "0";

    [ObservableProperty]
    public partial string FechadosAnteriorNumero { get; set; } = "0";

    /// <summary>"quinta-feira, 30 de outubro de 2026", no alto da tela.</summary>
    public string DataDeHoje => Formato.DiaPorExtenso(DateTime.Today);

    public bool FiltroSemana => Filtro == FiltroPrazos.Semana;
    public bool FiltroVencidos => Filtro == FiltroPrazos.Vencidos;
    public bool FiltroTodos => Filtro == FiltroPrazos.Todos;

    public bool SemPrazos => !Carregando && Erro is null && Prazos.Count == 0;
    public bool SemCobrancas => !Carregando && Erro is null && Cobrancas.Count == 0;

    /// <summary>O que a lista de prazos diz quando está vazia, conforme a aba.</summary>
    public string MensagemSemPrazos => Filtro switch
    {
        FiltroPrazos.Semana => "Nenhum prazo vencendo nos próximos sete dias.",
        FiltroPrazos.Vencidos => "Nenhum prazo vencido. Está tudo em dia.",
        _ => "Nenhum prazo de protocolo em aberto."
    };

    [RelayCommand]
    private async Task Carregar()
    {
        Carregando = true;
        Erro = null;

        try
        {
            var visao = await _painel.MontarAsync();

            _todosOsPrazos = visao.Prazos;
            Vencidos = visao.Vencidos;
            Hoje = visao.Hoje;
            NaSemana = visao.NaSemana;

            QuantasCobrancas = visao.Cobrancas.Count;
            TotalEmAberto = Formato.Dinheiro(visao.TotalEmAberto);

            MostrarOMes(visao.Mes);

            Cobrancas.Clear();
            foreach (var cobranca in visao.Cobrancas)
            {
                Cobrancas.Add(new LinhaCobrancaViewModel(cobranca));
            }

            AplicarFiltro();
        }
        catch (Exception excecao)
        {
            Erro = $"Não foi possível carregar o painel: {excecao.Message}";
            _todosOsPrazos = [];
            Prazos.Clear();
            Cobrancas.Clear();
            Vencidos = Hoje = NaSemana = QuantasCobrancas = 0;
            TotalEmAberto = Formato.Dinheiro(0);
            MostrarOMes(new ComparacaoDoMes());
        }
        finally
        {
            Carregando = false;
            AvisarEstadoDasListas();
        }
    }

    [RelayCommand]
    private void TrocarAba(AbaDoPainel aba) => Aba = aba;

    partial void OnAbaChanged(AbaDoPainel value)
    {
        OnPropertyChanged(nameof(AbaPrazos));
        OnPropertyChanged(nameof(AbaMetricas));
    }

    [RelayCommand]
    private void TrocarFiltro(FiltroPrazos filtro) => Filtro = filtro;

    partial void OnFiltroChanged(FiltroPrazos value)
    {
        AplicarFiltro();
        OnPropertyChanged(nameof(FiltroSemana));
        OnPropertyChanged(nameof(FiltroVencidos));
        OnPropertyChanged(nameof(FiltroTodos));
        OnPropertyChanged(nameof(MensagemSemPrazos));
        AvisarEstadoDasListas();
    }

    /// <summary>Leva à ficha do cliente daquela linha, sem perder o painel de vista.</summary>
    [RelayCommand]
    private void AbrirCliente(int clienteId) => _aoAbrirCliente?.Invoke(clienteId);

    private void AplicarFiltro()
    {
        // O mesmo corte do contador "nos proximos 7 dias", de propósito: aba e cartão
        // mostrando números diferentes para a mesma pergunta é o que faz desconfiar da tela.
        var filtrados = Filtro switch
        {
            FiltroPrazos.Semana => _todosOsPrazos.Where(p => p.Dias is >= 0 and <= 7),
            FiltroPrazos.Vencidos => _todosOsPrazos.Where(p => p.Dias < 0),
            _ => _todosOsPrazos
        };

        Prazos.Clear();
        foreach (var prazo in filtrados)
        {
            Prazos.Add(new LinhaPrazoViewModel(prazo));
        }
    }

    /// <summary>Escreve os números do mês e a variação contra o mês anterior.</summary>
    private void MostrarOMes(ComparacaoDoMes mes)
    {
        // Sem data é porque a carga falhou: a faixa some em vez de mostrar "janeiro".
        if (mes.Agora.Mes == default)
        {
            TituloDoMes = ComparadoCom = VariacaoEntrou = Fechados = VariacaoFechados = string.Empty;
            NomeDoMes = NomeDoMesAnterior = string.Empty;
            Entrou = EntrouAnterior = ValorFechado = ValorFechadoAnterior = Formato.Dinheiro(0);
            FechadosNumero = FechadosAnteriorNumero = "0";
            TemNumerosDoMes = false;
            return;
        }

        TemNumerosDoMes = true;

        NomeDoMes = Formato.Mes(mes.Agora.Mes);
        NomeDoMesAnterior = Formato.Mes(mes.Anterior.Mes);

        TituloDoMes = $"O mês · {NomeDoMes}";
        ComparadoCom = $"de 1 a {mes.Agora.Ate.Day} de {NomeDoMes}, "
                       + $"comparado com 1 a {mes.Anterior.Ate.Day} de {NomeDoMesAnterior}";

        Entrou = Formato.Dinheiro(mes.Agora.Entrou);
        EntrouAnterior = Formato.Dinheiro(mes.Anterior.Entrou);

        ValorFechado = Formato.Dinheiro(mes.Agora.ValorFechado);
        ValorFechadoAnterior = Formato.Dinheiro(mes.Anterior.ValorFechado);

        FechadosNumero = mes.Agora.Fechados.ToString();
        FechadosAnteriorNumero = mes.Anterior.Fechados.ToString();

        Fechados = mes.Agora.Fechados == 1
            ? "1 serviço fechado"
            : $"{mes.Agora.Fechados} serviços fechados";

        // Mês passado sem nada recebido não dá percentual: toda variação seria infinita.
        // Dizer "sem base" é mais honesto do que inventar um número.
        if (mes.VariacaoEntrou is not { } variacao)
        {
            VariacaoEntrou = mes.Agora.Entrou > 0 ? "sem base no mês passado" : string.Empty;
            CorDaVariacaoEntrou = "TextoApagado";
        }
        else
        {
            VariacaoEntrou = $"{Seta(variacao)} {Math.Abs(variacao):0}%";
            CorDaVariacaoEntrou = Cor(variacao);
        }

        var diferenca = Math.Abs(mes.DiferencaFechados);

        // Com a unidade: ao lado de um valor em reais, um "▼ 10" seco se lê como dinheiro.
        VariacaoFechados = mes.DiferencaFechados == 0
            ? "igual ao mês passado"
            : $"{Seta(mes.DiferencaFechados)} {diferenca} {(diferenca == 1 ? "serviço" : "serviços")}";

        CorDaVariacaoFechados = Cor(diferenca);
    }

    private static string Seta(decimal valor) => valor > 0 ? "▲" : "▼";

    // Entrar menos e fechar menos é piora, e a tela diz isso pela cor que o resto do
    // sistema já usa para dinheiro: verde para o que soma, vermelho para o que falta.
    private static string Cor(decimal valor) => valor switch
    {
        > 0 => "Sucesso",
        < 0 => "Alerta",
        _ => "TextoApagado"
    };

    private void AvisarEstadoDasListas()
    {
        OnPropertyChanged(nameof(SemPrazos));
        OnPropertyChanged(nameof(SemCobrancas));
    }
}
