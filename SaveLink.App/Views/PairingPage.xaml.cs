using SaveLink.App.ViewModels;

namespace SaveLink.App.Views;

public partial class PairingPage : ContentPage
{
    public PairingPage(PairingViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
