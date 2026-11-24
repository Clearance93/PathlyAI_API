using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Pathly_Core;
using Pathly_Services;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace Pathly_Tests
{
    public class PaystackGatewayTests
    {
        private const string Secret = "sk_test_unit_test_key";

        private static PaystackGateway CreateGateway(string secret = Secret) =>
            new(new HttpClient(), Options.Create(new PaystackSettings { SecretKey = secret }),
                NullLogger<PaystackGateway>.Instance);

        private static string Sign(string body)
        {
            using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(Secret));

            return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(body))).ToLowerInvariant();
        }

        [Fact]
        public void VerifyWebhookSignature_AcceptsValidSignature()
        {
            const string body = "{\"event\":\"charge.success\"}";

            Assert.True(CreateGateway().VerifyWebhookSignature(body, Sign(body)));
        }

        [Fact]
        public void VerifyWebhookSignature_RejectsTamperedBodyAndMissingSignature()
        {
            const string body = "{\"event\":\"charge.success\"}";
            var gateway = CreateGateway();

            Assert.False(gateway.VerifyWebhookSignature(body + " ", Sign(body)));
            Assert.False(gateway.VerifyWebhookSignature(body, string.Empty));
        }

        [Fact]
        public void VerifyWebhookSignature_RejectsEverythingWhenNotConfigured()
        {
            const string body = "{}";

            Assert.False(CreateGateway(string.Empty).VerifyWebhookSignature(body, Sign(body)));
        }

        [Fact]
        public void ParseWebhook_ReadsChargeSuccessFields()
        {
            const string body = """
                {"event":"charge.success","data":{"id":42,"reference":"PATHLY-1","amount":4900,"currency":"ZAR",
                 "customer":{"email":"a@b.co"},"plan":{"plan_code":"PLN_x"}}}
                """;

            var parsed = CreateGateway().ParseWebhook(body);

            Assert.NotNull(parsed);
            Assert.Equal("charge.success", parsed!.Event);
            Assert.Equal("PATHLY-1", parsed.Reference);
            Assert.Equal(4900, parsed.AmountInCents);
            Assert.Equal("ZAR", parsed.Currency);
            Assert.Equal("a@b.co", parsed.CustomerEmail);
            Assert.Equal("PLN_x", parsed.ProviderPlanCode);
            Assert.Equal("42", parsed.ProviderTransactionRef);
        }

        [Fact]
        public void ParseWebhook_ReturnsNullForMalformedPayload()
        {
            var gateway = CreateGateway();

            Assert.Null(gateway.ParseWebhook("not json"));
            Assert.Null(gateway.ParseWebhook("{\"event\":\"x\"}"));
        }
    }
}
