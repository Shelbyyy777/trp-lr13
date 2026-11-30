using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddSimpleConsole(options => options.SingleLine = true);

builder.Services.AddSingleton(new ConnectionFactory
{
    HostName = builder.Configuration["RABBITMQ_HOST"] ?? "localhost",
    Port = builder.Configuration.GetValue("RABBITMQ_PORT", 5672),
    UserName = builder.Configuration["RABBITMQ_USER"] ?? "lab",
    Password = builder.Configuration["RABBITMQ_PASSWORD"] ?? "lab-demo",
    AutomaticRecoveryEnabled = true
});
builder.Services.AddSingleton<MessagePublisher>();
builder.Services.AddSingleton<RabbitMqConsumerService>();
builder.Services.AddHostedService(services => services.GetRequiredService<RabbitMqConsumerService>());

var app = builder.Build();

app.MapGet("/health", (RabbitMqConsumerService consumer) =>
    consumer.IsReady ? Results.Ok() : Results.StatusCode(503));

app.MapPost("/send", async (
    string? text, MessagePublisher publisher, ILogger<Program> logger,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(text) || text.Length > 1024)
        return Results.BadRequest(new { error = "Введите сообщение длиной от 1 до 1024 символов." });

    try
    {
        await publisher.PublishAsync(text, cancellationToken);
        return Results.Accepted(value: new { queue = MessagePublisher.QueueName, text });
    }
    catch (RabbitMQ.Client.Exceptions.RabbitMQClientException exception)
    {
        logger.LogWarning(exception, "Не удалось опубликовать сообщение");
        return Results.StatusCode(503);
    }
});

app.Run();
