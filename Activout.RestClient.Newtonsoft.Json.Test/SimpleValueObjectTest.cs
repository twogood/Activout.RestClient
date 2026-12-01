using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using RichardSzalay.MockHttp;
using Xunit;

namespace Activout.RestClient.Newtonsoft.Json.Test
{
    public class MySimpleValueObject
    {
        public string Value { get; }

        public MySimpleValueObject(string value)
        {
            Value = value;
        }
    }

    public readonly record struct MyStructValueObject(Guid Value);

    public class NullableStructStuff
    {
        public MyStructValueObject? Id { get; init; }
    }

    public class Stuff
    {
        public MySimpleValueObject? FooBar { get; init; }

        public int? NullableInteger { get; init; }
    }

    public interface IValueObjectClient
    {
        Stuff GetStuff();

        [Get("value")]
        Task<MySimpleValueObject> GetValue();

        [Post]
        Task SetStuff(Stuff wrapper);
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
                .WithContent(JsonConvert.SerializeObject(new
                {
                    FooBar = "foobar",
                    NullableInteger = 42
                }))
                .Respond(HttpStatusCode.OK);

            var client = CreateClient();

            var wrapper = new Stuff
            {
                FooBar = new MySimpleValueObject("foobar"),
                NullableInteger = 42
            };

            // Act
            await client.SetStuff(wrapper);

            // Assert
            _mockHttp.VerifyNoOutstandingExpectation();
        }

        [Fact]
        public void TestSimpleValueObjectDeserialization()
        {
            // Arrange
            _mockHttp
                .Expect(BaseUri)
                .Respond(new StringContent(JsonConvert.SerializeObject(new
                {
                    FooBar = "foobar",
                    NullableInteger = 42
                }),
                    Encoding.UTF8,
                    "application/json"));

            var client = CreateClient();

            // Act
            var result = client.GetStuff();

            // Assert
            _mockHttp.VerifyNoOutstandingExpectation();
            Assert.Equal("foobar", result.FooBar?.Value);
        }

        [Fact]
        public void TestSimpleValueObjectDeserializationWithNulls()
        {
            // Arrange
            _mockHttp
                .Expect(BaseUri)
                .Respond(new StringContent(JsonConvert.SerializeObject(new
                {
                    FooBar = (string?)null,
                    NullableInteger = (int?)null
                }),
                    Encoding.UTF8,
                    "application/json"));

            var client = CreateClient();

            // Act
            var result = client.GetStuff();

            // Assert
            _mockHttp.VerifyNoOutstandingExpectation();
            Assert.Null(result.FooBar);
            Assert.Null(result.NullableInteger);
        }

        [Fact]
        public void TestNullableStructValueObjectRoundTrip()
        {
            var converter = new SimpleValueObjectConverter();
            var guid = Guid.NewGuid();

            var json = JsonConvert.SerializeObject(new NullableStructStuff { Id = new MyStructValueObject(guid) }, converter);
            Assert.Equal($"{{\"Id\":\"{guid}\"}}", json);
            Assert.Equal(guid, JsonConvert.DeserializeObject<NullableStructStuff>(json, converter)!.Id?.Value);

            var nullJson = JsonConvert.SerializeObject(new NullableStructStuff(), converter);
            Assert.Equal("{\"Id\":null}", nullJson);
            Assert.Null(JsonConvert.DeserializeObject<NullableStructStuff>(nullJson, converter)!.Id);

            Assert.True(converter.CanConvert(typeof(MyStructValueObject?)));
            Assert.False(converter.CanConvert(typeof(int?)));
        }

        private IValueObjectClient CreateClient()
        {
            return _restClientFactory.CreateBuilder()
                .With(_mockHttp.ToHttpClient())
                .WithNewtonsoftJson()
                .BaseUri(new Uri(BaseUri))
                .Build<IValueObjectClient>();
        }
    }
}