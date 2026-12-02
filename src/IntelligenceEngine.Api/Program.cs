var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet("/", () => "IntelligenceEngine API");

app.Run();
