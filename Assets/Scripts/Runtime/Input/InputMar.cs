/// <summary>
/// 输入管理器，持有全局共享的输入黑板。
/// </summary>
public sealed class InputMar : Singleton<InputMar>
{
    public InputBlackboard Blackboard { get; } = new InputBlackboard();

    private InputMar()
    {
    }
}
