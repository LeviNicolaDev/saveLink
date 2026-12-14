namespace SaveLink.App;

public partial class MainPage : ContentPage
{
	private int _contador;

	public MainPage()
	{
		InitializeComponent();
	}

	private void AoClicarContador(object? origemEvento, EventArgs argumentosEvento)
	{
		_contador = checked(_contador + 1);
		BotaoContador.Text = _contador == 1
			? $"Clicked {_contador} time"
			: $"Clicked {_contador} times";

		SemanticScreenReader.Announce(BotaoContador.Text);
	}
}
