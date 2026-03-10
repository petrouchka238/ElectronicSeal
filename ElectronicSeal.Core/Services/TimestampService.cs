using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using ElectronicSeal.Core.Models;

namespace ElectronicSeal.Core.Services;

/// <summary>
/// RFC 3161 タイムスタンプサービス
/// 時刻認証局（TSA）から公式タイムスタンプを取得し、
/// 「その時刻にその文書が存在した」ことを第三者証明する
/// </summary>
public class TimestampService
{
    // 無料の公開TSAエンドポイント（優先順）
    // FreeTSA.org は個人・商用問わず無料で利用可能
    private static readonly string[] DefaultTsaUrls =
    [
        "https://freetsa.org/tsr",
        "http://timestamp.digicert.com",
        "http://timestamp.sectigo.com"
    ];

    private readonly HttpClient _httpClient;

    public TimestampService(HttpClient? httpClient = null)
    {
        _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
    }

    /// <summary>
    /// データのSHA-256ハッシュに対してRFC3161タイムスタンプを取得する
    /// </summary>
    public async Task<TimestampResult> GetTimestampAsync(byte[] dataToTimestamp, string? tsaUrl = null)
    {
        byte[] hash = SHA256.HashData(dataToTimestamp);
        return await GetTimestampForHashAsync(hash, tsaUrl);
    }

    /// <summary>
    /// 事前計算済みのSHA-256ハッシュ値に対してRFC3161タイムスタンプを取得する
    /// （印鑑画像など、ハッシュが既知の場合に使用）
    /// </summary>
    public async Task<TimestampResult> GetTimestampForHashAsync(byte[] sha256Hash, string? tsaUrl = null)
    {
        byte[] hash = sha256Hash;

        var urlsToTry = tsaUrl != null ? new[] { tsaUrl } : DefaultTsaUrls;

        foreach (var url in urlsToTry)
        {
            var result = await TryGetTimestampAsync(hash, url);
            if (result.Success)
                return result;
        }

        return new TimestampResult
        {
            Success = false,
            ErrorMessage = "すべてのTSAへの接続に失敗しました。ネットワーク接続を確認してください。"
        };
    }

    private async Task<TimestampResult> TryGetTimestampAsync(byte[] sha256Hash, string tsaUrl)
    {
        try
        {
            // RFC 3161 タイムスタンプリクエストを作成
            var nonce = new byte[8];
            RandomNumberGenerator.Fill(nonce);

            var tsReq = Rfc3161TimestampRequest.CreateFromHash(
                sha256Hash,
                HashAlgorithmName.SHA256,
                requestSignerCertificates: true,
                nonce: nonce);

            var requestBytes = tsReq.Encode();

            // TSAにHTTP POSTリクエスト送信
            using var content = new ByteArrayContent(requestBytes);
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
                "application/timestamp-query");

            var response = await _httpClient.PostAsync(tsaUrl, content);
            response.EnsureSuccessStatusCode();

            var responseBytes = await response.Content.ReadAsByteArrayAsync();

            // レスポンスをパース（直接トークン）
            if (Rfc3161TimestampToken.TryDecode(responseBytes, out var token, out _))
            {
                return new TimestampResult
                {
                    Success = true,
                    Timestamp = token.TokenInfo.Timestamp.UtcDateTime,
                    TokenBytes = responseBytes,
                    TsaUrl = tsaUrl
                };
            }

            // FreeTSAなどはTSR（TimeStampResponse）形式で返すため内部を探す
            return TryParseTimestampResponse(responseBytes, tsaUrl);
        }
        catch (Exception ex)
        {
            return new TimestampResult
            {
                Success = false,
                ErrorMessage = $"TSA ({tsaUrl}) エラー: {ex.Message}"
            };
        }
    }

    /// <summary>
    /// TSR（TimeStampResponse）のASN.1構造からトークンを取り出す
    /// </summary>
    private TimestampResult TryParseTimestampResponse(byte[] responseBytes, string tsaUrl)
    {
        try
        {
            if (responseBytes.Length > 10 && responseBytes[0] == 0x30)
            {
                for (int offset = 2; offset < responseBytes.Length - 4; offset++)
                {
                    if (responseBytes[offset] == 0x30)
                    {
                        var candidate = responseBytes[offset..];
                        if (Rfc3161TimestampToken.TryDecode(candidate, out var nestedToken, out _))
                        {
                            return new TimestampResult
                            {
                                Success = true,
                                Timestamp = nestedToken.TokenInfo.Timestamp.UtcDateTime,
                                TokenBytes = candidate,
                                TsaUrl = tsaUrl
                            };
                        }
                    }
                }
            }
        }
        catch { /* パース失敗は無視 */ }

        return new TimestampResult
        {
            Success = false,
            ErrorMessage = $"TSA ({tsaUrl}) レスポンスのパースに失敗しました。"
        };
    }

    /// <summary>
    /// 保存済みタイムスタンプトークンを検証する
    /// </summary>
    public bool VerifyTimestamp(byte[] tokenBytes, byte[] originalDataHash)
    {
        try
        {
            if (!Rfc3161TimestampToken.TryDecode(tokenBytes, out var token, out _))
                return false;

            // ハッシュが一致するか確認（ReadOnlyMemory<byte> → Span で比較）
            var tokenHash = token.TokenInfo.GetMessageHash();
            return tokenHash.Span.SequenceEqual(originalDataHash);
        }
        catch
        {
            return false;
        }
    }
}
