#nullable enable

using System.Collections.Generic;
using System.Linq;
using Zelda.Simulation.Math;

namespace Zelda.Simulation.Actors
{
    /// <summary>负责管理 BaseProc 对象及其调度；管理器本身不继承 BaseProc。</summary>
    public sealed class BaseProcMgr : Singleton<BaseProcMgr>
    {
        private readonly SortedDictionary<long, BaseProc> objects = new SortedDictionary<long, BaseProc>();
        private readonly List<long> updateOrder = new List<long>();

        public IEnumerable<BaseProc> Objects => objects.Values;
        public int Count => objects.Count;
        public long LastId { get; private set; }

        private BaseProcMgr()
        {
        }

        /// <summary>接收已构造、已装配的对象；初始化成功后才分配编号和登记。</summary>
        public T Create<T>(T instance, long id = 0) where T : BaseProc
        {
            instance.Init();
            if (id == 0) id = AllocateId();
            objects.Add(id, instance);
            instance.Id = id;
            LastId = System.Math.Max(LastId, id);
            return instance;
        }

        /// <summary>为创建命令预留编号，业务层不自行推算下一个编号。</summary>
        public long AllocateId() => checked(++LastId);

        /// <summary>按编号更新帧开始时已有的对象；新增对象下一帧更新，已销毁对象跳过。</summary>
        public void Simulate(long frame, Fix64 deltaTime)
        {
            updateOrder.Clear();
            updateOrder.AddRange(objects.Keys);
            foreach (long id in updateOrder)
                if (objects.TryGetValue(id, out BaseProc? instance))
                    instance.Simulate(frame, deltaTime);
        }

        public void Destroy(long id)
        {
            if (!objects.Remove(id, out var instance)) return;
            try { instance.Destroy(); }
            finally { instance.Removed?.Invoke(); }
        }

        /// <summary>房间退出时统一销毁全部对象，再恢复编号序列。</summary>
        public void Clear(long restoredLastId = 0)
        {
            foreach (long id in objects.Keys.Reverse().ToArray()) Destroy(id);
            RestoreLastId(restoredLastId);
        }

        /// <summary>恢复快照的编号序列，同时保留仍存活对象已经占用的编号。</summary>
        public void RestoreLastId(long restoredLastId) =>
            LastId = System.Math.Max(restoredLastId, objects.Keys.LastOrDefault());

        /// <summary>按编号查找；不存在时返回 false，instance 为 null。</summary>
        public bool TryGet(long id, out BaseProc? instance) => objects.TryGetValue(id, out instance);
    }
}
