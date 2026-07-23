using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Brain.Application.Providers;

namespace Brain.Worker.Providers;

public sealed class ProviderAdapterValidationException(string message) : InvalidOperationException(message);
public sealed class ProviderAdapterRequestException(string message) : InvalidOperationException(message);

public abstract class RemoteProviderAdapterBase(
    HttpClient client,
    IProviderSecretResolver secrets,
    ProviderEndpointConfiguration configuration) : IRemoteProviderAdapter
{
    protected HttpClient Client { get; } = client;
    protected IProviderSecretResolver Secrets { get; } = secrets;
    protected ProviderEndpointConfiguration Configuration { get; } = configuration;

    public abstract ProviderKind Kind { get; }

    public abstract Task<ProviderChatResult> CompleteAsync(ProviderChatRequest request, CancellationToken ct = default);
    public abstract Task<ProviderHealthCheckResult> CheckHealthAsync(CancellationToken ct = default);

    protected void EnsureConfiguration()
    {
        var validation = ProviderConfigurationValidator.Validate(Configuration);
        if (!validation.IsValid || Configuration.Kind != Kind)
            throw new ProviderAdapterValidationException(validation.Message ?? "Provider configuration does not match the adapter.");
    }

    protected static void EnsureRequest(ProviderChatRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.TaskId)) throw new ProviderAdapterValidationException("Provider request requires a task id.");
        if (string.IsNullOrWhiteSpace(request.Prompt)) throw new ProviderAdapterValidationException("Provider request requires a prompt.");
    }

    protected async ValueTask<string> ResolveSecretAsync(CancellationToken ct)
    {
        try
        {
            return await Secrets.ResolveAsync(Configuration.SecretReference, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // The resolver can contain a provider key in its diagnostic. Never let
            // that diagnostic flow into the worker exception logger.
            throw new ProviderAdapterRequestException("secret_unavailable");
        }
    }

    protected static async Task<ProviderHealthCheckResult> ToHealthAsync(Func<Task<HttpResponseMessage>> send)
    {
        try
        {
            using var response = await send();
            return response.IsSuccessStatusCode
                ? new ProviderHealthCheckResult(true, "healthy", "Provider connection succeeded.")
                : new ProviderHealthCheckResult(false, $"provider_request_failed:{(int)response.StatusCode}", "Provider connection failed.");
        }
        catch (HttpRequestException)
        {
            return new ProviderHealthCheckResult(false, "provider_unreachable", "Provider endpoint could not be reached.");
        }
        catch (TaskCanceledException)
        {
            return new ProviderHealthCheckResult(false, "provider_timeout", "Provider connection timed out.");
        }
        catch (Exception)
        {
            return new ProviderHealthCheckResult(false, "secret_unavailable", "Provider secret is not available.");
        }
    }

    protected static Uri Combine(string endpoint, string relative) => new(new Uri(endpoint.TrimEnd('/') + "/", UriKind.Absolute), relative);

    protected static ProviderChatResult ParseText(JsonDocument document, string[] path, string model)
    {
        JsonElement value = document.RootElement;
        foreach (var segment in path)
        {
            if (int.TryParse(segment, out var index))
            {
                if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() <= index) throw new ProviderAdapterRequestException("provider_response_invalid");
                value = value[index];
            }
            else if (!value.TryGetProperty(segment, out value))
            {
                throw new ProviderAdapterRequestException("provider_response_invalid");
            }
        }
        var content = value.GetString();
        if (string.IsNullOrWhiteSpace(content)) throw new ProviderAdapterRequestException("provider_response_invalid");
        var requestId = document.RootElement.TryGetProperty("id", out var id) ? id.GetString() : null;
        return new ProviderChatResult(content, model, requestId);
    }
}

public sealed class GroqProviderAdapter(HttpClient client, IProviderSecretResolver secrets, ProviderEndpointConfiguration configuration)
    : RemoteProviderAdapterBase(client, secrets, configuration)
{
    public override ProviderKind Kind => ProviderKind.GroqApi;

    public override async Task<ProviderChatResult> CompleteAsync(ProviderChatRequest request, CancellationToken ct = default)
    {
        EnsureConfiguration();
        EnsureRequest(request);
        using var message = new HttpRequestMessage(HttpMethod.Post, Combine(Configuration.Endpoint, "chat/completions"));
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await ResolveSecretAsync(ct));
        message.Content = new StringContent(JsonSerializer.Serialize(new { model = Configuration.Model, messages = new[] { new { role = "user", content = request.Prompt } } }), Encoding.UTF8, "application/json");
        using var response = await Client.SendAsync(message, ct);
        if (!response.IsSuccessStatusCode) throw new ProviderAdapterRequestException($"provider_request_failed:{(int)response.StatusCode}");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(ct));
        return ParseText(document, ["choices", "0", "message", "content"], Configuration.Model);
    }

    public override Task<ProviderHealthCheckResult> CheckHealthAsync(CancellationToken ct = default)
    {
        EnsureConfiguration();
        return ToHealthAsync(async () =>
        {
            using var message = new HttpRequestMessage(HttpMethod.Get, Combine(Configuration.Endpoint, "models"));
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await ResolveSecretAsync(ct));
            return await Client.SendAsync(message, ct);
        });
    }
}

public sealed class GeminiProviderAdapter(HttpClient client, IProviderSecretResolver secrets, ProviderEndpointConfiguration configuration)
    : RemoteProviderAdapterBase(client, secrets, configuration)
{
    public override ProviderKind Kind => ProviderKind.GeminiApi;

    public override async Task<ProviderChatResult> CompleteAsync(ProviderChatRequest request, CancellationToken ct = default)
    {
        EnsureConfiguration();
        EnsureRequest(request);
        using var message = new HttpRequestMessage(HttpMethod.Post, Combine(Configuration.Endpoint, $"models/{Uri.EscapeDataString(Configuration.Model)}:generateContent"));
        message.Headers.Add("x-goog-api-key", await ResolveSecretAsync(ct));
        message.Content = new StringContent(JsonSerializer.Serialize(new { contents = new[] { new { parts = new[] { new { text = request.Prompt } } } } }), Encoding.UTF8, "application/json");
        using var response = await Client.SendAsync(message, ct);
        if (!response.IsSuccessStatusCode) throw new ProviderAdapterRequestException($"provider_request_failed:{(int)response.StatusCode}");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(ct));
        return ParseText(document, ["candidates", "0", "content", "parts", "0", "text"], Configuration.Model);
    }

    public override Task<ProviderHealthCheckResult> CheckHealthAsync(CancellationToken ct = default)
    {
        EnsureConfiguration();
        return ToHealthAsync(async () =>
        {
            using var message = new HttpRequestMessage(HttpMethod.Get, Combine(Configuration.Endpoint, $"models/{Uri.EscapeDataString(Configuration.Model)}"));
            message.Headers.Add("x-goog-api-key", await ResolveSecretAsync(ct));
            return await Client.SendAsync(message, ct);
        });
    }
}
