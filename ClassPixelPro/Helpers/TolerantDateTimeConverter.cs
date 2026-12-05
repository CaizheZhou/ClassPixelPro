using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClassPixelPro.Helpers;

/// <summary>
/// 容错 DateTime 转换器：Web 后台可能对非空 DateTime 字段下发 null（如组件表单未填
/// 目标时间时把 OverTime 写成 null）。标准反序列化遇到 null 直接抛
/// InvalidOperationException 导致整份配置解析失败（12-05 组件布局事故的第二环，
/// 且发生在 ComponentsService 构造函数内 → 应用启动即死）。此处回落默认值。
/// </summary>
public class TolerantDateTimeConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null) return default;
        if (reader.TokenType == JsonTokenType.String)
        {
            var str = reader.GetString();
            if (string.IsNullOrWhiteSpace(str)) return default;
            if (DateTime.TryParse(str, out var dt)) return dt;
            return default;
        }
        if (reader.TokenType == JsonTokenType.Number)
        {
            // 兼容 unix 时间戳（秒/毫秒）
            if (reader.TryGetInt64(out var n))
                return n > 10_000_000_000 ? DateTimeOffset.FromUnixTimeMilliseconds(n).LocalDateTime
                                           : DateTimeOffset.FromUnixTimeSeconds(n).LocalDateTime;
            return default;
        }
        return default;
    }

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        // 保持 .NET 默认 ISO 8601 形态
        writer.WriteStringValue(value);
    }
}

/// <summary>
/// 可空 DateTime 直通（null 合法），带字符串解析兜底。
/// </summary>
public class TolerantNullableDateTimeConverter : JsonConverter<DateTime?>
{
    public override DateTime? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null) return null;
        if (reader.TokenType == JsonTokenType.String)
        {
            var str = reader.GetString();
            if (string.IsNullOrWhiteSpace(str)) return null;
            if (DateTime.TryParse(str, out var dt)) return dt;
            return null;
        }
        if (reader.TokenType == JsonTokenType.Number)
        {
            if (reader.TryGetInt64(out var n))
                return n > 10_000_000_000 ? DateTimeOffset.FromUnixTimeMilliseconds(n).LocalDateTime
                                           : DateTimeOffset.FromUnixTimeSeconds(n).LocalDateTime;
            return null;
        }
        return null;
    }

    public override void Write(Utf8JsonWriter writer, DateTime? value, JsonSerializerOptions options)
    {
        if (value.HasValue) writer.WriteStringValue(value.Value);
        else writer.WriteNullValue();
    }
}
