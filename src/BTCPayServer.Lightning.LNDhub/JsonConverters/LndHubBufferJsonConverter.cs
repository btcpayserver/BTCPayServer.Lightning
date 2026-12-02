using System;
using System.Globalization;
using System.Reflection;
using NBitcoin;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BTCPayServer.Lightning.LNDhub.JsonConverters
{
    public class LndHubBufferJsonConverter : JsonConverter
    {
        public override bool CanConvert(Type objectType) =>
            typeof(string).GetTypeInfo().IsAssignableFrom(objectType.GetTypeInfo());

        public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
        {
            switch (reader.TokenType)
            {
                case JsonToken.String:
                    var hex = (string)reader.Value;
                    if (hex?.Length != 64 || !uint256.TryParse(hex, out var value))
                        throw new JsonSerializationException("Expected a 32-byte hexadecimal value");
                    return value;
                case JsonToken.StartObject:
                    var obj = JObject.Load(reader);
                    if (obj["type"]?.Type != JTokenType.String || obj["type"].Value<string>() != "Buffer" ||
                        obj["data"] is not JArray data || data.Count != 32)
                        throw new JsonSerializationException("Expected a Buffer containing 32 bytes");

                    var bytes = new byte[32];
                    for (var i = 0; i < bytes.Length; i++)
                    {
                        if (data[i].Type != JTokenType.Integer ||
                            !byte.TryParse(data[i].ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out bytes[i]))
                            throw new JsonSerializationException("Buffer values must be integers between 0 and 255");
                    }
                    return new uint256(bytes, false);
                case JsonToken.Null:
                    return null;
                default:
                    throw new JsonSerializationException("Expected a hexadecimal string or Buffer");
            };
        }

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            switch (value)
            {
                case uint256 val:
                    writer.WriteValue(val.ToString());
                    break;
                case string str:
                    writer.WriteValue(str);
                    break;
                default:
                    writer.WriteNull();
                    break;
            }
        }
    }
}
