using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SaveLink.App.Views;

namespace SaveLink.App.ViewModels;

public sealed partial class OnboardingViewModel : ObservableObject
{
    [RelayCommand]
    private async Task IniciarPareamentoAsync()
    {
        var shell = Shell.Current ?? throw new InvalidOperationException("A navegação do aplicativo não está disponível.");
        await shell.GoToAsync(nameof(PairingPage));
    }
}
