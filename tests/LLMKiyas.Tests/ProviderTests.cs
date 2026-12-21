using System.Net;
using System.Text.Json.Nodes;
using LLMKiyas.Core.Comparison;
using LLMKiyas.Core.Providers;

namespace LLMKiyas.Tests;

public class ProviderTests
{
    private static readonly ChatRequest Request = new()
    {
        Model = "test-model", Prompt = "Merhaba", SystemPrompt = "Kısa cevap ver", Temperature = 0.5, MaxTokens = 100,
    };

    private static async Task<(string Text, TokenUsage? Usage, string? Finish)> Collect(ILlmProvider provider)
    {
        var text = "";
        TokenUsage? usage = null;
        string? finish = null;
        await foreach (var c in provider.StreamAsync(Request))
        {
            text += c.Text;
            if (c.Usage is not null) usage = usage is null ? c.Usage : usage.Merge(c.Usage);
            finish = c.FinishReason ?? finish;
        }
        return (text, usage, finish);
    }

    [Fact]
    public async Task OpenAiCompatible_ParsesStreamAndUsage()
    {
        const string sse = """
            data: {"choices":[{"delta":{"role":"assistant","content":""}}]}

            data: {"choices":[{"delta":{"content":"Mer"}}]}

            data: {"choices":[{"delta":{"content":"haba!"},"finish_reason":"stop"}]}

            data: {"choices":[],"usage":{"prompt_tokens":12,"completion_tokens":3}}

            data: [DONE]

            """;
        var (http, handler) = FakeHttp(sse);
        var provider = ProviderFactory.Create(ProviderCatalog.Groq, null, "anahtar", http);

        var (text, usage, finish) = await Collect(provider);

        Assert.Equal("Merhaba!", text);
        Assert.Equal(12, usage?.InputTokens);
        Assert.Equal(3, usage?.OutputTokens);
        Assert.Equal("stop", finish);

        var (req, body) = handler.Requests.Single();
        Assert.Equal("https://api.groq.com/openai/v1/chat/completions", req.RequestUri!.ToString());
        Assert.Equal("Bearer anahtar", req.Headers.Authorization!.ToString());
        var json = JsonNode.Parse(body!)!;
        Assert.Equal(100, (int)json["max_completion_tokens"]!); // Groq yeni alan adını kullanır
        Assert.Equal("system", (string)json["messages"]![0]!["role"]!);
        Assert.True((bool)json["stream"]!);
    }

    [Fact]
    public async Task OpenAiCompatible_ReadsGroqUsageField()
    {
        const string sse = """
            data: {"choices":[{"delta":{"content":"Selam"},"finish_reason":"stop"}],"x_groq":{"usage":{"prompt_tokens":5,"completion_tokens":2}}}

            data: [DONE]

            """;
        var (http, _) = FakeHttp(sse);
        var (_, usage, _) = await Collect(ProviderFactory.Create(ProviderCatalog.Groq, null, "k", http));
        Assert.Equal(5, usage?.InputTokens);
        Assert.Equal(2, usage?.OutputTokens);
    }

    [Fact]
    public async Task OpenAiCompatible_RetriesWithoutTemperatureWhenRejected()
    {
        var calls = 0;
        var (http, handler) = FakeHandler.Create(_ => ++calls == 1
            ? FakeHandler.Text("""{"error":{"message":"Unsupported value: 'temperature' does not support 0.5"}}""", HttpStatusCode.BadRequest, "application/json")
            : FakeHandler.Text("data: {\"choices\":[{\"delta\":{\"content\":\"tamam\"}}]}\n\ndata: [DONE]\n\n"));

        var (text, _, _) = await Collect(ProviderFactory.Create(ProviderCatalog.OpenAI, null, "k", http));

        Assert.Equal("tamam", text);
        Assert.Equal(2, handler.Requests.Count);
        Assert.Null(JsonNode.Parse(handler.Requests[1].Body!)!["temperature"]);
    }

    [Fact]
    public async Task Gemini_ParsesStreamSkipsThoughtsAndReadsUsage()
    {
        const string sse = """
            data: {"candidates":[{"content":{"parts":[{"text":"Düşünüyorum","thought":true}],"role":"model"}}]}

            data: {"candidates":[{"content":{"parts":[{"text":"Ankara "}],"role":"model"}}]}

            data: {"candidates":[{"content":{"parts":[{"text":"başkenttir."}],"role":"model"},"finishReason":"STOP"}],"usageMetadata":{"promptTokenCount":8,"candidatesTokenCount":4,"thoughtsTokenCount":10}}

            """;
        var (http, handler) = FakeHttp(sse);
        var (text, usage, finish) = await Collect(ProviderFactory.Create(ProviderCatalog.Gemini, null, "gkey", http));

        Assert.Equal("Ankara başkenttir.", text);
        Assert.Equal(8, usage?.InputTokens);
        Assert.Equal(14, usage?.OutputTokens);
        Assert.Equal("STOP", finish);

        var (req, body) = handler.Requests.Single();
        Assert.Equal("https://generativelanguage.googleapis.com/v1beta/models/test-model:streamGenerateContent?alt=sse", req.RequestUri!.ToString());
        Assert.Equal("gkey", req.Headers.GetValues("x-goog-api-key").Single());
        var json = JsonNode.Parse(body!)!;
        Assert.Equal("Kısa cevap ver", (string)json["systemInstruction"]!["parts"]![0]!["text"]!);
        Assert.Equal(100, (int)json["generationConfig"]!["maxOutputTokens"]!);
    }

    [Fact]
    public async Task Anthropic_ParsesEventStream()
    {
        const string sse = """
            event: message_start
            data: {"type":"message_start","message":{"id":"m1","usage":{"input_tokens":20,"output_tokens":1}}}

            event: content_block_start
            data: {"type":"content_block_start","index":0,"content_block":{"type":"text","text":""}}

            event: ping
            data: {"type": "ping"}

            event: content_block_delta
            data: {"type":"content_block_delta","index":0,"delta":{"type":"text_delta","text":"Merhaba"}}

            event: content_block_delta
            data: {"type":"content_block_delta","index":0,"delta":{"type":"text_delta","text":" dünya"}}

            event: message_delta
            data: {"type":"message_delta","delta":{"stop_reason":"end_turn"},"usage":{"output_tokens":6}}

            event: message_stop
            data: {"type":"message_stop"}

            """;
        var (http, handler) = FakeHttp(sse);
        var (text, usage, finish) = await Collect(ProviderFactory.Create(ProviderCatalog.Anthropic, null, "akey", http));

        Assert.Equal("Merhaba dünya", text);
        Assert.Equal(20, usage?.InputTokens);
        Assert.Equal(6, usage?.OutputTokens);
        Assert.Equal("end_turn", finish);

        var (req, body) = handler.Requests.Single();
        Assert.Equal("akey", req.Headers.GetValues("x-api-key").Single());
        Assert.Equal("2023-06-01", req.Headers.GetValues("anthropic-version").Single());
        Assert.Equal("Kısa cevap ver", (string)JsonNode.Parse(body!)!["system"]!);
    }

    [Fact]
    public async Task Anthropic_ErrorEventThrows()
    {
        const string sse = "event: error\ndata: {\"type\":\"error\",\"error\":{\"type\":\"overloaded_error\",\"message\":\"Overloaded\"}}\n\n";
        var (http, _) = FakeHttp(sse);
        var ex = await Assert.ThrowsAsync<LlmException>(() => Collect(ProviderFactory.Create(ProviderCatalog.Anthropic, null, "k", http)));
        Assert.Contains("Overloaded", ex.Message);
    }

    [Fact]
    public async Task Ollama_ParsesNdjson()
    {
        const string ndjson = """
            {"model":"llama3.2","message":{"role":"assistant","content":"Bir"},"done":false}
            {"model":"llama3.2","message":{"role":"assistant","content":" iki"},"done":false}
            {"model":"llama3.2","message":{"role":"assistant","content":""},"done":true,"done_reason":"stop","prompt_eval_count":15,"eval_count":2}
            """;
        var (http, handler) = FakeHttp(ndjson, "application/x-ndjson");
        var (text, usage, finish) = await Collect(ProviderFactory.Create(ProviderCatalog.Ollama, null, null, http));

        Assert.Equal("Bir iki", text);
        Assert.Equal(15, usage?.InputTokens);
        Assert.Equal(2, usage?.OutputTokens);
        Assert.Equal("stop", finish);
        Assert.Equal("http://localhost:11434/api/chat", handler.Requests.Single().Request.RequestUri!.ToString());
        Assert.Equal(100, (int)JsonNode.Parse(handler.Requests.Single().Body!)!["options"]!["num_predict"]!);
    }

    [Fact]
    public async Task MissingApiKey_GivesFriendlyError()
    {
        var (http, handler) = FakeHttp("");
        var ex = await Assert.ThrowsAsync<LlmException>(() => Collect(ProviderFactory.Create(ProviderCatalog.Gemini, null, "  ", http)));
        Assert.Contains("API anahtarı girilmemiş", ex.Message);
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, """{"error":{"message":"Invalid API Key"}}""", "API anahtarı geçersiz")]
    [InlineData(HttpStatusCode.TooManyRequests, """{"error":{"message":"Rate limit"}}""", "kota sınırı")]
    [InlineData(HttpStatusCode.NotFound, """[{"error":{"code":404,"message":"models/x is not found"}}]""", "models/x is not found")]
    public async Task HttpErrors_AreTranslated(HttpStatusCode status, string body, string expected)
    {
        var (http, _) = FakeHandler.Create(_ => FakeHandler.Text(body, status, "application/json"));
        var ex = await Assert.ThrowsAsync<LlmException>(() => Collect(ProviderFactory.Create(ProviderCatalog.Gemini, null, "k", http)));
        Assert.Contains(expected, ex.Message);
        Assert.Equal((int)status, ex.StatusCode);
    }

    [Fact]
    public async Task Ollama_ModelNotFound_SuggestsPull()
    {
        var (http, _) = FakeHandler.Create(_ => FakeHandler.Text("""{"error":"model 'abc' not found"}""", HttpStatusCode.NotFound, "application/json"));
        var ex = await Assert.ThrowsAsync<LlmException>(() => Collect(ProviderFactory.Create(ProviderCatalog.Ollama, null, null, http)));
        Assert.Contains("Modeli indir", ex.Message); // terminal komutu yerine paneldeki tek tık düğmesini önerir
        Assert.DoesNotContain("terminal", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ConnectionRefused_LocalProviderGivesHint()
    {
        var (http, _) = FakeHandler.Create(_ => throw new HttpRequestException("Bağlantı reddedildi"));
        var ex = await Assert.ThrowsAsync<LlmException>(() => Collect(ProviderFactory.Create(ProviderCatalog.Ollama, null, null, http)));
        Assert.Contains("Ollama (yerel) çalışıyor mu", ex.Message);
    }

    [Fact]
    public async Task ListModels_ParsesEachProvider()
    {
        var (http, _) = FakeHandler.Create(req => req.RequestUri!.AbsolutePath switch
        {
            "/api/tags" => FakeHandler.Text("""{"models":[{"name":"qwen3:latest"},{"name":"llama3.2:latest"}]}""", mediaType: "application/json"),
            "/v1beta/models" => FakeHandler.Text("""{"models":[{"name":"models/gemini-x","supportedGenerationMethods":["generateContent"]},{"name":"models/embed","supportedGenerationMethods":["embedContent"]}]}""", mediaType: "application/json"),
            _ => FakeHandler.Text("""{"data":[{"id":"b-model"},{"id":"a-model"}]}""", mediaType: "application/json"),
        });

        Assert.Equal(["llama3.2:latest", "qwen3:latest"], await ProviderFactory.Create(ProviderCatalog.Ollama, null, null, http).ListModelsAsync());
        Assert.Equal(["gemini-x"], await ProviderFactory.Create(ProviderCatalog.Gemini, null, "k", http).ListModelsAsync());
        Assert.Equal(["a-model", "b-model"], await ProviderFactory.Create(ProviderCatalog.Groq, null, "k", http).ListModelsAsync());
    }

    [Fact]
    public async Task CustomBaseUrl_IsUsed()
    {
        var (http, handler) = FakeHttp("data: [DONE]\n\n");
        await Collect(ProviderFactory.Create(ProviderCatalog.LmStudio, "http://192.168.1.5:1234/v1/", null, http));
        Assert.Equal("http://192.168.1.5:1234/v1/chat/completions", handler.Requests.Single().Request.RequestUri!.ToString());
        Assert.Null(JsonNode.Parse(handler.Requests.Single().Body!)!["stream_options"]);
    }

    private static (HttpClient, FakeHandler) FakeHttp(string body, string mediaType = "text/event-stream") =>
        FakeHandler.Create(_ => FakeHandler.Text(body, mediaType: mediaType));
}
