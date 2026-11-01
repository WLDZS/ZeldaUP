using System;

namespace Zelda.Simulation.Components
{
    /// <summary>声明组件在配置面板中的名称、适用端和依赖。</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class ActorComponentAttribute : Attribute
    {
        public string Label { get; }
        public string Description { get; set; } = "";
        public bool ClientOnly { get; set; }
        public Type[] Dependencies { get; set; } = Array.Empty<Type>();

        public ActorComponentAttribute(string label)
        {
            Label = label;
        }
    }
}
