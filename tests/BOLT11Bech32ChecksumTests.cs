using System;
using System.Linq;
using NBitcoin;
using NBitcoin.DataEncoders;
using Xunit;

namespace BTCPayServer.Lightning.Tests
{
    public class BOLT11Bech32ChecksumTests
    {
        [Fact]
        public void ParseRejectsLongBadChecksumString()
        {
            var invoice = "lnbc1" + new string('q', 4091);

            Assert.Throws<FormatException>(() => BOLT11PaymentRequest.Parse(invoice, Network.Main));
        }

        [Theory]
        [InlineData(1023)]
        [InlineData(1024)]
        [InlineData(1025)]
        [InlineData(4096)]
        public void ValidChecksumsAreAcceptedRegardlessOfLength(int length)
        {
            var encoded = EncodeWithLength(length);

            var decoded = InternalBech32Encoder.Instance.DecodeData(encoded);

            Assert.Equal("lnbc", decoded.HumanReadablePart);
            // DecodeData includes the six checksum groups in its result.
            Assert.Equal(length - 5, decoded.Data.Length);
            Assert.All(decoded.Data.Take(length - 11), value => Assert.Equal((byte)0, value));
        }

        [Theory]
        [InlineData(1023)]
        [InlineData(1024)]
        [InlineData(1025)]
        [InlineData(4096)]
        public void InvalidChecksumsOnlyLocateErrorsWithinSupportedLength(int length)
        {
            var encoded = EncodeWithLength(length);
            encoded = encoded.Substring(0, length - 1) + (encoded[length - 1] == 'q' ? 'p' : 'q');

            if (length <= 1024)
            {
                var error = Assert.Throws<Bech32FormatException>(() => InternalBech32Encoder.Instance.DecodeData(encoded));
                Assert.Equal(new[] { length - 1 }, error.ErrorIndexes);
            }
            else
            {
                Assert.Throws<FormatException>(() => InternalBech32Encoder.Instance.DecodeData(encoded));
            }
        }

        private static string EncodeWithLength(int length)
        {
            var encoder = Encoders.Bech32("lnbc");
            encoder.SquashBytes = false;
            var encoded = encoder.EncodeData(new byte[length - 11], Bech32EncodingType.BECH32);
            Assert.Equal(length, encoded.Length);
            return encoded;
        }
    }
}
