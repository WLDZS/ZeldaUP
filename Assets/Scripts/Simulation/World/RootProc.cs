#nullable enable

using System;
using Zelda.Simulation.Events;
using Zelda.Simulation.Math;

namespace Zelda.Simulation.World
{
    /// <summary>
    /// Unity 与服务器共用的模拟入口，每个进程通过 Ins 访问自己的实例。
    /// 两端传入经过的时间；客户端消费本地预测预算后登记首次完成的帧。本类不读取时钟、不创建线程。
    /// </summary>
    public sealed class RootProc : Singleton<RootProc>
    {
        public const int MaxTicksPerUpdate = 8;
        public int TickRate { get; } = 64;
        public Fix64 FixedDeltaTime { get; }

        public long TickCount { get; private set; }
        public bool IsRunning { get; private set; }
        public bool NetworkDriven { get; private set; }

        /// <summary>当前模拟世界的事件总线；订阅者负责释放自己的订阅句柄。</summary>
        public EventBus Events { get; } = new EventBus();

        /// <summary>每个逻辑帧执行一次，参数为从 1 开始的帧编号和固定步长。</summary>
        public event Action<long, Fix64>? Tick;

        // 把外部时间乘以 TickRate 后累计，避免把每帧时长截成整数毫秒产生漂移。
        // TimeSpan 的一个 tick 是 100 纳秒，与这里的游戏逻辑 Tick 不是同一概念。
        private long accumulatedTime;
        private bool predictionPaused;
        private bool changingState;

        private RootProc()
        {
            FixedDeltaTime = Fix64.FromRatio(1, TickRate);
        }

        /// <summary>对齐首次完成的帧号；客户端可在加入或重新对齐时一次性预置预测提前量。</summary>
        public void ResetClock(long frame, bool networkDriven, int predictionSteps = 0)
        {
            TickCount = frame;
            accumulatedTime = predictionSteps * TimeSpan.TicksPerSecond;
            predictionPaused = false;
            NetworkDriven = networkDriven;
        }

        /// <summary>
        /// 累计客户端本地时间，消费本轮可新增的预测 Tick；不登记帧号或发布 Tick。
        /// clockRate 只校准实际调度速度，模拟步长仍为 1/64 秒；限窗冻结时丢弃计时欠账。
        /// </summary>
        public int GetPredictionSteps(TimeSpan elapsed, int availableFrames, double clockRate = 1)
        {
            if (!IsRunning || changingState || !NetworkDriven) return 0;
            if (availableFrames <= 0)
            {
                accumulatedTime = 0;
                predictionPaused = true;
                return 0;
            }
            if (predictionPaused)
            {
                // 这段时间是在等待确认或恢复，不能在重新开放窗口时计为待补算时间。
                elapsed = TimeSpan.Zero;
                predictionPaused = false;
            }

            accumulatedTime += (long)(elapsed.Ticks * TickRate * clockRate);
            int steps = (int)System.Math.Min(accumulatedTime / TimeSpan.TicksPerSecond,
                System.Math.Min(availableFrames, MaxTicksPerUpdate));
            accumulatedTime -= steps * TimeSpan.TicksPerSecond;
            if (steps == availableFrames)
            {
                accumulatedTime = 0;
                predictionPaused = true;
            }
            return steps;
        }

        /// <summary>客户端首次完成网络驱动帧（含预测）后登记；重放不重复调用，权威确认进度由预测协调器保存。</summary>
        public void ConfirmFrame(long frame)
        {
            if (!IsRunning || !NetworkDriven || frame != TickCount + 1)
                throw new InvalidOperationException("只能按顺序登记首次完成的网络驱动帧。");
            TickCount = frame;
            Tick?.Invoke(frame, FixedDeltaTime);
        }

        /// <summary>
        /// 同步发布 Starting，成功后设为运行并发布 Started；重复开始不重复发布。
        /// Starting 失败时保持暂停；Started 失败时已处于运行状态，由调用方处理故障并停止。
        /// 不重置世界、帧编号或尚未补算的时间。生命周期处理器不可重入 Start/Stop。
        /// </summary>
        public void Start()
        {
            if (changingState) throw new InvalidOperationException("不能在生命周期事件处理中再次启动或停止模拟。");
            if (IsRunning) return;

            changingState = true;
            try
            {
                Events.Publish(new SimulationStarting());
                IsRunning = true;
                Events.Publish(new SimulationStarted());
            }
            finally
            {
                changingState = false;
            }
        }

        /// <summary>设为暂停后发布 Stopped；重复停止不重复发布，不销毁对象或清除订阅。</summary>
        public void Stop()
        {
            if (changingState) throw new InvalidOperationException("不能在生命周期事件处理中再次启动或停止模拟。");
            if (!IsRunning) return;

            changingState = true;
            try
            {
                IsRunning = false;
                Events.Publish(new SimulationStopped());
            }
            finally
            {
                changingState = false;
            }
        }

        /// <summary>
        /// 由主线程驱动。elapsed 只用于决定执行几步，不作为游戏逻辑的步长。
        /// 单次最多补算 8 帧，剩余时间保留到下次调用，不丢帧。
        /// 供服务器或离线模拟定时驱动；联机客户端使用 GetPredictionSteps 和 ConfirmFrame。
        /// </summary>
        public int Advance(TimeSpan elapsed)
        {
            if (!IsRunning || changingState || NetworkDriven)
                return 0;

            accumulatedTime += elapsed.Ticks * TickRate;
            int steps = 0;
            while (IsRunning && accumulatedTime >= TimeSpan.TicksPerSecond && steps < MaxTicksPerUpdate)
            {
                accumulatedTime -= TimeSpan.TicksPerSecond;
                TickCount++;
                steps++;

                // 服务器在 Tick 回调中组帧，并执行共享世界模拟。
                Tick?.Invoke(TickCount, FixedDeltaTime);
            }
            return steps;
        }
    }
}
