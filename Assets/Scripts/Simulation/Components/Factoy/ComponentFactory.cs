#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Configs;

namespace Zelda.Simulation.Components
{
    /// <summary>按程序集一次性发现组件并缓存元数据、构造委托；装配 Actor 时只查缓存。</summary>
    public sealed class ComponentFactory
    {
        private sealed class Registration
        {
            public readonly Type Type;
            public readonly bool ClientOnly;
            public readonly Type[] Dependencies;
            public readonly Func<IActorComp> Create;

            public Registration(Type type, ActorComponentAttribute metadata, Func<IActorComp> create)
            {
                Type = type;
                ClientOnly = metadata.ClientOnly;
                Dependencies = (Type[])metadata.Dependencies.Clone();
                Create = create;
            }
        }

        private static readonly MethodInfo ConstructMethod = typeof(ComponentFactory)
            .GetMethod(nameof(Construct), BindingFlags.NonPublic | BindingFlags.Static)!;

        private readonly HashSet<Assembly> assemblies = new HashSet<Assembly>();
        private readonly Dictionary<string, Registration> registrations = new Dictionary<string, Registration>(StringComparer.Ordinal);

        public int Count => registrations.Count;
        public int RegisteredAssemblyCount => assemblies.Count;

        /// <summary>无逐类型手工清单；同名组件、无公开无参构造等注册错误在启动阶段报出。</summary>
        public void RegisterAssembly(Assembly assembly)
        {
            if (assemblies.Contains(assembly)) return;

            Type[] types = assembly.GetTypes();
            Array.Sort(types, (left, right) => string.Compare(left.FullName, right.FullName, StringComparison.Ordinal));
            var pending = new Dictionary<string, Registration>(StringComparer.Ordinal);
            foreach (Type type in types)
            {
                if (!type.IsClass || type.IsAbstract || type.ContainsGenericParameters || !typeof(IActorComp).IsAssignableFrom(type))
                    continue;
                var metadata = Attribute.GetCustomAttribute(type, typeof(ActorComponentAttribute), inherit: false) as ActorComponentAttribute;
                if (metadata == null) continue;
                if (registrations.ContainsKey(type.Name) || pending.ContainsKey(type.Name))
                    throw new ArgumentException($"组件类型名重复：{type.Name}。配置使用短类型名，请避免重名。", nameof(assembly));

                // 反射绑定泛型构造方法只在登记时进行；每次创建直接调用同一个缓存委托。
                var create = (Func<IActorComp>)ConstructMethod.MakeGenericMethod(type).CreateDelegate(typeof(Func<IActorComp>));
                pending.Add(type.Name, new Registration(type, metadata, create));
            }

            // 整个程序集检查成功后才发布，避免半张工厂表。
            foreach (var entry in pending) registrations.Add(entry.Key, entry.Value);
            assemblies.Add(assembly);
        }

        private static IActorComp Construct<T>() where T : class, IActorComp, new()
        {
            return new T();
        }

        internal void Assemble(ActorBase actor, List<ComponentConfig> configs, bool includeClientOnly)
        {
            if (configs == null) throw new ArgumentException("配置缺少组件列表。", nameof(configs));
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var selected = new List<KeyValuePair<ComponentConfig, Registration>>();
            var selectedTypes = new HashSet<Type>();
            foreach (ComponentConfig config in configs)
            {
                if (config == null || string.IsNullOrWhiteSpace(config.Type))
                    throw new ArgumentException("配置中存在空组件或空类型。", nameof(configs));
                if (!seen.Add(config.Type))
                    throw new ArgumentException($"组件重复：{config.Type}", nameof(configs));

                registrations.TryGetValue(config.Type, out Registration? registration);
                if (registration != null && config.ClientOnly != registration.ClientOnly)
                    throw new ArgumentException($"{config.Type} 的 ClientOnly 与组件声明不一致。", nameof(configs));
                if (config.ClientOnly && !includeClientOnly) continue;
                if (registration == null)
                    throw new ArgumentException($"组件尚未注册：{config.Type}", nameof(configs));

                selected.Add(new KeyValuePair<ComponentConfig, Registration>(config, registration));
                selectedTypes.Add(registration.Type);
            }

            foreach (var entry in selected)
            {
                foreach (Type dependency in entry.Value.Dependencies)
                {
                    if (!selectedTypes.Contains(dependency))
                        throw new ArgumentException($"{entry.Key.Type} 需要 {dependency.Name}。", nameof(configs));
                }
            }

            foreach (var entry in selected)
            {
                IActorComp component = entry.Value.Create();
                if (component is IConfigurableComp configurable) configurable.ApplyConfig(entry.Key);
                actor.Components.Add(component);
            }
        }
    }
}
