using System;
using NBitcoin;
using Xunit;

namespace BTCPayServer.Lightning.Tests
{
    // The BOLT11 "$30 for coffee beans" vector with only the timestamp or the x field changed (issue #207).
    public class BOLT11TimestampExpiryTests
    {
        [Fact]
        public void ReadsThirtyFiveBitTimestamp()
        {
            var invoice = BOLT11PaymentRequest.Parse(
                "lnbc25m1yqqqqqqpp5qqqsyqcyq5rqwzqfqqqsyqcyq5rqwzqfqqqsyqcyq5rqwzqfqypqdq5vdhkven9v5sxyetpdeessp5zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zygs9qrsgq4vc4e3vj7p7p223zrqt9drl5az4vu828l60gul59ldrqtms9xpp8wf85w28m55np05sgzynvrldu9mqynv07yufnn6njd9mgpph07ysqavpklj", Network.Main);
            Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1L << 32), invoice.Timestamp);
        }

        [Fact]
        public void ReadsThirtyFiveBitExpiry()
        {
            var invoice = BOLT11PaymentRequest.Parse(
                "lnbc25m1pvjluezpp5qqqsyqcyq5rqwzqfqqqsyqcyq5rqwzqfqqqsyqcyq5rqwzqfqypqdq5vdhkven9v5sxyetpdeessp5zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zygs9qrsgqxq8yqqqqqqzr3kwuglfl0pv644gtvhjl9z37zqk4mnum6l79qz497yc4ewjysz9zjkuktxp24x0slhjc9yh9catp687ejwh4as5af9z9c5hsdxa0qqn0nn0e", Network.Main);
            Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1496314658L + (1L << 32)), invoice.ExpiryDate);
        }

        [Fact]
        public void RejectsExpiryBeyondSupportedDates()
        {
            var invoice = "lnbc25m1pvjluezpp5qqqsyqcyq5rqwzqfqqqsyqcyq5rqwzqfqqqsyqcyq5rqwzqfqypqdq5vdhkven9v5sxyetpdeessp5zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zygs9qrsgqxt6"
                + new string('l', 378)
                + "tsvaft29n6srs0kwc6yjf88nv47988uw9qw0zu3zx7tfw8c79lhjxtxvqnq53snj3q073ej4d5qwhnlfm8gpxga40jmfe6jv5es53xgpajzw7f";
            Assert.Throws<FormatException>(() => BOLT11PaymentRequest.Parse(invoice, Network.Main));
        }

        [Fact]
        public void AcceptsLastSupportedExpirySecond()
        {
            // x = 249107333503 on timestamp 2^32, the last whole second before DateTimeOffset.MaxValue
            var invoice = BOLT11PaymentRequest.Parse(
                "lnbc25m1yqqqqqqpp5qqqsyqcyq5rqwzqfqqqsyqcyq5rqwzqfqqqsyqcyq5rqwzqfqypqdq5vdhkven9v5sxyetpdeessp5zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zygs9qrsgqxqg88llgstlnypgxe00ujdgqe7kujtl6hd9ryjxnz9p6rxvyeaka6dcqqve802x80x4dfghw9tmx75shghydtjaz9d22yyahdp0lau7rmy3zh32qpcpyejjje", Network.Main);
            Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.MaxValue.ToUnixTimeSeconds()), invoice.ExpiryDate, TimeSpan.FromMilliseconds(1));
        }

        [Fact]
        public void RejectsFirstUnsupportedExpirySecond()
        {
            // x = 249107333504
            Assert.Throws<FormatException>(() => BOLT11PaymentRequest.Parse(
                "lnbc25m1yqqqqqqpp5qqqsyqcyq5rqwzqfqqqsyqcyq5rqwzqfqqqsyqcyq5rqwzqfqypqdq5vdhkven9v5sxyetpdeessp5zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zyg3zygs9qrsgqxqg88llgsvqsfwx206p3h62554mgzmh8zgd094n7hlyk4xmvc7xvlq6e7nureuzwtwetq67m9xexlgn7ekcmwwzd9rx5tvd4e9s0ffggj8vk9797pqpfc37ff", Network.Main));
        }
    }
}
