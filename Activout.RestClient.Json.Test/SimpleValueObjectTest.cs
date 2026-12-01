using System.Net;
using System.Text;
using System.Text.Json;
using RichardSzalay.MockHttp;
using Xunit;

namespace Activout.RestClient.Json.Test;

public record MySimpleValueObject(string Value);

public readonly record struct MyStructValueObject(Guid Value);

public class NullableStructData
{
    public MyStructValueObject? Id { get; init; }
}

public class ApiData
{
    public MySimpleValueObject? FooBar { get; init; }
    public int? NullableInteger { get; init; }
}

public interface IValueObjectClient
{
    Task<ApiData> GetData();

    [Get("value")]
    Task<MySimpleValueObject> GetValue();

    [Post]
    Task SetData(ApiData wrapper);
}

public class SimpleValueObjectTest
{
    private const string BaseUri = "https://example.com/api/";

    private readonly IRestClientFactory _restClientFactory = new RestClientFactory();
    private readonly MockHttpMessageHandler _mockHttp = new();

    [Fact]
    public async Task TestRootStringLiteralToValueObject()
    {
        _mockHttp.Expect(BaseUri + "value").Respond("application/json", "\"foobar\"");

        var result = await CreateClient().GetValue();

        Assert.Equal("foobar", result.Value);
    }

    [Fact]
    public async Task TestSimpleValueObjectSerialization()
    {
        // Arrange
        _mockHttp
            .Expect(HttpMethod.Post, BaseUri)
            .WithContent(JsonSerializer.Serialize(new
            {
                FooBar = "foobar",
                NullableInteger = 42
            }))
            .Respond(HttpStatusCode.OK);

        var client = CreateClient();

        var wrapper = new ApiData
        {
            FooBar = new MySimpleValueObject("foobar"),
            NullableInteger = 42
        };

        // Act
        await client.SetData(wrapper);

        // Assert
        _mockHttp.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task TestSimpleValueObjectDeserialization()
    {
        // Arrange
        _mockHttp
            .Expect(BaseUri)
            .Respond(new StringContent(JsonSerializer.Serialize(new
            {
                FooBar = "foobar",
                NullableInteger = 42
            }),
                Encoding.UTF8,
                "application/json"));

        var client = CreateClient();

        // Act
        var result = await client.GetData();

        // Assert
        _mockHttp.VerifyNoOutstandingExpectation();
        Assert.Equal("foobar", result.FooBar?.Value);
    }

    [Fact]
    public async Task TestSimpleValueObjectDeserializationWithNulls()
    {
        // Arrange
        _mockHttp
            .Expect(BaseUri)
            .Respond(new StringContent(JsonSerializer.Serialize(new
            {
                FooBar = (string?)null,
                NullableInteger = (int?)null
            }),
                Encoding.UTF8,
                "application/json"));

        var client = CreateClient();

        // Act
        var result = await client.GetData();

        // Assert
        _mockHttp.VerifyNoOutstandingExpectation();
        Assert.Null(result.FooBar);
        Assert.Null(result.NullableInteger);
    }

    private IValueObjectClient CreateClient()
    {
        return _restClientFactory.CreateBuilder()
            .With(_mockHttp.ToHttpClient())
            .WithSystemTextJson()
            .BaseUri(new Uri(BaseUri))
            .Build<IValueObjectClient>();
    }

    [Fact]
    public void TestNullableStructValueObjectRoundTrip()
    {
        var converter = new SimpleValueObjectConverter();
        var options = new JsonSerializerOptions { Converters = { converter } };
        var guid = Guid.NewGuid();

        var json = JsonSerializer.Serialize(new NullableStructData { Id = new MyStructValueObject(guid) }, options);
        Assert.Equal($"{{\"Id\":\"{guid}\"}}", json);
        Assert.Equal(guid, JsonSerializer.Deserialize<NullableStructData>(json, options)!.Id?.Value);

        var nullJson = JsonSerializer.Serialize(new NullableStructData(), options);
        Assert.Equal("{\"Id\":null}", nullJson);
        Assert.Null(JsonSerializer.Deserialize<NullableStructData>(nullJson, options)!.Id);

        Assert.True(converter.CanConvert(typeof(MyStructValueObject)));
        Assert.False(converter.CanConvert(typeof(int?)));
    }
}
