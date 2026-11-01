#nullable disable

using System;

/// <summary>
/// 纯 C# 单例基类，不依赖 Unity 生命周期。
/// 派生类使用私有无参构造函数，统一通过 Ins 访问。
/// </summary>
public abstract class Singleton<T> where T : Singleton<T>
{
    private static readonly Lazy<T> instance = new Lazy<T>(
        () => (T)Activator.CreateInstance(typeof(T), nonPublic: true));

    public static T Ins => instance.Value;

    protected Singleton()
    {
    }
}
