#nullable enable

using System;
using System.Diagnostics;
using UnityEngine;

/// <summary>客户端模拟启动入口：启动纯 C# 模拟并提供经过的时间。</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(50)]
public sealed class RootProcMono : MonoBehaviour
{
    public ClientRoot Root { get; } = new ClientRoot();

    private readonly Stopwatch clock = new Stopwatch();
    private TimeSpan previousTime;
    private TimeSpan frameElapsed;

    private void Awake()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        Application.targetFrameRate = Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value);
#endif
    }

    private void OnEnable()
    {
        var root = Root;
        try
        {
            root.Start();
            // 初始化耗时不计入模拟经过的时间。
            clock.Restart();
            previousTime = TimeSpan.Zero;
            frameElapsed = TimeSpan.Zero;
        }
        catch
        {
            clock.Stop();
            // Started 处理器可能在进入运行状态后失败；停止模拟，同时保留原始启动异常。
            if (root.IsRunning)
            {
                try { root.Stop(); }
                catch (Exception stopError) { UnityEngine.Debug.LogException(stopError, this); }
            }
            throw;
        }
    }

    private void Update()
    {
        TimeSpan now = clock.Elapsed;
        frameElapsed = now - previousTime;
        Root.UpdateFrame(frameElapsed);
        previousTime = now;
    }

    private void LateUpdate() => Root.LateUpdateFrame(frameElapsed);

    private void OnDisable()
    {
        clock.Stop();
        Root.Stop();
    }

    private void OnDestroy() => Root.Dispose();
}
