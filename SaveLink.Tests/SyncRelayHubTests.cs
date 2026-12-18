using System.Net;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SaveLink.Relay;

namespace SaveLink.Tests;

public sealed class SyncRelayHubTests
{
    [Fact]
    public async Task Health_QuandoAplicacaoIniciada_DeveRetornarOkELimiteConfigurado()
    {
        using var fabrica = new WebApplicationFactory<Program>();
        using var clienteHttp = fabrica.CreateClient();

        var resposta = await clienteHttp.GetAsync("/health");
        var opcoesHub = fabrica.Services.GetRequiredService<IOptions<HubOptions>>().Value;

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(512 * 1024, opcoesHub.MaximumReceiveMessageSize);
    }

    [Fact]
    public async Task ForwardEnvelope_QuandoAmbosDispositivosEstaoRegistrados_DeveRepassarPayload()
    {
        using var fabrica = new WebApplicationFactory<Program>();
        await using var remetente = CriarConexao(fabrica);
        await using var destinatario = CriarConexao(fabrica);
        var idRemetente = Guid.NewGuid().ToString();
        var idDestinatario = Guid.NewGuid().ToString();
        var payloadEsperado = new byte[] { 4, 8, 15, 16, 23, 42 };
        var envelopeRecebido = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);

        destinatario.On<byte[]>("EnvelopeReceived", payload => envelopeRecebido.TrySetResult(payload));
        await remetente.StartAsync();
        await destinatario.StartAsync();
        await remetente.InvokeAsync("RegisterDevice", idRemetente);
        await destinatario.InvokeAsync("RegisterDevice", idDestinatario);

        await remetente.InvokeAsync("ForwardEnvelope", idDestinatario, payloadEsperado);
        var payloadRecebido = await envelopeRecebido.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(payloadEsperado, payloadRecebido);
    }

    [Fact]
    public async Task ForwardEnvelope_QuandoRemetenteNaoEstaRegistrado_DeveRecusarRepasse()
    {
        using var fabrica = new WebApplicationFactory<Program>();
        await using var remetente = CriarConexao(fabrica);
        await using var destinatario = CriarConexao(fabrica);

        await remetente.StartAsync();
        await destinatario.StartAsync();
        await destinatario.InvokeAsync("RegisterDevice", Guid.NewGuid().ToString());

        await Assert.ThrowsAsync<HubException>(() => remetente.InvokeAsync(
            "ForwardEnvelope",
            Guid.NewGuid().ToString(),
            new byte[] { 1, 2, 3 }));
    }

    private static HubConnection CriarConexao(WebApplicationFactory<Program> fabrica)
    {
        return new HubConnectionBuilder()
            .WithUrl(new Uri(fabrica.Server.BaseAddress, "/syncRelayHub"), opcoes =>
            {
                opcoes.HttpMessageHandlerFactory = _ => fabrica.Server.CreateHandler();
                opcoes.Transports = HttpTransportType.LongPolling;
            })
            .Build();
    }
}
