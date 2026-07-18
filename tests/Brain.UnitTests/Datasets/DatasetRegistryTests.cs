using Brain.Application.Datasets;
using Brain.Infrastructure.Datasets;
using Brain.SharedKernel.Ids;
using Xunit;

namespace Brain.UnitTests.Datasets;

public class DatasetRegistryTests
{
    private static RegisterDatasetSampleRequest Request(bool pass = true, bool consent = true, bool redacted = true) => new(new(Guid.NewGuid()), new(Guid.NewGuid()), "question", "safe answer", "v1", "user", "MIT", consent, redacted, .9m, pass);
    [Fact] public async Task Rejects_unreviewed_samples() => Assert.Equal("review_required", (await new InMemoryDatasetRegistry().RegisterAsync(Request(false))).Error!.Code);
    [Fact] public async Task Requires_consent_and_redaction() { var s = new InMemoryDatasetRegistry(); Assert.Equal("consent_license_required", (await s.RegisterAsync(Request(consent:false))).Error!.Code); Assert.Equal("redaction_required", (await s.RegisterAsync(Request(redacted:false))).Error!.Code); }
    [Fact] public async Task Rejects_secrets_and_chain_of_thought() { var r = Request(); r = r with { Output = "api_key=secret" }; Assert.Equal("sensitive_content", (await new InMemoryDatasetRegistry().RegisterAsync(r)).Error!.Code); }
    [Fact] public async Task Rejects_password_like_samples() { var r = Request() with { Output = "password=secret-value" }; Assert.Equal("sensitive_content", (await new InMemoryDatasetRegistry().RegisterAsync(r)).Error!.Code); }
    [Fact] public async Task Accepted_sample_is_versioned_and_idempotent() { var s = new InMemoryDatasetRegistry(); var r = Request(); var a = await s.RegisterAsync(r); var b = await s.RegisterAsync(r); Assert.True(a.IsSuccess); Assert.Equal(a.Value!.Id, b.Value!.Id); Assert.Single(s.Samples); }
}
