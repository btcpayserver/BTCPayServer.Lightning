using System;
using Xunit;

namespace BTCPayServer.Lightning.Tests
{
    public class LightningConnectionStringHelperTests
    {
        [Theory]
        [InlineData("https://example.com", false, true)]
        [InlineData("http://example.com", false, false)]
        [InlineData("http://example.com", true, true)]
        [InlineData("http://node.onion", false, true)]
        [InlineData("http://NODE.ONION", false, true)]
        [InlineData("http://notonion", false, false)]
        [InlineData("http://node.onion.example.com", false, false)]
        public void LegacyEndpointCheckRequiresHttpsOnionOrExplicitOptIn(string endpoint, bool allowInsecure, bool expected)
        {
#pragma warning disable CS0618 // Exercise the compatibility API used by existing plugins.
            Assert.Equal(expected, LightningConnectionStringHelper.VerifySecureEndpoint(new Uri(endpoint), allowInsecure));
#pragma warning restore CS0618
        }
    }
}
