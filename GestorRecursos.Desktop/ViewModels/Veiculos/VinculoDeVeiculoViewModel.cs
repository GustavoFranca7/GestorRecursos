using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GestorRecursos.Core.Data;
using GestorRecursos.Core.Models;
using GestorRecursos.Desktop.Servicos;

namespace GestorRecursos.Desktop.ViewModels;

/// <summary>Liga um cliente a um carro, a partir do histórico do veículo.</summary>
/// <remarks>
/// O caminho antigo ia pelo contrário: abrir a ficha do cliente e procurar o carro lá.
/// Funciona, mas o filtro "sem dono vinculado" mostra o problema na seção Veículos e
/// mandava resolver em outra tela — que é onde a tarefa costuma ser esquecida.
/// </remarks>
public partial class VinculoDeVeiculoViewModel : ViewModelBase
{
    private readonly VeiculoDAO _veiculos = new();
    private readonly ClienteDAO _clientes = new();

    private readonly int _veiculoId;
    private readonly Action? _aoCancelar;
    private readonly Action? _aoSalvar;

    private List<ClienteParaEscolha> _todos = [];

    public VinculoDeVeiculoViewModel(
        int veiculoId,
        string placa,
        Action? aoCancelar = null,
        Action? aoSalvar = null)
    {
        _veiculoId = veiculoId;
        _aoCancelar = aoCancelar;
        _aoSalvar = aoSalvar;

        Placa = placa;
        CarregarCommand.Execute(null);
    }

    public string Placa { get; }

    public ObservableCollection<ClienteEscolhivelViewModel> Clientes { get; } = [];

    [ObservableProperty]
    public partial string Busca { get; set; } = string.Empty;

    [ObservableProperty]
    public partial ClienteEscolhivelViewModel? Escolhido { get; set; }

    /// <summary>Proprietário ou condutor indicado. Um carro tem um dono só.</summary>
    [ObservableProperty]
    public partial bool EhProprietario { get; set; } = true;

    [ObservableProperty]
    public partial bool Carregando { get; set; }

    [ObservableProperty]
    public partial bool Salvando { get; set; }

    [ObservableProperty]
    public partial string? Erro { get; set; }

    public bool EhCondutor => !EhProprietario;
    public bool TemErro => Erro is not null;
    public bool TemEscolhido => Escolhido is not null;
    public bool SemResultado => !Carregando && Clientes.Count == 0;

    public string Explicacao =>
        $"Escolha o cliente que vai ficar ligado à placa {Placa} e diga em que papel.";

    [RelayCommand]
    private async Task Carregar()
    {
        Carregando = true;

        try
        {
            _todos = await _clientes.ListarParaEscolhaAsync();
            Filtrar();
        }
        catch (Exception excecao)
        {
            Erro = $"Não foi possível carregar os clientes: {excecao.Message}";
        }
        finally
        {
            Carregando = false;
        }
    }

    private void Filtrar()
    {
        var termo = Busca.Trim().ToLowerInvariant();

        // Pelos dígitos também: quem tem o CPF na mão digita sem pontuação.
        var digitos = new string([.. termo.Where(char.IsDigit)]);

        var itens = _todos.Where(c =>
            termo.Length == 0
            || c.Nome.Contains(termo, StringComparison.OrdinalIgnoreCase)
            || (digitos.Length > 0 && c.Cpf.Contains(digitos, StringComparison.Ordinal)));

        // 60 de cada vez: a lista serve para escolher um, não para navegar o cadastro.
        // Quem não achou refina a busca, que é mais rápido do que rolar centenas.
        Clientes.Clear();
        foreach (var cliente in itens.Take(60))
        {
            Clientes.Add(new ClienteEscolhivelViewModel(cliente));
        }

        // A escolha anterior pode ter saído do filtro: deixá-la valendo faria o botão
        // salvar um cliente que já não está na tela.
        Escolhido = null;

        OnPropertyChanged(nameof(SemResultado));
    }

    [RelayCommand]
    private void Escolher(ClienteEscolhivelViewModel? cliente)
    {
        if (cliente is null)
        {
            return;
        }

        foreach (var outro in Clientes)
        {
            outro.Escolhido = false;
        }

        cliente.Escolhido = true;
        Escolhido = cliente;
        Erro = null;
    }

    partial void OnBuscaChanged(string value) => Filtrar();

    partial void OnEscolhidoChanged(ClienteEscolhivelViewModel? value) =>
        OnPropertyChanged(nameof(TemEscolhido));

    partial void OnEhProprietarioChanged(bool value) => OnPropertyChanged(nameof(EhCondutor));

    partial void OnErroChanged(string? value) => OnPropertyChanged(nameof(TemErro));

    [RelayCommand]
    private void EscolherProprietario() => EhProprietario = true;

    [RelayCommand]
    private void EscolherCondutor() => EhProprietario = false;

    [RelayCommand]
    private void Cancelar() => _aoCancelar?.Invoke();

    [RelayCommand]
    private async Task Salvar()
    {
        if (Escolhido is not { } cliente)
        {
            Erro = "Escolha um cliente na lista.";
            return;
        }

        Salvando = true;
        Erro = null;

        try
        {
            await _veiculos.VincularAsync(
                cliente.Dados.Id,
                _veiculoId,
                EhProprietario ? VinculoVeiculo.Proprietario : VinculoVeiculo.Condutor);

            Notificacoes.Sucesso($"{cliente.Dados.Nome} ligado à placa {Placa}.");
            _aoSalvar?.Invoke();
        }
        catch (InvalidOperationException jaTemDono)
        {
            // O carro já tem proprietário: a regra vem do DAO, e a frase dele já explica
            // o que fazer — ligar como condutor indicado.
            Erro = jaTemDono.Message;
        }
        catch (Exception excecao)
        {
            Erro = $"Não foi possível ligar o cliente ao veículo: {excecao.Message}";
        }
        finally
        {
            Salvando = false;
        }
    }
}

/// <summary>Um cliente na lista de escolha, que sabe se está escolhido.</summary>
/// <remarks>
/// O estado mora na linha, e não num conversor comparando com o selecionado: o XAML não
/// passa o item como parâmetro de conversor, e a volta por cima sairia mais frágil.
/// </remarks>
public partial class ClienteEscolhivelViewModel(ClienteParaEscolha dados) : ObservableObject
{
    public ClienteParaEscolha Dados { get; } = dados;

    public string Nome { get; } = dados.Nome;
    public string Cpf { get; } = Formato.Cpf(dados.Cpf);

    [ObservableProperty]
    public partial bool Escolhido { get; set; }
}
