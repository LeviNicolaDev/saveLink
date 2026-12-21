using SaveLink.App.ViewModels;

namespace SaveLink.App.Views;

public partial class FileExplorerPage : ContentPage
{
    public FileExplorerPage(FileExplorerViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
