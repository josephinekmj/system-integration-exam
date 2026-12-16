using AIHelpDesk.Worker;
using EasyNetQ;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddEasyNetQ(builder.Configuration.GetConnectionString("RabbitMq")
    ?? throw new InvalidOperationException("Missing ConnectionStrings:RabbitMq"));

builder.Services.AddHttpClient("AIMock", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["AIMock:BaseUrl"]
        ?? throw new InvalidOperationException("Missing AIMock:BaseUrl"));
    client.Timeout = TimeSpan.FromSeconds(10);
});

builder.Services.AddHostedService<AiJobWorker>();

var host = builder.Build();
host.Run();