using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using RichardSzalay.MockHttp;
using Xunit;

namespace Activout.RestClient.Test;

public class RawResponseTest
{
    private const string BaseUri = "https://example.com/api";

    private readonly MockHttpMessageHandler _mockHttp = new();

    private ITestService CreateService() => new RestClientFactory().CreateBuilder()
        .With(_mockHttp.ToHttpClient())
        .BaseUri(BaseUri)
        .Build<ITestService>();

    [Fact]
    public async Task String_IsRawBody_RegardlessOfContentType()
    {
        _mockHttp.When(HttpMethod.Get, $"{BaseUri}/text").Respond("application/json", "{\"a\":1}");

        Assert.Equal("{\"a\":1}", await CreateService().GetString());
    }

    [Fact]
    public async Task ByteArray_IsRawBody_RegardlessOfContentType()
    {
        var bytes = new byte[] { 0x89, 0x50, 0x4E, 0x47 };
        _mockHttp.When(HttpMethod.Get, $"{BaseUri}/bytes")
            .Respond(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(bytes) { Headers = { { "Content-Type", "image/png" } } }
            });

        Assert.Equal(bytes, await CreateService().GetBytes());
    }

    [Fact]
    public async Task DefaultErrorType_IsRawBody_ForJsonError()
    {
        _mockHttp.When(HttpMethod.Get, $"{BaseUri}/text")
            .Respond(HttpStatusCode.BadRequest, "application/json", "{\"error\":\"bad\"}");

        var exception = await Assert.ThrowsAsync<RestClientException>(() => CreateService().GetString());

        Assert.Equal(HttpStatusCode.BadRequest, exception.StatusCode);
        Assert.Equal("{\"error\":\"bad\"}", exception.ErrorResponse);
    }

    public interface ITestService
    {
        [Get("text")]
        Task<string> GetString();

        [Get("bytes")]
        Task<byte[]> GetBytes();
    }
}
