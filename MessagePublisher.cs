using System.Text;
using RabbitMQ.Client;

public sealed class MessagePublisher(ConnectionFactory factory)
{
    public const string QueueName = "hello";

    public async Task PublishAsync(string message, CancellationToken cancellationToken)
    {
        await using var connection = await factory.CreateConnectionAsync(cancellationToken);
        var options = new CreateChannelOptions(
            publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true);
        await using var channel = await connection.CreateChannelAsync(options, cancellationToken);
        await DeclareQueueAsync(channel, cancellationToken);

        var properties = new BasicProperties { Persistent = true, ContentType = "text/plain" };
        await channel.BasicPublishAsync(exchange: string.Empty, routingKey: QueueName,
            mandatory: true, basicProperties: properties, body: Encoding.UTF8.GetBytes(message),
            cancellationToken: cancellationToken);
    }

    public static Task<QueueDeclareOk> DeclareQueueAsync(IChannel channel, CancellationToken cancellationToken) =>
        channel.QueueDeclareAsync(queue: QueueName, durable: true, exclusive: false,
            autoDelete: false, arguments: null, cancellationToken: cancellationToken);
}
