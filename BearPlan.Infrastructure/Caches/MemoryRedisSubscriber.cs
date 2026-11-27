using System.Collections.Concurrent;
using BearPlan.Core.Caches;

namespace BearPlan.Infrastructure.Caches;

/// <summary>
/// 进程内发布/订阅实现：无 Redis 环境（UseRedisCache=false）下的回退，
/// 仅支持单实例部署场景（本地开发），多实例间消息不互通。
/// </summary>
public class MemoryRedisSubscriber : IRedisSubscriber
{
    private readonly ConcurrentDictionary<string, List<Action<string>>> _channels = new();

    public Task SubscribeAsync(string channel, Action<string> onMessage)
    {
        var callbacks = _channels.GetOrAdd(channel, _ => new List<Action<string>>());
        lock (callbacks)
        {
            callbacks.Add(onMessage);
        }

        return Task.CompletedTask;
    }

    public Task UnsubscribeAsync(string channel, Action<string> onMessage)
    {
        if (_channels.TryGetValue(channel, out var callbacks))
        {
            lock (callbacks)
            {
                callbacks.Remove(onMessage);
            }
        }

        return Task.CompletedTask;
    }

    public Task PublishAsync(string channel, string message)
    {
        if (_channels.TryGetValue(channel, out var callbacks))
        {
            Action<string>[] snapshot;
            lock (callbacks)
            {
                snapshot = callbacks.ToArray();
            }

            foreach (var callback in snapshot)
            {
                callback(message);
            }
        }

        return Task.CompletedTask;
    }
}
