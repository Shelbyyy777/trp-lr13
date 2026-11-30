using System.Text;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitMQ.Client.Exceptions;

public sealed class RabbitMqConsumerService(
    ConnectionFactory factory, ILogger<RabbitMqConsumerService> logger) : BackgroundService
{
    private IChannel? _channel;

    public bool IsReady => Volatile.Read(ref _channel)?.IsOpen == true;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await factory.CreateConnectionAsync(stoppingToken);
                await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
                await MessagePublisher.DeclareQueueAsync(channel, stoppingToken);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, delivery) =>
                {
                    var message = Encoding.UTF8.GetString(delivery.Body.Span);
                    logger.LogInformation("Получено сообщение: {Message}", message);
                    await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false,
                        cancellationToken: delivery.CancellationToken);
                };

                await channel.BasicConsumeAsync(MessagePublisher.QueueName, autoAck: false,
                    consumer: consumer, cancellationToken: stoppingToken);
                Volatile.Write(ref _channel, channel);
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
                }
                finally
                {
                    Volatile.Write(ref _channel, null);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (RabbitMQClientException exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("Подключение к RabbitMQ будет повторено: {Reason}", exception.Message);
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
        }
    }
}
