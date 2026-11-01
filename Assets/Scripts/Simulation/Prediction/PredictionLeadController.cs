using Zelda.Simulation.World;
#nullable enable

using System;

namespace Zelda.Simulation.Prediction
{
    /// <summary>
    /// 用输入的真实到达反馈控制预测提前量；时间由运行适配传入，不读取设备或墙上时钟。
    /// 样本相对本地时钟归一化，调高预测头后收到旧反馈不会重复增加同一份提前量。
    /// </summary>
    public sealed class PredictionLeadController
    {
        public const int SafetyMarginFrames = 2;
        private const int Capacity = 128;
        private const long SampleLifetimeTicks = 2 * TimeSpan.TicksPerSecond;
        private const long LeadDecreaseIntervalTicks = TimeSpan.TicksPerSecond / 2;
        private const long ClockCalibrationIntervalTicks = TimeSpan.TicksPerSecond;
        private const double MaxClockRateIncrease = 0.05;
        private const double MaxClockRateDecrease = 0.25;
        private const int ClockResetThresholdFrames = 8;
        private static readonly long TickDuration = TimeSpan.TicksPerSecond / RootProc.Ins.TickRate;

        private struct SentInput
        {
            public long Sequence, TargetFrame, ClockFrame, SentAtTicks;
        }

        private struct ArrivalSample
        {
            public bool Active;
            public long RequiredOffset, SentAtTicks;
        }

        private readonly SentInput[] sent = new SentInput[Capacity];
        private readonly ArrivalSample[] samples = new ArrivalSample[Capacity];
        private readonly long[] sortedOffsets = new long[Capacity];
        private long epochTicks;
        private long lastFeedbackSequence;
        private long nextDecreaseTimeTicks;
        private long decreaseSamplesAfterTicks;
        private int nextSample;
        private bool leadIncreasePending;
        private long lastPredictionTimeTicks;
        private long lastClockCalibrationTimeTicks;
        private long lastClockCalibrationFeedback;

        public bool IsInitialized { get; private set; }
        public int SampleCount { get; private set; }
        public long TargetOffsetFrames { get; private set; }
        public int JitterFrames { get; private set; }
        public long LastArrivalLeadFrames { get; private set; }
        public long FeedbackCount { get; private set; }
        public long LateInputCount { get; private set; }
        public long LastFeedbackTimeTicks { get; private set; }
        public double ClockRate { get; private set; } = 1;
        public int TargetPredictionDepth { get; private set; }

        /// <summary>新连接建立本地时钟原点及初始提前量；后续快照对齐使用 EnsureTargetAtLeast。</summary>
        public void Reset(long nowTicks, long initialTargetFrame)
        {
            if (nowTicks < 0) throw new ArgumentOutOfRangeException(nameof(nowTicks));
            if (initialTargetFrame < 0) throw new ArgumentOutOfRangeException(nameof(initialTargetFrame));
            Array.Clear(sent, 0, sent.Length);
            Array.Clear(samples, 0, samples.Length);
            epochTicks = nowTicks;
            TargetOffsetFrames = initialTargetFrame;
            lastFeedbackSequence = 0;
            nextSample = 0;
            SampleCount = JitterFrames = 0;
            LastArrivalLeadFrames = FeedbackCount = LateInputCount = LastFeedbackTimeTicks = 0;
            IsInitialized = true;
            leadIncreasePending = false;
            lastPredictionTimeTicks = nowTicks;
            lastClockCalibrationTimeTicks = nowTicks;
            lastClockCalibrationFeedback = 0;
            ClockRate = 1;
            TargetPredictionDepth = 0;
            DelayDecrease(nowTicks);
        }

        /// <summary>仅记录首次发送的新帧输入；重放不调用本方法。</summary>
        public void RecordSent(long sequence, long targetFrame, long nowTicks)
        {
            if (!IsInitialized) throw new InvalidOperationException("预测提前量尚未初始化。");
            if (sequence <= 0) throw new ArgumentOutOfRangeException(nameof(sequence));
            if (targetFrame <= 0) throw new ArgumentOutOfRangeException(nameof(targetFrame));
            sent[sequence % Capacity] = new SentInput
            {
                Sequence = sequence, TargetFrame = targetFrame,
                ClockFrame = LocalClockFrame(nowTicks), SentAtTicks = nowTicks
            };
        }

        /// <summary>到达反馈不是采用确认；迟到反馈同样参与统计，重复及无法匹配的反馈不参与。</summary>
        public bool Observe(long sequence, long targetFrame, long serverFrame, long nowTicks)
        {
            if (!IsInitialized || sequence <= lastFeedbackSequence || serverFrame < 0) return false;
            SentInput input = sent[sequence % Capacity];
            if (input.Sequence != sequence || input.TargetFrame != targetFrame || nowTicks < input.SentAtTicks)
                return false;
            long offset = serverFrame - input.ClockFrame;
            if (offset > long.MaxValue - SafetyMarginFrames) return false;

            lastFeedbackSequence = sequence;
            sent[sequence % Capacity] = default;
            LastArrivalLeadFrames = targetFrame - serverFrame;
            FeedbackCount++;
            if (LastArrivalLeadFrames <= 0) LateInputCount++;
            LastFeedbackTimeTicks = nowTicks;

            // 反馈回来时可能已经很旧；仍记录到达统计，但不给过期测量新的控制生命期。
            if (nowTicks - input.SentAtTicks >= SampleLifetimeTicks)
            {
                UpdateStatistics(nowTicks);
                return true;
            }
            samples[nextSample] = new ArrivalSample
            {
                Active = true, RequiredOffset = offset + SafetyMarginFrames, SentAtTicks = input.SentAtTicks
            };
            nextSample = (nextSample + 1) % Capacity;
            long required = UpdateStatistics(nowTicks);
            if (required > TargetOffsetFrames)
            {
                TargetOffsetFrames = required;
                leadIncreasePending = true;
                DelayDecrease(nowTicks);
            }
            else if (LastArrivalLeadFrames <= 0)
                DelayDecrease(nowTicks);
            else if (required < TargetOffsetFrames && nowTicks >= nextDecreaseTimeTicks
                && input.SentAtTicks >= decreaseSamplesAfterTicks)
            {
                // 消除多余偏移的50%；分半求均值，避免大帧号相加或求差溢出。
                long halves = TargetOffsetFrames / 2 + required / 2;
                long remainders = TargetOffsetFrames % 2 + required % 2;
                TargetOffsetFrames = halves + (remainders < 0 ? -1 : remainders / 2);
                DelayDecrease(nowTicks);
            }
            return true;
        }

        /// <summary>由本地经过时间计算目标位置；只读统计过期不主动降低提前量，目标受未确认预测窗口硬上限约束。</summary>
        public long GetTargetFrame(long nowTicks, long confirmedFrame)
        {
            if (!IsInitialized) return confirmedFrame;
            UpdateStatistics(nowTicks);
            long localFrame = LocalClockFrame(nowTicks);
            long upper = confirmedFrame > long.MaxValue - ClientPrediction.MaxPredictionFrames
                ? long.MaxValue : confirmedFrame + ClientPrediction.MaxPredictionFrames;
            // 在加法之前比较，外部帧号接近整数上界时也不会溢出绕回。
            if (TargetOffsetFrames >= upper - localFrame) return upper;
            if (TargetOffsetFrames <= confirmedFrame - localFrame) return confirmedFrame;
            return localFrame + TargetOffsetFrames;
        }

        /// <summary>快照或权威越过预测头时，只向前重建基准，保留真实发送记录和近期网络样本。</summary>
        public void EnsureTargetAtLeast(long nowTicks, long targetFrame)
        {
            if (!IsInitialized)
            {
                Reset(nowTicks, targetFrame);
                return;
            }
            long required = targetFrame - LocalClockFrame(nowTicks);
            if (required <= TargetOffsetFrames) return;
            TargetOffsetFrames = required;
            leadIncreasePending = true;
            DelayDecrease(nowTicks);
        }

        /// <summary>快照或向前对齐后重建计时预算，保留到达样本和已经发送的输入身份。</summary>
        public void ResetClock(RootProc clock, long nowTicks, long predictedFrame, long confirmedFrame)
        {
            long target = GetTargetFrame(nowTicks, confirmedFrame);
            TargetPredictionDepth = (int)(target - confirmedFrame);
            int initialSteps = (int)System.Math.Max(0, target - predictedFrame);
            clock.ResetClock(predictedFrame, networkDriven: true, predictionSteps: initialSteps);
            lastPredictionTimeTicks = nowTicks;
            lastClockCalibrationTimeTicks = nowTicks;
            lastClockCalibrationFeedback = FeedbackCount;
            ClockRate = 1;
            leadIncreasePending = false;
        }

        /// <summary>统一决定快增、校准和追赶，再由 RootProc 消费计时预算；不执行世界模拟或发送输入。</summary>
        public int GetPredictionSteps(RootProc clock, long nowTicks, long predictedFrame, long confirmedFrame,
            bool canPredict = true)
        {
            TimeSpan elapsed = TimeSpan.FromTicks(System.Math.Max(0, nowTicks - lastPredictionTimeTicks));
            lastPredictionTimeTicks = nowTicks;
            int availableFrames = canPredict
                ? ClientPrediction.MaxPredictionFrames - (int)(predictedFrame - confirmedFrame) : 0;
            long target = GetTargetFrame(nowTicks, confirmedFrame);
            TargetPredictionDepth = (int)(target - confirmedFrame);
            if (availableFrames > 0 && leadIncreasePending)
            {
                if (target > predictedFrame)
                {
                    ResetClock(clock, nowTicks, predictedFrame, confirmedFrame);
                    elapsed = TimeSpan.Zero;
                }
                leadIncreasePending = false;
            }
            if (availableFrames > 0 && nowTicks - lastClockCalibrationTimeTicks >= ClockCalibrationIntervalTicks)
            {
                double expectedLocalFrame = predictedFrame + elapsed.TotalSeconds * clock.TickRate * ClockRate;
                lastClockCalibrationTimeTicks = nowTicks;
                ClockRate = 1;
                if (SampleCount > 0 && FeedbackCount > lastClockCalibrationFeedback)
                {
                    double error = target - expectedLocalFrame;
                    if (error >= ClockResetThresholdFrames)
                    {
                        ResetClock(clock, nowTicks, predictedFrame, confirmedFrame);
                        elapsed = TimeSpan.Zero;
                    }
                    else if (System.Math.Abs(error) > 1)
                        // 将死区外的误差换算为一秒内需要增减的Tick比例；超前时允许更快收敛。
                        ClockRate += System.Math.Max(-MaxClockRateDecrease,
                            System.Math.Min(MaxClockRateIncrease, (error - System.Math.Sign(error)) / clock.TickRate));
                    lastClockCalibrationFeedback = FeedbackCount;
                }
            }
            return clock.GetPredictionSteps(elapsed, availableFrames, ClockRate);
        }

        private long LocalClockFrame(long nowTicks) => nowTicks <= epochTicks ? 0 : (nowTicks - epochTicks) / TickDuration;

        private void DelayDecrease(long nowTicks)
        {
            nextDecreaseTimeTicks = nowTicks > long.MaxValue - LeadDecreaseIntervalTicks
                ? long.MaxValue : nowTicks + LeadDecreaseIntervalTicks;
            // 减小后必须等到新的发送样本；不能让调参之前积压的反馈继续推动慢减。
            decreaseSamplesAfterTicks = nowTicks;
        }

        private long UpdateStatistics(long nowTicks)
        {
            int count = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                if (!samples[i].Active) continue;
                if (nowTicks - samples[i].SentAtTicks >= SampleLifetimeTicks)
                {
                    samples[i].Active = false;
                    continue;
                }
                sortedOffsets[count++] = samples[i].RequiredOffset;
            }
            SampleCount = count;
            if (count == 0)
            {
                JitterFrames = 0;
                return TargetOffsetFrames;
            }
            Array.Sort(sortedOffsets, 0, count);
            long percentile = sortedOffsets[(count * 99 + 99) / 100 - 1];
            long median = sortedOffsets[(count + 1) / 2 - 1];
            JitterFrames = median < percentile - int.MaxValue ? int.MaxValue : (int)(percentile - median);
            return percentile;
        }
    }
}
