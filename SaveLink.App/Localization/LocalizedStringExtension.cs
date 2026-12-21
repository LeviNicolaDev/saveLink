using System.Globalization;
using System.Resources;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Xaml;

namespace SaveLink.App.Localization;

[ContentProperty(nameof(Key))]
public sealed class LocalizedStringExtension : IMarkupExtension
{
    private static readonly ResourceManager Recursos = new(
        "SaveLink.App.Resources.Strings.AppResources",
        typeof(LocalizedStringExtension).Assembly);

    public string Key { get; set; } = string.Empty;

    public object ProvideValue(IServiceProvider serviceProvider) => ObterTexto(Key);

    public static string ObterTexto(string chave)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(chave);

        var cultura = CultureInfo.CurrentUICulture.Name.Equals("pt-BR", StringComparison.OrdinalIgnoreCase)
            ? CultureInfo.GetCultureInfo("pt-BR")
            : CultureInfo.GetCultureInfo("en-US");

        return Recursos.GetString(chave, cultura)
            ?? throw new InvalidOperationException($"Localized resource '{chave}' was not found for culture '{cultura.Name}'.");
    }
}
