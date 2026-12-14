var construtorAplicativo = WebApplication.CreateBuilder(args);
construtorAplicativo.Services.AddSignalR();

var aplicativo = construtorAplicativo.Build();

aplicativo.MapGet("/", () => "Hello World!");
aplicativo.MapGet("/health", () => Results.Ok());

aplicativo.Run();
