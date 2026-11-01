#nullable enable
using System;
using System.Collections.Generic;

namespace Zelda.Simulation.Components
{
    /// <summary>按具体类型查找组件，并保留组件的添加顺序。</summary>
    public sealed class ActorComponentSet
    {
        private readonly Dictionary<Type, IActorComp> _byType = new();
        private readonly List<IActorComp> _ordered = new();

        /// <summary>按添加顺序访问组件；外部不能通过此集合增删或重排组件。</summary>
        public IReadOnlyList<IActorComp> Ordered { get; }

        public ActorComponentSet()
        {
            Ordered = _ordered.AsReadOnly();
        }

        /// <summary>添加组件；同一种具体类型只能添加一次。</summary>
        public void Add(IActorComp component)
        {
            _byType.Add(component.GetType(), component);
            _ordered.Add(component);
        }

        /// <summary>按具体类型查找组件，未找到时返回 null。</summary>
        public T? Get<T>() where T : class, IActorComp
        {
            return _byType.TryGetValue(typeof(T), out var component)
                ? (T)component
                : null;
        }
    }
}
