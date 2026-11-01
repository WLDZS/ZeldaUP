#nullable enable

using System;
using System.Collections.Generic;

namespace Zelda.Simulation.Events
{
    /// <summary>
    /// 单线程、同步的类型化事件总线。按订阅顺序派发，处理器异常直接向发布者传播。
    /// 每次发布使用当时的委托快照；派发期间的订阅变更从下一次发布（包括嵌套发布）生效。
    /// </summary>
    public sealed class EventBus
    {
        private readonly Dictionary<Type, object> channels = new Dictionary<Type, object>();

        /// <summary>每次订阅独立；释放返回的句柄只移除这一次订阅，可重复释放。</summary>
        public IDisposable Subscribe<T>(Action<T> handler) where T : struct
        {
            if (!channels.TryGetValue(typeof(T), out object? entry))
            {
                entry = new Channel<T>();
                channels.Add(typeof(T), entry);
            }

            var channel = (Channel<T>)entry;
            var subscription = new Subscription<T>(channel, handler);
            channel.Handlers += subscription.Invoke;
            return subscription;
        }

        /// <summary>在当前线程立即派发；没有订阅者时不执行操作，不缓存或补发事件。</summary>
        public void Publish<T>(T message) where T : struct
        {
            if (channels.TryGetValue(typeof(T), out object? entry))
            {
                Action<T>? snapshot = ((Channel<T>)entry).Handlers;
                snapshot?.Invoke(message);
            }
        }

        private sealed class Channel<T> where T : struct
        {
            public Action<T>? Handlers;
        }

        private sealed class Subscription<T> : IDisposable where T : struct
        {
            private Channel<T>? channel;
            private readonly Action<T> handler;

            public Subscription(Channel<T> channel, Action<T> handler)
            {
                this.channel = channel;
                this.handler = handler;
            }

            // 每次订阅都有独立委托目标，同一个 handler 重复订阅也能准确退订。
            // 当前快照即使包含已经退订的处理器，仍按此次发布开始时的顺序执行。
            public void Invoke(T message) => handler(message);

            public void Dispose()
            {
                if (channel == null) return;
                channel.Handlers -= Invoke;
                channel = null;
            }
        }
    }
}
