/// <summary>完整快照恢复时清理表现历史，以新快照建立显示基准。</summary>
public interface IResettableActorView
{
    void ResetPresentation();
}
