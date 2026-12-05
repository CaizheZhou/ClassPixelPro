using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClassPixelPro.Helpers;

/// <summary>
/// 容错枚举转换器：同时接受数字枚举值（客户端标准序列化形态）与枚举名字符串
/// （如 Web 端后台误存的 "Stretch"）。标准 EnumConverter 遇字符串名在非 Web
/// 序列化配置下会抛 JsonException 导致整份配置拉取失败；这里像
/// <see cref="TolerantGuidConverter"/> 一样兜底解析，解析不了回落默认值。
/// </summary>
public class TolerantEnumConverter<T> : JsonConverter<T> where T : struct, Enum
{
    public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number)
        {
            if (reader.TryGetInt64(out var n))
            {
                var e = Enum.ToObject(typeToConvert, n);
                if (Enum.IsDefined(typeToConvert, e)) return (T)e;
            }
            // 越界数字回落默认值
            return default;
        }
        if (reader.TokenType == JsonTokenType.String)
        {
            var str = reader.GetString();
            if (string.IsNullOrWhiteSpace(str)) return default;
            if (Enum.TryParse<T>(str, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed)) return parsed;
            if (long.TryParse(str, out var n) && Enum.IsDefined(typeToConvert, Enum.ToObject(typeToConvert, n)))
                return (T)Enum.ToObject(typeToConvert, n);
            return default;
        }
        return default;
    }

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
    {
        // 保持客户端标准序列化形态：数字枚举
        writer.WriteNumberValue(Convert.ToInt64(value));
    }
}
