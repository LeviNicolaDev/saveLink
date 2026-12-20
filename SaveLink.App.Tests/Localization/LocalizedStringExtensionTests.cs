using System.Globalization;
using SaveLink.App.Localization;

namespace SaveLink.App.Tests.Localization;

public sealed class LocalizedStringExtensionTests
{
    [Theory]
    [InlineData("pt-BR", "Painel")]
    [InlineData("en-US", "Dashboard")]
    [InlineData("pt-PT", "Dashboard")]
    [InlineData("fr-FR", "Dashboard")]
    public void ProvideValue_QuandoCulturaDoSistemaMuda_DeveSelecionarIdiomaEsperado(string nomeCultura, string textoEsperado)
    {
        var culturaAnterior = CultureInfo.CurrentUICulture;

        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(nomeCultura);
            var extensao = new LocalizedStringExtension { Key = "Navigation_Dashboard" };
            var textoObtido = extensao.ProvideValue(new ProvedorDeServicosVazio());

            Assert.Equal(textoEsperado, textoObtido);
        }
        finally
        {
            CultureInfo.CurrentUICulture = culturaAnterior;
        }
    }

    [Fact]
    public void ProvideValue_QuandoChaveNaoExiste_DeveInformarErroDeRecurso()
    {
        var extensao = new LocalizedStringExtension { Key = "Missing_Resource" };

        var excecao = Assert.Throws<InvalidOperationException>(
            () => extensao.ProvideValue(new ProvedorDeServicosVazio()));

        Assert.Contains("Missing_Resource", excecao.Message);
    }

    private sealed class ProvedorDeServicosVazio : IServiceProvider
    {
        public object? GetService(Type tipoServico)
        {
            return null;
        }
    }
}
