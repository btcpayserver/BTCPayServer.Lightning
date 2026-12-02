using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using BTCPayServer.Lightning.Phoenixd.Models;
using NBitcoin;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BTCPayServer.Lightning.Phoenixd
{
    public class PhoenixdClient
    {
        private readonly Uri _address;
        private readonly string _username;
        private readonly PhoenixdCredentials _creds;
        private readonly HttpClient _httpClient;
        private static readonly HttpClient SharedClient = new();

        public Network Network { get; }
        internal HttpClient HttpClient => _httpClient;

        public PhoenixdClient(Uri address, string password, Network network, HttpClient httpClient = null) : this(address, null, password, network, httpClient) { }
        public PhoenixdClient(Uri address, string username, string password, Network network, HttpClient httpClient = null) :
            this(address, username, new PhoenixdCredentials.ByPassword(password), network, httpClient) { }
        public PhoenixdClient(Uri address, string username, PhoenixdCredentials creds, Network network, HttpClient httpClient = null)
        {
            if (address == null)
                throw new ArgumentNullException(nameof(address));
            if (network == null)
                throw new ArgumentNullException(nameof(network));
            var addressBuilder = new UriBuilder(address);
            if (!addressBuilder.Path.EndsWith("/", StringComparison.Ordinal))
                addressBuilder.Path += "/";
            _address = addressBuilder.Uri;
            _username = username;
            _creds = creds ?? throw new ArgumentNullException(nameof(creds));
            Network = network;
            _httpClient = httpClient ?? SharedClient;
        }

        public async Task<GetInfoResponse> GetInfo(CancellationToken cts = default)
        {
            return await SendCommandAsync<NoRequestModel, GetInfoResponse>("getinfo", NoRequestModel.Instance, cts, true);
        }

        public async Task<GetBalanceResponse> GetBalance(CancellationToken cts = default)
        {
            return await SendCommandAsync<NoRequestModel, GetBalanceResponse>("getbalance", NoRequestModel.Instance, cts, true);
        }

        public async Task<CreateInvoiceResponse> CreateInvoice(string description, long? amountSat = null,
            int? expirySeconds = null, BitcoinAddress fallbackAddress = null,
            string descriptionHash = null, CancellationToken cts = default)
        {
            return await SendCommandAsync<CreateInvoiceRequest, CreateInvoiceResponse>("createinvoice",
                new CreateInvoiceRequest
                {
                    Description = description,
                    DescriptionHash = descriptionHash,
                    ExpirySeconds = expirySeconds,
                    AmountSat = amountSat == 0 ? null : amountSat
                }, cts);
        }

        public async Task<PayInvoiceResponse> PayInvoice(string bolt11, long? amountSat = null, CancellationToken cts = default)
        {
            return await SendCommandAsync<PayInvoiceRequest, PayInvoiceResponse>("payinvoice",
                new PayInvoiceRequest
                {
                    Invoice = bolt11,
                    AmountSat = amountSat
                }, cts);
        }

        public async Task<GetIncomingPaymentResponse> GetIncomingPayment(string paymentHash, string invoice = null,
            CancellationToken cts = default)
        {
            if (!IsValidPaymentHash(paymentHash))
                return null;
            return await SendCommandAsync<NoRequestModel, GetIncomingPaymentResponse>($"payments/incoming/{Uri.EscapeDataString(paymentHash)}", NoRequestModel.Instance, cts, true);
        }

        public async Task<GetIncomingPaymentResponse[]> ListIncomingPayments(bool all = false, long? offset = null,
            int? limit = null, CancellationToken cts = default)
        {
            var query = new Dictionary<string, string>();
            if (all)
                query.Add("all", "true");
            if (offset is not null)
                query.Add("offset", offset.Value.ToString());
            if (limit is not null)
                query.Add("limit", limit.Value.ToString());
            return await SendCommandAsync<NoRequestModel, GetIncomingPaymentResponse[]>("payments/incoming" + BuildQuery(query), NoRequestModel.Instance, cts, true);
        }

        public async Task<GetOutgoingPaymentResponse> GetOutgoingPayment(string paymentHash, string invoice = null,
            CancellationToken cts = default)
        {
            if (!IsValidPaymentHash(paymentHash))
                return null;
            return await SendCommandAsync<NoRequestModel, GetOutgoingPaymentResponse>($"payments/outgoingbyhash/{Uri.EscapeDataString(paymentHash)}", NoRequestModel.Instance, cts, true);
        }

        private static bool IsValidPaymentHash(string paymentHash)
        {
            // Reject malformed IDs before constructing an authenticated request.
            return paymentHash != null && paymentHash.Length == 64 &&
                   paymentHash.All(c => (c >= '0' && c <= '9') ||
                                        (c >= 'a' && c <= 'f') ||
                                        (c >= 'A' && c <= 'F'));
        }

        public async Task<GetOutgoingPaymentResponse[]> ListOutgoingPayments(bool all = false, long? offset = null,
            int? limit = null, CancellationToken cts = default)
        {
            var query = new Dictionary<string, string>();
            if (all)
                query.Add("all", "true");
            if (offset is not null)
                query.Add("offset", offset.Value.ToString());
            if (limit is not null)
                query.Add("limit", limit.Value.ToString());
            return await SendCommandAsync<NoRequestModel, GetOutgoingPaymentResponse[]>("payments/outgoing" + BuildQuery(query), NoRequestModel.Instance, cts, true);
        }

        private static string BuildQuery(Dictionary<string, string> query)
        {
            if (query.Count == 0)
                return string.Empty;
            return "?" + string.Join("&", query.Select(pair => $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));
        }

        public async Task<string> SendPayment(string address, long amountSat, long feerateSat,
            CancellationToken cts = default)
        {
            return await SendCommandAsync<SendPaymentRequest, string>($"sendtoaddress",
                new SendPaymentRequest
                {
                    AmountSat = amountSat,
                    Address = address,
                    FeerateSatByte = feerateSat
                }, cts);
        }

        JsonSerializer _Serializer;
        JsonSerializerSettings _SerializerSettings;
        JsonSerializerSettings SerializerSettings
        {
            get
            {
                if (_SerializerSettings == null)
                {
                    var jsonSerializer = new JsonSerializerSettings();
                    NBitcoin.JsonConverters.Serializer.RegisterFrontConverters(jsonSerializer, Network);
                    _SerializerSettings = jsonSerializer;
                }
                return _SerializerSettings;
            }
        }
        JsonSerializer Serializer
        {
            get
            {
                if (_Serializer == null)
                {
                    _Serializer = JsonSerializer.Create(SerializerSettings);
                }
                return _Serializer;
            }
        }

        private async Task<TResponse> SendCommandAsync<TRequest, TResponse>(string method, TRequest data, CancellationToken cts, bool httpGet = false)
        {
            HttpContent content = null;
            if (data != null && !(data is NoRequestModel))
            {
                var jobj = JObject.FromObject(data, Serializer);
                Dictionary<string, string> x = new Dictionary<string, string>();
                foreach (var item in jobj)
                {
                    if (item.Value == null || (item.Value.Type == JTokenType.Null))
                    {
                        continue;
                    }
                    x.Add(item.Key, item.Value.ToString());
                }
                content = new FormUrlEncodedContent(x.Select(pair => pair));
            }

            for (int retry = 0; ; retry++)
            {
                using var httpRequest = new HttpRequestMessage
                {
                    Method = httpGet ? HttpMethod.Get : HttpMethod.Post,
                    RequestUri = new Uri(_address, method),
                    Content = content
                };
                httpRequest.Headers.Accept.Clear();
                httpRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                httpRequest.Headers.Authorization = _creds.CreateAuthenticationHeaderValue(_username);
                try
                {
                    using var rawResult = await _httpClient.SendAsync(httpRequest, cts);
                    var rawJson = await rawResult.Content.ReadAsStringAsync();
                    if (!rawResult.IsSuccessStatusCode)
                    {
                        PhoenixdApiError apiError = null;

                        try
                        {
                            apiError = JsonConvert.DeserializeObject<PhoenixdApiError>(rawJson, SerializerSettings);
                        }
                        catch
                        {
                            apiError = new PhoenixdApiError { Error = rawJson };
                        }

                        throw new PhoenixdApiException { Error = apiError };
                    }

                    try
                    {
                        return JsonConvert.DeserializeObject<TResponse>(rawJson, SerializerSettings);
                    }
                    catch
                    {
                        if (typeof(TResponse) == typeof(string))
                            return (TResponse)(object)rawJson;
                        throw new PhoenixdApiException { Error = new PhoenixdApiError { Error = rawJson } };
                    }
                }
                // POSTs may already have executed; only read-only GETs can be replayed safely.
                catch (HttpRequestException e) when (httpGet && e.InnerException is IOException && retry < 10)
                {
                    await Task.Delay(100 * (retry + 1), cts);
                }
            }
        }

        internal class NoRequestModel
        {
            public static NoRequestModel Instance = new NoRequestModel();
        }

        internal class PhoenixdApiException : Exception
        {
            public PhoenixdApiError Error { get; set; }

            public override string Message => Error?.Error;
        }

        internal class PhoenixdApiError
        {
            public string Error { get; set; }
        }
    }
}
