using Microsoft.AspNetCore.SignalR;

using Moq;

using Umbraco.AI.Agent.Copilot.Workspace.Web.Hubs;

namespace Umbraco.AI.Agent.Copilot.Workspace.Tests.Unit.Hubs;

// Stands in for the hub's clients: records what is sent to each connection.
internal sealed class HubSink
{
    private readonly Lock _lock = new();
    private readonly List<(string ConnectionId, string Method, object Message)> _sent = [];

    public HubSink()
    {
        var clients = new Mock<IHubClients>();
        clients.Setup(c => c.Client(It.IsAny<string>())).Returns((string id) =>
        {
            var proxy = new Mock<ISingleClientProxy>();
            proxy.Setup(p => p.SendCoreAsync(It.IsAny<string>(), It.IsAny<object?[]>(), It.IsAny<CancellationToken>()))
                .Returns(async (string method, object?[] args, CancellationToken _) =>
                {
                    if (Failing.Contains(id))
                    {
                        throw new IOException("send failed");
                    }

                    if (Stalled.TryGetValue(id, out var released))
                    {
                        await released.Task;
                    }

                    OnSend?.Invoke(method);
                    lock (_lock)
                    {
                        _sent.Add((id, method, args[0]!));
                    }
                });
            return proxy.Object;
        });

        // Written by hand: Moq can't build a hub context over an internal hub.
        Context = new FakeHubContext(clients.Object);
    }

    public IHubContext<CopilotWorkspaceHub> Context { get; }

    public HashSet<string> Failing { get; } = [];

    // Sends to these wait until the source is completed.
    public Dictionary<string, TaskCompletionSource> Stalled { get; } = [];

    public Action<string>? OnSend { get; set; }

    public IReadOnlyList<(string ConnectionId, string Method, object Message)> Sent
    {
        get
        {
            lock (_lock)
            {
                return _sent.ToList();
            }
        }
    }

    public IReadOnlyList<object> To(string connectionId)
        => Sent.Where(s => s.ConnectionId == connectionId).Select(s => s.Message).ToList();

    private sealed class FakeHubContext(IHubClients clients) : IHubContext<CopilotWorkspaceHub>
    {
        public IHubClients Clients { get; } = clients;

        public IGroupManager Groups => throw new NotSupportedException();
    }
}
