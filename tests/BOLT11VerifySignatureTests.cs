using NBitcoin;
using Xunit;

namespace BTCPayServer.Lightning.Tests
{
    public class BOLT11VerifySignatureTests
    {
        // "Signature is not recoverable" from the invalid examples of BOLT 11.
        const string NotRecoverable =
            "lnbc2500u1pvjluezpp5qqqsyqcyq5rqwzqfqqqsyqcyq5rqwzqfqqqsyqcyq5rqwzqfqypqdq5xysxxatsyp3k7enxv4jsxqzpusp5zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zygs9qrsgqwgt7mcn5yqw3yx0w94pswkpq6j9uh6xfqqqtsk4tnarugeektd4hg5975x9am52rz4qskukxdmjemg92vvqz8nvmsye63r5ykel43pgz7zq0g2";

        [Fact]
        public void UnrecoverableSignatureDoesNotVerify()
        {
            var invoice = BOLT11PaymentRequest.Parse(NotRecoverable, Network.Main);
            Assert.False(invoice.VerifySignature());
        }

        [Theory]
        [InlineData(4)]
        [InlineData(255)]
        public void OutOfRangeRecoveryIdDoesNotVerify(int recoveryId)
        {
            var invoice = BOLT11PaymentRequest.Parse(NotRecoverable, Network.Main);
            invoice.RecoveryId = recoveryId;
            Assert.False(invoice.VerifySignature());
        }
    }
}
