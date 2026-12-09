using System;
using NBitcoin;
using Xunit;

namespace BTCPayServer.Lightning.Tests
{
    public class BOLT11NetworkPrefixTests
    {
        // The "$30 for coffee beans" vector from BOLT11.
        private const string MainnetInvoice =
            "lnbc25m1pvjluezpp5qqqsyqcyq5rqwzqfqqqsyqcyq5rqwzqfqqqsyqcyq5rqwzqfqypqdq5vdhkven9v5sxyetpdeessp5zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zygs9q5sqqqqqqqqqqqqqqqqsgq2a25dxl5hrntdtn6zvydt7d66hyzsyhqs4wdynavys42xgl6sgx9c4g7me86a27t07mdtfry458rtjr0v92cnmswpsjscgt2vcse3sgpz3uapa";

        // The same payload re-signed with the public BOLT11 example key for each prefix.
        private const string SignetInvoice =
            "lntbs25m1pvjluezpp5qqqsyqcyq5rqwzqfqqqsyqcyq5rqwzqfqqqsyqcyq5rqwzqfqypqdq5vdhkven9v5sxyetpdeessp5zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zygs9q5sqqqqqqqqqqqqqqqqsgq9cuakuahhywlw8g93eugygvgvfjda7t7qkpueswkq8nhqwnmgdsr5r28hlnnj3mfp6rh8f530ssw5aqcu0kqw3glp5twaufqw9hasmcq4g4a4j";
        private const string TestnetInvoice =
            "lntb25m1pvjluezpp5qqqsyqcyq5rqwzqfqqqsyqcyq5rqwzqfqqqsyqcyq5rqwzqfqypqdq5vdhkven9v5sxyetpdeessp5zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zygs9q5sqqqqqqqqqqqqqqqqsgqvgwsh0nqundr4qujwfqj9mtuy40k84sehw4dnnqu95h79tqc7hx94q3jchcm75mulwvntv0gaflgh6jqjknnqexgagpzqnste0ggtlsp3cpewd";

        [Theory]
        [InlineData("Signet", MainnetInvoice)]
        [InlineData("Testnet4", MainnetInvoice)]
        [InlineData("Signet", TestnetInvoice)]
        [InlineData("Testnet4", SignetInvoice)]
        public void RejectsInvoiceFromAnotherNetwork(string networkName, string invoice)
        {
            var network = networkName == "Signet" ? Bitcoin.Instance.Signet : Bitcoin.Instance.Testnet4;
            var exception = Assert.Throws<FormatException>(() => BOLT11PaymentRequest.Parse(invoice, network));
            Assert.Equal("Invalid BOLT11: Invalid prefix", exception.Message);
            Assert.False(BOLT11PaymentRequest.TryParse(invoice, out var parsed, network));
            Assert.Null(parsed);
        }

        [Theory]
        [InlineData("Signet", SignetInvoice, "lntbs")]
        [InlineData("Testnet4", TestnetInvoice, "lntb")]
        public void AcceptsInvoiceForMatchingNetwork(string networkName, string invoice, string prefix)
        {
            var network = networkName == "Signet" ? Bitcoin.Instance.Signet : Bitcoin.Instance.Testnet4;
            var parsed = BOLT11PaymentRequest.Parse(invoice, network);
            var payee = new PubKey("03e7156ae33b0a208d0744199163177e909e80176e55d97a2f221ede0f934dd9ad");

            Assert.Equal(prefix, parsed.Prefix);
            Assert.Equal(LightMoney.FromUnit(25m, LightMoneyUnit.MilliBTC), parsed.MinimumAmount);
            Assert.Equal(payee, parsed.GetPayeePubKey());
            Assert.True(payee.Verify(parsed.Hash, parsed.ECDSASignature));
        }
    }
}
