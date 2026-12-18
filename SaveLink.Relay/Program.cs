using SaveLink.Relay;

var construtorAplicativo = WebApplication.CreateBuilder(args);
construtorAplicativo.Services.AddSignalR(opcoes =>
    opcoes.MaximumReceiveMessageSize = 512 * 1024);
construtorAplicativo.Services.AddSingleton<DeviceConnectionRegistry>();

var aplicativo = construtorAplicativo.Build();

aplicativo.MapGet("/", () => "Hello World!");
aplicativo.MapGet("/health", () => Results.Ok());
aplicativo.MapHub<SyncRelayHub>("/syncRelayHub");

aplicativo.Run();

public partial class Program
{
}
