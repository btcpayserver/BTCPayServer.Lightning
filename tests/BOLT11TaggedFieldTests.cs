using System;
using NBitcoin;
using Xunit;

namespace BTCPayServer.Lightning.Tests
{
    // BOLT 11 requires a reader to fail the payment when a fixed-length tagged
    // field (p, h, s, n) has the wrong length, and when the required p field is
    // absent. Both inputs below are the official BOLT 11 invalid test vectors
    // (11-payment-encoding.md), used byte for byte, because a wrong-length field
    // and a missing field cannot be produced by the encoder. Parse must throw
    // FormatException for both.
    public class BOLT11TaggedFieldTests
    {
        [Theory]
        // "Same, but with an `n` field of invalid length."
        [InlineData("lnbc25m1pvjluezpp5qqqsyqcyq5rqwzqfqqqsyqcyq5rqwzqfqqqsyqcyq5rqwzqfqypqdq5vdhkven9v5sxyetpdeessp5zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zygs9q5sqqqqqqqqqqqqqqqqsgqnp5qqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqf9dt6rzhc3ynq3u7axf4xc3zaw3fy2kyqal6n86nh5j3lhgcutdjzhvswudd5l8ay9acgrrpd2e6vw9sdqxq6dzq983sgt7dpxk5wacqacdc2y")]
        // "Missing required `p` field."
        [InlineData("lnbc25m1pvjluezdq5vdhkven9v5sxyetpdeessp5zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zygs9q5sqqqqqqqqqqqqqqqqsgqjy08jd52dtj25pefkh0enc54lxtjtr8wnum2msrq2d8uztp9vhhpccq93ljpff0kkjgzkzcp2czlyenjphf6upazjlc8uxw7za0ynusqrfhg8u")]
        public void ParseRejectsInvalidTaggedFields(string invoice)
        {
            Assert.Throws<FormatException>(() => BOLT11PaymentRequest.Parse(invoice, Network.Main));
        }
    }
}
