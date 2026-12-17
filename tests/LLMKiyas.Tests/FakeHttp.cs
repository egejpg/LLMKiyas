using System.Net;
using System.Text;

namespace LLMKiyas.Tests;

/// <summary>Gerçek ağa çıkmadan, önceden hazırlanmış yanıt döndüren sahte HTTP işleyicisi.</summary>
internal sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    public List<(HttpRequestMessage Request, string? Body)> Requests { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
        Requests.Add((request, body));
        return respond(request);
    }

    public static HttpResponseMessage Text(string content, HttpStatusCode status = HttpStatusCode.OK, string mediaType = "text/event-stream") =>
        new(status) { Content = new StringContent(content, Encoding.UTF8, mediaType) };

    public static (HttpClient Client, FakeHandler Handler) Create(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new FakeHandler(respond);
        return (new HttpClient(handler), handler);
    }
}
