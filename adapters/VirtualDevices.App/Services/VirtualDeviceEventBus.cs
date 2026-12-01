using System.Collections.Concurrent;
using System.Threading.Channels;
using VirtualDevices.App.Models;

namespace VirtualDevices.App.Services;

public sealed class VirtualDeviceEventBus
{
    private readonly ConcurrentDictionary<ChannelReader<VirtualDeviceEvent>, Channel<VirtualDeviceEvent>> subscribers = new();

    internal int SubscriberCount => subscribers.Count;

    public ChannelReader<VirtualDeviceEvent> Subscribe()
    {
        var channel = Channel.CreateUnbounded<VirtualDeviceEvent>();
        subscribers[channel.Reader] = channel;
        return channel.Reader;
    }

    /// <summary>
    /// Subscribes a reader that may fall behind, such as a browser on the event stream. It keeps at most
    /// <paramref name="capacity"/> events and drops the oldest, so a client that stops reading cannot grow memory.
    /// </summary>
    public ChannelReader<VirtualDeviceEvent> SubscribeLossy(int capacity)
    {
        var channel = Channel.CreateBounded<VirtualDeviceEvent>(new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
        });
        subscribers[channel.Reader] = channel;
        return channel.Reader;
    }

    public void Unsubscribe(ChannelReader<VirtualDeviceEvent> reader)
    {
        if (subscribers.TryRemove(reader, out var channel))
        {
            channel.Writer.TryComplete();
        }
    }

    public async Task PublishAsync(VirtualDeviceEvent evt, CancellationToken cancellationToken)
    {
        foreach (var channel in subscribers.Values)
        {
            try
            {
                await channel.Writer.WriteAsync(evt, cancellationToken);
            }
            catch (ChannelClosedException)
            {
            }
        }
    }
}
