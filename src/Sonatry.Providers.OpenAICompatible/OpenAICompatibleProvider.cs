using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Sonatry.Providers.OpenAICompatible;

public sealed class OpenAICompatibleProvider : ITextGenerationProvider
{
    private readonly HttpClient client;
    private readonly OpenAICompatibleOptions options;
    private readonly ICredentialStore? credentials;
    public TextProviderDescriptor Descriptor { get; }
    public OpenAICompatibleProvider(HttpClient client, OpenAICompatibleOptions options, ICredentialStore? credentials = null)
    {
        if (!options.BaseUrl.IsAbsoluteUri || options.BaseUrl.Scheme is not ("http" or "https") ||
            options.BaseUrl.UserInfo.Length > 0 || options.BaseUrl.Query.Length > 0 || options.BaseUrl.Fragment.Length > 0 ||
            !options.BaseUrl.AbsoluteUri.EndsWith('/') || string.IsNullOrWhiteSpace(options.Model) ||
            options.TimeoutSeconds is < 1 or > 600 || options.MaxInputCharacters is < 1000 or > 100000)
            throw new SonatryException("invalid_provider_config", "Invalid provider endpoint/model/timeout/context limit. Base URL must end in '/'.");
        if (!options.BaseUrl.IsLoopback && (!options.AllowRemote || options.BaseUrl.Scheme != "https"))
            throw new SonatryException("remote_provider_disabled", "Remote text transfer requires AllowRemote=true and HTTPS.");
        this.client = client;
        this.options = options;
        this.credentials = credentials;
        var fingerprint = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(options)));
        Descriptor = new(options.InstanceId, options.Model, options.BaseUrl.IsLoopback, options.MaxInputCharacters, fingerprint);
    }

    public async Task<string> GenerateJsonAsync(JsonGenerationRequest request, CancellationToken cancellationToken)
    {
        if (request.UserPrompt.Length > options.MaxInputCharacters || request.SystemPrompt.Length > 5000 || request.MaxOutputTokens is < 1 or > 8192)
            throw new SonatryException("provider_context_limit", "Request exceeds the configured provider limits.");
        var key = options.CredentialName is { Length: > 0 } credentialName ? credentials?.Get(credentialName) : null;
        if (string.IsNullOrWhiteSpace(key) && options.ApiKeyEnvironmentVariable is { Length: > 0 } name)
            key = Environment.GetEnvironmentVariable(name);
        if ((options.ApiKeyEnvironmentVariable is { Length: > 0 } || options.CredentialName is { Length: > 0 }) && string.IsNullOrWhiteSpace(key))
            throw new SonatryException("provider_key_missing", "Set the referenced provider credential or its API key environment variable.");
        using var message = new HttpRequestMessage(HttpMethod.Post, new Uri(options.BaseUrl, "chat/completions"));
        if (key is not null) message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        var body = new Dictionary<string, object?>
        {
            ["model"] = options.Model, ["temperature"] = 0, ["max_tokens"] = request.MaxOutputTokens,
            ["messages"] = new[] { new { role = "system", content = request.SystemPrompt }, new { role = "user", content = request.UserPrompt } },
            ["response_format"] = new { type = "json_schema", json_schema = new { name = "sonatry", strict = true, schema = request.Schema } }
        };
        if (!string.IsNullOrWhiteSpace(options.ReasoningEffort)) body["reasoning_effort"] = options.ReasoningEffort;
        message.Content = JsonContent.Create(body);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
        try
        {
            using var response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode)
                throw new SonatryException("provider_http_error", $"Text provider returned HTTP {(int)response.StatusCode}; no automatic retry was performed.");
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var output = new MemoryStream();
            var buffer = new byte[8192];
            int read;
            while ((read = await stream.ReadAsync(buffer, timeout.Token)) > 0)
            {
                if (output.Length + read > 1048576) throw new SonatryException("provider_response_limit", "Provider response exceeds 1 MiB.");
                output.Write(buffer, 0, read);
            }
            using var document = JsonDocument.Parse(output.ToArray());
            var choice = document.RootElement.GetProperty("choices")[0];
            if (choice.GetProperty("finish_reason").GetString() != "stop")
                throw new SonatryException("provider_incomplete", "Provider did not finish the JSON response.");
            var content = choice.GetProperty("message").GetProperty("content").GetString();
            if (string.IsNullOrWhiteSpace(content)) throw new SonatryException("provider_empty", "Provider returned no JSON content.");
            using var parsed = JsonDocument.Parse(content);
            return content;
        }
        catch (OperationCanceledException e) when (!cancellationToken.IsCancellationRequested)
        { throw new SonatryException("provider_timeout", "Text provider timed out; audio processing is independent.", e); }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
        { throw new SonatryException("invalid_provider_response", "Provider returned an invalid JSON completion.", e); }
    }
}
