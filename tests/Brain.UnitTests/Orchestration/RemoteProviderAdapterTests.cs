using System.Net;
using System.Text;
using Brain.Application.Providers;
using Brain.Worker.Providers;
using Xunit;

namespace Brain.UnitTests.Orchestration;

public sealed class RemoteProviderAdapterTests
{
    [Fact]
    public void Configuration_rejects_raw_key_and_non_https_endpoint()
    {
        var rawKey = new ProviderEndpointConfiguration(
            ProviderKind.GroqApi, "https://api.groq.com/openai/v1", "llama-3.3-70b-versatile", new ProviderSecretReference("gsk_live_value"));
        var insecureEndpoint = new ProviderEndpointConfiguration(
            ProviderKind.GroqApi, "http://api.groq.com", "llama-3.3-70b-versatile", new ProviderSecretReference("providers/groq/api-key"));

        Assert.False(ProviderConfigurationValidator.Validate(rawKey).IsValid);
        Assert.False(ProviderConfigurationValidator.Validate(insecureEndpoint).IsValid);
    }

    [Fact]
    public void Configuration_rejects_generic_value_that_is_not_an_opaque_secret_reference()
    {
        var configuration = new ProviderEndpointConfiguration(
            ProviderKind.GroqApi, "https://api.groq.com/openai/v1", "llama-3.3-70b-versatile", new ProviderSecretReference("my-api-key"));

        var validation = ProviderConfigurationValidator.Validate(configuration);

        Assert.False(validation.IsValid);
        Assert.Equal("secret_reference_invalid", validation.Code);
    }

    [Fact]
    public async Task Groq_adapter_sends_explicit_model_with_resolved_secret_and_returns_text()
    {
        var handler = new StubHandler(request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("https://gateway.example.test/openai/v1/chat/completions", request.RequestUri!.ToString());
            Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            Assert.Equal("secret-from-store", request.Headers.Authorization.Parameter);
            var body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            Assert.Contains("\"model\":\"llama-3.3-70b-versatile\"", body);
            Assert.Contains("hello", body);
            return Json("{\"id\":\"req-1\",\"choices\":[{\"message\":{\"content\":\"Groq reply\"}}]}");
        });
        var adapter = new GroqProviderAdapter(new HttpClient(handler), new FixedSecretResolver("secret-from-store"), GroqConfiguration());

        var result = await adapter.CompleteAsync(new ProviderChatRequest("task-1", "hello"));

        Assert.Equal("Groq reply", result.Content);
        Assert.Equal("llama-3.3-70b-versatile", result.Model);
        Assert.Equal("req-1", result.ProviderRequestId);
    }

    [Fact]
    public async Task Gemini_adapter_uses_secret_header_never_in_url_and_returns_text()
    {
        var handler = new StubHandler(request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("https://generativelanguage.example.test/v1beta/models/gemini-2.5-flash:generateContent", request.RequestUri!.ToString());
            Assert.Equal("secret-from-store", request.Headers.GetValues("x-goog-api-key").Single());
            Assert.DoesNotContain("secret-from-store", request.RequestUri!.ToString(), StringComparison.Ordinal);
            var body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            Assert.Contains("hello", body);
            return Json("{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"Gemini reply\"}]}}]}");
        });
        var adapter = new GeminiProviderAdapter(new HttpClient(handler), new FixedSecretResolver("secret-from-store"), GeminiConfiguration());

        var result = await adapter.CompleteAsync(new ProviderChatRequest("task-2", "hello"));

        Assert.Equal("Gemini reply", result.Content);
        Assert.Equal("gemini-2.5-flash", result.Model);
    }

    [Fact]
    public async Task Health_check_returns_safe_failure_without_secret()
    {
        var adapter = new GroqProviderAdapter(new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized))), new FixedSecretResolver("gsk_should_not_leak"), GroqConfiguration());

        var health = await adapter.CheckHealthAsync();

        Assert.False(health.IsHealthy);
        Assert.Equal("provider_request_failed:401", health.Code);
        Assert.DoesNotContain("gsk_should_not_leak", health.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Health_check_hides_secret_store_failure()
    {
        var adapter = new GeminiProviderAdapter(new HttpClient(new StubHandler(_ => throw new Xunit.Sdk.XunitException("HTTP must not be called"))), new ThrowingSecretResolver(), GeminiConfiguration());

        var health = await adapter.CheckHealthAsync();

        Assert.False(health.IsHealthy);
        Assert.Equal("secret_unavailable", health.Code);
        Assert.DoesNotContain("AIza_private_value", health.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Completion_redacts_secret_resolver_exception_before_it_can_reach_worker_logging()
    {
        var adapter = new GroqProviderAdapter(
            new HttpClient(new StubHandler(_ => throw new Xunit.Sdk.XunitException("HTTP must not be called"))),
            new ThrowingSecretResolver(),
            GroqConfiguration());

        var exception = await Assert.ThrowsAsync<ProviderAdapterRequestException>(() =>
            adapter.CompleteAsync(new ProviderChatRequest("task-3", "hello")));

        Assert.Equal("secret_unavailable", exception.Message);
        Assert.DoesNotContain("AIza_private_value", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Default_profiles_expose_all_configurable_provider_kinds_and_codex_is_sole_review_authority()
    {
        var profiles = ProviderProfiles.CreateDefault();

        Assert.Contains(profiles, profile => profile.Kind == ProviderKind.CodexLocal && profile.IsCodexReviewAuthority);
        Assert.Contains(profiles, profile => profile.Kind == ProviderKind.AntigravityCli);
        Assert.Contains(profiles, profile => profile.Kind == ProviderKind.GroqApi);
        Assert.Contains(profiles, profile => profile.Kind == ProviderKind.GeminiApi);
        Assert.Contains(profiles, profile => profile.Kind == ProviderKind.ClaudeApi);
        Assert.Single(profiles, profile => profile.IsCodexReviewAuthority);
        Assert.All(profiles, profile => Assert.NotNull(profile.Configuration));
    }

    private static ProviderEndpointConfiguration GroqConfiguration() => new(
        ProviderKind.GroqApi, "https://gateway.example.test/openai/v1", "llama-3.3-70b-versatile", new ProviderSecretReference("secret://providers/groq/api-key"));

    private static ProviderEndpointConfiguration GeminiConfiguration() => new(
        ProviderKind.GeminiApi, "https://generativelanguage.example.test/v1beta", "gemini-2.5-flash", new ProviderSecretReference("secret://providers/gemini/api-key"));

    private static HttpResponseMessage Json(string json) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
    };

    private sealed class FixedSecretResolver(string value) : IProviderSecretResolver
    {
        public ValueTask<string> ResolveAsync(ProviderSecretReference reference, CancellationToken ct = default) => ValueTask.FromResult(value);
    }

    private sealed class ThrowingSecretResolver : IProviderSecretResolver
    {
        public ValueTask<string> ResolveAsync(ProviderSecretReference reference, CancellationToken ct = default) =>
            ValueTask.FromException<string>(new InvalidOperationException("AIza_private_value"));
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(handler(request));
    }
}
