#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Text;
using NBitcoin;
using NBitcoin.Crypto;
using NBitcoin.DataEncoders;

namespace BTCPayServer.Lightning
{
    public class RouteInformation
    {
        internal RouteInformation(BitReader reader, int size)
        {
            var hops = new List<HopInformation>();

            while (size >= HopInformation.Size)
            {
                size -= HopInformation.Size;
                hops.Add(new HopInformation(reader));
            }
            Hops = hops;
        }
        public IReadOnlyList<HopInformation> Hops { get; }
    }

    public class HopInformation
    {
        internal const int Size = 264 + 64 + 32 + 32 + 16;
        internal HopInformation(BitReader reader)
        {
            PubKey = new PubKey(reader.ReadBytes(264 / 8));
            ShortChannelId = Encoders.Hex.EncodeData(reader.ReadBytes(64 / 8));
            FeeBase = LightMoney.FromUnit(reader.ReadULongBE(32), LightMoneyUnit.MilliSatoshi);
            FeeProportional = (decimal)reader.ReadULongBE(32) / 1000000m;
            CLTVExpiryDelay = (ushort)reader.ReadULongBE(16);
        }
        public PubKey PubKey { get; }
        public string ShortChannelId { get; }
        public LightMoney FeeBase { get; }
        public decimal FeeProportional { get; set; }
        public ushort CLTVExpiryDelay { get; }
    }

    public class BOLT11PaymentRequest
    {
        static Dictionary<(string CrytpoCode, ChainName), string> _Prefixes;
        static BOLT11PaymentRequest()
        {
            _Prefixes = new Dictionary<(string CrytpoCode, ChainName), string>();
            _Prefixes.Add(("BTC", ChainName.Mainnet), "lnbc");
            _Prefixes.Add(("BTC", ChainName.Testnet), "lntb");
            _Prefixes.Add(("BTC", ChainName.Regtest), "lnbcrt");
            _Prefixes.Add(("BTC", Bitcoin.Instance.Signet.ChainName), "lntbs");
            _Prefixes.Add(("BTC", Bitcoin.Instance.Testnet4.ChainName), "lntb");
        }
        readonly static char[] digits = new[] { '0', '1', '2', '3', '4', '5', '6', '7', '8', '9' };
        string _str;
        private BOLT11PaymentRequest(string str, Network network)
        {
            if (str == null)
                throw new ArgumentNullException(nameof(str));
            if (network == null)
                throw new ArgumentNullException(nameof(network));
            _str = str.ToLowerInvariant().Trim();
            if (str.StartsWith("lightning:", StringComparison.OrdinalIgnoreCase))
                str = str.Substring("lightning:".Length);
            var decoded = InternalBech32Encoder.Instance.DecodeData(str);
            var hrp = decoded.HumanReadablePart.ToLowerInvariant();
            Prefix = hrp;
            MinimumAmount = LightMoney.Zero;
            if (Prefix.Length == 0)
                throw new FormatException("Invalid BOLT11: No prefix");
            int firstNumberIndex = -1;
            for (int i = 0; i < Prefix.Length; i++)
            {
                int digit = Array.IndexOf(digits, Prefix[i]);
                if (digit != -1)
                {
                    if (firstNumberIndex == -1)
                        firstNumberIndex = i;
                }
                else if (firstNumberIndex != -1)
                {
                    break;
                }
            }

            if (firstNumberIndex != -1)
            {
                LightMoneyUnit unit = LightMoneyUnit.BTC;
                var amountEndIndex = Prefix.Length;
                switch (Prefix[Prefix.Length - 1])
                {
                    case 'm':
                        unit = LightMoneyUnit.MilliBTC;
                        amountEndIndex--;
                        break;
                    case 'u':
                        unit = LightMoneyUnit.Micro;
                        amountEndIndex--;
                        break;
                    case 'n':
                        unit = LightMoneyUnit.Nano;
                        amountEndIndex--;
                        break;
                    case 'p':
                        unit = LightMoneyUnit.MilliSatoshi;
                        amountEndIndex--;
                        break;
                    default:
                        if (Array.IndexOf(digits, Prefix[Prefix.Length - 1]) == -1)
                            throw new FormatException("Invalid BOLT11: invalid amount multiplier");
                        unit = LightMoneyUnit.BTC;
                        break;
                }

                for (var i = firstNumberIndex; i < amountEndIndex; i++)
                {
                    if (Array.IndexOf(digits, Prefix[i]) == -1)
                        throw new FormatException("Invalid BOLT11: invalid amount");
                }

                var amountText = Prefix.Substring(firstNumberIndex, amountEndIndex - firstNumberIndex);
                if (!decimal.TryParse(amountText, NumberStyles.None, CultureInfo.InvariantCulture, out var amount))
                    throw new FormatException("Invalid BOLT11: invalid amount");
                if (Prefix[Prefix.Length - 1] == 'p')
                {
                    if (amount % 10 != 0)
                        throw new FormatException("Pico BTC denomination which is not a multiple of 10 is not supported by BTCPayServer.Lightning");
                    amount /= 10;
                }
                try
                {
                    MinimumAmount = LightMoney.FromUnit(amount, unit);
                }
                catch (OverflowException ex)
                {
                    throw new FormatException("Invalid BOLT11: amount is too large", ex);
                }
                Prefix = Prefix.Substring(0, firstNumberIndex);
                if (Prefix.Length == 0)
                    throw new FormatException("Invalid BOLT11: No prefix");
            }

            if (_Prefixes.TryGetValue((network.NetworkSet.CryptoCode, network.ChainName), out var expectedPrefix) &&
                expectedPrefix != Prefix)
                throw new FormatException("Invalid BOLT11: Invalid prefix");

            var bitArray = new BitArray(decoded.Data.Length * 5);
            for (int di = 0; di < decoded.Data.Length; di++)
            {
                bitArray.Set(di * 5 + 0, ((decoded.Data[di] >> 4) & 0x01) == 1);
                bitArray.Set(di * 5 + 1, ((decoded.Data[di] >> 3) & 0x01) == 1);
                bitArray.Set(di * 5 + 2, ((decoded.Data[di] >> 2) & 0x01) == 1);
                bitArray.Set(di * 5 + 3, ((decoded.Data[di] >> 1) & 0x01) == 1);
                bitArray.Set(di * 5 + 4, ((decoded.Data[di] >> 0) & 0x01) == 1);
            }

            var reader = new BitReader(bitArray);
            reader.Position = reader.Count - 520 - 30;
            if (reader.Position < 0)
                throw new FormatException("Invalid BOLT11: Invalid size");

            if (!reader.CanConsume(65))
                throw new FormatException("Invalid BOLT11: Invalid size");
            var rs = reader.ReadBytes(64);
            _Signature = rs;
            if (!ECDSASignature.TryParseFromCompact(rs, out var s) || s is null)
                throw new FormatException("Invalid BOLT11: Invalid ECDSA signature");
            ECDSASignature = s;
            RecoveryId = reader.ReadBytes(1)[0];

            reader.Position = 0;
            Timestamp = Utils.UnixTimeToDateTime(reader.ReadULongBE(35));

            void AssertSize(int c)
            {
                if (!reader.CanConsume(c))
                    throw new FormatException("Invalid BOLT11: invalid size");
            }
            ExpiryDate = Timestamp + TimeSpan.FromHours(1);
            MinFinalCLTVExpiry = 9;
            var fallbackAddresses = new List<BitcoinAddress>();
            var routes = new List<RouteInformation>();
            var features = FeatureBits.None;
            BitArray? rawFeatures = null;
            while (reader.Position != reader.Count - 520 - 30)
            {
                AssertSize(5 + 10);
                var tag = (Bolt11FieldType)reader.ReadULongBE(5);
                var size = (int)(reader.ReadULongBE(10) * 5);
                AssertSize(size);
                var afterReadPosition = reader.Position + size;
                switch (tag)
                {
                    case Bolt11FieldType.P:
                        if (size != 52 * 5)
                            break;
                        if (PaymentHash != null)
                            throw new FormatException("Invalid BOLT11: Duplicate 'p'");
                        PaymentHash = new uint256(reader.ReadBytes(32), false);
                        break;

                    case Bolt11FieldType.X:
                        var expiry = reader.ReadULongBE(size);
                        if (expiry > (ulong)((DateTimeOffset.MaxValue - Timestamp).Ticks / TimeSpan.TicksPerSecond))
                            throw new FormatException("Invalid BOLT11: Invalid expiry");
                        ExpiryDate = Timestamp + TimeSpan.FromSeconds(expiry);
                        break;

                    case Bolt11FieldType.D:
                        var bytesCount = size / 8;
                        var bytes = reader.ReadBytes(bytesCount);
                        try
                        {
                            ShortDescription = UTF8NoBOM.GetString(bytes, 0, bytesCount);
                        }
                        catch
                        {
                        }
                        break;

                    case Bolt11FieldType.S:
                        if (size != 52 * 5)
                            break;
                        if (PaymentSecret != null)
                            throw new FormatException("Invalid BOLT11: Duplicate 's'");
                        PaymentSecret = new uint256(reader.ReadBytes(32), false);
                        break;

                    case Bolt11FieldType.N:
                        if (size != 53 * 5)
                            break;
                        ExplicitPayeePubKey = new PubKey(reader.ReadBytes(33));
                        break;

                    case Bolt11FieldType.C:
                        var value = reader.ReadULongBE(size);
                        if (value > int.MaxValue)
                            break;
                        MinFinalCLTVExpiry = (int)value;
                        break;

                    case Bolt11FieldType.F:
                        if (size < 5)
                            break;
                        var version = reader.ReadULongBE(5);
                        switch (version)
                        {
                            case 0:
                                if (size == 5 + (20 * 8))
                                {
                                    fallbackAddresses.Add(new BitcoinWitPubKeyAddress(new WitKeyId(reader.ReadBytes(20)), network));
                                }
                                else if (size == 5 + (32 * 8) + 4)
                                {
                                    fallbackAddresses.Add(new BitcoinWitScriptAddress(new WitScriptId(reader.ReadBytes(32)), network));
                                }
                                break;
                            case 17:
                                if (size != 5 + (20 * 8))
                                    break;
                                fallbackAddresses.Add(new BitcoinPubKeyAddress(new KeyId(reader.ReadBytes(20)), network));
                                break;
                            case 18:
                                if (size != 5 + (20 * 8))
                                    break;
                                fallbackAddresses.Add(new BitcoinScriptAddress(new ScriptId(reader.ReadBytes(20)), network));
                                break;
                            default:
                                break;
                        }
                        break;

                    case Bolt11FieldType.H:
                        if (size != 52 * 5)
                            break;
                        DescriptionHash = new uint256(reader.ReadBytes(32), false);
                        break;

                    case Bolt11FieldType.R:
                        if (size < 264 + 64 + 32 + 32 + 16)
                            break;
                        var positionBefore = reader.Position;
                        var routeInformation = new RouteInformation(reader, size);
                        var readen = reader.Position - positionBefore;
                        if (size - readen >= 5)
                            break;
                        routes.Add(routeInformation);
                        break;

                    case Bolt11FieldType.Nine:
                        if (size < 5)
                        {
                            break;
                        }

                        // Read which feature bits are set from right-to-left.
                        // 'size' can advertise more feature bits than the strongly
                        // typed FeatureBits enum (backed by a 64-bit integer) can
                        // hold. A feature bit at index 63 or above cannot be
                        // represented as a distinct enum flag: shifting by >= 64
                        // wraps around in .NET and would set an unrelated, lower
                        // feature bit (e.g. the trampoline placeholder bit 149 would
                        // incorrectly set bit 21). Capture every advertised bit in
                        // RawFeatureBits and only fold the representable ones into
                        // the FeatureBits enum.
                        rawFeatures = new BitArray(size);
                        for (var i = size - 1; i >= 0; i--)
                        {
                            if (!reader.Read())
                                continue;
                            rawFeatures[i] = true;
                            if (i < 63)
                                features |= (FeatureBits)((long) 1 << i);
                        }
                        break;
                }
                var skip = afterReadPosition - reader.Position;
                if (skip < 0)
                    throw new FormatException("Invalid BOLT11: Invalid size");
                reader.Consume(skip);
            }

            reader = new BitReader(bitArray, bitArray.Count - 520 - 30);
            int byteCount = Math.DivRem(reader.Count, 8, out var remainder);
            if (remainder != 0)
                byteCount++;
            var hashedData = UTF8NoBOM.GetBytes(hrp).Concat(reader.ReadBytes(byteCount)).ToArray();
            Hash = new uint256(Hashes.SHA256(hashedData));
            Routes = routes;
            FallbackAddresses = fallbackAddresses;
            FeatureBits = features;
            RawFeatureBits = rawFeatures ?? new BitArray(0);
        }

        public bool VerifySignature()
        {
            if (ExplicitPayeePubKey != null)
                return ExplicitPayeePubKey.Verify(Hash, ECDSASignature);
            try
            {
                // Verifying with the recovered pubkey is useless, but the recovery itself can fail
                RecoverPayeePubKey(Hash);
                return true;
            }
            catch (Exception e) when (e is InvalidOperationException || e is ArgumentException)
            {
                return false;
            }
        }

        // Bolt11FieldType defines the byte values that correspond to the supported
        // field types of a Bolt11 invoice.
        // The field name is the character representing that 5-bit value in the
        // bech32 string.
        private enum Bolt11FieldType : ulong
        {
            // 256-bit SHA256 payment_hash.
            P = 1,

            // Expiry time in seconds.
            X = 6,

            // Short description of purpose of payment (UTF-8).
            D = 13,

            // This 256-bit secret prevents forwarding nodes from probing the
            // payment recipient.
            S = 16,

            // 33-byte public key of the payee node.
            N = 19,

            // min_final_cltv_expiry to use for the last HTLC in the route.
            C = 24,

            // Fallback on-chain address: for Bitcoin, this starts with
            // a 5-bit version and contains a witness program or P2PKH
            // or P2SH address.
            F = 9,

            // 256-bit description of purpose of payment (SHA256).
            H = 23,

            // One or more entries containing extra routing information
            // for a private route; there may be more than one r field
            //  * pubkey (264 bits)
            //  * short_channel_id (64 bits)
            //  * fee_base_msat (32 bits, big-endian)
            //  * fee_proportional_millionths (32 bits, big-endian)
            //  * cltv_expiry_delta (16 bits, big-endian)
            R = 3,

            // One or more 5-bit values containing features supported or
            // required for receiving this payment.
            Nine = 5
        }

        public int MinFinalCLTVExpiry { get; }

        public uint256 Hash { get; }
        public IReadOnlyList<BitcoinAddress> FallbackAddresses { get; }
        public IReadOnlyList<RouteInformation> Routes { get; }
        /// <summary>
        /// The payee pubkey exposed by the 'n' field.
        /// In most case, you want to use GetPayeePubKey instead, as this will also try to recover the public key from the signature
        /// </summary>
        public PubKey? ExplicitPayeePubKey { get; }

        /// <summary>
        /// Try to get the signature first from ExplicitPayeePubKey then from the signature
        /// </summary>
        /// <returns>The public key of the payee</returns>
        public PubKey GetPayeePubKey()
        {
            if (ExplicitPayeePubKey != null)
                return ExplicitPayeePubKey;

            return RecoverPayeePubKey(Hash);
        }

        byte[] _Signature;
        public int RecoveryId { get; set; }
        public ECDSASignature ECDSASignature { get; }

        public PubKey RecoverPayeePubKey(uint256 hash)
        {
            if (hash == null)
                throw new ArgumentNullException(nameof(hash));
            return PubKey.RecoverCompact(hash, new CompactSignature(RecoveryId, _Signature));
        }

        public string Prefix { get; }
        public LightMoney MinimumAmount { get; }

        public DateTimeOffset Timestamp { get; }
        public string? ShortDescription { get; }
        public uint256? DescriptionHash { get; set; }
        public uint256? PaymentHash { get; }
        public uint256? PaymentSecret { get; }
        public DateTimeOffset ExpiryDate { get; }
        public FeatureBits FeatureBits { get; }

        /// <summary>
        /// All feature bits advertised by the invoice, indexed by feature bit number
        /// (<c>RawFeatureBits[n]</c> is <c>true</c> when feature bit <c>n</c> is set).
        /// Unlike <see cref="FeatureBits"/> — which is backed by a 64-bit enum and can
        /// therefore only represent feature bits below 63 — this exposes every feature
        /// bit, including large ones such as the trampoline placeholder (bit 149).
        /// </summary>
        public BitArray RawFeatureBits { get; }

        public static bool TryParse(string str, [MaybeNullWhen(false)] out BOLT11PaymentRequest? result, Network network)
        {
            if (str is null)
                throw new ArgumentNullException(nameof(str));
            if (network is null)
                throw new ArgumentNullException(nameof(network));
            result = null;
            try
            {
                result = Parse(str, network);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static BOLT11PaymentRequest Parse(string str, Network network)
        {
            if (str == null)
                throw new ArgumentNullException(nameof(str));
            if (network == null)
                throw new ArgumentNullException(nameof(network));
            return new BOLT11PaymentRequest(str, network);
        }
        static readonly Encoding UTF8NoBOM = new UTF8Encoding(false);
        public bool VerifyDescriptionHash(string text)
        {
            if (text == null)
                throw new ArgumentNullException(nameof(text));
            if (DescriptionHash == null)
                throw new InvalidOperationException($"{nameof(DescriptionHash)} ('h' field) is not specified in the BOLT11 object");
            var bytes = UTF8NoBOM.GetBytes(text);
            return new uint256(Hashes.SHA256(bytes), false) == DescriptionHash;
        }

        public override string ToString()
        {
            return _str;
        }
    }
}
