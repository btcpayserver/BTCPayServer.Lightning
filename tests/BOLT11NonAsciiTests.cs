using System;
using NBitcoin;
using Xunit;

namespace BTCPayServer.Lightning.Tests
{
    public class BOLT11NonAsciiTests
    {
        // "Same, but all upper case." from the BOLT 11 vectors.
        const string UpperCase =
            "LNBC25M1PVJLUEZPP5QQQSYQCYQ5RQWZQFQQQSYQCYQ5RQWZQFQQQSYQCYQ5RQWZQFQYPQDQ5VDHKVEN9V5SXYETPDEESSP5ZYG3ZYG3ZYG3ZYG3ZYG3ZYG3ZYG3ZYG3ZYG3ZYG3ZYG3ZYG3ZYGS9Q5SQQQQQQQQQQQQQQQQSGQ2A25DXL5HRNTDTN6ZVYDT7D66HYZSYHQS4WDYNAVYS42XGL6SGX9C4G7ME86A27T07MDTFRY458RTJR0V92CNMSWPSJSCGT2VCSE3SGPZ3UAPA";

        [Theory]
        // U+212A KELVIN SIGN lowercases to 'k'.
        [InlineData('K', '\u212A', false)]
        // The low byte of each of these is the char it replaces, in the data part and in the prefix.
        [InlineData('q', '\u0171', true)]
        [InlineData('l', '\u026C', true)]
        public void ParseRejectsNonAsciiLookalikes(char original, char lookalike, bool lowerCase)
        {
            var invoice = lowerCase ? UpperCase.ToLowerInvariant() : UpperCase;
            BOLT11PaymentRequest.Parse(invoice, Network.Main);

            var index = invoice.IndexOf(original);
            var changed = invoice.Substring(0, index) + lookalike + invoice.Substring(index + 1);

            Assert.Throws<FormatException>(() => BOLT11PaymentRequest.Parse(changed, Network.Main));
            Assert.False(BOLT11PaymentRequest.TryParse("lightning:" + changed, out _, Network.Main));
        }
    }
}
