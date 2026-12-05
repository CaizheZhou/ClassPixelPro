using System;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using ClassPixelPro.Core.Converters;
using ClassPixelPro.Shared;
using ClassPixelPro.Shared.Helpers;

using Microsoft.Extensions.Logging;
using Org.BouncyCastle.Security;
using PhainonDistributionCenter.Shared.Models.Api.Responses;
using Sentry;

namespace ClassPixelPro.Helpers;

public class WebRequestHelper(Uri? baseUri = null, bool phainon = false)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters =
        {
            new ColorHexJsonConverter(),
            new TolerantGuidConverter(),
            new TolerantNullableGuidConverter(),
            // Avalonia 枚举（HorizontalAlignment 等）：Web 后台可能以字符串名（"Stretch"）下发，
            // 标准数字枚举反序列化遇字符串直接抛异常导致整份内容拉取失败（12-05 事故）。
            new TolerantEnumConverter<Avalonia.Layout.HorizontalAlignment>(),
            // Web 后台可能对非空 DateTime 字段下发 null（组件表单未填目标时间等）
            new TolerantDateTimeConverter(),
            new TolerantNullableDateTimeConverter(),
        }
    };
    private HttpClient HttpClient { get; } = new(new SentryHttpMessageHandler())
    {
        BaseAddress = baseUri
    };

    private const int MaxRetries = 7;

    public static WebRequestHelper Default { get; } = new();

    public async Task<T> GetJson<T>(Uri uri, int retries = 3, CancellationToken? cancellationToken = null,
        bool verifySign = false, string? publicKey = null) where T : class
    {
        var logger = IAppHost.TryGetService<ILogger<WebRequestHelper>>();
        cancellationToken ??= CancellationToken.None;
        if (retries > MaxRetries)
        {
            throw new InvalidOperationException("重试次数超过规定最大重试次数。");
        }
        logger?.LogTrace("Json GET: {}", uri);
        var retryTime = TimeSpan.FromSeconds(0.5);
        Exception? innerException = null;
        for (var i = 0; i <= retries; i++)
        {
            try
            {
                var data = await HttpClient.GetStringAsync(uri, cancellationToken.Value);
                if (verifySign && publicKey != null)
                {
                    var signUri = new UriBuilder(uri);
                    signUri.Path += ".sig";
                    var sign = await HttpClient.GetByteArrayAsync(signUri.Uri, CancellationToken.None);
                    var valid = DetachedSignatureProcessor.VerifyDetachedSignature(data, sign, publicKey);
                    if (!valid)
                    {
                        throw new GeneralSecurityException("数据签名校验失败。");
                    }
                }

                T? r;
                if (phainon)
                {
                    var phainonResult = JsonSerializer.Deserialize<Result<T>>(data, JsonOptions);
                    phainonResult?.VerifySuccess();
                    r = phainonResult?.Content;
                }
                else
                {
                    r = JsonSerializer.Deserialize<T>(data, JsonOptions);
                }
                return r ?? throw new InvalidOperationException("Json.Deserialize returned null value.");
            }
            catch (Exception ex)
            {
                innerException = ex;
                logger?.LogWarning(ex, "Json GET 请求失败（第 {} 次重试）{}", i, uri);
                retryTime *= 2;
                var realRetryTime = retryTime + retryTime * RandomNumberGenerator.GetInt32(0, 500) / 1000;
                if (i < retries)
                {
                    await Task.Run(() => cancellationToken.Value.WaitHandle.WaitOne(realRetryTime), cancellationToken.Value);
                }
            }
        }

        throw new Exception($"在 {retries} 次重试后无法完成对 {uri} 的GET请求：{innerException?.Message}", innerException);
    }

    public async Task<T> SaveJson<T>(Uri uri, string path, int retries = 3, CancellationToken? cancellationToken = null,
        bool verifySign = false, string? publicKey = null) where T : class
    {
        var j = await this.GetJson<T>(uri, retries, cancellationToken, verifySign, publicKey);
        ConfigureFileHelper.SaveConfig(path, j);
        return j;
    }
    
}

/// <summary>
/// 容错 Guid 转换器：遇到空字符串或无效 Guid 时返回 Guid.Empty
/// </summary>
public class TolerantGuidConverter : JsonConverter<Guid>
{
    public override Guid Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            var str = reader.GetString();
            if (string.IsNullOrWhiteSpace(str))
                return Guid.Empty;
            if (Guid.TryParse(str, out var guid))
                return guid;
            return Guid.Empty;
        }
        if (reader.TokenType == JsonTokenType.Null)
            return Guid.Empty;
        return reader.GetGuid();
    }

    public override void Write(Utf8JsonWriter writer, Guid value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value);
    }
}

/// <summary>
/// 容错可空 Guid 转换器
/// </summary>
public class TolerantNullableGuidConverter : JsonConverter<Guid?>
{
    public override Guid? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
            return null;
        if (reader.TokenType == JsonTokenType.String)
        {
            var str = reader.GetString();
            if (string.IsNullOrWhiteSpace(str))
                return null;
            if (Guid.TryParse(str, out var guid))
                return guid;
            return null;
        }
        return reader.GetGuid();
    }

    public override void Write(Utf8JsonWriter writer, Guid? value, JsonSerializerOptions options)
    {
        if (value.HasValue)
            writer.WriteStringValue(value.Value);
        else
            writer.WriteNullValue();
    }
}