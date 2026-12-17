namespace TabTabGo.WebStream.AMQP.Options
{
    public class AMQPOptions
    {
        public string UserName { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string Host { get; set; } = string.Empty;
        public int Port { get; set; }
        public string Vhost { get; set; } = string.Empty;
        public string QueueName { get; set; } = string.Empty;
    }
}
