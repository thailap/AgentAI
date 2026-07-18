using Microsoft.Extensions.Hosting;
Host.CreateDefaultBuilder(args).ConfigureServices(s=>s.AddHostedService<Worker>()).Build().Run();
public sealed class Worker : BackgroundService { protected override async Task ExecuteAsync(CancellationToken stoppingToken){ while(!stoppingToken.IsCancellationRequested) await Task.Delay(1000,stoppingToken); } }
