using System.Text.Json;
using Brain.Application.Orchestration;

namespace Brain.Infrastructure.Orchestration;
public sealed class FileTaskQueue : ITaskQueue
{
    private readonly string _file; private readonly SemaphoreSlim _gate = new(1,1);
    public FileTaskQueue(string filePath) { _file=filePath; Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_file))!); }
    private async Task<List<OrchestrationTask>> Read(){ if(!File.Exists(_file)) return []; await using var s=File.OpenRead(_file); return await JsonSerializer.DeserializeAsync<List<OrchestrationTask>>(s) ?? []; }
    private async Task Write(List<OrchestrationTask> x){ var tmp=_file+".tmp"; await using(var s=File.Create(tmp)) await JsonSerializer.SerializeAsync(s,x); File.Move(tmp,_file,true); }
    public async Task EnqueueAsync(OrchestrationTask task,CancellationToken ct=default){ await _gate.WaitAsync(ct); try{var x=await Read(); x.Add(task with {State=TaskState.queued}); await Write(x);}finally{_gate.Release();} }
    public async Task<OrchestrationTask?> LeaseAsync(string workerId,TimeSpan lease,CancellationToken ct=default){ await _gate.WaitAsync(ct); try{var x=await Read(); var i=x.FindIndex(t=>t.State==TaskState.queued); if(i<0)return null; var t=x[i] with {State=TaskState.leased,WorkerId=workerId,LeaseUntil=DateTimeOffset.UtcNow+lease}; x[i]=t; await Write(x); return t;}finally{_gate.Release();} }
    public async Task HeartbeatAsync(string id,string workerId,TimeSpan lease,CancellationToken ct=default)=>await Mutate(id,t=>t.WorkerId==workerId?t with{LeaseUntil=DateTimeOffset.UtcNow+lease}:t,ct);
    public async Task SetStateAsync(string id,string workerId,TaskState state,CancellationToken ct=default)=>await Mutate(id,t=>t.WorkerId==workerId?t with{State=state,LeaseUntil=state is TaskState.passed or TaskState.blocked?null:t.LeaseUntil}:t,ct);
    private async Task Mutate(string id,Func<OrchestrationTask,OrchestrationTask> f,CancellationToken ct){await _gate.WaitAsync(ct);try{var x=await Read();var i=x.FindIndex(t=>t.Id==id);if(i>=0){x[i]=f(x[i]);await Write(x);}}finally{_gate.Release();}}
    public async Task ReclaimExpiredAsync(CancellationToken ct=default){await _gate.WaitAsync(ct);try{var x=await Read();var now=DateTimeOffset.UtcNow;for(var i=0;i<x.Count;i++)if(x[i].LeaseUntil<now && x[i].State is TaskState.leased or TaskState.implementing or TaskState.self_review or TaskState.fixing)x[i]=x[i] with{State=TaskState.queued,WorkerId=null,LeaseUntil=null,Attempts=x[i].Attempts+1};await Write(x);}finally{_gate.Release();}}
    public async Task<IReadOnlyList<OrchestrationTask>> SnapshotAsync(CancellationToken ct=default){await _gate.WaitAsync(ct);try{return await Read();}finally{_gate.Release();}}
}
