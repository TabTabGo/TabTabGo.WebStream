using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;
using Amqp;
using Amqp.Listener;

namespace TabTabGo.WebStream.AMQP.Tests;

/// <summary>
/// A real AMQP 1.0 listener inside the test process (AMQPNetLite's own <see cref="ContainerHost"/>), so the transport is
/// tested over a socket without a broker or Docker. <c>/publish</c> collects what clients send; <c>/consume</c> offers what the
/// test writes to <see cref="Outbox"/> and records how the client settled it.
/// </summary>
internal sealed class InProcessBroker : IDisposable
{
    private const int BindAttempts = 10;

    private readonly ContainerHost _host;
    private readonly object _gate = new();
    private readonly HashSet<object> _connections = [];

    /// <param name="port">
    /// 0 picks a free port; read <see cref="Port"/> afterwards. AMQPNetLite cannot listen on port 0 and report the bound port, and another
    /// process can take a freshly probed port before the listener binds it (the test hosts run in parallel), so a taken port is retried
    /// with a new one. A fixed port (a test that must restart the broker on the same address) is bound once and fails if it is taken.
    /// </param>
    public InProcessBroker(string user = "svc", string password = "pw", int port = 0)
    {
        for (var attempt = 1; ; attempt++)
        {
            var host = new ContainerHost([new Uri($"amqp://localhost:{(port == 0 ? FreePort() : port)}")], null, $"{user}:{password}");
            host.RegisterMessageProcessor("/publish", new Sink(this));
            host.RegisterMessageSource("/consume", new Source(this));
            try
            {
                host.Open();
                _host = host;
                Port = host.Listeners[0].Address.Port;
                return;
            }
            catch (SocketException error) when (error.SocketErrorCode == SocketError.AddressAlreadyInUse && port == 0 && attempt < BindAttempts)
            {
                host.Close();
            }
        }
    }

    public int Port { get; }

    public List<Message> Received { get; } = [];

    public List<string> Settlements { get; } = [];

    /// <summary>For each <c>Modified</c> settlement, whether the client marked the delivery as failed.</summary>
    public List<bool> ModifiedDeliveryFailed { get; } = [];

    public Channel<Message> Outbox { get; } = Channel.CreateUnbounded<Message>();

    public int ConnectionCount
    {
        get
        {
            lock (_gate)
            {
                return _connections.Count;
            }
        }
    }

    public static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    public void Dispose() => _host.Close();

    private void Record(MessageContext context)
    {
        lock (_gate)
        {
            Received.Add(context.Message);
            _connections.Add(context.Link.Session.Connection);
        }
    }

    private sealed class Sink(InProcessBroker broker) : IMessageProcessor
    {
        public int Credit => 100;

        public void Process(MessageContext messageContext)
        {
            broker.Record(messageContext);
            messageContext.Complete();
        }
    }

    private sealed class Source(InProcessBroker broker) : IMessageSource
    {
        public async Task<ReceiveContext> GetMessageAsync(ListenerLink link)
        {
            var message = await broker.Outbox.Reader.ReadAsync();
            return new ReceiveContext(link, message);
        }

        public void DisposeMessage(ReceiveContext receiveContext, DispositionContext dispositionContext)
        {
            lock (broker._gate)
            {
                broker.Settlements.Add(dispositionContext.DeliveryState.GetType().Name);
                if (dispositionContext.DeliveryState is Amqp.Framing.Modified modified)
                {
                    broker.ModifiedDeliveryFailed.Add(modified.DeliveryFailed);
                }
            }

            dispositionContext.Complete();
        }
    }
}
