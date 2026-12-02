using IntelligenceEngine.Mcp;
using Microsoft.Extensions.Hosting;

var host = McpHostBuilder.Create(args).Build();
await host.RunAsync();
