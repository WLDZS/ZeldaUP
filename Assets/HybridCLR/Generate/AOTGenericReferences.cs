using System.Collections.Generic;
public class AOTGenericReferences : UnityEngine.MonoBehaviour
{

    // {{ AOT assemblies
    public static readonly IReadOnlyList<string> PatchedAOTAssemblyList = new List<string>
    {
        "DOTween.dll",
        "MagicaClothV2.dll",
        "Newtonsoft.Json.dll",
        "System.Core.dll",
        "System.dll",
        "UniTask.dll",
        "Unity.Collections.dll",
        "Unity.InputSystem.dll",
        "UnityEngine.CoreModule.dll",
        "UnityEngine.JSONSerializeModule.dll",
        "YooAsset.dll",
        "mscorlib.dll",
    };
    // }}

    // {{ constraint implement type
    // }} 

    // {{ AOT generic types
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.ClientBootstrap.<>c__DisplayClass63_0.<<ReturnToRoomAsync>g__LeaveAsync|0>d>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.ClientBootstrap.<EnterBattleAsync>d__56>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.ClientBootstrap.<GetBattleAdmissionAsync>d__57,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.ClientBootstrap.<InitializeAsync>d__47>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.ClientBootstrap.<LoadSceneAsync>d__64>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.ClientBootstrap.<NavigateAsync>d__54>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.ClientBootstrap.<ReturnToRoomAsync>d__63>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.ClientBootstrap.<StartAsync>d__46>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.ClientBootstrap.<WaitForBattleStartAsync>d__58>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.ClientBootstrap.<WatchBattleAsync>d__62>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.ClientRooms.<>c__DisplayClass35_0.<<CreateAsync>b__0>d>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.ClientRooms.<>c__DisplayClass36_0.<<JoinAsync>b__0>d>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.ClientRooms.<>c__DisplayClass37_0.<<ReadyAsync>b__0>d>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.ClientRooms.<>c__DisplayClass38_0.<<LeaveAsync>b__0>d>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.ClientRooms.<BattleOperationAsync>d__45>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.ClientRooms.<FetchAsync>d__48>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.ClientRooms.<OperateAsync>d__44>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.ClientRooms.<PollAsync>d__47>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.ClientRooms.<ReadLatestAsync>d__46>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.ClientRooms.<RestoreAsync>d__42>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.LobbyClient.<CreateRoomAsync>d__29,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.LobbyClient.<GetBattleJoinInfoAsync>d__36,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.LobbyClient.<GetMeAsync>d__13,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.LobbyClient.<GetMyRoomAsync>d__27,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.LobbyClient.<GetRoomAsync>d__28,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.LobbyClient.<JoinRoomAsync>d__30,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.LobbyClient.<LeaveRoomAsync>d__31>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.LobbyClient.<ListRoomsAsync>d__26,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.LobbyClient.<LoginAsync>d__12,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.LobbyClient.<LogoutAsync>d__14>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.LobbyClient.<RegisterAsync>d__11,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.LobbyClient.<ReturnFromBattleAsync>d__32>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.LobbyClient.<SendAsync>d__15,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.LobbyClient.<SetReadyAsync>d__33,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.LobbyClient.<StartRoomAsync>d__34,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.LobbyClient.<StopRoomAsync>d__35>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.LobbyView.<LogoutAsync>d__27>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.LoginView.<<OpenRegistration>b__31_0>d>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.LoginView.<>c__DisplayClass34_0.<<SubmitRegistration>b__0>d>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.LoginView.<>c__DisplayClass35_0.<<Submit>b__1>d>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask.<>c<Zelda.Client.LoginView.<ExecuteAsync>d__36>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.ClientBootstrap.<>c__DisplayClass63_0.<<ReturnToRoomAsync>g__LeaveAsync|0>d>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.ClientBootstrap.<EnterBattleAsync>d__56>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.ClientBootstrap.<GetBattleAdmissionAsync>d__57,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.ClientBootstrap.<InitializeAsync>d__47>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.ClientBootstrap.<LoadSceneAsync>d__64>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.ClientBootstrap.<NavigateAsync>d__54>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.ClientBootstrap.<ReturnToRoomAsync>d__63>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.ClientBootstrap.<StartAsync>d__46>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.ClientBootstrap.<WaitForBattleStartAsync>d__58>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.ClientBootstrap.<WatchBattleAsync>d__62>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.ClientRooms.<>c__DisplayClass35_0.<<CreateAsync>b__0>d>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.ClientRooms.<>c__DisplayClass36_0.<<JoinAsync>b__0>d>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.ClientRooms.<>c__DisplayClass37_0.<<ReadyAsync>b__0>d>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.ClientRooms.<>c__DisplayClass38_0.<<LeaveAsync>b__0>d>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.ClientRooms.<BattleOperationAsync>d__45>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.ClientRooms.<FetchAsync>d__48>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.ClientRooms.<OperateAsync>d__44>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.ClientRooms.<PollAsync>d__47>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.ClientRooms.<ReadLatestAsync>d__46>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.ClientRooms.<RestoreAsync>d__42>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.LobbyClient.<CreateRoomAsync>d__29,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.LobbyClient.<GetBattleJoinInfoAsync>d__36,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.LobbyClient.<GetMeAsync>d__13,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.LobbyClient.<GetMyRoomAsync>d__27,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.LobbyClient.<GetRoomAsync>d__28,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.LobbyClient.<JoinRoomAsync>d__30,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.LobbyClient.<LeaveRoomAsync>d__31>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.LobbyClient.<ListRoomsAsync>d__26,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.LobbyClient.<LoginAsync>d__12,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.LobbyClient.<LogoutAsync>d__14>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.LobbyClient.<RegisterAsync>d__11,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.LobbyClient.<ReturnFromBattleAsync>d__32>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.LobbyClient.<SendAsync>d__15,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.LobbyClient.<SetReadyAsync>d__33,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.LobbyClient.<StartRoomAsync>d__34,object>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.LobbyClient.<StopRoomAsync>d__35>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.LobbyView.<LogoutAsync>d__27>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.LoginView.<<OpenRegistration>b__31_0>d>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.LoginView.<>c__DisplayClass34_0.<<SubmitRegistration>b__0>d>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.LoginView.<>c__DisplayClass35_0.<<Submit>b__1>d>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTask<Zelda.Client.LoginView.<ExecuteAsync>d__36>
    // Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>
    // Cysharp.Threading.Tasks.CompilerServices.IStateMachineRunnerPromise<object>
    // Cysharp.Threading.Tasks.ITaskPoolNode<object>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // Cysharp.Threading.Tasks.IUniTaskSource<System.ValueTuple<byte,object>>
    // Cysharp.Threading.Tasks.IUniTaskSource<object>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<System.ValueTuple<byte,object>>
    // Cysharp.Threading.Tasks.UniTask.Awaiter<object>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<System.ValueTuple<byte,object>>
    // Cysharp.Threading.Tasks.UniTask.IsCanceledSource<object>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<System.ValueTuple<byte,object>>
    // Cysharp.Threading.Tasks.UniTask.MemoizeSource<object>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // Cysharp.Threading.Tasks.UniTask<System.ValueTuple<byte,object>>
    // Cysharp.Threading.Tasks.UniTask<object>
    // Cysharp.Threading.Tasks.UniTaskCompletionSourceCore<Cysharp.Threading.Tasks.AsyncUnit>
    // Cysharp.Threading.Tasks.UniTaskCompletionSourceCore<object>
    // MagicaCloth2.ExNativeArray<Unity.Mathematics.float3>
    // MagicaCloth2.ExSimpleNativeArray.SerializationData<Unity.Mathematics.float3>
    // MagicaCloth2.ExSimpleNativeArray.SerializationData<int>
    // MagicaCloth2.ExSimpleNativeArray<Unity.Mathematics.float3>
    // MagicaCloth2.ExSimpleNativeArray<int>
    // System.Action<BattleRoyaleEffects.ProjectileSample>
    // System.Action<MagicaCloth2.DataChunk>
    // System.Action<RibbonTrail.SamplePoint>
    // System.Action<System.ArraySegment<byte>,byte>
    // System.Action<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>
    // System.Action<System.Collections.Generic.KeyValuePair<SkillCueId,object>>
    // System.Action<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Action<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Action<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Action<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Action<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Action<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Action<System.ValueTuple<object,float>>
    // System.Action<System.ValueTuple<object,int,int,UnityEngine.Color,byte,UnityEngine.Color,byte>>
    // System.Action<System.ValueTuple<object,long,long,Zelda.Simulation.Math.Fix64>>
    // System.Action<System.ValueTuple<object,long,uint,Zelda.Simulation.Math.LocalPose,byte,long,long>>
    // System.Action<System.ValueTuple<object,object>>
    // System.Action<UnityEngine.Color>
    // System.Action<UnityEngine.EventSystems.RaycastResult>
    // System.Action<UnityEngine.PhysicsScene,Unity.Collections.NativeArray<UnityEngine.ModifiableContactPair>>
    // System.Action<UnityEngine.Rendering.ScriptableRenderContext,object>
    // System.Action<UnityEngine.Vector2>
    // System.Action<UnityEngine.Vector3>
    // System.Action<Zelda.Simulation.Commands.HitResult>
    // System.Action<Zelda.Simulation.Commands.PlayerMove>
    // System.Action<Zelda.Simulation.Commands.WorldDamageResult>
    // System.Action<Zelda.Simulation.Events.ActorCreated>
    // System.Action<Zelda.Simulation.Events.ActorRemoved>
    // System.Action<Zelda.Simulation.Events.SimulationStarted>
    // System.Action<Zelda.Simulation.Events.SimulationStarting>
    // System.Action<Zelda.Simulation.Events.SimulationStopped>
    // System.Action<Zelda.Simulation.Math.FixVector3>
    // System.Action<Zelda.Simulation.Physics.ColliderData>
    // System.Action<Zelda.Simulation.Physics.PhysicsBox>
    // System.Action<Zelda.Simulation.Skills.SkillCue>
    // System.Action<Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Action<byte,object>
    // System.Action<int,int>
    // System.Action<int>
    // System.Action<long,Zelda.Simulation.Math.Fix64>
    // System.Action<long>
    // System.Action<object,Zelda.Simulation.Snapshots.SnapshotHash>
    // System.Action<object,int>
    // System.Action<object,object>
    // System.Action<object>
    // System.ArraySegment.Enumerator<Unity.Mathematics.float3>
    // System.ArraySegment.Enumerator<UnityEngine.ModifiableContactPair>
    // System.ArraySegment.Enumerator<Zelda.Simulation.Math.Fix64>
    // System.ArraySegment.Enumerator<byte>
    // System.ArraySegment.Enumerator<int>
    // System.ArraySegment<Unity.Mathematics.float3>
    // System.ArraySegment<UnityEngine.ModifiableContactPair>
    // System.ArraySegment<Zelda.Simulation.Math.Fix64>
    // System.ArraySegment<byte>
    // System.ArraySegment<int>
    // System.ByReference<Unity.Mathematics.float3>
    // System.ByReference<UnityEngine.ModifiableContactPair>
    // System.ByReference<Zelda.Simulation.Math.Fix64>
    // System.ByReference<byte>
    // System.ByReference<int>
    // System.Collections.Generic.ArraySortHelper<BattleRoyaleEffects.ProjectileSample>
    // System.Collections.Generic.ArraySortHelper<MagicaCloth2.DataChunk>
    // System.Collections.Generic.ArraySortHelper<RibbonTrail.SamplePoint>
    // System.Collections.Generic.ArraySortHelper<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>
    // System.Collections.Generic.ArraySortHelper<System.Collections.Generic.KeyValuePair<SkillCueId,object>>
    // System.Collections.Generic.ArraySortHelper<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.ArraySortHelper<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.ArraySortHelper<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.ArraySortHelper<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.ArraySortHelper<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.ArraySortHelper<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.ArraySortHelper<System.ValueTuple<object,float>>
    // System.Collections.Generic.ArraySortHelper<System.ValueTuple<object,int,int,UnityEngine.Color,byte,UnityEngine.Color,byte>>
    // System.Collections.Generic.ArraySortHelper<System.ValueTuple<object,long,long,Zelda.Simulation.Math.Fix64>>
    // System.Collections.Generic.ArraySortHelper<System.ValueTuple<object,long,uint,Zelda.Simulation.Math.LocalPose,byte,long,long>>
    // System.Collections.Generic.ArraySortHelper<System.ValueTuple<object,object>>
    // System.Collections.Generic.ArraySortHelper<UnityEngine.Color>
    // System.Collections.Generic.ArraySortHelper<UnityEngine.EventSystems.RaycastResult>
    // System.Collections.Generic.ArraySortHelper<UnityEngine.Vector2>
    // System.Collections.Generic.ArraySortHelper<UnityEngine.Vector3>
    // System.Collections.Generic.ArraySortHelper<Zelda.Simulation.Commands.HitResult>
    // System.Collections.Generic.ArraySortHelper<Zelda.Simulation.Commands.PlayerMove>
    // System.Collections.Generic.ArraySortHelper<Zelda.Simulation.Commands.WorldDamageResult>
    // System.Collections.Generic.ArraySortHelper<Zelda.Simulation.Math.FixVector3>
    // System.Collections.Generic.ArraySortHelper<Zelda.Simulation.Physics.ColliderData>
    // System.Collections.Generic.ArraySortHelper<Zelda.Simulation.Physics.PhysicsBox>
    // System.Collections.Generic.ArraySortHelper<Zelda.Simulation.Skills.SkillCue>
    // System.Collections.Generic.ArraySortHelper<Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Collections.Generic.ArraySortHelper<int>
    // System.Collections.Generic.ArraySortHelper<long>
    // System.Collections.Generic.ArraySortHelper<object>
    // System.Collections.Generic.Comparer<BattleRoyaleEffects.ProjectileSample>
    // System.Collections.Generic.Comparer<MagicaCloth2.DataChunk>
    // System.Collections.Generic.Comparer<RibbonTrail.SamplePoint>
    // System.Collections.Generic.Comparer<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>
    // System.Collections.Generic.Comparer<System.Collections.Generic.KeyValuePair<SkillCueId,object>>
    // System.Collections.Generic.Comparer<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.Comparer<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.Comparer<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.Comparer<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.Comparer<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Collections.Generic.Comparer<System.ValueTuple<byte,object>>
    // System.Collections.Generic.Comparer<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.Comparer<System.ValueTuple<object,float>>
    // System.Collections.Generic.Comparer<System.ValueTuple<object,int,int,UnityEngine.Color,byte,UnityEngine.Color,byte>>
    // System.Collections.Generic.Comparer<System.ValueTuple<object,long,long,Zelda.Simulation.Math.Fix64>>
    // System.Collections.Generic.Comparer<System.ValueTuple<object,long,uint,Zelda.Simulation.Math.LocalPose,byte,long,long>>
    // System.Collections.Generic.Comparer<System.ValueTuple<object,object>>
    // System.Collections.Generic.Comparer<UnityEngine.Color>
    // System.Collections.Generic.Comparer<UnityEngine.EntityId>
    // System.Collections.Generic.Comparer<UnityEngine.EventSystems.RaycastResult>
    // System.Collections.Generic.Comparer<UnityEngine.Vector2>
    // System.Collections.Generic.Comparer<UnityEngine.Vector3>
    // System.Collections.Generic.Comparer<Zelda.Simulation.Commands.HitResult>
    // System.Collections.Generic.Comparer<Zelda.Simulation.Commands.PlayerMove>
    // System.Collections.Generic.Comparer<Zelda.Simulation.Commands.WorldDamageResult>
    // System.Collections.Generic.Comparer<Zelda.Simulation.Math.Fix64>
    // System.Collections.Generic.Comparer<Zelda.Simulation.Math.FixVector3>
    // System.Collections.Generic.Comparer<Zelda.Simulation.Math.LocalPose>
    // System.Collections.Generic.Comparer<Zelda.Simulation.Physics.ColliderData>
    // System.Collections.Generic.Comparer<Zelda.Simulation.Physics.PhysicsBox>
    // System.Collections.Generic.Comparer<Zelda.Simulation.Physics.ShapeContact>
    // System.Collections.Generic.Comparer<Zelda.Simulation.Skills.SkillCue>
    // System.Collections.Generic.Comparer<Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Collections.Generic.Comparer<byte>
    // System.Collections.Generic.Comparer<double>
    // System.Collections.Generic.Comparer<float>
    // System.Collections.Generic.Comparer<int>
    // System.Collections.Generic.Comparer<long>
    // System.Collections.Generic.Comparer<object>
    // System.Collections.Generic.Comparer<uint>
    // System.Collections.Generic.ComparisonComparer<BattleRoyaleEffects.ProjectileSample>
    // System.Collections.Generic.ComparisonComparer<MagicaCloth2.DataChunk>
    // System.Collections.Generic.ComparisonComparer<RibbonTrail.SamplePoint>
    // System.Collections.Generic.ComparisonComparer<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>
    // System.Collections.Generic.ComparisonComparer<System.Collections.Generic.KeyValuePair<SkillCueId,object>>
    // System.Collections.Generic.ComparisonComparer<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.ComparisonComparer<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.ComparisonComparer<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.ComparisonComparer<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.ComparisonComparer<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.ComparisonComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Collections.Generic.ComparisonComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Collections.Generic.ComparisonComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Collections.Generic.ComparisonComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Collections.Generic.ComparisonComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Collections.Generic.ComparisonComparer<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Collections.Generic.ComparisonComparer<System.ValueTuple<byte,object>>
    // System.Collections.Generic.ComparisonComparer<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.ComparisonComparer<System.ValueTuple<object,float>>
    // System.Collections.Generic.ComparisonComparer<System.ValueTuple<object,int,int,UnityEngine.Color,byte,UnityEngine.Color,byte>>
    // System.Collections.Generic.ComparisonComparer<System.ValueTuple<object,long,long,Zelda.Simulation.Math.Fix64>>
    // System.Collections.Generic.ComparisonComparer<System.ValueTuple<object,long,uint,Zelda.Simulation.Math.LocalPose,byte,long,long>>
    // System.Collections.Generic.ComparisonComparer<System.ValueTuple<object,object>>
    // System.Collections.Generic.ComparisonComparer<UnityEngine.Color>
    // System.Collections.Generic.ComparisonComparer<UnityEngine.EntityId>
    // System.Collections.Generic.ComparisonComparer<UnityEngine.EventSystems.RaycastResult>
    // System.Collections.Generic.ComparisonComparer<UnityEngine.Vector2>
    // System.Collections.Generic.ComparisonComparer<UnityEngine.Vector3>
    // System.Collections.Generic.ComparisonComparer<Zelda.Simulation.Commands.HitResult>
    // System.Collections.Generic.ComparisonComparer<Zelda.Simulation.Commands.PlayerMove>
    // System.Collections.Generic.ComparisonComparer<Zelda.Simulation.Commands.WorldDamageResult>
    // System.Collections.Generic.ComparisonComparer<Zelda.Simulation.Math.Fix64>
    // System.Collections.Generic.ComparisonComparer<Zelda.Simulation.Math.FixVector3>
    // System.Collections.Generic.ComparisonComparer<Zelda.Simulation.Math.LocalPose>
    // System.Collections.Generic.ComparisonComparer<Zelda.Simulation.Physics.ColliderData>
    // System.Collections.Generic.ComparisonComparer<Zelda.Simulation.Physics.PhysicsBox>
    // System.Collections.Generic.ComparisonComparer<Zelda.Simulation.Physics.ShapeContact>
    // System.Collections.Generic.ComparisonComparer<Zelda.Simulation.Skills.SkillCue>
    // System.Collections.Generic.ComparisonComparer<Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Collections.Generic.ComparisonComparer<byte>
    // System.Collections.Generic.ComparisonComparer<double>
    // System.Collections.Generic.ComparisonComparer<float>
    // System.Collections.Generic.ComparisonComparer<int>
    // System.Collections.Generic.ComparisonComparer<long>
    // System.Collections.Generic.ComparisonComparer<object>
    // System.Collections.Generic.ComparisonComparer<uint>
    // System.Collections.Generic.Dictionary.Enumerator<SkillCueId,System.ValueTuple<object,long,long>>
    // System.Collections.Generic.Dictionary.Enumerator<SkillCueId,Zelda.Simulation.Skills.SkillCue>
    // System.Collections.Generic.Dictionary.Enumerator<SkillCueId,object>
    // System.Collections.Generic.Dictionary.Enumerator<System.ValueTuple<UnityEngine.EntityId,UnityEngine.EntityId>,GroundWeaponDropDemo.MaterialPair>
    // System.Collections.Generic.Dictionary.Enumerator<System.ValueTuple<object,object,int>,object>
    // System.Collections.Generic.Dictionary.Enumerator<System.ValueTuple<object,object,object>,object>
    // System.Collections.Generic.Dictionary.Enumerator<UnityEngine.EntityId,UnityEngine.EntityId>
    // System.Collections.Generic.Dictionary.Enumerator<UnityEngine.EntityId,int>
    // System.Collections.Generic.Dictionary.Enumerator<int,System.ValueTuple<object,object>>
    // System.Collections.Generic.Dictionary.Enumerator<int,UnityEngine.RenderInstancedDataLayout>
    // System.Collections.Generic.Dictionary.Enumerator<int,object>
    // System.Collections.Generic.Dictionary.Enumerator<long,ConfirmedInventory>
    // System.Collections.Generic.Dictionary.Enumerator<long,System.ValueTuple<object,object>>
    // System.Collections.Generic.Dictionary.Enumerator<long,Zelda.Simulation.Math.Fix64>
    // System.Collections.Generic.Dictionary.Enumerator<long,Zelda.Simulation.Math.LocalPose>
    // System.Collections.Generic.Dictionary.Enumerator<long,object>
    // System.Collections.Generic.Dictionary.Enumerator<object,CharacterAnimSet.SkillAnimationBinding>
    // System.Collections.Generic.Dictionary.Enumerator<object,Zelda.Simulation.Physics.Shape>
    // System.Collections.Generic.Dictionary.Enumerator<object,byte>
    // System.Collections.Generic.Dictionary.Enumerator<object,object>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<SkillCueId,System.ValueTuple<object,long,long>>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<SkillCueId,Zelda.Simulation.Skills.SkillCue>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<SkillCueId,object>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<System.ValueTuple<UnityEngine.EntityId,UnityEngine.EntityId>,GroundWeaponDropDemo.MaterialPair>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<System.ValueTuple<object,object,int>,object>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<System.ValueTuple<object,object,object>,object>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<UnityEngine.EntityId,UnityEngine.EntityId>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<UnityEngine.EntityId,int>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<int,System.ValueTuple<object,object>>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<int,UnityEngine.RenderInstancedDataLayout>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<int,object>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<long,ConfirmedInventory>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<long,System.ValueTuple<object,object>>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<long,Zelda.Simulation.Math.Fix64>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<long,Zelda.Simulation.Math.LocalPose>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<long,object>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<object,CharacterAnimSet.SkillAnimationBinding>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<object,Zelda.Simulation.Physics.Shape>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<object,byte>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<object,object>
    // System.Collections.Generic.Dictionary.KeyCollection<SkillCueId,System.ValueTuple<object,long,long>>
    // System.Collections.Generic.Dictionary.KeyCollection<SkillCueId,Zelda.Simulation.Skills.SkillCue>
    // System.Collections.Generic.Dictionary.KeyCollection<SkillCueId,object>
    // System.Collections.Generic.Dictionary.KeyCollection<System.ValueTuple<UnityEngine.EntityId,UnityEngine.EntityId>,GroundWeaponDropDemo.MaterialPair>
    // System.Collections.Generic.Dictionary.KeyCollection<System.ValueTuple<object,object,int>,object>
    // System.Collections.Generic.Dictionary.KeyCollection<System.ValueTuple<object,object,object>,object>
    // System.Collections.Generic.Dictionary.KeyCollection<UnityEngine.EntityId,UnityEngine.EntityId>
    // System.Collections.Generic.Dictionary.KeyCollection<UnityEngine.EntityId,int>
    // System.Collections.Generic.Dictionary.KeyCollection<int,System.ValueTuple<object,object>>
    // System.Collections.Generic.Dictionary.KeyCollection<int,UnityEngine.RenderInstancedDataLayout>
    // System.Collections.Generic.Dictionary.KeyCollection<int,object>
    // System.Collections.Generic.Dictionary.KeyCollection<long,ConfirmedInventory>
    // System.Collections.Generic.Dictionary.KeyCollection<long,System.ValueTuple<object,object>>
    // System.Collections.Generic.Dictionary.KeyCollection<long,Zelda.Simulation.Math.Fix64>
    // System.Collections.Generic.Dictionary.KeyCollection<long,Zelda.Simulation.Math.LocalPose>
    // System.Collections.Generic.Dictionary.KeyCollection<long,object>
    // System.Collections.Generic.Dictionary.KeyCollection<object,CharacterAnimSet.SkillAnimationBinding>
    // System.Collections.Generic.Dictionary.KeyCollection<object,Zelda.Simulation.Physics.Shape>
    // System.Collections.Generic.Dictionary.KeyCollection<object,byte>
    // System.Collections.Generic.Dictionary.KeyCollection<object,object>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<SkillCueId,System.ValueTuple<object,long,long>>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<SkillCueId,Zelda.Simulation.Skills.SkillCue>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<SkillCueId,object>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<System.ValueTuple<UnityEngine.EntityId,UnityEngine.EntityId>,GroundWeaponDropDemo.MaterialPair>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<System.ValueTuple<object,object,int>,object>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<System.ValueTuple<object,object,object>,object>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<UnityEngine.EntityId,UnityEngine.EntityId>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<UnityEngine.EntityId,int>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<int,System.ValueTuple<object,object>>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<int,UnityEngine.RenderInstancedDataLayout>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<int,object>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<long,ConfirmedInventory>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<long,System.ValueTuple<object,object>>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<long,Zelda.Simulation.Math.Fix64>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<long,Zelda.Simulation.Math.LocalPose>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<long,object>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<object,CharacterAnimSet.SkillAnimationBinding>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<object,Zelda.Simulation.Physics.Shape>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<object,byte>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<object,object>
    // System.Collections.Generic.Dictionary.ValueCollection<SkillCueId,System.ValueTuple<object,long,long>>
    // System.Collections.Generic.Dictionary.ValueCollection<SkillCueId,Zelda.Simulation.Skills.SkillCue>
    // System.Collections.Generic.Dictionary.ValueCollection<SkillCueId,object>
    // System.Collections.Generic.Dictionary.ValueCollection<System.ValueTuple<UnityEngine.EntityId,UnityEngine.EntityId>,GroundWeaponDropDemo.MaterialPair>
    // System.Collections.Generic.Dictionary.ValueCollection<System.ValueTuple<object,object,int>,object>
    // System.Collections.Generic.Dictionary.ValueCollection<System.ValueTuple<object,object,object>,object>
    // System.Collections.Generic.Dictionary.ValueCollection<UnityEngine.EntityId,UnityEngine.EntityId>
    // System.Collections.Generic.Dictionary.ValueCollection<UnityEngine.EntityId,int>
    // System.Collections.Generic.Dictionary.ValueCollection<int,System.ValueTuple<object,object>>
    // System.Collections.Generic.Dictionary.ValueCollection<int,UnityEngine.RenderInstancedDataLayout>
    // System.Collections.Generic.Dictionary.ValueCollection<int,object>
    // System.Collections.Generic.Dictionary.ValueCollection<long,ConfirmedInventory>
    // System.Collections.Generic.Dictionary.ValueCollection<long,System.ValueTuple<object,object>>
    // System.Collections.Generic.Dictionary.ValueCollection<long,Zelda.Simulation.Math.Fix64>
    // System.Collections.Generic.Dictionary.ValueCollection<long,Zelda.Simulation.Math.LocalPose>
    // System.Collections.Generic.Dictionary.ValueCollection<long,object>
    // System.Collections.Generic.Dictionary.ValueCollection<object,CharacterAnimSet.SkillAnimationBinding>
    // System.Collections.Generic.Dictionary.ValueCollection<object,Zelda.Simulation.Physics.Shape>
    // System.Collections.Generic.Dictionary.ValueCollection<object,byte>
    // System.Collections.Generic.Dictionary.ValueCollection<object,object>
    // System.Collections.Generic.Dictionary<SkillCueId,System.ValueTuple<object,long,long>>
    // System.Collections.Generic.Dictionary<SkillCueId,Zelda.Simulation.Skills.SkillCue>
    // System.Collections.Generic.Dictionary<SkillCueId,object>
    // System.Collections.Generic.Dictionary<System.ValueTuple<UnityEngine.EntityId,UnityEngine.EntityId>,GroundWeaponDropDemo.MaterialPair>
    // System.Collections.Generic.Dictionary<System.ValueTuple<object,object,int>,object>
    // System.Collections.Generic.Dictionary<System.ValueTuple<object,object,object>,object>
    // System.Collections.Generic.Dictionary<UnityEngine.EntityId,UnityEngine.EntityId>
    // System.Collections.Generic.Dictionary<UnityEngine.EntityId,int>
    // System.Collections.Generic.Dictionary<int,System.ValueTuple<object,object>>
    // System.Collections.Generic.Dictionary<int,UnityEngine.RenderInstancedDataLayout>
    // System.Collections.Generic.Dictionary<int,object>
    // System.Collections.Generic.Dictionary<long,ConfirmedInventory>
    // System.Collections.Generic.Dictionary<long,System.ValueTuple<object,object>>
    // System.Collections.Generic.Dictionary<long,Zelda.Simulation.Math.Fix64>
    // System.Collections.Generic.Dictionary<long,Zelda.Simulation.Math.LocalPose>
    // System.Collections.Generic.Dictionary<long,object>
    // System.Collections.Generic.Dictionary<object,CharacterAnimSet.SkillAnimationBinding>
    // System.Collections.Generic.Dictionary<object,Zelda.Simulation.Physics.Shape>
    // System.Collections.Generic.Dictionary<object,byte>
    // System.Collections.Generic.Dictionary<object,object>
    // System.Collections.Generic.EqualityComparer<CharacterAnimSet.SkillAnimationBinding>
    // System.Collections.Generic.EqualityComparer<ConfirmedInventory>
    // System.Collections.Generic.EqualityComparer<GroundWeaponDropDemo.MaterialPair>
    // System.Collections.Generic.EqualityComparer<SkillCueId>
    // System.Collections.Generic.EqualityComparer<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.EqualityComparer<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.EqualityComparer<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.EqualityComparer<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.EqualityComparer<System.Guid>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<UnityEngine.EntityId,UnityEngine.EntityId>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<byte,object>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<long,long,int>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<object,long,long>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<object,object,int>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<object,object,object>>
    // System.Collections.Generic.EqualityComparer<System.ValueTuple<object,object>>
    // System.Collections.Generic.EqualityComparer<UnityEngine.Color>
    // System.Collections.Generic.EqualityComparer<UnityEngine.EntityId>
    // System.Collections.Generic.EqualityComparer<UnityEngine.RenderInstancedDataLayout>
    // System.Collections.Generic.EqualityComparer<UnityEngine.Vector3>
    // System.Collections.Generic.EqualityComparer<Zelda.Simulation.Commands.HitTarget>
    // System.Collections.Generic.EqualityComparer<Zelda.Simulation.Commands.WorldDamageResult>
    // System.Collections.Generic.EqualityComparer<Zelda.Simulation.Math.Fix64>
    // System.Collections.Generic.EqualityComparer<Zelda.Simulation.Math.FixVector3>
    // System.Collections.Generic.EqualityComparer<Zelda.Simulation.Math.LocalPose>
    // System.Collections.Generic.EqualityComparer<Zelda.Simulation.Physics.Shape>
    // System.Collections.Generic.EqualityComparer<Zelda.Simulation.Physics.ShapeContact>
    // System.Collections.Generic.EqualityComparer<Zelda.Simulation.Skills.SkillCue>
    // System.Collections.Generic.EqualityComparer<byte>
    // System.Collections.Generic.EqualityComparer<double>
    // System.Collections.Generic.EqualityComparer<float>
    // System.Collections.Generic.EqualityComparer<int>
    // System.Collections.Generic.EqualityComparer<long>
    // System.Collections.Generic.EqualityComparer<object>
    // System.Collections.Generic.EqualityComparer<uint>
    // System.Collections.Generic.HashSet.Enumerator<SkillCueId>
    // System.Collections.Generic.HashSet.Enumerator<System.Guid>
    // System.Collections.Generic.HashSet.Enumerator<System.ValueTuple<long,long,int>>
    // System.Collections.Generic.HashSet.Enumerator<int>
    // System.Collections.Generic.HashSet.Enumerator<long>
    // System.Collections.Generic.HashSet.Enumerator<object>
    // System.Collections.Generic.HashSet<SkillCueId>
    // System.Collections.Generic.HashSet<System.Guid>
    // System.Collections.Generic.HashSet<System.ValueTuple<long,long,int>>
    // System.Collections.Generic.HashSet<int>
    // System.Collections.Generic.HashSet<long>
    // System.Collections.Generic.HashSet<object>
    // System.Collections.Generic.HashSetEqualityComparer<SkillCueId>
    // System.Collections.Generic.HashSetEqualityComparer<System.Guid>
    // System.Collections.Generic.HashSetEqualityComparer<System.ValueTuple<long,long,int>>
    // System.Collections.Generic.HashSetEqualityComparer<int>
    // System.Collections.Generic.HashSetEqualityComparer<long>
    // System.Collections.Generic.HashSetEqualityComparer<object>
    // System.Collections.Generic.ICollection<BattleRoyaleEffects.ProjectileSample>
    // System.Collections.Generic.ICollection<MagicaCloth2.DataChunk>
    // System.Collections.Generic.ICollection<RibbonTrail.SamplePoint>
    // System.Collections.Generic.ICollection<SkillCueId>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<SkillCueId,Zelda.Simulation.Skills.SkillCue>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<SkillCueId,object>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<System.ValueTuple<UnityEngine.EntityId,UnityEngine.EntityId>,GroundWeaponDropDemo.MaterialPair>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<System.ValueTuple<object,object,int>,object>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<System.ValueTuple<object,object,object>,object>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<UnityEngine.EntityId,UnityEngine.EntityId>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<UnityEngine.EntityId,int>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<int,System.ValueTuple<object,object>>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<int,UnityEngine.RenderInstancedDataLayout>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<int,object>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<long,ConfirmedInventory>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,object>>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.LocalPose>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<object,CharacterAnimSet.SkillAnimationBinding>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<object,Zelda.Simulation.Physics.Shape>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<object,byte>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.ICollection<System.Guid>
    // System.Collections.Generic.ICollection<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.ICollection<System.ValueTuple<long,long,int>>
    // System.Collections.Generic.ICollection<System.ValueTuple<object,float>>
    // System.Collections.Generic.ICollection<System.ValueTuple<object,int,int,UnityEngine.Color,byte,UnityEngine.Color,byte>>
    // System.Collections.Generic.ICollection<System.ValueTuple<object,long,long,Zelda.Simulation.Math.Fix64>>
    // System.Collections.Generic.ICollection<System.ValueTuple<object,long,uint,Zelda.Simulation.Math.LocalPose,byte,long,long>>
    // System.Collections.Generic.ICollection<System.ValueTuple<object,object>>
    // System.Collections.Generic.ICollection<UnityEngine.Color>
    // System.Collections.Generic.ICollection<UnityEngine.EventSystems.RaycastResult>
    // System.Collections.Generic.ICollection<UnityEngine.Vector2>
    // System.Collections.Generic.ICollection<UnityEngine.Vector3>
    // System.Collections.Generic.ICollection<Zelda.Simulation.Commands.HitResult>
    // System.Collections.Generic.ICollection<Zelda.Simulation.Commands.HitTarget>
    // System.Collections.Generic.ICollection<Zelda.Simulation.Commands.PlayerMove>
    // System.Collections.Generic.ICollection<Zelda.Simulation.Commands.WorldDamageResult>
    // System.Collections.Generic.ICollection<Zelda.Simulation.Math.Fix64>
    // System.Collections.Generic.ICollection<Zelda.Simulation.Math.FixVector3>
    // System.Collections.Generic.ICollection<Zelda.Simulation.Math.LocalPose>
    // System.Collections.Generic.ICollection<Zelda.Simulation.Physics.ColliderData>
    // System.Collections.Generic.ICollection<Zelda.Simulation.Physics.PhysicsBox>
    // System.Collections.Generic.ICollection<Zelda.Simulation.Skills.SkillCue>
    // System.Collections.Generic.ICollection<Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Collections.Generic.ICollection<Zelda.Simulation.Snapshots.PlayerBinding>
    // System.Collections.Generic.ICollection<int>
    // System.Collections.Generic.ICollection<long>
    // System.Collections.Generic.ICollection<object>
    // System.Collections.Generic.IComparer<BattleRoyaleEffects.ProjectileSample>
    // System.Collections.Generic.IComparer<MagicaCloth2.DataChunk>
    // System.Collections.Generic.IComparer<RibbonTrail.SamplePoint>
    // System.Collections.Generic.IComparer<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>
    // System.Collections.Generic.IComparer<System.Collections.Generic.KeyValuePair<SkillCueId,object>>
    // System.Collections.Generic.IComparer<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.IComparer<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.IComparer<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.IComparer<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.IComparer<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.IComparer<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.IComparer<System.ValueTuple<object,float>>
    // System.Collections.Generic.IComparer<System.ValueTuple<object,int,int,UnityEngine.Color,byte,UnityEngine.Color,byte>>
    // System.Collections.Generic.IComparer<System.ValueTuple<object,long,long,Zelda.Simulation.Math.Fix64>>
    // System.Collections.Generic.IComparer<System.ValueTuple<object,long,uint,Zelda.Simulation.Math.LocalPose,byte,long,long>>
    // System.Collections.Generic.IComparer<System.ValueTuple<object,object>>
    // System.Collections.Generic.IComparer<UnityEngine.Color>
    // System.Collections.Generic.IComparer<UnityEngine.EventSystems.RaycastResult>
    // System.Collections.Generic.IComparer<UnityEngine.Vector2>
    // System.Collections.Generic.IComparer<UnityEngine.Vector3>
    // System.Collections.Generic.IComparer<Zelda.Simulation.Commands.HitResult>
    // System.Collections.Generic.IComparer<Zelda.Simulation.Commands.PlayerMove>
    // System.Collections.Generic.IComparer<Zelda.Simulation.Commands.WorldDamageResult>
    // System.Collections.Generic.IComparer<Zelda.Simulation.Math.FixVector3>
    // System.Collections.Generic.IComparer<Zelda.Simulation.Physics.ColliderData>
    // System.Collections.Generic.IComparer<Zelda.Simulation.Physics.PhysicsBox>
    // System.Collections.Generic.IComparer<Zelda.Simulation.Skills.SkillCue>
    // System.Collections.Generic.IComparer<Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Collections.Generic.IComparer<byte>
    // System.Collections.Generic.IComparer<int>
    // System.Collections.Generic.IComparer<long>
    // System.Collections.Generic.IComparer<object>
    // System.Collections.Generic.IDictionary<long,object>
    // System.Collections.Generic.IDictionary<object,object>
    // System.Collections.Generic.IEnumerable<BattleRoyaleEffects.ProjectileSample>
    // System.Collections.Generic.IEnumerable<MagicaCloth2.DataChunk>
    // System.Collections.Generic.IEnumerable<RibbonTrail.SamplePoint>
    // System.Collections.Generic.IEnumerable<SkillCueId>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<SkillCueId,Zelda.Simulation.Skills.SkillCue>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<SkillCueId,object>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<System.ValueTuple<UnityEngine.EntityId,UnityEngine.EntityId>,GroundWeaponDropDemo.MaterialPair>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<System.ValueTuple<object,object,int>,object>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<System.ValueTuple<object,object,object>,object>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<UnityEngine.EntityId,UnityEngine.EntityId>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<UnityEngine.EntityId,int>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<int,System.ValueTuple<object,object>>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<int,UnityEngine.RenderInstancedDataLayout>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<int,object>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<long,ConfirmedInventory>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,object>>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.LocalPose>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<object,CharacterAnimSet.SkillAnimationBinding>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<object,Zelda.Simulation.Physics.Shape>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<object,byte>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.IEnumerable<System.Guid>
    // System.Collections.Generic.IEnumerable<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.IEnumerable<System.ValueTuple<long,long,int>>
    // System.Collections.Generic.IEnumerable<System.ValueTuple<object,float>>
    // System.Collections.Generic.IEnumerable<System.ValueTuple<object,int,int,UnityEngine.Color,byte,UnityEngine.Color,byte>>
    // System.Collections.Generic.IEnumerable<System.ValueTuple<object,long,long,Zelda.Simulation.Math.Fix64>>
    // System.Collections.Generic.IEnumerable<System.ValueTuple<object,long,uint,Zelda.Simulation.Math.LocalPose,byte,long,long>>
    // System.Collections.Generic.IEnumerable<System.ValueTuple<object,object>>
    // System.Collections.Generic.IEnumerable<UnityEngine.Color>
    // System.Collections.Generic.IEnumerable<UnityEngine.EventSystems.RaycastResult>
    // System.Collections.Generic.IEnumerable<UnityEngine.Vector2>
    // System.Collections.Generic.IEnumerable<UnityEngine.Vector3>
    // System.Collections.Generic.IEnumerable<Zelda.Simulation.Commands.HitResult>
    // System.Collections.Generic.IEnumerable<Zelda.Simulation.Commands.HitTarget>
    // System.Collections.Generic.IEnumerable<Zelda.Simulation.Commands.PlayerMove>
    // System.Collections.Generic.IEnumerable<Zelda.Simulation.Commands.WorldDamageResult>
    // System.Collections.Generic.IEnumerable<Zelda.Simulation.Math.Fix64>
    // System.Collections.Generic.IEnumerable<Zelda.Simulation.Math.FixVector3>
    // System.Collections.Generic.IEnumerable<Zelda.Simulation.Math.LocalPose>
    // System.Collections.Generic.IEnumerable<Zelda.Simulation.Physics.ColliderData>
    // System.Collections.Generic.IEnumerable<Zelda.Simulation.Physics.PhysicsBox>
    // System.Collections.Generic.IEnumerable<Zelda.Simulation.Skills.SkillCue>
    // System.Collections.Generic.IEnumerable<Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Collections.Generic.IEnumerable<Zelda.Simulation.Snapshots.PlayerBinding>
    // System.Collections.Generic.IEnumerable<byte>
    // System.Collections.Generic.IEnumerable<int>
    // System.Collections.Generic.IEnumerable<long>
    // System.Collections.Generic.IEnumerable<object>
    // System.Collections.Generic.IEnumerator<BattleRoyaleEffects.ProjectileSample>
    // System.Collections.Generic.IEnumerator<MagicaCloth2.DataChunk>
    // System.Collections.Generic.IEnumerator<RibbonTrail.SamplePoint>
    // System.Collections.Generic.IEnumerator<SkillCueId>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<SkillCueId,Zelda.Simulation.Skills.SkillCue>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<SkillCueId,object>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<System.ValueTuple<UnityEngine.EntityId,UnityEngine.EntityId>,GroundWeaponDropDemo.MaterialPair>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<System.ValueTuple<object,object,int>,object>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<System.ValueTuple<object,object,object>,object>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<UnityEngine.EntityId,UnityEngine.EntityId>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<UnityEngine.EntityId,int>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<int,System.ValueTuple<object,object>>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<int,UnityEngine.RenderInstancedDataLayout>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<int,object>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<long,ConfirmedInventory>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,object>>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.LocalPose>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<object,CharacterAnimSet.SkillAnimationBinding>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<object,Zelda.Simulation.Physics.Shape>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<object,byte>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.IEnumerator<System.Guid>
    // System.Collections.Generic.IEnumerator<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.IEnumerator<System.ValueTuple<long,long,int>>
    // System.Collections.Generic.IEnumerator<System.ValueTuple<object,float>>
    // System.Collections.Generic.IEnumerator<System.ValueTuple<object,int,int,UnityEngine.Color,byte,UnityEngine.Color,byte>>
    // System.Collections.Generic.IEnumerator<System.ValueTuple<object,long,long,Zelda.Simulation.Math.Fix64>>
    // System.Collections.Generic.IEnumerator<System.ValueTuple<object,long,uint,Zelda.Simulation.Math.LocalPose,byte,long,long>>
    // System.Collections.Generic.IEnumerator<System.ValueTuple<object,object>>
    // System.Collections.Generic.IEnumerator<UnityEngine.Color>
    // System.Collections.Generic.IEnumerator<UnityEngine.EventSystems.RaycastResult>
    // System.Collections.Generic.IEnumerator<UnityEngine.Vector2>
    // System.Collections.Generic.IEnumerator<UnityEngine.Vector3>
    // System.Collections.Generic.IEnumerator<Zelda.Simulation.Commands.HitResult>
    // System.Collections.Generic.IEnumerator<Zelda.Simulation.Commands.HitTarget>
    // System.Collections.Generic.IEnumerator<Zelda.Simulation.Commands.PlayerMove>
    // System.Collections.Generic.IEnumerator<Zelda.Simulation.Commands.WorldDamageResult>
    // System.Collections.Generic.IEnumerator<Zelda.Simulation.Math.FixVector3>
    // System.Collections.Generic.IEnumerator<Zelda.Simulation.Physics.ColliderData>
    // System.Collections.Generic.IEnumerator<Zelda.Simulation.Physics.PhysicsBox>
    // System.Collections.Generic.IEnumerator<Zelda.Simulation.Skills.SkillCue>
    // System.Collections.Generic.IEnumerator<Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Collections.Generic.IEnumerator<Zelda.Simulation.Snapshots.PlayerBinding>
    // System.Collections.Generic.IEnumerator<byte>
    // System.Collections.Generic.IEnumerator<int>
    // System.Collections.Generic.IEnumerator<long>
    // System.Collections.Generic.IEnumerator<object>
    // System.Collections.Generic.IEqualityComparer<SkillCueId>
    // System.Collections.Generic.IEqualityComparer<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.IEqualityComparer<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.IEqualityComparer<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.IEqualityComparer<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.IEqualityComparer<System.Guid>
    // System.Collections.Generic.IEqualityComparer<System.ValueTuple<UnityEngine.EntityId,UnityEngine.EntityId>>
    // System.Collections.Generic.IEqualityComparer<System.ValueTuple<long,long,int>>
    // System.Collections.Generic.IEqualityComparer<System.ValueTuple<object,object,int>>
    // System.Collections.Generic.IEqualityComparer<System.ValueTuple<object,object,object>>
    // System.Collections.Generic.IEqualityComparer<UnityEngine.EntityId>
    // System.Collections.Generic.IEqualityComparer<Zelda.Simulation.Commands.HitTarget>
    // System.Collections.Generic.IEqualityComparer<Zelda.Simulation.Commands.WorldDamageResult>
    // System.Collections.Generic.IEqualityComparer<byte>
    // System.Collections.Generic.IEqualityComparer<int>
    // System.Collections.Generic.IEqualityComparer<long>
    // System.Collections.Generic.IEqualityComparer<object>
    // System.Collections.Generic.IList<BattleRoyaleEffects.ProjectileSample>
    // System.Collections.Generic.IList<MagicaCloth2.DataChunk>
    // System.Collections.Generic.IList<RibbonTrail.SamplePoint>
    // System.Collections.Generic.IList<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>
    // System.Collections.Generic.IList<System.Collections.Generic.KeyValuePair<SkillCueId,object>>
    // System.Collections.Generic.IList<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.IList<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>>
    // System.Collections.Generic.IList<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.IList<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.IList<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.IList<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.IList<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.IList<System.ValueTuple<object,float>>
    // System.Collections.Generic.IList<System.ValueTuple<object,int,int,UnityEngine.Color,byte,UnityEngine.Color,byte>>
    // System.Collections.Generic.IList<System.ValueTuple<object,long,long,Zelda.Simulation.Math.Fix64>>
    // System.Collections.Generic.IList<System.ValueTuple<object,long,uint,Zelda.Simulation.Math.LocalPose,byte,long,long>>
    // System.Collections.Generic.IList<System.ValueTuple<object,object>>
    // System.Collections.Generic.IList<UnityEngine.Color>
    // System.Collections.Generic.IList<UnityEngine.EventSystems.RaycastResult>
    // System.Collections.Generic.IList<UnityEngine.Vector2>
    // System.Collections.Generic.IList<UnityEngine.Vector3>
    // System.Collections.Generic.IList<Zelda.Simulation.Commands.HitResult>
    // System.Collections.Generic.IList<Zelda.Simulation.Commands.PlayerMove>
    // System.Collections.Generic.IList<Zelda.Simulation.Commands.WorldDamageResult>
    // System.Collections.Generic.IList<Zelda.Simulation.Math.Fix64>
    // System.Collections.Generic.IList<Zelda.Simulation.Math.FixVector3>
    // System.Collections.Generic.IList<Zelda.Simulation.Math.LocalPose>
    // System.Collections.Generic.IList<Zelda.Simulation.Physics.ColliderData>
    // System.Collections.Generic.IList<Zelda.Simulation.Physics.PhysicsBox>
    // System.Collections.Generic.IList<Zelda.Simulation.Skills.SkillCue>
    // System.Collections.Generic.IList<Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Collections.Generic.IList<int>
    // System.Collections.Generic.IList<long>
    // System.Collections.Generic.IList<object>
    // System.Collections.Generic.IReadOnlyCollection<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.IReadOnlyCollection<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.IReadOnlyCollection<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.IReadOnlyCollection<Zelda.Simulation.Math.Fix64>
    // System.Collections.Generic.IReadOnlyCollection<Zelda.Simulation.Math.LocalPose>
    // System.Collections.Generic.IReadOnlyCollection<object>
    // System.Collections.Generic.IReadOnlyDictionary<long,long>
    // System.Collections.Generic.IReadOnlyDictionary<long,object>
    // System.Collections.Generic.IReadOnlyDictionary<object,object>
    // System.Collections.Generic.IReadOnlyList<Zelda.Simulation.Math.Fix64>
    // System.Collections.Generic.IReadOnlyList<Zelda.Simulation.Math.LocalPose>
    // System.Collections.Generic.IReadOnlyList<object>
    // System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>
    // System.Collections.Generic.KeyValuePair<SkillCueId,Zelda.Simulation.Skills.SkillCue>
    // System.Collections.Generic.KeyValuePair<SkillCueId,object>
    // System.Collections.Generic.KeyValuePair<System.ValueTuple<UnityEngine.EntityId,UnityEngine.EntityId>,GroundWeaponDropDemo.MaterialPair>
    // System.Collections.Generic.KeyValuePair<System.ValueTuple<object,object,int>,object>
    // System.Collections.Generic.KeyValuePair<System.ValueTuple<object,object,object>,object>
    // System.Collections.Generic.KeyValuePair<UnityEngine.EntityId,UnityEngine.EntityId>
    // System.Collections.Generic.KeyValuePair<UnityEngine.EntityId,int>
    // System.Collections.Generic.KeyValuePair<int,System.ValueTuple<object,object>>
    // System.Collections.Generic.KeyValuePair<int,UnityEngine.RenderInstancedDataLayout>
    // System.Collections.Generic.KeyValuePair<int,object>
    // System.Collections.Generic.KeyValuePair<long,ConfirmedInventory>
    // System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>
    // System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,object>>
    // System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>
    // System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.LocalPose>
    // System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>
    // System.Collections.Generic.KeyValuePair<long,long>
    // System.Collections.Generic.KeyValuePair<long,object>
    // System.Collections.Generic.KeyValuePair<object,CharacterAnimSet.SkillAnimationBinding>
    // System.Collections.Generic.KeyValuePair<object,Zelda.Simulation.Physics.Shape>
    // System.Collections.Generic.KeyValuePair<object,byte>
    // System.Collections.Generic.KeyValuePair<object,object>
    // System.Collections.Generic.List.Enumerator<BattleRoyaleEffects.ProjectileSample>
    // System.Collections.Generic.List.Enumerator<MagicaCloth2.DataChunk>
    // System.Collections.Generic.List.Enumerator<RibbonTrail.SamplePoint>
    // System.Collections.Generic.List.Enumerator<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>
    // System.Collections.Generic.List.Enumerator<System.Collections.Generic.KeyValuePair<SkillCueId,object>>
    // System.Collections.Generic.List.Enumerator<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.List.Enumerator<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.List.Enumerator<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.List.Enumerator<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.List.Enumerator<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.List.Enumerator<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.List.Enumerator<System.ValueTuple<object,float>>
    // System.Collections.Generic.List.Enumerator<System.ValueTuple<object,int,int,UnityEngine.Color,byte,UnityEngine.Color,byte>>
    // System.Collections.Generic.List.Enumerator<System.ValueTuple<object,long,long,Zelda.Simulation.Math.Fix64>>
    // System.Collections.Generic.List.Enumerator<System.ValueTuple<object,long,uint,Zelda.Simulation.Math.LocalPose,byte,long,long>>
    // System.Collections.Generic.List.Enumerator<System.ValueTuple<object,object>>
    // System.Collections.Generic.List.Enumerator<UnityEngine.Color>
    // System.Collections.Generic.List.Enumerator<UnityEngine.EventSystems.RaycastResult>
    // System.Collections.Generic.List.Enumerator<UnityEngine.Vector2>
    // System.Collections.Generic.List.Enumerator<UnityEngine.Vector3>
    // System.Collections.Generic.List.Enumerator<Zelda.Simulation.Commands.HitResult>
    // System.Collections.Generic.List.Enumerator<Zelda.Simulation.Commands.PlayerMove>
    // System.Collections.Generic.List.Enumerator<Zelda.Simulation.Commands.WorldDamageResult>
    // System.Collections.Generic.List.Enumerator<Zelda.Simulation.Math.FixVector3>
    // System.Collections.Generic.List.Enumerator<Zelda.Simulation.Physics.ColliderData>
    // System.Collections.Generic.List.Enumerator<Zelda.Simulation.Physics.PhysicsBox>
    // System.Collections.Generic.List.Enumerator<Zelda.Simulation.Skills.SkillCue>
    // System.Collections.Generic.List.Enumerator<Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Collections.Generic.List.Enumerator<int>
    // System.Collections.Generic.List.Enumerator<long>
    // System.Collections.Generic.List.Enumerator<object>
    // System.Collections.Generic.List<BattleRoyaleEffects.ProjectileSample>
    // System.Collections.Generic.List<MagicaCloth2.DataChunk>
    // System.Collections.Generic.List<RibbonTrail.SamplePoint>
    // System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>
    // System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<SkillCueId,object>>
    // System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.List<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.List<System.ValueTuple<object,float>>
    // System.Collections.Generic.List<System.ValueTuple<object,int,int,UnityEngine.Color,byte,UnityEngine.Color,byte>>
    // System.Collections.Generic.List<System.ValueTuple<object,long,long,Zelda.Simulation.Math.Fix64>>
    // System.Collections.Generic.List<System.ValueTuple<object,long,uint,Zelda.Simulation.Math.LocalPose,byte,long,long>>
    // System.Collections.Generic.List<System.ValueTuple<object,object>>
    // System.Collections.Generic.List<UnityEngine.Color>
    // System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>
    // System.Collections.Generic.List<UnityEngine.Vector2>
    // System.Collections.Generic.List<UnityEngine.Vector3>
    // System.Collections.Generic.List<Zelda.Simulation.Commands.HitResult>
    // System.Collections.Generic.List<Zelda.Simulation.Commands.PlayerMove>
    // System.Collections.Generic.List<Zelda.Simulation.Commands.WorldDamageResult>
    // System.Collections.Generic.List<Zelda.Simulation.Math.FixVector3>
    // System.Collections.Generic.List<Zelda.Simulation.Physics.ColliderData>
    // System.Collections.Generic.List<Zelda.Simulation.Physics.PhysicsBox>
    // System.Collections.Generic.List<Zelda.Simulation.Skills.SkillCue>
    // System.Collections.Generic.List<Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Collections.Generic.List<int>
    // System.Collections.Generic.List<long>
    // System.Collections.Generic.List<object>
    // System.Collections.Generic.ObjectComparer<BattleRoyaleEffects.ProjectileSample>
    // System.Collections.Generic.ObjectComparer<MagicaCloth2.DataChunk>
    // System.Collections.Generic.ObjectComparer<RibbonTrail.SamplePoint>
    // System.Collections.Generic.ObjectComparer<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>
    // System.Collections.Generic.ObjectComparer<System.Collections.Generic.KeyValuePair<SkillCueId,object>>
    // System.Collections.Generic.ObjectComparer<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.ObjectComparer<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.ObjectComparer<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.ObjectComparer<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.ObjectComparer<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<byte,object>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<object,float>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<object,int,int,UnityEngine.Color,byte,UnityEngine.Color,byte>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<object,long,long,Zelda.Simulation.Math.Fix64>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<object,long,uint,Zelda.Simulation.Math.LocalPose,byte,long,long>>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<object,object>>
    // System.Collections.Generic.ObjectComparer<UnityEngine.Color>
    // System.Collections.Generic.ObjectComparer<UnityEngine.EntityId>
    // System.Collections.Generic.ObjectComparer<UnityEngine.EventSystems.RaycastResult>
    // System.Collections.Generic.ObjectComparer<UnityEngine.Vector2>
    // System.Collections.Generic.ObjectComparer<UnityEngine.Vector3>
    // System.Collections.Generic.ObjectComparer<Zelda.Simulation.Commands.HitResult>
    // System.Collections.Generic.ObjectComparer<Zelda.Simulation.Commands.PlayerMove>
    // System.Collections.Generic.ObjectComparer<Zelda.Simulation.Commands.WorldDamageResult>
    // System.Collections.Generic.ObjectComparer<Zelda.Simulation.Math.Fix64>
    // System.Collections.Generic.ObjectComparer<Zelda.Simulation.Math.FixVector3>
    // System.Collections.Generic.ObjectComparer<Zelda.Simulation.Math.LocalPose>
    // System.Collections.Generic.ObjectComparer<Zelda.Simulation.Physics.ColliderData>
    // System.Collections.Generic.ObjectComparer<Zelda.Simulation.Physics.PhysicsBox>
    // System.Collections.Generic.ObjectComparer<Zelda.Simulation.Physics.ShapeContact>
    // System.Collections.Generic.ObjectComparer<Zelda.Simulation.Skills.SkillCue>
    // System.Collections.Generic.ObjectComparer<Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Collections.Generic.ObjectComparer<byte>
    // System.Collections.Generic.ObjectComparer<double>
    // System.Collections.Generic.ObjectComparer<float>
    // System.Collections.Generic.ObjectComparer<int>
    // System.Collections.Generic.ObjectComparer<long>
    // System.Collections.Generic.ObjectComparer<object>
    // System.Collections.Generic.ObjectComparer<uint>
    // System.Collections.Generic.ObjectEqualityComparer<CharacterAnimSet.SkillAnimationBinding>
    // System.Collections.Generic.ObjectEqualityComparer<ConfirmedInventory>
    // System.Collections.Generic.ObjectEqualityComparer<GroundWeaponDropDemo.MaterialPair>
    // System.Collections.Generic.ObjectEqualityComparer<SkillCueId>
    // System.Collections.Generic.ObjectEqualityComparer<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.ObjectEqualityComparer<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.ObjectEqualityComparer<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.ObjectEqualityComparer<System.Guid>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<UnityEngine.EntityId,UnityEngine.EntityId>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<byte,object>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<long,long,int>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<object,long,long>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<object,object,int>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<object,object,object>>
    // System.Collections.Generic.ObjectEqualityComparer<System.ValueTuple<object,object>>
    // System.Collections.Generic.ObjectEqualityComparer<UnityEngine.Color>
    // System.Collections.Generic.ObjectEqualityComparer<UnityEngine.EntityId>
    // System.Collections.Generic.ObjectEqualityComparer<UnityEngine.RenderInstancedDataLayout>
    // System.Collections.Generic.ObjectEqualityComparer<UnityEngine.Vector3>
    // System.Collections.Generic.ObjectEqualityComparer<Zelda.Simulation.Commands.HitTarget>
    // System.Collections.Generic.ObjectEqualityComparer<Zelda.Simulation.Commands.WorldDamageResult>
    // System.Collections.Generic.ObjectEqualityComparer<Zelda.Simulation.Math.Fix64>
    // System.Collections.Generic.ObjectEqualityComparer<Zelda.Simulation.Math.FixVector3>
    // System.Collections.Generic.ObjectEqualityComparer<Zelda.Simulation.Math.LocalPose>
    // System.Collections.Generic.ObjectEqualityComparer<Zelda.Simulation.Physics.Shape>
    // System.Collections.Generic.ObjectEqualityComparer<Zelda.Simulation.Physics.ShapeContact>
    // System.Collections.Generic.ObjectEqualityComparer<Zelda.Simulation.Skills.SkillCue>
    // System.Collections.Generic.ObjectEqualityComparer<byte>
    // System.Collections.Generic.ObjectEqualityComparer<double>
    // System.Collections.Generic.ObjectEqualityComparer<float>
    // System.Collections.Generic.ObjectEqualityComparer<int>
    // System.Collections.Generic.ObjectEqualityComparer<long>
    // System.Collections.Generic.ObjectEqualityComparer<object>
    // System.Collections.Generic.ObjectEqualityComparer<uint>
    // System.Collections.Generic.Queue.Enumerator<ActorViewTimeline.Sample>
    // System.Collections.Generic.Queue.Enumerator<object>
    // System.Collections.Generic.Queue<ActorViewTimeline.Sample>
    // System.Collections.Generic.Queue<object>
    // System.Collections.Generic.SortedDictionary.<>c__DisplayClass34_0<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>
    // System.Collections.Generic.SortedDictionary.<>c__DisplayClass34_0<long,Zelda.Simulation.Physics.ShapeContact>
    // System.Collections.Generic.SortedDictionary.<>c__DisplayClass34_0<long,long>
    // System.Collections.Generic.SortedDictionary.<>c__DisplayClass34_0<long,object>
    // System.Collections.Generic.SortedDictionary.<>c__DisplayClass34_1<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>
    // System.Collections.Generic.SortedDictionary.<>c__DisplayClass34_1<long,Zelda.Simulation.Physics.ShapeContact>
    // System.Collections.Generic.SortedDictionary.<>c__DisplayClass34_1<long,long>
    // System.Collections.Generic.SortedDictionary.<>c__DisplayClass34_1<long,object>
    // System.Collections.Generic.SortedDictionary.Enumerator<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>
    // System.Collections.Generic.SortedDictionary.Enumerator<long,Zelda.Simulation.Physics.ShapeContact>
    // System.Collections.Generic.SortedDictionary.Enumerator<long,long>
    // System.Collections.Generic.SortedDictionary.Enumerator<long,object>
    // System.Collections.Generic.SortedDictionary.KeyCollection.<>c__DisplayClass5_0<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>
    // System.Collections.Generic.SortedDictionary.KeyCollection.<>c__DisplayClass5_0<long,Zelda.Simulation.Physics.ShapeContact>
    // System.Collections.Generic.SortedDictionary.KeyCollection.<>c__DisplayClass5_0<long,long>
    // System.Collections.Generic.SortedDictionary.KeyCollection.<>c__DisplayClass5_0<long,object>
    // System.Collections.Generic.SortedDictionary.KeyCollection.<>c__DisplayClass6_0<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>
    // System.Collections.Generic.SortedDictionary.KeyCollection.<>c__DisplayClass6_0<long,Zelda.Simulation.Physics.ShapeContact>
    // System.Collections.Generic.SortedDictionary.KeyCollection.<>c__DisplayClass6_0<long,long>
    // System.Collections.Generic.SortedDictionary.KeyCollection.<>c__DisplayClass6_0<long,object>
    // System.Collections.Generic.SortedDictionary.KeyCollection.Enumerator<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>
    // System.Collections.Generic.SortedDictionary.KeyCollection.Enumerator<long,Zelda.Simulation.Physics.ShapeContact>
    // System.Collections.Generic.SortedDictionary.KeyCollection.Enumerator<long,long>
    // System.Collections.Generic.SortedDictionary.KeyCollection.Enumerator<long,object>
    // System.Collections.Generic.SortedDictionary.KeyCollection<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>
    // System.Collections.Generic.SortedDictionary.KeyCollection<long,Zelda.Simulation.Physics.ShapeContact>
    // System.Collections.Generic.SortedDictionary.KeyCollection<long,long>
    // System.Collections.Generic.SortedDictionary.KeyCollection<long,object>
    // System.Collections.Generic.SortedDictionary.KeyValuePairComparer<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>
    // System.Collections.Generic.SortedDictionary.KeyValuePairComparer<long,Zelda.Simulation.Physics.ShapeContact>
    // System.Collections.Generic.SortedDictionary.KeyValuePairComparer<long,long>
    // System.Collections.Generic.SortedDictionary.KeyValuePairComparer<long,object>
    // System.Collections.Generic.SortedDictionary.ValueCollection.<>c__DisplayClass5_0<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>
    // System.Collections.Generic.SortedDictionary.ValueCollection.<>c__DisplayClass5_0<long,Zelda.Simulation.Physics.ShapeContact>
    // System.Collections.Generic.SortedDictionary.ValueCollection.<>c__DisplayClass5_0<long,long>
    // System.Collections.Generic.SortedDictionary.ValueCollection.<>c__DisplayClass5_0<long,object>
    // System.Collections.Generic.SortedDictionary.ValueCollection.<>c__DisplayClass6_0<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>
    // System.Collections.Generic.SortedDictionary.ValueCollection.<>c__DisplayClass6_0<long,Zelda.Simulation.Physics.ShapeContact>
    // System.Collections.Generic.SortedDictionary.ValueCollection.<>c__DisplayClass6_0<long,long>
    // System.Collections.Generic.SortedDictionary.ValueCollection.<>c__DisplayClass6_0<long,object>
    // System.Collections.Generic.SortedDictionary.ValueCollection.Enumerator<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>
    // System.Collections.Generic.SortedDictionary.ValueCollection.Enumerator<long,Zelda.Simulation.Physics.ShapeContact>
    // System.Collections.Generic.SortedDictionary.ValueCollection.Enumerator<long,long>
    // System.Collections.Generic.SortedDictionary.ValueCollection.Enumerator<long,object>
    // System.Collections.Generic.SortedDictionary.ValueCollection<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>
    // System.Collections.Generic.SortedDictionary.ValueCollection<long,Zelda.Simulation.Physics.ShapeContact>
    // System.Collections.Generic.SortedDictionary.ValueCollection<long,long>
    // System.Collections.Generic.SortedDictionary.ValueCollection<long,object>
    // System.Collections.Generic.SortedDictionary<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>
    // System.Collections.Generic.SortedDictionary<long,Zelda.Simulation.Physics.ShapeContact>
    // System.Collections.Generic.SortedDictionary<long,long>
    // System.Collections.Generic.SortedDictionary<long,object>
    // System.Collections.Generic.SortedSet.<>c__DisplayClass52_0<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.SortedSet.<>c__DisplayClass52_0<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.SortedSet.<>c__DisplayClass52_0<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.SortedSet.<>c__DisplayClass52_0<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.SortedSet.<>c__DisplayClass52_0<object>
    // System.Collections.Generic.SortedSet.<>c__DisplayClass53_0<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.SortedSet.<>c__DisplayClass53_0<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.SortedSet.<>c__DisplayClass53_0<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.SortedSet.<>c__DisplayClass53_0<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.SortedSet.<>c__DisplayClass53_0<object>
    // System.Collections.Generic.SortedSet.<>c__DisplayClass85_0<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.SortedSet.<>c__DisplayClass85_0<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.SortedSet.<>c__DisplayClass85_0<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.SortedSet.<>c__DisplayClass85_0<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.SortedSet.<>c__DisplayClass85_0<object>
    // System.Collections.Generic.SortedSet.<Reverse>d__94<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.SortedSet.<Reverse>d__94<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.SortedSet.<Reverse>d__94<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.SortedSet.<Reverse>d__94<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.SortedSet.<Reverse>d__94<object>
    // System.Collections.Generic.SortedSet.Enumerator<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.SortedSet.Enumerator<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.SortedSet.Enumerator<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.SortedSet.Enumerator<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.SortedSet.Enumerator<object>
    // System.Collections.Generic.SortedSet.Node<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.SortedSet.Node<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.SortedSet.Node<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.SortedSet.Node<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.SortedSet.Node<object>
    // System.Collections.Generic.SortedSet.TreeSubSet.<>c__DisplayClass9_0<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.SortedSet.TreeSubSet.<>c__DisplayClass9_0<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.SortedSet.TreeSubSet.<>c__DisplayClass9_0<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.SortedSet.TreeSubSet.<>c__DisplayClass9_0<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.SortedSet.TreeSubSet.<>c__DisplayClass9_0<object>
    // System.Collections.Generic.SortedSet.TreeSubSet<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.SortedSet.TreeSubSet<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.SortedSet.TreeSubSet<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.SortedSet.TreeSubSet<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.SortedSet.TreeSubSet<object>
    // System.Collections.Generic.SortedSet<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.SortedSet<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.SortedSet<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.SortedSet<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.SortedSet<object>
    // System.Collections.Generic.SortedSetEqualityComparer<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.SortedSetEqualityComparer<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.SortedSetEqualityComparer<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.SortedSetEqualityComparer<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.SortedSetEqualityComparer<object>
    // System.Collections.Generic.Stack.Enumerator<object>
    // System.Collections.Generic.Stack<object>
    // System.Collections.Generic.TreeSet<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.TreeSet<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.TreeSet<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.TreeSet<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.TreeWalkPredicate<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.Generic.TreeWalkPredicate<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.Generic.TreeWalkPredicate<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.Generic.TreeWalkPredicate<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.TreeWalkPredicate<object>
    // System.Collections.ObjectModel.ReadOnlyCollection<BattleRoyaleEffects.ProjectileSample>
    // System.Collections.ObjectModel.ReadOnlyCollection<MagicaCloth2.DataChunk>
    // System.Collections.ObjectModel.ReadOnlyCollection<RibbonTrail.SamplePoint>
    // System.Collections.ObjectModel.ReadOnlyCollection<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>
    // System.Collections.ObjectModel.ReadOnlyCollection<System.Collections.Generic.KeyValuePair<SkillCueId,object>>
    // System.Collections.ObjectModel.ReadOnlyCollection<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Collections.ObjectModel.ReadOnlyCollection<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.ObjectModel.ReadOnlyCollection<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Collections.ObjectModel.ReadOnlyCollection<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.ObjectModel.ReadOnlyCollection<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.ObjectModel.ReadOnlyCollection<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Collections.ObjectModel.ReadOnlyCollection<System.ValueTuple<object,float>>
    // System.Collections.ObjectModel.ReadOnlyCollection<System.ValueTuple<object,int,int,UnityEngine.Color,byte,UnityEngine.Color,byte>>
    // System.Collections.ObjectModel.ReadOnlyCollection<System.ValueTuple<object,long,long,Zelda.Simulation.Math.Fix64>>
    // System.Collections.ObjectModel.ReadOnlyCollection<System.ValueTuple<object,long,uint,Zelda.Simulation.Math.LocalPose,byte,long,long>>
    // System.Collections.ObjectModel.ReadOnlyCollection<System.ValueTuple<object,object>>
    // System.Collections.ObjectModel.ReadOnlyCollection<UnityEngine.Color>
    // System.Collections.ObjectModel.ReadOnlyCollection<UnityEngine.EventSystems.RaycastResult>
    // System.Collections.ObjectModel.ReadOnlyCollection<UnityEngine.Vector2>
    // System.Collections.ObjectModel.ReadOnlyCollection<UnityEngine.Vector3>
    // System.Collections.ObjectModel.ReadOnlyCollection<Zelda.Simulation.Commands.HitResult>
    // System.Collections.ObjectModel.ReadOnlyCollection<Zelda.Simulation.Commands.PlayerMove>
    // System.Collections.ObjectModel.ReadOnlyCollection<Zelda.Simulation.Commands.WorldDamageResult>
    // System.Collections.ObjectModel.ReadOnlyCollection<Zelda.Simulation.Math.Fix64>
    // System.Collections.ObjectModel.ReadOnlyCollection<Zelda.Simulation.Math.FixVector3>
    // System.Collections.ObjectModel.ReadOnlyCollection<Zelda.Simulation.Math.LocalPose>
    // System.Collections.ObjectModel.ReadOnlyCollection<Zelda.Simulation.Physics.ColliderData>
    // System.Collections.ObjectModel.ReadOnlyCollection<Zelda.Simulation.Physics.PhysicsBox>
    // System.Collections.ObjectModel.ReadOnlyCollection<Zelda.Simulation.Skills.SkillCue>
    // System.Collections.ObjectModel.ReadOnlyCollection<Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Collections.ObjectModel.ReadOnlyCollection<int>
    // System.Collections.ObjectModel.ReadOnlyCollection<long>
    // System.Collections.ObjectModel.ReadOnlyCollection<object>
    // System.Collections.ObjectModel.ReadOnlyDictionary.DictionaryEnumerator<long,object>
    // System.Collections.ObjectModel.ReadOnlyDictionary.DictionaryEnumerator<object,object>
    // System.Collections.ObjectModel.ReadOnlyDictionary.KeyCollection<long,object>
    // System.Collections.ObjectModel.ReadOnlyDictionary.KeyCollection<object,object>
    // System.Collections.ObjectModel.ReadOnlyDictionary.ValueCollection<long,object>
    // System.Collections.ObjectModel.ReadOnlyDictionary.ValueCollection<object,object>
    // System.Collections.ObjectModel.ReadOnlyDictionary<long,object>
    // System.Collections.ObjectModel.ReadOnlyDictionary<object,object>
    // System.Comparison<BattleRoyaleEffects.ProjectileSample>
    // System.Comparison<MagicaCloth2.DataChunk>
    // System.Comparison<RibbonTrail.SamplePoint>
    // System.Comparison<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>
    // System.Comparison<System.Collections.Generic.KeyValuePair<SkillCueId,object>>
    // System.Comparison<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Comparison<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Comparison<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Comparison<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Comparison<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Comparison<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Comparison<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Comparison<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Comparison<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Comparison<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Comparison<System.ValueTuple<byte,object>>
    // System.Comparison<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Comparison<System.ValueTuple<object,float>>
    // System.Comparison<System.ValueTuple<object,int,int,UnityEngine.Color,byte,UnityEngine.Color,byte>>
    // System.Comparison<System.ValueTuple<object,long,long,Zelda.Simulation.Math.Fix64>>
    // System.Comparison<System.ValueTuple<object,long,uint,Zelda.Simulation.Math.LocalPose,byte,long,long>>
    // System.Comparison<System.ValueTuple<object,object>>
    // System.Comparison<UnityEngine.Color>
    // System.Comparison<UnityEngine.EntityId>
    // System.Comparison<UnityEngine.EventSystems.RaycastResult>
    // System.Comparison<UnityEngine.Vector2>
    // System.Comparison<UnityEngine.Vector3>
    // System.Comparison<Zelda.Simulation.Commands.HitResult>
    // System.Comparison<Zelda.Simulation.Commands.PlayerMove>
    // System.Comparison<Zelda.Simulation.Commands.WorldDamageResult>
    // System.Comparison<Zelda.Simulation.Math.Fix64>
    // System.Comparison<Zelda.Simulation.Math.FixVector3>
    // System.Comparison<Zelda.Simulation.Math.LocalPose>
    // System.Comparison<Zelda.Simulation.Physics.ColliderData>
    // System.Comparison<Zelda.Simulation.Physics.PhysicsBox>
    // System.Comparison<Zelda.Simulation.Physics.ShapeContact>
    // System.Comparison<Zelda.Simulation.Skills.SkillCue>
    // System.Comparison<Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Comparison<byte>
    // System.Comparison<double>
    // System.Comparison<float>
    // System.Comparison<int>
    // System.Comparison<long>
    // System.Comparison<object>
    // System.Comparison<uint>
    // System.Converter<long,Zelda.Simulation.Commands.HitTarget>
    // System.Converter<object,uint>
    // System.Func<Cysharp.Threading.Tasks.UniTask>
    // System.Func<SkillCueId,byte>
    // System.Func<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>,SkillCueId>
    // System.Func<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>,byte>
    // System.Func<System.Collections.Generic.KeyValuePair<SkillCueId,object>,byte>
    // System.Func<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>,long>
    // System.Func<System.Collections.Generic.KeyValuePair<long,long>,Zelda.Simulation.Snapshots.PlayerBinding>
    // System.Func<System.Collections.Generic.KeyValuePair<long,long>,byte>
    // System.Func<System.Collections.Generic.KeyValuePair<long,long>,long>
    // System.Func<System.Collections.Generic.KeyValuePair<object,object>,System.Collections.Generic.KeyValuePair<object,object>>
    // System.Func<System.Collections.Generic.KeyValuePair<object,object>,byte>
    // System.Func<System.Collections.Generic.KeyValuePair<object,object>,int>
    // System.Func<System.Collections.Generic.KeyValuePair<object,object>,object>
    // System.Func<System.Nullable<Zelda.Simulation.Commands.PlayerMove>>
    // System.Func<System.Threading.CancellationToken,Cysharp.Threading.Tasks.UniTask>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Func<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Func<System.ValueTuple<byte,object>>
    // System.Func<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>,Zelda.Simulation.Commands.HitTarget>
    // System.Func<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>,byte>
    // System.Func<UnityEngine.Vector2,byte>
    // System.Func<Zelda.Client.BattleRoomNavigationState>
    // System.Func<Zelda.Simulation.Commands.HitResult,byte>
    // System.Func<Zelda.Simulation.Commands.HitTarget,byte>
    // System.Func<Zelda.Simulation.Commands.WorldDamageResult,byte>
    // System.Func<Zelda.Simulation.Commands.WorldDamageResult,long>
    // System.Func<Zelda.Simulation.Skills.SkillCue,byte>
    // System.Func<Zelda.Simulation.Snapshots.CompSnapshot,Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Func<Zelda.Simulation.Snapshots.CompSnapshot,byte>
    // System.Func<Zelda.Simulation.Snapshots.PlayerBinding,byte>
    // System.Func<byte>
    // System.Func<int,byte>
    // System.Func<int,int>
    // System.Func<int>
    // System.Func<long,byte>
    // System.Func<long,long>
    // System.Func<long,object>
    // System.Func<long>
    // System.Func<object,System.Collections.Generic.KeyValuePair<object,object>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Func<object,System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Func<object,System.ValueTuple<byte,object>>
    // System.Func<object,Zelda.Protocol.BattleLoaded>
    // System.Func<object,Zelda.Protocol.BattleStatus>
    // System.Func<object,Zelda.Protocol.InputArrivalFeedback>
    // System.Func<object,Zelda.Protocol.JoinRejected>
    // System.Func<object,Zelda.Protocol.JoinRequest>
    // System.Func<object,Zelda.Protocol.JoinResponse>
    // System.Func<object,Zelda.Protocol.MoveInput>
    // System.Func<object,Zelda.Protocol.SnapshotRequest>
    // System.Func<object,Zelda.Simulation.Math.LocalPose>
    // System.Func<object,Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Func<object,Zelda.Simulation.Snapshots.PlayerBinding>
    // System.Func<object,byte>
    // System.Func<object,int,object>
    // System.Func<object,int>
    // System.Func<object,long>
    // System.Func<object,object,object>
    // System.Func<object,object>
    // System.Func<object>
    // System.IComparable<Zelda.Simulation.Math.Fix64>
    // System.IEquatable<SkillCueId>
    // System.IEquatable<Zelda.Simulation.Commands.HitTarget>
    // System.IEquatable<Zelda.Simulation.Commands.WorldDamageResult>
    // System.IEquatable<Zelda.Simulation.Math.Fix64>
    // System.IEquatable<Zelda.Simulation.Snapshots.SnapshotHash>
    // System.Linq.Buffer<SkillCueId>
    // System.Linq.Buffer<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>
    // System.Linq.Buffer<System.Collections.Generic.KeyValuePair<SkillCueId,object>>
    // System.Linq.Buffer<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>>
    // System.Linq.Buffer<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Linq.Buffer<Zelda.Simulation.Commands.HitTarget>
    // System.Linq.Buffer<Zelda.Simulation.Commands.WorldDamageResult>
    // System.Linq.Buffer<Zelda.Simulation.Physics.ColliderData>
    // System.Linq.Buffer<Zelda.Simulation.Skills.SkillCue>
    // System.Linq.Buffer<Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Linq.Buffer<Zelda.Simulation.Snapshots.PlayerBinding>
    // System.Linq.Buffer<int>
    // System.Linq.Buffer<long>
    // System.Linq.Buffer<object>
    // System.Linq.Enumerable.<ConcatIterator>d__59<object>
    // System.Linq.Enumerable.<DistinctIterator>d__68<long>
    // System.Linq.Enumerable.<OfTypeIterator>d__97<object>
    // System.Linq.Enumerable.<ReverseIterator>d__79<object>
    // System.Linq.Enumerable.<SelectIterator>d__5<object,object>
    // System.Linq.Enumerable.<SelectManyIterator>d__17<object,object>
    // System.Linq.Enumerable.Iterator<SkillCueId>
    // System.Linq.Enumerable.Iterator<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>
    // System.Linq.Enumerable.Iterator<System.Collections.Generic.KeyValuePair<SkillCueId,object>>
    // System.Linq.Enumerable.Iterator<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Linq.Enumerable.Iterator<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Linq.Enumerable.Iterator<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Linq.Enumerable.Iterator<Zelda.Simulation.Commands.HitTarget>
    // System.Linq.Enumerable.Iterator<Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Linq.Enumerable.Iterator<Zelda.Simulation.Snapshots.PlayerBinding>
    // System.Linq.Enumerable.Iterator<int>
    // System.Linq.Enumerable.Iterator<long>
    // System.Linq.Enumerable.Iterator<object>
    // System.Linq.Enumerable.WhereArrayIterator<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>
    // System.Linq.Enumerable.WhereArrayIterator<System.Collections.Generic.KeyValuePair<SkillCueId,object>>
    // System.Linq.Enumerable.WhereArrayIterator<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Linq.Enumerable.WhereArrayIterator<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Linq.Enumerable.WhereArrayIterator<int>
    // System.Linq.Enumerable.WhereArrayIterator<long>
    // System.Linq.Enumerable.WhereArrayIterator<object>
    // System.Linq.Enumerable.WhereEnumerableIterator<SkillCueId>
    // System.Linq.Enumerable.WhereEnumerableIterator<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>
    // System.Linq.Enumerable.WhereEnumerableIterator<System.Collections.Generic.KeyValuePair<SkillCueId,object>>
    // System.Linq.Enumerable.WhereEnumerableIterator<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Linq.Enumerable.WhereEnumerableIterator<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Linq.Enumerable.WhereEnumerableIterator<Zelda.Simulation.Commands.HitTarget>
    // System.Linq.Enumerable.WhereEnumerableIterator<Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Linq.Enumerable.WhereEnumerableIterator<Zelda.Simulation.Snapshots.PlayerBinding>
    // System.Linq.Enumerable.WhereEnumerableIterator<int>
    // System.Linq.Enumerable.WhereEnumerableIterator<long>
    // System.Linq.Enumerable.WhereEnumerableIterator<object>
    // System.Linq.Enumerable.WhereListIterator<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>
    // System.Linq.Enumerable.WhereListIterator<System.Collections.Generic.KeyValuePair<SkillCueId,object>>
    // System.Linq.Enumerable.WhereListIterator<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Linq.Enumerable.WhereListIterator<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Linq.Enumerable.WhereListIterator<int>
    // System.Linq.Enumerable.WhereListIterator<long>
    // System.Linq.Enumerable.WhereListIterator<object>
    // System.Linq.Enumerable.WhereSelectArrayIterator<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>,SkillCueId>
    // System.Linq.Enumerable.WhereSelectArrayIterator<System.Collections.Generic.KeyValuePair<long,long>,Zelda.Simulation.Snapshots.PlayerBinding>
    // System.Linq.Enumerable.WhereSelectArrayIterator<System.Collections.Generic.KeyValuePair<long,long>,long>
    // System.Linq.Enumerable.WhereSelectArrayIterator<System.Collections.Generic.KeyValuePair<object,object>,System.Collections.Generic.KeyValuePair<object,object>>
    // System.Linq.Enumerable.WhereSelectArrayIterator<System.Collections.Generic.KeyValuePair<object,object>,object>
    // System.Linq.Enumerable.WhereSelectArrayIterator<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>,Zelda.Simulation.Commands.HitTarget>
    // System.Linq.Enumerable.WhereSelectArrayIterator<Zelda.Simulation.Snapshots.CompSnapshot,Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Linq.Enumerable.WhereSelectArrayIterator<object,System.Collections.Generic.KeyValuePair<object,object>>
    // System.Linq.Enumerable.WhereSelectArrayIterator<object,Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Linq.Enumerable.WhereSelectArrayIterator<object,Zelda.Simulation.Snapshots.PlayerBinding>
    // System.Linq.Enumerable.WhereSelectArrayIterator<object,long>
    // System.Linq.Enumerable.WhereSelectArrayIterator<object,object>
    // System.Linq.Enumerable.WhereSelectEnumerableIterator<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>,SkillCueId>
    // System.Linq.Enumerable.WhereSelectEnumerableIterator<System.Collections.Generic.KeyValuePair<long,long>,Zelda.Simulation.Snapshots.PlayerBinding>
    // System.Linq.Enumerable.WhereSelectEnumerableIterator<System.Collections.Generic.KeyValuePair<long,long>,long>
    // System.Linq.Enumerable.WhereSelectEnumerableIterator<System.Collections.Generic.KeyValuePair<object,object>,System.Collections.Generic.KeyValuePair<object,object>>
    // System.Linq.Enumerable.WhereSelectEnumerableIterator<System.Collections.Generic.KeyValuePair<object,object>,object>
    // System.Linq.Enumerable.WhereSelectEnumerableIterator<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>,Zelda.Simulation.Commands.HitTarget>
    // System.Linq.Enumerable.WhereSelectEnumerableIterator<Zelda.Simulation.Snapshots.CompSnapshot,Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Linq.Enumerable.WhereSelectEnumerableIterator<object,System.Collections.Generic.KeyValuePair<object,object>>
    // System.Linq.Enumerable.WhereSelectEnumerableIterator<object,Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Linq.Enumerable.WhereSelectEnumerableIterator<object,Zelda.Simulation.Snapshots.PlayerBinding>
    // System.Linq.Enumerable.WhereSelectEnumerableIterator<object,long>
    // System.Linq.Enumerable.WhereSelectEnumerableIterator<object,object>
    // System.Linq.Enumerable.WhereSelectListIterator<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>,SkillCueId>
    // System.Linq.Enumerable.WhereSelectListIterator<System.Collections.Generic.KeyValuePair<long,long>,Zelda.Simulation.Snapshots.PlayerBinding>
    // System.Linq.Enumerable.WhereSelectListIterator<System.Collections.Generic.KeyValuePair<long,long>,long>
    // System.Linq.Enumerable.WhereSelectListIterator<System.Collections.Generic.KeyValuePair<object,object>,System.Collections.Generic.KeyValuePair<object,object>>
    // System.Linq.Enumerable.WhereSelectListIterator<System.Collections.Generic.KeyValuePair<object,object>,object>
    // System.Linq.Enumerable.WhereSelectListIterator<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>,Zelda.Simulation.Commands.HitTarget>
    // System.Linq.Enumerable.WhereSelectListIterator<Zelda.Simulation.Snapshots.CompSnapshot,Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Linq.Enumerable.WhereSelectListIterator<object,System.Collections.Generic.KeyValuePair<object,object>>
    // System.Linq.Enumerable.WhereSelectListIterator<object,Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Linq.Enumerable.WhereSelectListIterator<object,Zelda.Simulation.Snapshots.PlayerBinding>
    // System.Linq.Enumerable.WhereSelectListIterator<object,long>
    // System.Linq.Enumerable.WhereSelectListIterator<object,object>
    // System.Linq.EnumerableSorter<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>,long>
    // System.Linq.EnumerableSorter<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>>
    // System.Linq.EnumerableSorter<System.Collections.Generic.KeyValuePair<object,object>,int>
    // System.Linq.EnumerableSorter<System.Collections.Generic.KeyValuePair<object,object>,object>
    // System.Linq.EnumerableSorter<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Linq.EnumerableSorter<Zelda.Simulation.Commands.WorldDamageResult,byte>
    // System.Linq.EnumerableSorter<Zelda.Simulation.Commands.WorldDamageResult>
    // System.Linq.EnumerableSorter<int,int>
    // System.Linq.EnumerableSorter<int>
    // System.Linq.EnumerableSorter<long,long>
    // System.Linq.EnumerableSorter<long>
    // System.Linq.EnumerableSorter<object,int>
    // System.Linq.EnumerableSorter<object,long>
    // System.Linq.EnumerableSorter<object,object>
    // System.Linq.EnumerableSorter<object>
    // System.Linq.IOrderedEnumerable<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>>
    // System.Linq.IOrderedEnumerable<Zelda.Simulation.Commands.WorldDamageResult>
    // System.Linq.IOrderedEnumerable<object>
    // System.Linq.IdentityFunction.<>c<object>
    // System.Linq.IdentityFunction<object>
    // System.Linq.OrderedEnumerable.<GetEnumerator>d__1<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>>
    // System.Linq.OrderedEnumerable.<GetEnumerator>d__1<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Linq.OrderedEnumerable.<GetEnumerator>d__1<Zelda.Simulation.Commands.WorldDamageResult>
    // System.Linq.OrderedEnumerable.<GetEnumerator>d__1<int>
    // System.Linq.OrderedEnumerable.<GetEnumerator>d__1<long>
    // System.Linq.OrderedEnumerable.<GetEnumerator>d__1<object>
    // System.Linq.OrderedEnumerable<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>,long>
    // System.Linq.OrderedEnumerable<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>>
    // System.Linq.OrderedEnumerable<System.Collections.Generic.KeyValuePair<object,object>,int>
    // System.Linq.OrderedEnumerable<System.Collections.Generic.KeyValuePair<object,object>,object>
    // System.Linq.OrderedEnumerable<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Linq.OrderedEnumerable<Zelda.Simulation.Commands.WorldDamageResult,byte>
    // System.Linq.OrderedEnumerable<Zelda.Simulation.Commands.WorldDamageResult>
    // System.Linq.OrderedEnumerable<int,int>
    // System.Linq.OrderedEnumerable<int>
    // System.Linq.OrderedEnumerable<long,long>
    // System.Linq.OrderedEnumerable<long>
    // System.Linq.OrderedEnumerable<object,int>
    // System.Linq.OrderedEnumerable<object,long>
    // System.Linq.OrderedEnumerable<object,object>
    // System.Linq.OrderedEnumerable<object>
    // System.Linq.Set<long>
    // System.Nullable<ActorViewTimeline.State>
    // System.Nullable<UnityEngine.Vector3>
    // System.Nullable<Zelda.Protocol.BattleStatus>
    // System.Nullable<Zelda.Protocol.JoinRequest>
    // System.Nullable<Zelda.Simulation.Commands.PlayerMove>
    // System.Nullable<Zelda.Simulation.Math.Fix64>
    // System.Nullable<Zelda.Simulation.Math.FixQuaternion>
    // System.Nullable<Zelda.Simulation.Math.FixVector3>
    // System.Nullable<byte>
    // System.Nullable<int>
    // System.Predicate<BattleRoyaleEffects.ProjectileSample>
    // System.Predicate<MagicaCloth2.DataChunk>
    // System.Predicate<RibbonTrail.SamplePoint>
    // System.Predicate<SkillCueId>
    // System.Predicate<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>
    // System.Predicate<System.Collections.Generic.KeyValuePair<SkillCueId,object>>
    // System.Predicate<System.Collections.Generic.KeyValuePair<long,System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>>>
    // System.Predicate<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Predicate<System.Collections.Generic.KeyValuePair<long,long>>
    // System.Predicate<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Predicate<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Predicate<System.Guid>
    // System.Predicate<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>>
    // System.Predicate<System.ValueTuple<long,long,int>>
    // System.Predicate<System.ValueTuple<object,float>>
    // System.Predicate<System.ValueTuple<object,int,int,UnityEngine.Color,byte,UnityEngine.Color,byte>>
    // System.Predicate<System.ValueTuple<object,long,long,Zelda.Simulation.Math.Fix64>>
    // System.Predicate<System.ValueTuple<object,long,uint,Zelda.Simulation.Math.LocalPose,byte,long,long>>
    // System.Predicate<System.ValueTuple<object,object>>
    // System.Predicate<UnityEngine.Color>
    // System.Predicate<UnityEngine.EventSystems.RaycastResult>
    // System.Predicate<UnityEngine.Vector2>
    // System.Predicate<UnityEngine.Vector3>
    // System.Predicate<Zelda.Simulation.Commands.HitResult>
    // System.Predicate<Zelda.Simulation.Commands.PlayerMove>
    // System.Predicate<Zelda.Simulation.Commands.WorldDamageResult>
    // System.Predicate<Zelda.Simulation.Math.FixVector3>
    // System.Predicate<Zelda.Simulation.Physics.ColliderData>
    // System.Predicate<Zelda.Simulation.Physics.PhysicsBox>
    // System.Predicate<Zelda.Simulation.Skills.SkillCue>
    // System.Predicate<Zelda.Simulation.Snapshots.CompSnapshot>
    // System.Predicate<int>
    // System.Predicate<long>
    // System.Predicate<object>
    // System.Predicate<ushort>
    // System.ReadOnlySpan.Enumerator<Unity.Mathematics.float3>
    // System.ReadOnlySpan.Enumerator<UnityEngine.ModifiableContactPair>
    // System.ReadOnlySpan.Enumerator<Zelda.Simulation.Math.Fix64>
    // System.ReadOnlySpan.Enumerator<byte>
    // System.ReadOnlySpan.Enumerator<int>
    // System.ReadOnlySpan<Unity.Mathematics.float3>
    // System.ReadOnlySpan<UnityEngine.ModifiableContactPair>
    // System.ReadOnlySpan<Zelda.Simulation.Math.Fix64>
    // System.ReadOnlySpan<byte>
    // System.ReadOnlySpan<int>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<System.ValueTuple<byte,object>>
    // System.Runtime.CompilerServices.AsyncTaskMethodBuilder<object>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<System.ValueTuple<byte,object>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable.ConfiguredTaskAwaiter<object>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<System.ValueTuple<byte,object>>
    // System.Runtime.CompilerServices.ConfiguredTaskAwaitable<object>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<System.ValueTuple<byte,object>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter<object>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<System.ValueTuple<byte,object>>
    // System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable<object>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Runtime.CompilerServices.TaskAwaiter<System.ValueTuple<byte,object>>
    // System.Runtime.CompilerServices.TaskAwaiter<object>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<System.ValueTuple<byte,object>>
    // System.Runtime.CompilerServices.ValueTaskAwaiter<object>
    // System.Span.Enumerator<Unity.Mathematics.float3>
    // System.Span.Enumerator<UnityEngine.ModifiableContactPair>
    // System.Span.Enumerator<Zelda.Simulation.Math.Fix64>
    // System.Span.Enumerator<byte>
    // System.Span.Enumerator<int>
    // System.Span<Unity.Mathematics.float3>
    // System.Span<UnityEngine.ModifiableContactPair>
    // System.Span<Zelda.Simulation.Math.Fix64>
    // System.Span<byte>
    // System.Span<int>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<System.ValueTuple<byte,object>>
    // System.Threading.Tasks.ContinuationTaskFromResultTask<object>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Threading.Tasks.Sources.IValueTaskSource<System.ValueTuple<byte,object>>
    // System.Threading.Tasks.Sources.IValueTaskSource<object>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Threading.Tasks.Task<System.ValueTuple<byte,object>>
    // System.Threading.Tasks.Task<object>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<System.ValueTuple<byte,object>>
    // System.Threading.Tasks.TaskFactory.<>c__DisplayClass35_0<object>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Threading.Tasks.TaskFactory<System.ValueTuple<byte,object>>
    // System.Threading.Tasks.TaskFactory<object>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<System.ValueTuple<byte,object>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask.<>c<object>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<System.ValueTuple<byte,object>>
    // System.Threading.Tasks.ValueTask.ValueTaskSourceAsTask<object>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.Threading.Tasks.ValueTask<System.ValueTuple<byte,object>>
    // System.Threading.Tasks.ValueTask<object>
    // System.ValueTuple<UnityEngine.EntityId,UnityEngine.EntityId>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,System.ValueTuple<byte,object>>>
    // System.ValueTuple<byte,System.ValueTuple<byte,object>>
    // System.ValueTuple<byte,object>
    // System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>
    // System.ValueTuple<long,long,double,UnityEngine.Vector3>
    // System.ValueTuple<long,long,int>
    // System.ValueTuple<long,long,long,long,int,int,object>
    // System.ValueTuple<long,long>
    // System.ValueTuple<long,object,object>
    // System.ValueTuple<object,float>
    // System.ValueTuple<object,int,int,UnityEngine.Color,byte,UnityEngine.Color,byte>
    // System.ValueTuple<object,int>
    // System.ValueTuple<object,long,Zelda.Simulation.Math.FixVector3>
    // System.ValueTuple<object,long,long,Zelda.Simulation.Math.Fix64>
    // System.ValueTuple<object,long,long>
    // System.ValueTuple<object,long,uint,Zelda.Simulation.Math.LocalPose,byte,long,long>
    // System.ValueTuple<object,object,byte>
    // System.ValueTuple<object,object,int>
    // System.ValueTuple<object,object,object>
    // System.ValueTuple<object,object>
    // Unity.Collections.LowLevel.Unsafe.UnsafeList.ParallelReader<Unity.Mathematics.float3>
    // Unity.Collections.LowLevel.Unsafe.UnsafeList.ParallelReader<int>
    // Unity.Collections.LowLevel.Unsafe.UnsafeList.ParallelWriter<Unity.Mathematics.float3>
    // Unity.Collections.LowLevel.Unsafe.UnsafeList.ParallelWriter<int>
    // Unity.Collections.LowLevel.Unsafe.UnsafeList.ReadOnly<Unity.Mathematics.float3>
    // Unity.Collections.LowLevel.Unsafe.UnsafeList.ReadOnly<int>
    // Unity.Collections.LowLevel.Unsafe.UnsafeList<Unity.Mathematics.float3>
    // Unity.Collections.LowLevel.Unsafe.UnsafeList<int>
    // Unity.Collections.NativeArray.Enumerator<Unity.Mathematics.float3>
    // Unity.Collections.NativeArray.Enumerator<UnityEngine.ModifiableContactPair>
    // Unity.Collections.NativeArray.Enumerator<int>
    // Unity.Collections.NativeArray.ReadOnly.Enumerator<Unity.Mathematics.float3>
    // Unity.Collections.NativeArray.ReadOnly.Enumerator<UnityEngine.ModifiableContactPair>
    // Unity.Collections.NativeArray.ReadOnly.Enumerator<int>
    // Unity.Collections.NativeArray.ReadOnly<Unity.Mathematics.float3>
    // Unity.Collections.NativeArray.ReadOnly<UnityEngine.ModifiableContactPair>
    // Unity.Collections.NativeArray.ReadOnly<int>
    // Unity.Collections.NativeArray<Unity.Mathematics.float3>
    // Unity.Collections.NativeArray<UnityEngine.ModifiableContactPair>
    // Unity.Collections.NativeArray<int>
    // Unity.Collections.NativeList.ParallelWriter<Unity.Mathematics.float3>
    // Unity.Collections.NativeList.ParallelWriter<int>
    // Unity.Collections.NativeList<Unity.Mathematics.float3>
    // Unity.Collections.NativeList<int>
    // UnityEngine.Events.InvokableCall<byte>
    // UnityEngine.Events.UnityAction<UnityEngine.SceneManagement.Scene,int>
    // UnityEngine.Events.UnityAction<byte>
    // UnityEngine.Events.UnityEvent<byte>
    // UnityEngine.InputSystem.InputBindingComposite<UnityEngine.Vector2>
    // UnityEngine.InputSystem.InputControl<UnityEngine.Vector2>
    // UnityEngine.InputSystem.InputControl<int>
    // UnityEngine.InputSystem.InputProcessor<UnityEngine.Vector2>
    // UnityEngine.InputSystem.InputProcessor<int>
    // UnityEngine.InputSystem.Utilities.InlinedArray<object>
    // UnityEngine.InputSystem.Utilities.ReadOnlyArray.Enumerator<object>
    // UnityEngine.InputSystem.Utilities.ReadOnlyArray<object>
    // }}

    public void RefMethods()
    {
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,Zelda.Client.ClientBootstrap.<>c__DisplayClass63_0.<<ReturnToRoomAsync>g__LeaveAsync|0>d>(Cysharp.Threading.Tasks.UniTask.Awaiter&,Zelda.Client.ClientBootstrap.<>c__DisplayClass63_0.<<ReturnToRoomAsync>g__LeaveAsync|0>d&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,Zelda.Client.ClientBootstrap.<EnterBattleAsync>d__56>(Cysharp.Threading.Tasks.UniTask.Awaiter&,Zelda.Client.ClientBootstrap.<EnterBattleAsync>d__56&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,Zelda.Client.ClientBootstrap.<InitializeAsync>d__47>(Cysharp.Threading.Tasks.UniTask.Awaiter&,Zelda.Client.ClientBootstrap.<InitializeAsync>d__47&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,Zelda.Client.ClientBootstrap.<LoadSceneAsync>d__64>(Cysharp.Threading.Tasks.UniTask.Awaiter&,Zelda.Client.ClientBootstrap.<LoadSceneAsync>d__64&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,Zelda.Client.ClientBootstrap.<NavigateAsync>d__54>(Cysharp.Threading.Tasks.UniTask.Awaiter&,Zelda.Client.ClientBootstrap.<NavigateAsync>d__54&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,Zelda.Client.ClientBootstrap.<ReturnToRoomAsync>d__63>(Cysharp.Threading.Tasks.UniTask.Awaiter&,Zelda.Client.ClientBootstrap.<ReturnToRoomAsync>d__63&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,Zelda.Client.ClientBootstrap.<StartAsync>d__46>(Cysharp.Threading.Tasks.UniTask.Awaiter&,Zelda.Client.ClientBootstrap.<StartAsync>d__46&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,Zelda.Client.ClientBootstrap.<WaitForBattleStartAsync>d__58>(Cysharp.Threading.Tasks.UniTask.Awaiter&,Zelda.Client.ClientBootstrap.<WaitForBattleStartAsync>d__58&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,Zelda.Client.ClientBootstrap.<WatchBattleAsync>d__62>(Cysharp.Threading.Tasks.UniTask.Awaiter&,Zelda.Client.ClientBootstrap.<WatchBattleAsync>d__62&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,Zelda.Client.ClientRooms.<>c__DisplayClass38_0.<<LeaveAsync>b__0>d>(Cysharp.Threading.Tasks.UniTask.Awaiter&,Zelda.Client.ClientRooms.<>c__DisplayClass38_0.<<LeaveAsync>b__0>d&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,Zelda.Client.ClientRooms.<BattleOperationAsync>d__45>(Cysharp.Threading.Tasks.UniTask.Awaiter&,Zelda.Client.ClientRooms.<BattleOperationAsync>d__45&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,Zelda.Client.ClientRooms.<OperateAsync>d__44>(Cysharp.Threading.Tasks.UniTask.Awaiter&,Zelda.Client.ClientRooms.<OperateAsync>d__44&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,Zelda.Client.ClientRooms.<PollAsync>d__47>(Cysharp.Threading.Tasks.UniTask.Awaiter&,Zelda.Client.ClientRooms.<PollAsync>d__47&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,Zelda.Client.ClientRooms.<ReadLatestAsync>d__46>(Cysharp.Threading.Tasks.UniTask.Awaiter&,Zelda.Client.ClientRooms.<ReadLatestAsync>d__46&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,Zelda.Client.ClientRooms.<RestoreAsync>d__42>(Cysharp.Threading.Tasks.UniTask.Awaiter&,Zelda.Client.ClientRooms.<RestoreAsync>d__42&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,Zelda.Client.LobbyView.<LogoutAsync>d__27>(Cysharp.Threading.Tasks.UniTask.Awaiter&,Zelda.Client.LobbyView.<LogoutAsync>d__27&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,Zelda.Client.LoginView.<<OpenRegistration>b__31_0>d>(Cysharp.Threading.Tasks.UniTask.Awaiter&,Zelda.Client.LoginView.<<OpenRegistration>b__31_0>d&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,Zelda.Client.LoginView.<>c__DisplayClass35_0.<<Submit>b__1>d>(Cysharp.Threading.Tasks.UniTask.Awaiter&,Zelda.Client.LoginView.<>c__DisplayClass35_0.<<Submit>b__1>d&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,Zelda.Client.LoginView.<ExecuteAsync>d__36>(Cysharp.Threading.Tasks.UniTask.Awaiter&,Zelda.Client.LoginView.<ExecuteAsync>d__36&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.ClientBootstrap.<EnterBattleAsync>d__56>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.ClientBootstrap.<EnterBattleAsync>d__56&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.ClientBootstrap.<NavigateAsync>d__54>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.ClientBootstrap.<NavigateAsync>d__54&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.ClientRooms.<>c__DisplayClass35_0.<<CreateAsync>b__0>d>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.ClientRooms.<>c__DisplayClass35_0.<<CreateAsync>b__0>d&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.ClientRooms.<>c__DisplayClass36_0.<<JoinAsync>b__0>d>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.ClientRooms.<>c__DisplayClass36_0.<<JoinAsync>b__0>d&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.ClientRooms.<>c__DisplayClass37_0.<<ReadyAsync>b__0>d>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.ClientRooms.<>c__DisplayClass37_0.<<ReadyAsync>b__0>d&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.ClientRooms.<BattleOperationAsync>d__45>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.ClientRooms.<BattleOperationAsync>d__45&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.ClientRooms.<FetchAsync>d__48>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.ClientRooms.<FetchAsync>d__48&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.LobbyClient.<LeaveRoomAsync>d__31>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.LobbyClient.<LeaveRoomAsync>d__31&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.LobbyClient.<LogoutAsync>d__14>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.LobbyClient.<LogoutAsync>d__14&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.LobbyClient.<ReturnFromBattleAsync>d__32>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.LobbyClient.<ReturnFromBattleAsync>d__32&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.LobbyClient.<StopRoomAsync>d__35>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.LobbyClient.<StopRoomAsync>d__35&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.LoginView.<>c__DisplayClass34_0.<<SubmitRegistration>b__0>d>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.LoginView.<>c__DisplayClass34_0.<<SubmitRegistration>b__0>d&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.LoginView.<>c__DisplayClass35_0.<<Submit>b__1>d>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.LoginView.<>c__DisplayClass35_0.<<Submit>b__1>d&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<System.Runtime.CompilerServices.TaskAwaiter,Zelda.Client.ClientRooms.<OperateAsync>d__44>(System.Runtime.CompilerServices.TaskAwaiter&,Zelda.Client.ClientRooms.<OperateAsync>d__44&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<System.Runtime.CompilerServices.TaskAwaiter,Zelda.Client.ClientRooms.<PollAsync>d__47>(System.Runtime.CompilerServices.TaskAwaiter&,Zelda.Client.ClientRooms.<PollAsync>d__47&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<System.Runtime.CompilerServices.TaskAwaiter,Zelda.Client.ClientRooms.<ReadLatestAsync>d__46>(System.Runtime.CompilerServices.TaskAwaiter&,Zelda.Client.ClientRooms.<ReadLatestAsync>d__46&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<System.Runtime.CompilerServices.TaskAwaiter,Zelda.Client.ClientRooms.<RestoreAsync>d__42>(System.Runtime.CompilerServices.TaskAwaiter&,Zelda.Client.ClientRooms.<RestoreAsync>d__42&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<YooAsset.OperationAwaiter,Zelda.Client.ClientBootstrap.<EnterBattleAsync>d__56>(YooAsset.OperationAwaiter&,Zelda.Client.ClientBootstrap.<EnterBattleAsync>d__56&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.AwaitUnsafeOnCompleted<YooAsset.OperationAwaiter,Zelda.Client.ClientBootstrap.<InitializeAsync>d__47>(YooAsset.OperationAwaiter&,Zelda.Client.ClientBootstrap.<InitializeAsync>d__47&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter,Zelda.Client.ClientBootstrap.<GetBattleAdmissionAsync>d__57>(Cysharp.Threading.Tasks.UniTask.Awaiter&,Zelda.Client.ClientBootstrap.<GetBattleAdmissionAsync>d__57&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.ClientBootstrap.<GetBattleAdmissionAsync>d__57>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.ClientBootstrap.<GetBattleAdmissionAsync>d__57&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.LobbyClient.<CreateRoomAsync>d__29>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.LobbyClient.<CreateRoomAsync>d__29&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.LobbyClient.<GetBattleJoinInfoAsync>d__36>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.LobbyClient.<GetBattleJoinInfoAsync>d__36&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.LobbyClient.<GetMeAsync>d__13>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.LobbyClient.<GetMeAsync>d__13&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.LobbyClient.<GetMyRoomAsync>d__27>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.LobbyClient.<GetMyRoomAsync>d__27&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.LobbyClient.<GetRoomAsync>d__28>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.LobbyClient.<GetRoomAsync>d__28&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.LobbyClient.<JoinRoomAsync>d__30>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.LobbyClient.<JoinRoomAsync>d__30&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.LobbyClient.<ListRoomsAsync>d__26>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.LobbyClient.<ListRoomsAsync>d__26&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.LobbyClient.<LoginAsync>d__12>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.LobbyClient.<LoginAsync>d__12&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.LobbyClient.<RegisterAsync>d__11>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.LobbyClient.<RegisterAsync>d__11&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.LobbyClient.<SendAsync>d__15>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.LobbyClient.<SendAsync>d__15&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.LobbyClient.<SetReadyAsync>d__33>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.LobbyClient.<SetReadyAsync>d__33&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.AwaitUnsafeOnCompleted<Cysharp.Threading.Tasks.UniTask.Awaiter<object>,Zelda.Client.LobbyClient.<StartRoomAsync>d__34>(Cysharp.Threading.Tasks.UniTask.Awaiter<object>&,Zelda.Client.LobbyClient.<StartRoomAsync>d__34&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.ClientBootstrap.<>c__DisplayClass63_0.<<ReturnToRoomAsync>g__LeaveAsync|0>d>(Zelda.Client.ClientBootstrap.<>c__DisplayClass63_0.<<ReturnToRoomAsync>g__LeaveAsync|0>d&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.ClientBootstrap.<EnterBattleAsync>d__56>(Zelda.Client.ClientBootstrap.<EnterBattleAsync>d__56&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.ClientBootstrap.<InitializeAsync>d__47>(Zelda.Client.ClientBootstrap.<InitializeAsync>d__47&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.ClientBootstrap.<LoadSceneAsync>d__64>(Zelda.Client.ClientBootstrap.<LoadSceneAsync>d__64&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.ClientBootstrap.<NavigateAsync>d__54>(Zelda.Client.ClientBootstrap.<NavigateAsync>d__54&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.ClientBootstrap.<ReturnToRoomAsync>d__63>(Zelda.Client.ClientBootstrap.<ReturnToRoomAsync>d__63&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.ClientBootstrap.<StartAsync>d__46>(Zelda.Client.ClientBootstrap.<StartAsync>d__46&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.ClientBootstrap.<WaitForBattleStartAsync>d__58>(Zelda.Client.ClientBootstrap.<WaitForBattleStartAsync>d__58&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.ClientBootstrap.<WatchBattleAsync>d__62>(Zelda.Client.ClientBootstrap.<WatchBattleAsync>d__62&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.ClientRooms.<>c__DisplayClass35_0.<<CreateAsync>b__0>d>(Zelda.Client.ClientRooms.<>c__DisplayClass35_0.<<CreateAsync>b__0>d&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.ClientRooms.<>c__DisplayClass36_0.<<JoinAsync>b__0>d>(Zelda.Client.ClientRooms.<>c__DisplayClass36_0.<<JoinAsync>b__0>d&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.ClientRooms.<>c__DisplayClass37_0.<<ReadyAsync>b__0>d>(Zelda.Client.ClientRooms.<>c__DisplayClass37_0.<<ReadyAsync>b__0>d&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.ClientRooms.<>c__DisplayClass38_0.<<LeaveAsync>b__0>d>(Zelda.Client.ClientRooms.<>c__DisplayClass38_0.<<LeaveAsync>b__0>d&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.ClientRooms.<BattleOperationAsync>d__45>(Zelda.Client.ClientRooms.<BattleOperationAsync>d__45&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.ClientRooms.<FetchAsync>d__48>(Zelda.Client.ClientRooms.<FetchAsync>d__48&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.ClientRooms.<OperateAsync>d__44>(Zelda.Client.ClientRooms.<OperateAsync>d__44&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.ClientRooms.<PollAsync>d__47>(Zelda.Client.ClientRooms.<PollAsync>d__47&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.ClientRooms.<ReadLatestAsync>d__46>(Zelda.Client.ClientRooms.<ReadLatestAsync>d__46&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.ClientRooms.<RestoreAsync>d__42>(Zelda.Client.ClientRooms.<RestoreAsync>d__42&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.LobbyClient.<LeaveRoomAsync>d__31>(Zelda.Client.LobbyClient.<LeaveRoomAsync>d__31&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.LobbyClient.<LogoutAsync>d__14>(Zelda.Client.LobbyClient.<LogoutAsync>d__14&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.LobbyClient.<ReturnFromBattleAsync>d__32>(Zelda.Client.LobbyClient.<ReturnFromBattleAsync>d__32&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.LobbyClient.<StopRoomAsync>d__35>(Zelda.Client.LobbyClient.<StopRoomAsync>d__35&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.LobbyView.<LogoutAsync>d__27>(Zelda.Client.LobbyView.<LogoutAsync>d__27&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.LoginView.<<OpenRegistration>b__31_0>d>(Zelda.Client.LoginView.<<OpenRegistration>b__31_0>d&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.LoginView.<>c__DisplayClass34_0.<<SubmitRegistration>b__0>d>(Zelda.Client.LoginView.<>c__DisplayClass34_0.<<SubmitRegistration>b__0>d&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.LoginView.<>c__DisplayClass35_0.<<Submit>b__1>d>(Zelda.Client.LoginView.<>c__DisplayClass35_0.<<Submit>b__1>d&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder.Start<Zelda.Client.LoginView.<ExecuteAsync>d__36>(Zelda.Client.LoginView.<ExecuteAsync>d__36&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<Zelda.Client.ClientBootstrap.<GetBattleAdmissionAsync>d__57>(Zelda.Client.ClientBootstrap.<GetBattleAdmissionAsync>d__57&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<Zelda.Client.LobbyClient.<CreateRoomAsync>d__29>(Zelda.Client.LobbyClient.<CreateRoomAsync>d__29&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<Zelda.Client.LobbyClient.<GetBattleJoinInfoAsync>d__36>(Zelda.Client.LobbyClient.<GetBattleJoinInfoAsync>d__36&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<Zelda.Client.LobbyClient.<GetMeAsync>d__13>(Zelda.Client.LobbyClient.<GetMeAsync>d__13&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<Zelda.Client.LobbyClient.<GetMyRoomAsync>d__27>(Zelda.Client.LobbyClient.<GetMyRoomAsync>d__27&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<Zelda.Client.LobbyClient.<GetRoomAsync>d__28>(Zelda.Client.LobbyClient.<GetRoomAsync>d__28&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<Zelda.Client.LobbyClient.<JoinRoomAsync>d__30>(Zelda.Client.LobbyClient.<JoinRoomAsync>d__30&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<Zelda.Client.LobbyClient.<ListRoomsAsync>d__26>(Zelda.Client.LobbyClient.<ListRoomsAsync>d__26&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<Zelda.Client.LobbyClient.<LoginAsync>d__12>(Zelda.Client.LobbyClient.<LoginAsync>d__12&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<Zelda.Client.LobbyClient.<RegisterAsync>d__11>(Zelda.Client.LobbyClient.<RegisterAsync>d__11&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<Zelda.Client.LobbyClient.<SendAsync>d__15>(Zelda.Client.LobbyClient.<SendAsync>d__15&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<Zelda.Client.LobbyClient.<SetReadyAsync>d__33>(Zelda.Client.LobbyClient.<SetReadyAsync>d__33&)
        // System.Void Cysharp.Threading.Tasks.CompilerServices.AsyncUniTaskMethodBuilder<object>.Start<Zelda.Client.LobbyClient.<StartRoomAsync>d__34>(Zelda.Client.LobbyClient.<StartRoomAsync>d__34&)
        // object DG.Tweening.TweenSettingsExtensions.OnKill<object>(object,DG.Tweening.TweenCallback)
        // object DG.Tweening.TweenSettingsExtensions.SetDelay<object>(object,float)
        // object DG.Tweening.TweenSettingsExtensions.SetEase<object>(object,DG.Tweening.Ease)
        // object DG.Tweening.TweenSettingsExtensions.SetRecyclable<object>(object,bool)
        // object DG.Tweening.TweenSettingsExtensions.SetUpdate<object>(object,bool)
        // object Newtonsoft.Json.JsonConvert.DeserializeObject<object>(string)
        // object Newtonsoft.Json.JsonConvert.DeserializeObject<object>(string,Newtonsoft.Json.JsonSerializerSettings)
        // object System.Activator.CreateInstance<object>()
        // System.Collections.ObjectModel.ReadOnlyCollection<Zelda.Simulation.Math.Fix64> System.Array.AsReadOnly<Zelda.Simulation.Math.Fix64>(Zelda.Simulation.Math.Fix64[])
        // System.Collections.ObjectModel.ReadOnlyCollection<Zelda.Simulation.Math.LocalPose> System.Array.AsReadOnly<Zelda.Simulation.Math.LocalPose>(Zelda.Simulation.Math.LocalPose[])
        // System.Collections.ObjectModel.ReadOnlyCollection<object> System.Array.AsReadOnly<object>(object[])
        // Zelda.Simulation.Commands.HitTarget[] System.Array.ConvertAll<long,Zelda.Simulation.Commands.HitTarget>(long[],System.Converter<long,Zelda.Simulation.Commands.HitTarget>)
        // uint[] System.Array.ConvertAll<object,uint>(object[],System.Converter<object,uint>)
        // ActorCueView.CueVariantBinding[] System.Array.Empty<ActorCueView.CueVariantBinding>()
        // CharacterAnimSet.ClipBinding[] System.Array.Empty<CharacterAnimSet.ClipBinding>()
        // CharacterAnimSet.MotionNode[] System.Array.Empty<CharacterAnimSet.MotionNode>()
        // CharacterAnimSet.SkillAnimationBinding[] System.Array.Empty<CharacterAnimSet.SkillAnimationBinding>()
        // CharacterAnimSet.SkillLayerWeight[] System.Array.Empty<CharacterAnimSet.SkillLayerWeight>()
        // CharacterAnimSet.WeaponLayerWeight[] System.Array.Empty<CharacterAnimSet.WeaponLayerWeight>()
        // ClothPoseDriver.Connection[] System.Array.Empty<ClothPoseDriver.Connection>()
        // ClothPoseDriver.Driver[] System.Array.Empty<ClothPoseDriver.Driver>()
        // ClothPoseDriver.Output[] System.Array.Empty<ClothPoseDriver.Output>()
        // ClothPoseDriver.Pose[] System.Array.Empty<ClothPoseDriver.Pose>()
        // ClothProxyDriver.Binding[] System.Array.Empty<ClothProxyDriver.Binding>()
        // ClothProxyDriver.BonePose[] System.Array.Empty<ClothProxyDriver.BonePose>()
        // CueSocketBinding[] System.Array.Empty<CueSocketBinding>()
        // GroundWeaponDropDemo.MaterialPair[] System.Array.Empty<GroundWeaponDropDemo.MaterialPair>()
        // MovementStepBinding[] System.Array.Empty<MovementStepBinding>()
        // MovementTakeoffCue[] System.Array.Empty<MovementTakeoffCue>()
        // PrefabCatalog.Entry[] System.Array.Empty<PrefabCatalog.Entry>()
        // UnityEngine.Matrix4x4[] System.Array.Empty<UnityEngine.Matrix4x4>()
        // Zelda.Simulation.Commands.HitResult[] System.Array.Empty<Zelda.Simulation.Commands.HitResult>()
        // Zelda.Simulation.Commands.HitTarget[] System.Array.Empty<Zelda.Simulation.Commands.HitTarget>()
        // Zelda.Simulation.Commands.PlayerMove[] System.Array.Empty<Zelda.Simulation.Commands.PlayerMove>()
        // Zelda.Simulation.Commands.WorldDamageResult[] System.Array.Empty<Zelda.Simulation.Commands.WorldDamageResult>()
        // Zelda.Simulation.Physics.ColliderData[] System.Array.Empty<Zelda.Simulation.Physics.ColliderData>()
        // Zelda.Simulation.Skills.SkillCue[] System.Array.Empty<Zelda.Simulation.Skills.SkillCue>()
        // Zelda.Simulation.Snapshots.CompSnapshot[] System.Array.Empty<Zelda.Simulation.Snapshots.CompSnapshot>()
        // Zelda.Simulation.Snapshots.PlayerBinding[] System.Array.Empty<Zelda.Simulation.Snapshots.PlayerBinding>()
        // byte[] System.Array.Empty<byte>()
        // float[] System.Array.Empty<float>()
        // int[] System.Array.Empty<int>()
        // long[] System.Array.Empty<long>()
        // object[] System.Array.Empty<object>()
        // bool System.Array.Exists<object>(object[],System.Predicate<object>)
        // bool System.Array.Exists<ushort>(ushort[],System.Predicate<ushort>)
        // object System.Array.Find<object>(object[],System.Predicate<object>)
        // int System.Array.FindIndex<object>(object[],System.Predicate<object>)
        // int System.Array.FindIndex<object>(object[],int,int,System.Predicate<object>)
        // int System.Array.FindIndex<ushort>(ushort[],System.Predicate<ushort>)
        // int System.Array.FindIndex<ushort>(ushort[],int,int,System.Predicate<ushort>)
        // int System.Array.IndexOf<int>(int[],int)
        // int System.Array.IndexOfImpl<int>(int[],int,int,int)
        // System.Void System.Array.Sort<long>(long[])
        // System.Void System.Array.Sort<long>(long[],int,int)
        // System.Void System.Array.Sort<long>(long[],int,int,System.Collections.Generic.IComparer<long>)
        // System.Void System.Array.Sort<object>(object[],System.Comparison<object>)
        // int System.HashCode.Combine<byte,long,long,long,Zelda.Simulation.Math.Fix64>(byte,long,long,long,Zelda.Simulation.Math.Fix64)
        // int System.HashCode.Combine<long,byte,Zelda.Simulation.Math.FixVector3,Zelda.Simulation.Math.FixVector3,Zelda.Simulation.Math.FixQuaternion>(long,byte,Zelda.Simulation.Math.FixVector3,Zelda.Simulation.Math.FixVector3,Zelda.Simulation.Math.FixQuaternion)
        // bool System.Linq.Enumerable.Any<Zelda.Simulation.Commands.HitResult>(System.Collections.Generic.IEnumerable<Zelda.Simulation.Commands.HitResult>,System.Func<Zelda.Simulation.Commands.HitResult,bool>)
        // bool System.Linq.Enumerable.Any<Zelda.Simulation.Skills.SkillCue>(System.Collections.Generic.IEnumerable<Zelda.Simulation.Skills.SkillCue>,System.Func<Zelda.Simulation.Skills.SkillCue,bool>)
        // bool System.Linq.Enumerable.Any<Zelda.Simulation.Snapshots.CompSnapshot>(System.Collections.Generic.IEnumerable<Zelda.Simulation.Snapshots.CompSnapshot>,System.Func<Zelda.Simulation.Snapshots.CompSnapshot,bool>)
        // bool System.Linq.Enumerable.Any<Zelda.Simulation.Snapshots.PlayerBinding>(System.Collections.Generic.IEnumerable<Zelda.Simulation.Snapshots.PlayerBinding>,System.Func<Zelda.Simulation.Snapshots.PlayerBinding,bool>)
        // bool System.Linq.Enumerable.Any<object>(System.Collections.Generic.IEnumerable<object>,System.Func<object,bool>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.Concat<object>(System.Collections.Generic.IEnumerable<object>,System.Collections.Generic.IEnumerable<object>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.ConcatIterator<object>(System.Collections.Generic.IEnumerable<object>,System.Collections.Generic.IEnumerable<object>)
        // int System.Linq.Enumerable.Count<long>(System.Collections.Generic.IEnumerable<long>)
        // int System.Linq.Enumerable.Count<object>(System.Collections.Generic.IEnumerable<object>,System.Func<object,bool>)
        // System.Collections.Generic.IEnumerable<long> System.Linq.Enumerable.Distinct<long>(System.Collections.Generic.IEnumerable<long>)
        // System.Collections.Generic.IEnumerable<long> System.Linq.Enumerable.DistinctIterator<long>(System.Collections.Generic.IEnumerable<long>,System.Collections.Generic.IEqualityComparer<long>)
        // System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64> System.Linq.Enumerable.First<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>>(System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>>)
        // object System.Linq.Enumerable.First<object>(System.Collections.Generic.IEnumerable<object>,System.Func<object,bool>)
        // object System.Linq.Enumerable.FirstOrDefault<object>(System.Collections.Generic.IEnumerable<object>,System.Func<object,bool>)
        // long System.Linq.Enumerable.LastOrDefault<long>(System.Collections.Generic.IEnumerable<long>)
        // long System.Linq.Enumerable.Max<object>(System.Collections.Generic.IEnumerable<object>,System.Func<object,long>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.OfType<object>(System.Collections.IEnumerable)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.OfTypeIterator<object>(System.Collections.IEnumerable)
        // System.Linq.IOrderedEnumerable<System.Collections.Generic.KeyValuePair<object,object>> System.Linq.Enumerable.OrderBy<System.Collections.Generic.KeyValuePair<object,object>,int>(System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<object,object>>,System.Func<System.Collections.Generic.KeyValuePair<object,object>,int>)
        // System.Linq.IOrderedEnumerable<System.Collections.Generic.KeyValuePair<object,object>> System.Linq.Enumerable.OrderBy<System.Collections.Generic.KeyValuePair<object,object>,object>(System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<object,object>>,System.Func<System.Collections.Generic.KeyValuePair<object,object>,object>,System.Collections.Generic.IComparer<object>)
        // System.Linq.IOrderedEnumerable<Zelda.Simulation.Commands.WorldDamageResult> System.Linq.Enumerable.OrderBy<Zelda.Simulation.Commands.WorldDamageResult,byte>(System.Collections.Generic.IEnumerable<Zelda.Simulation.Commands.WorldDamageResult>,System.Func<Zelda.Simulation.Commands.WorldDamageResult,byte>)
        // System.Linq.IOrderedEnumerable<int> System.Linq.Enumerable.OrderBy<int,int>(System.Collections.Generic.IEnumerable<int>,System.Func<int,int>)
        // System.Linq.IOrderedEnumerable<long> System.Linq.Enumerable.OrderBy<long,long>(System.Collections.Generic.IEnumerable<long>,System.Func<long,long>)
        // System.Linq.IOrderedEnumerable<object> System.Linq.Enumerable.OrderBy<object,int>(System.Collections.Generic.IEnumerable<object>,System.Func<object,int>)
        // System.Linq.IOrderedEnumerable<object> System.Linq.Enumerable.OrderBy<object,long>(System.Collections.Generic.IEnumerable<object>,System.Func<object,long>)
        // System.Linq.IOrderedEnumerable<object> System.Linq.Enumerable.OrderBy<object,object>(System.Collections.Generic.IEnumerable<object>,System.Func<object,object>,System.Collections.Generic.IComparer<object>)
        // System.Linq.IOrderedEnumerable<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>> System.Linq.Enumerable.OrderByDescending<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>,long>(System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>>,System.Func<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>,long>)
        // System.Linq.IOrderedEnumerable<object> System.Linq.Enumerable.OrderByDescending<object,int>(System.Collections.Generic.IEnumerable<object>,System.Func<object,int>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.Reverse<object>(System.Collections.Generic.IEnumerable<object>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.ReverseIterator<object>(System.Collections.Generic.IEnumerable<object>)
        // System.Collections.Generic.IEnumerable<SkillCueId> System.Linq.Enumerable.Select<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>,SkillCueId>(System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>,System.Func<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>,SkillCueId>)
        // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<object,object>> System.Linq.Enumerable.Select<System.Collections.Generic.KeyValuePair<object,object>,System.Collections.Generic.KeyValuePair<object,object>>(System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<object,object>>,System.Func<System.Collections.Generic.KeyValuePair<object,object>,System.Collections.Generic.KeyValuePair<object,object>>)
        // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<object,object>> System.Linq.Enumerable.Select<object,System.Collections.Generic.KeyValuePair<object,object>>(System.Collections.Generic.IEnumerable<object>,System.Func<object,System.Collections.Generic.KeyValuePair<object,object>>)
        // System.Collections.Generic.IEnumerable<Zelda.Simulation.Commands.HitTarget> System.Linq.Enumerable.Select<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>,Zelda.Simulation.Commands.HitTarget>(System.Collections.Generic.IEnumerable<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>>,System.Func<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>,Zelda.Simulation.Commands.HitTarget>)
        // System.Collections.Generic.IEnumerable<Zelda.Simulation.Snapshots.CompSnapshot> System.Linq.Enumerable.Select<Zelda.Simulation.Snapshots.CompSnapshot,Zelda.Simulation.Snapshots.CompSnapshot>(System.Collections.Generic.IEnumerable<Zelda.Simulation.Snapshots.CompSnapshot>,System.Func<Zelda.Simulation.Snapshots.CompSnapshot,Zelda.Simulation.Snapshots.CompSnapshot>)
        // System.Collections.Generic.IEnumerable<Zelda.Simulation.Snapshots.CompSnapshot> System.Linq.Enumerable.Select<object,Zelda.Simulation.Snapshots.CompSnapshot>(System.Collections.Generic.IEnumerable<object>,System.Func<object,Zelda.Simulation.Snapshots.CompSnapshot>)
        // System.Collections.Generic.IEnumerable<Zelda.Simulation.Snapshots.PlayerBinding> System.Linq.Enumerable.Select<System.Collections.Generic.KeyValuePair<long,long>,Zelda.Simulation.Snapshots.PlayerBinding>(System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<long,long>>,System.Func<System.Collections.Generic.KeyValuePair<long,long>,Zelda.Simulation.Snapshots.PlayerBinding>)
        // System.Collections.Generic.IEnumerable<Zelda.Simulation.Snapshots.PlayerBinding> System.Linq.Enumerable.Select<object,Zelda.Simulation.Snapshots.PlayerBinding>(System.Collections.Generic.IEnumerable<object>,System.Func<object,Zelda.Simulation.Snapshots.PlayerBinding>)
        // System.Collections.Generic.IEnumerable<long> System.Linq.Enumerable.Select<System.Collections.Generic.KeyValuePair<long,long>,long>(System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<long,long>>,System.Func<System.Collections.Generic.KeyValuePair<long,long>,long>)
        // System.Collections.Generic.IEnumerable<long> System.Linq.Enumerable.Select<object,long>(System.Collections.Generic.IEnumerable<object>,System.Func<object,long>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.Select<System.Collections.Generic.KeyValuePair<object,object>,object>(System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<object,object>>,System.Func<System.Collections.Generic.KeyValuePair<object,object>,object>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.Select<object,object>(System.Collections.Generic.IEnumerable<object>,System.Func<object,int,object>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.Select<object,object>(System.Collections.Generic.IEnumerable<object>,System.Func<object,object>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.SelectIterator<object,object>(System.Collections.Generic.IEnumerable<object>,System.Func<object,int,object>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.SelectMany<object,object>(System.Collections.Generic.IEnumerable<object>,System.Func<object,System.Collections.Generic.IEnumerable<object>>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.SelectManyIterator<object,object>(System.Collections.Generic.IEnumerable<object>,System.Func<object,System.Collections.Generic.IEnumerable<object>>)
        // bool System.Linq.Enumerable.SequenceEqual<Zelda.Simulation.Commands.HitTarget>(System.Collections.Generic.IEnumerable<Zelda.Simulation.Commands.HitTarget>,System.Collections.Generic.IEnumerable<Zelda.Simulation.Commands.HitTarget>)
        // bool System.Linq.Enumerable.SequenceEqual<Zelda.Simulation.Commands.HitTarget>(System.Collections.Generic.IEnumerable<Zelda.Simulation.Commands.HitTarget>,System.Collections.Generic.IEnumerable<Zelda.Simulation.Commands.HitTarget>,System.Collections.Generic.IEqualityComparer<Zelda.Simulation.Commands.HitTarget>)
        // bool System.Linq.Enumerable.SequenceEqual<Zelda.Simulation.Commands.WorldDamageResult>(System.Collections.Generic.IEnumerable<Zelda.Simulation.Commands.WorldDamageResult>,System.Collections.Generic.IEnumerable<Zelda.Simulation.Commands.WorldDamageResult>)
        // bool System.Linq.Enumerable.SequenceEqual<Zelda.Simulation.Commands.WorldDamageResult>(System.Collections.Generic.IEnumerable<Zelda.Simulation.Commands.WorldDamageResult>,System.Collections.Generic.IEnumerable<Zelda.Simulation.Commands.WorldDamageResult>,System.Collections.Generic.IEqualityComparer<Zelda.Simulation.Commands.WorldDamageResult>)
        // bool System.Linq.Enumerable.SequenceEqual<byte>(System.Collections.Generic.IEnumerable<byte>,System.Collections.Generic.IEnumerable<byte>)
        // bool System.Linq.Enumerable.SequenceEqual<byte>(System.Collections.Generic.IEnumerable<byte>,System.Collections.Generic.IEnumerable<byte>,System.Collections.Generic.IEqualityComparer<byte>)
        // bool System.Linq.Enumerable.SequenceEqual<long>(System.Collections.Generic.IEnumerable<long>,System.Collections.Generic.IEnumerable<long>)
        // bool System.Linq.Enumerable.SequenceEqual<long>(System.Collections.Generic.IEnumerable<long>,System.Collections.Generic.IEnumerable<long>,System.Collections.Generic.IEqualityComparer<long>)
        // object System.Linq.Enumerable.Single<object>(System.Collections.Generic.IEnumerable<object>)
        // object System.Linq.Enumerable.Single<object>(System.Collections.Generic.IEnumerable<object>,System.Func<object,bool>)
        // System.Linq.IOrderedEnumerable<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>> System.Linq.Enumerable.ThenBy<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>,long>(System.Linq.IOrderedEnumerable<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>>,System.Func<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>,long>)
        // System.Linq.IOrderedEnumerable<Zelda.Simulation.Commands.WorldDamageResult> System.Linq.Enumerable.ThenBy<Zelda.Simulation.Commands.WorldDamageResult,long>(System.Linq.IOrderedEnumerable<Zelda.Simulation.Commands.WorldDamageResult>,System.Func<Zelda.Simulation.Commands.WorldDamageResult,long>)
        // System.Linq.IOrderedEnumerable<object> System.Linq.Enumerable.ThenByDescending<object,long>(System.Linq.IOrderedEnumerable<object>,System.Func<object,long>)
        // SkillCueId[] System.Linq.Enumerable.ToArray<SkillCueId>(System.Collections.Generic.IEnumerable<SkillCueId>)
        // System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>[] System.Linq.Enumerable.ToArray<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>(System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>)
        // System.Collections.Generic.KeyValuePair<SkillCueId,object>[] System.Linq.Enumerable.ToArray<System.Collections.Generic.KeyValuePair<SkillCueId,object>>(System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<SkillCueId,object>>)
        // System.Collections.Generic.KeyValuePair<object,object>[] System.Linq.Enumerable.ToArray<System.Collections.Generic.KeyValuePair<object,object>>(System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<object,object>>)
        // Zelda.Simulation.Commands.HitTarget[] System.Linq.Enumerable.ToArray<Zelda.Simulation.Commands.HitTarget>(System.Collections.Generic.IEnumerable<Zelda.Simulation.Commands.HitTarget>)
        // Zelda.Simulation.Commands.WorldDamageResult[] System.Linq.Enumerable.ToArray<Zelda.Simulation.Commands.WorldDamageResult>(System.Collections.Generic.IEnumerable<Zelda.Simulation.Commands.WorldDamageResult>)
        // Zelda.Simulation.Physics.ColliderData[] System.Linq.Enumerable.ToArray<Zelda.Simulation.Physics.ColliderData>(System.Collections.Generic.IEnumerable<Zelda.Simulation.Physics.ColliderData>)
        // Zelda.Simulation.Skills.SkillCue[] System.Linq.Enumerable.ToArray<Zelda.Simulation.Skills.SkillCue>(System.Collections.Generic.IEnumerable<Zelda.Simulation.Skills.SkillCue>)
        // Zelda.Simulation.Snapshots.CompSnapshot[] System.Linq.Enumerable.ToArray<Zelda.Simulation.Snapshots.CompSnapshot>(System.Collections.Generic.IEnumerable<Zelda.Simulation.Snapshots.CompSnapshot>)
        // Zelda.Simulation.Snapshots.PlayerBinding[] System.Linq.Enumerable.ToArray<Zelda.Simulation.Snapshots.PlayerBinding>(System.Collections.Generic.IEnumerable<Zelda.Simulation.Snapshots.PlayerBinding>)
        // int[] System.Linq.Enumerable.ToArray<int>(System.Collections.Generic.IEnumerable<int>)
        // long[] System.Linq.Enumerable.ToArray<long>(System.Collections.Generic.IEnumerable<long>)
        // object[] System.Linq.Enumerable.ToArray<object>(System.Collections.Generic.IEnumerable<object>)
        // System.Collections.Generic.Dictionary<long,Zelda.Simulation.Math.LocalPose> System.Linq.Enumerable.ToDictionary<object,long,Zelda.Simulation.Math.LocalPose>(System.Collections.Generic.IEnumerable<object>,System.Func<object,long>,System.Func<object,Zelda.Simulation.Math.LocalPose>)
        // System.Collections.Generic.Dictionary<long,Zelda.Simulation.Math.LocalPose> System.Linq.Enumerable.ToDictionary<object,long,Zelda.Simulation.Math.LocalPose>(System.Collections.Generic.IEnumerable<object>,System.Func<object,long>,System.Func<object,Zelda.Simulation.Math.LocalPose>,System.Collections.Generic.IEqualityComparer<long>)
        // System.Collections.Generic.Dictionary<long,object> System.Linq.Enumerable.ToDictionary<object,long,object>(System.Collections.Generic.IEnumerable<object>,System.Func<object,long>,System.Func<object,object>,System.Collections.Generic.IEqualityComparer<long>)
        // System.Collections.Generic.Dictionary<long,object> System.Linq.Enumerable.ToDictionary<object,long>(System.Collections.Generic.IEnumerable<object>,System.Func<object,long>)
        // System.Collections.Generic.Dictionary<object,object> System.Linq.Enumerable.ToDictionary<object,object,object>(System.Collections.Generic.IEnumerable<object>,System.Func<object,object>,System.Func<object,object>,System.Collections.Generic.IEqualityComparer<object>)
        // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>> System.Linq.Enumerable.Where<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>(System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>,System.Func<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>,bool>)
        // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<SkillCueId,object>> System.Linq.Enumerable.Where<System.Collections.Generic.KeyValuePair<SkillCueId,object>>(System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<SkillCueId,object>>,System.Func<System.Collections.Generic.KeyValuePair<SkillCueId,object>,bool>)
        // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<long,long>> System.Linq.Enumerable.Where<System.Collections.Generic.KeyValuePair<long,long>>(System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<long,long>>,System.Func<System.Collections.Generic.KeyValuePair<long,long>,bool>)
        // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<object,object>> System.Linq.Enumerable.Where<System.Collections.Generic.KeyValuePair<object,object>>(System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<object,object>>,System.Func<System.Collections.Generic.KeyValuePair<object,object>,bool>)
        // System.Collections.Generic.IEnumerable<int> System.Linq.Enumerable.Where<int>(System.Collections.Generic.IEnumerable<int>,System.Func<int,bool>)
        // System.Collections.Generic.IEnumerable<long> System.Linq.Enumerable.Where<long>(System.Collections.Generic.IEnumerable<long>,System.Func<long,bool>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.Where<object>(System.Collections.Generic.IEnumerable<object>,System.Func<object,bool>)
        // System.Collections.Generic.IEnumerable<SkillCueId> System.Linq.Enumerable.Iterator<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>>.Select<SkillCueId>(System.Func<System.Collections.Generic.KeyValuePair<SkillCueId,System.ValueTuple<object,long,long>>,SkillCueId>)
        // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<object,object>> System.Linq.Enumerable.Iterator<System.Collections.Generic.KeyValuePair<object,object>>.Select<System.Collections.Generic.KeyValuePair<object,object>>(System.Func<System.Collections.Generic.KeyValuePair<object,object>,System.Collections.Generic.KeyValuePair<object,object>>)
        // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<object,object>> System.Linq.Enumerable.Iterator<object>.Select<System.Collections.Generic.KeyValuePair<object,object>>(System.Func<object,System.Collections.Generic.KeyValuePair<object,object>>)
        // System.Collections.Generic.IEnumerable<Zelda.Simulation.Commands.HitTarget> System.Linq.Enumerable.Iterator<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>>.Select<Zelda.Simulation.Commands.HitTarget>(System.Func<System.ValueTuple<long,Zelda.Simulation.Physics.ShapeContact>,Zelda.Simulation.Commands.HitTarget>)
        // System.Collections.Generic.IEnumerable<Zelda.Simulation.Snapshots.CompSnapshot> System.Linq.Enumerable.Iterator<Zelda.Simulation.Snapshots.CompSnapshot>.Select<Zelda.Simulation.Snapshots.CompSnapshot>(System.Func<Zelda.Simulation.Snapshots.CompSnapshot,Zelda.Simulation.Snapshots.CompSnapshot>)
        // System.Collections.Generic.IEnumerable<Zelda.Simulation.Snapshots.CompSnapshot> System.Linq.Enumerable.Iterator<object>.Select<Zelda.Simulation.Snapshots.CompSnapshot>(System.Func<object,Zelda.Simulation.Snapshots.CompSnapshot>)
        // System.Collections.Generic.IEnumerable<Zelda.Simulation.Snapshots.PlayerBinding> System.Linq.Enumerable.Iterator<System.Collections.Generic.KeyValuePair<long,long>>.Select<Zelda.Simulation.Snapshots.PlayerBinding>(System.Func<System.Collections.Generic.KeyValuePair<long,long>,Zelda.Simulation.Snapshots.PlayerBinding>)
        // System.Collections.Generic.IEnumerable<Zelda.Simulation.Snapshots.PlayerBinding> System.Linq.Enumerable.Iterator<object>.Select<Zelda.Simulation.Snapshots.PlayerBinding>(System.Func<object,Zelda.Simulation.Snapshots.PlayerBinding>)
        // System.Collections.Generic.IEnumerable<long> System.Linq.Enumerable.Iterator<System.Collections.Generic.KeyValuePair<long,long>>.Select<long>(System.Func<System.Collections.Generic.KeyValuePair<long,long>,long>)
        // System.Collections.Generic.IEnumerable<long> System.Linq.Enumerable.Iterator<object>.Select<long>(System.Func<object,long>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.Iterator<System.Collections.Generic.KeyValuePair<object,object>>.Select<object>(System.Func<System.Collections.Generic.KeyValuePair<object,object>,object>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.Iterator<object>.Select<object>(System.Func<object,object>)
        // System.Linq.IOrderedEnumerable<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>> System.Linq.IOrderedEnumerable<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>>.CreateOrderedEnumerable<long>(System.Func<System.Collections.Generic.KeyValuePair<long,Zelda.Simulation.Math.Fix64>,long>,System.Collections.Generic.IComparer<long>,bool)
        // System.Linq.IOrderedEnumerable<Zelda.Simulation.Commands.WorldDamageResult> System.Linq.IOrderedEnumerable<Zelda.Simulation.Commands.WorldDamageResult>.CreateOrderedEnumerable<long>(System.Func<Zelda.Simulation.Commands.WorldDamageResult,long>,System.Collections.Generic.IComparer<long>,bool)
        // System.Linq.IOrderedEnumerable<object> System.Linq.IOrderedEnumerable<object>.CreateOrderedEnumerable<long>(System.Func<object,long>,System.Collections.Generic.IComparer<long>,bool)
        // object& System.Runtime.CompilerServices.Unsafe.As<object,object>(object&)
        // System.Void* System.Runtime.CompilerServices.Unsafe.AsPointer<object>(object&)
        // System.Void* Unity.Collections.LowLevel.Unsafe.UnsafeUtility.AddressOf<UnityEngine.Vector2>(UnityEngine.Vector2&)
        // int Unity.Collections.LowLevel.Unsafe.UnsafeUtility.SizeOf<UnityEngine.Vector2>()
        // object UnityEngine.Component.GetComponent<object>()
        // object UnityEngine.Component.GetComponentInChildren<object>()
        // object UnityEngine.Component.GetComponentInChildren<object>(bool)
        // object UnityEngine.Component.GetComponentInParent<object>()
        // object UnityEngine.Component.GetComponentInParent<object>(bool)
        // object[] UnityEngine.Component.GetComponentsInChildren<object>(bool)
        // bool UnityEngine.Component.TryGetComponent<object>(object&)
        // object UnityEngine.GameObject.AddComponent<object>()
        // object UnityEngine.GameObject.GetComponent<object>()
        // object UnityEngine.GameObject.GetComponentInChildren<object>(bool)
        // object[] UnityEngine.GameObject.GetComponentsInChildren<object>()
        // object[] UnityEngine.GameObject.GetComponentsInChildren<object>(bool)
        // bool UnityEngine.GameObject.TryGetComponent<object>(object&)
        // System.Void UnityEngine.Graphics.RenderMeshInstanced<UnityEngine.Matrix4x4>(UnityEngine.RenderParams&,UnityEngine.Mesh,int,UnityEngine.Matrix4x4[],int,int)
        // UnityEngine.Vector2 UnityEngine.InputSystem.InputAction.ReadValue<UnityEngine.Vector2>()
        // UnityEngine.Vector2 UnityEngine.InputSystem.InputActionState.ApplyProcessors<UnityEngine.Vector2>(int,UnityEngine.Vector2,UnityEngine.InputSystem.InputControl<UnityEngine.Vector2>)
        // UnityEngine.Vector2 UnityEngine.InputSystem.InputActionState.ReadValue<UnityEngine.Vector2>(int,int,bool)
        // object UnityEngine.JsonUtility.FromJson<object>(string)
        // object UnityEngine.Object.Instantiate<object>(object)
        // object UnityEngine.Object.Instantiate<object>(object,UnityEngine.Transform)
        // object UnityEngine.Object.Instantiate<object>(object,UnityEngine.Transform,bool)
        // object UnityEngine.Object.Instantiate<object>(object,UnityEngine.Vector3,UnityEngine.Quaternion)
        // object UnityEngine.Object.Instantiate<object>(object,UnityEngine.Vector3,UnityEngine.Quaternion,UnityEngine.Transform)
        // int UnityEngine.Playables.PlayableExtensions.GetInputCount<UnityEngine.Animations.AnimationMixerPlayable>(UnityEngine.Animations.AnimationMixerPlayable)
        // System.Void UnityEngine.Playables.PlayableExtensions.SetInputCount<UnityEngine.Animations.AnimationMixerPlayable>(UnityEngine.Animations.AnimationMixerPlayable,int)
        // System.Void UnityEngine.Playables.PlayableExtensions.SetInputWeight<UnityEngine.Animations.AnimationLayerMixerPlayable>(UnityEngine.Animations.AnimationLayerMixerPlayable,int,float)
        // System.Void UnityEngine.Playables.PlayableExtensions.SetInputWeight<UnityEngine.Animations.AnimationMixerPlayable>(UnityEngine.Animations.AnimationMixerPlayable,int,float)
        // System.Void UnityEngine.Playables.PlayableExtensions.SetInputWeight<UnityEngine.Playables.Playable>(UnityEngine.Playables.Playable,int,float)
        // System.Void UnityEngine.Playables.PlayableExtensions.SetOutputCount<UnityEngine.Animations.AnimationMixerPlayable>(UnityEngine.Animations.AnimationMixerPlayable,int)
        // System.Void UnityEngine.Playables.PlayableExtensions.SetSpeed<UnityEngine.Animations.AnimationClipPlayable>(UnityEngine.Animations.AnimationClipPlayable,double)
        // System.Void UnityEngine.Playables.PlayableExtensions.SetTime<UnityEngine.Playables.Playable>(UnityEngine.Playables.Playable,double)
        // bool UnityEngine.Playables.PlayableGraph.Connect<UnityEngine.Animations.AnimatorControllerPlayable,UnityEngine.Animations.AnimationLayerMixerPlayable>(UnityEngine.Animations.AnimatorControllerPlayable,int,UnityEngine.Animations.AnimationLayerMixerPlayable,int)
        // bool UnityEngine.Playables.PlayableGraph.Connect<UnityEngine.Playables.Playable,UnityEngine.Animations.AnimationLayerMixerPlayable>(UnityEngine.Playables.Playable,int,UnityEngine.Animations.AnimationLayerMixerPlayable,int)
        // bool UnityEngine.Playables.PlayableGraph.Connect<UnityEngine.Playables.Playable,UnityEngine.Animations.AnimationMixerPlayable>(UnityEngine.Playables.Playable,int,UnityEngine.Animations.AnimationMixerPlayable,int)
        // bool UnityEngine.Playables.PlayableGraph.Connect<UnityEngine.Playables.Playable,UnityEngine.Playables.Playable>(UnityEngine.Playables.Playable,int,UnityEngine.Playables.Playable,int)
        // System.Void UnityEngine.Playables.PlayableGraph.DestroyPlayable<UnityEngine.Playables.Playable>(UnityEngine.Playables.Playable)
        // System.Void UnityEngine.Playables.PlayableGraph.Disconnect<UnityEngine.Animations.AnimationMixerPlayable>(UnityEngine.Animations.AnimationMixerPlayable,int)
        // int UnityEngine.Playables.PlayableOutputExtensions.GetSourceOutputPort<UnityEngine.Animations.AnimationPlayableOutput>(UnityEngine.Animations.AnimationPlayableOutput)
        // System.Void UnityEngine.Playables.PlayableOutputExtensions.SetSourcePlayable<UnityEngine.Animations.AnimationPlayableOutput,UnityEngine.Animations.AnimationLayerMixerPlayable>(UnityEngine.Animations.AnimationPlayableOutput,UnityEngine.Animations.AnimationLayerMixerPlayable)
        // object YooAsset.AssetHandle.GetAssetObject<object>()
        // YooAsset.AssetHandle YooAsset.ResourcePackage.LoadAssetAsync<object>(string,uint)
        // YooAsset.AssetHandle YooAsset.ResourcePackage.LoadAssetSync<object>(string)
    }
}
