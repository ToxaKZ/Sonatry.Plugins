using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Sonatry.Providers.OpenAI;

public sealed class OpenAIProvider : ITextGenerationProvider
{
    private readonly HttpClient client;
    private readonly OpenAIProviderOptions options;
    private readonly ICredentialStore? credentials;
    private readonly Uri baseUrl;

    public TextProviderDescriptor Descriptor { get; }

    public OpenAIProvider(HttpClient client, OpenAIProviderOptions options, ICredentialStore? credentials = null)
    {
        baseUrl = options.BaseUrl ?? new Uri("https://api.openai.com/v1/");
        if (!baseUrl.IsAbsoluteUri || baseUrl.Scheme is not ("http" or "https") ||
            !baseUrl.IsLoopback && baseUrl.Scheme != "https" || baseUrl.UserInfo.Length > 0 ||
            baseUrl.Query.Length > 0 || baseUrl.Fragment.Length > 0 || !baseUrl.AbsoluteUri.EndsWith('/') ||
            string.IsNullOrWhiteSpace(options.Model) || options.Model.Length > 128 ||
            string.IsNullOrWhiteSpace(options.InstanceId) || options.InstanceId.Length > 64 ||
            options.ReasoningEffort is not ("none" or "minimal" or "low" or "medium" or "high" or "xhigh" or "max") ||
            options.Verbosity is not ("low" or "medium" or "high") || options.MaxOutputTokens is < 32 or > 128000 ||
            options.TimeoutSeconds is < 1 or > 600 || options.MaxInputCharacters is < 1000 or > 1000000 ||
            options.MaxResponseBytes is < 1024 or > 8388608 ||
            !ValidReference(options.CredentialName, @"^[A-Za-z][A-Za-z0-9._-]{0,63}$") ||
            !ValidReference(options.ApiKeyEnvironmentVariable, @"^[A-Za-z_][A-Za-z0-9_]{0,127}$"))
            throw new SonatryException("invalid_provider_config", "Invalid OpenAI endpoint, model, credential reference, reasoning, verbosity or request limits.");

        this.client = client;
        this.options = options;
        this.credentials = credentials;
        var fingerprint = Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(options)));
        Descriptor = new(options.InstanceId, options.Model, baseUrl.IsLoopback, options.MaxInputCharacters, fingerprint);
    }

    public async Task<string> GenerateJsonAsync(JsonGenerationRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!baseUrl.IsLoopback && !options.AllowRemote)
            throw new SonatryException("remote_provider_disabled", "Enable remote text transfer in this OpenAI provider instance before starting analysis.");

        if (request.UserPrompt.Length > options.MaxInputCharacters || request.SystemPrompt.Length > 10000 ||
            request.MaxOutputTokens is < 1 or > 128000 || request.Schema.ValueKind != JsonValueKind.Object)
            throw new SonatryException("provider_context_limit", "Request exceeds the configured OpenAI limits or has no JSON schema.");

        var key = ResolveKey();
        using var message = new HttpRequestMessage(HttpMethod.Post, new Uri(baseUrl, "responses"));
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        message.Content = JsonContent.Create(new
        {
            model = options.Model,
            store = false,
            max_output_tokens = Math.Min(request.MaxOutputTokens, options.MaxOutputTokens),
            reasoning = new { effort = options.ReasoningEffort },
            input = new[]
            {
                new { role = "system", content = request.SystemPrompt },
                new { role = "user", content = request.UserPrompt }
            },
            text = new
            {
                verbosity = options.Verbosity,
                format = new { type = "json_schema", name = "sonatry", strict = true, schema = request.Schema }
            }
        });

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
        try
        {
            using var response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode)
                throw new SonatryException("provider_http_error", $"OpenAI returned HTTP {(int)response.StatusCode}. No automatic retry was performed.");

            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var buffer = new MemoryStream();
            var block = new byte[8192];
            int count;
            while ((count = await stream.ReadAsync(block, timeout.Token)) > 0)
            {
                if (buffer.Length + count > options.MaxResponseBytes)
                    throw new SonatryException("provider_response_limit", "OpenAI response exceeds the configured size limit.");
                buffer.Write(block, 0, count);
            }

            using var result = JsonDocument.Parse(buffer.ToArray());
            var root = result.RootElement;
            if (root.GetProperty("status").GetString() != "completed")
                throw new SonatryException("provider_incomplete", "OpenAI did not complete the structured response.");

            var output = new StringBuilder();
            foreach (var item in root.GetProperty("output").EnumerateArray())
            {
                if (item.GetProperty("type").GetString() != "message")
                    continue;

                foreach (var content in item.GetProperty("content").EnumerateArray())
                {
                    var type = content.GetProperty("type").GetString();
                    if (type == "refusal")
                        throw new SonatryException("provider_refusal", "OpenAI declined to produce the requested analysis.");
                    if (type == "output_text")
                        output.Append(content.GetProperty("text").GetString());
                }
            }

            if (output.Length == 0)
                throw new SonatryException("provider_empty", "OpenAI returned no structured text.");

            var json = output.ToString();
            using var parsed = JsonDocument.Parse(json);
            return json;
        }
        catch (OperationCanceledException error) when (!cancellationToken.IsCancellationRequested)
        {
            throw new SonatryException("provider_timeout", "OpenAI request timed out. No automatic retry was performed.", error);
        }
        catch (HttpRequestException error)
        {
            throw new SonatryException("provider_connection_error", "OpenAI request failed. No automatic retry was performed.", error);
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new SonatryException("invalid_provider_response", "OpenAI returned an invalid structured response.", error);
        }
    }

    private string ResolveKey()
    {
        var key = !string.IsNullOrWhiteSpace(options.CredentialName) ? credentials?.Get(options.CredentialName) : null;
        if (string.IsNullOrWhiteSpace(key) && !string.IsNullOrWhiteSpace(options.ApiKeyEnvironmentVariable))
            key = Environment.GetEnvironmentVariable(options.ApiKeyEnvironmentVariable);

        if (string.IsNullOrWhiteSpace(key))
            throw new SonatryException("provider_key_missing", "Set the referenced OpenAI credential through CLI/TUI or its configured environment variable.");

        key = key.Trim();
        if (key.Length > 16384 || key.Any(char.IsWhiteSpace) || key.Any(char.IsControl))
            throw new SonatryException("invalid_credential", "The configured OpenAI credential is invalid.");

        return key;
    }

    private static bool ValidReference(string? value, string pattern)
        => string.IsNullOrEmpty(value) || Regex.IsMatch(value, pattern, RegexOptions.CultureInvariant);
}
