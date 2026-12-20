using SaveLink.App.ViewModels;

namespace SaveLink.App.Views;

public partial class TrashPage : ContentPage
{
    public TrashPage(TrashViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
