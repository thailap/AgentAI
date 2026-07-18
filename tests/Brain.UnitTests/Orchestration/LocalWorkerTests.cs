using Brain.Application.Orchestration; using Brain.Infrastructure.Orchestration; using Xunit;
namespace Brain.UnitTests.Orchestration;
public class LocalWorkerTests
{
 [Fact] public async Task Persists_and_reclaims_expired_lease(){var f=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".json");var q=new FileTaskQueue(f);await q.EnqueueAsync(new("a","x"));var t=await q.LeaseAsync("w",TimeSpan.FromMilliseconds(-1));Assert.Equal(TaskState.leased,t!.State);await q.ReclaimExpiredAsync();Assert.Equal(TaskState.queued,(await q.SnapshotAsync())[0].State);File.Delete(f);}
}
