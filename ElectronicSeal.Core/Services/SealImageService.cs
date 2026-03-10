using SkiaSharp;

namespace ElectronicSeal.Core.Services;

/// <summary>
/// SkiaSharpで朱肉色の丸印（個人印）を生成するサービス
/// </summary>
public class SealImageService
{
    // 朱肉の赤色
    private static readonly SKColor SealRed = new(180, 30, 30);

    /// <summary>
    /// 個人印（丸印）の画像を生成してPNGバイト列で返す
    /// </summary>
    /// <param name="surnameText">苗字（印面に刻む文字）</param>
    /// <param name="sizePixels">画像サイズ（ピクセル）</param>
    /// <param name="showDate">日付を表示するか</param>
    /// <param name="sealDate">印鑑に表示する日付（nullなら本日）</param>
    public byte[] GeneratePersonalSeal(string surnameText, int sizePixels = 200,
        bool showDate = false, DateTime? sealDate = null)
    {
        using var bitmap = new SKBitmap(sizePixels, sizePixels);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);

        float cx = sizePixels / 2f;
        float cy = sizePixels / 2f;
        float r = sizePixels * 0.45f;       // 外円半径
        float innerR = sizePixels * 0.40f;  // 内円半径（二重丸）

        using var strokePaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            Color = SealRed
        };

        // 外円（太め）
        strokePaint.StrokeWidth = sizePixels * 0.03f;
        canvas.DrawCircle(cx, cy, r, strokePaint);

        // 内円（細め）
        strokePaint.StrokeWidth = sizePixels * 0.015f;
        canvas.DrawCircle(cx, cy, innerR, strokePaint);

        // 苗字テキストを描画
        DrawSurnameText(canvas, surnameText, cx, cy, innerR * 0.85f, sizePixels);

        // 日付表示（オプション）
        if (showDate)
        {
            var date = (sealDate ?? DateTime.Today).ToString("yyyy.MM.dd");
            DrawDateText(canvas, date, cx, cy, r, innerR, sizePixels);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    /// <summary>
    /// 苗字テキストを縦書き風に中央へ描画（SkiaSharp 3.x API対応）
    /// </summary>
    private void DrawSurnameText(SKCanvas canvas, string text, float cx, float cy,
        float maxRadius, int sizePixels)
    {
        if (string.IsNullOrEmpty(text)) return;

        var typeface = FindJapaneseFontTypeface();

        int charCount = text.Length;
        float availableHeight = maxRadius * 2f * 0.85f;
        float availableWidth = maxRadius * 2f * 0.6f;

        float fontSize;
        if (charCount == 1)
            fontSize = availableHeight * 0.75f;
        else if (charCount == 2)
            fontSize = availableHeight * 0.45f;
        else if (charCount <= 4)
            fontSize = availableHeight * 0.28f;
        else
            fontSize = availableHeight * 0.22f;

        float widthBasedSize = availableWidth * 0.85f;
        if (fontSize > widthBasedSize && charCount == 1)
            fontSize = widthBasedSize;

        using var font = new SKFont(typeface, fontSize);
        using var textPaint = new SKPaint
        {
            IsAntialias = true,
            Color = SealRed,
            Style = SKPaintStyle.Fill
        };

        // 縦書き（各文字を1文字ずつ縦に並べる）
        float charHeight = fontSize * 1.1f;
        float totalHeight = charCount * charHeight;
        float startY = cy - totalHeight / 2f + fontSize * 0.8f;

        for (int i = 0; i < charCount; i++)
        {
            canvas.DrawText(text[i].ToString(), cx, startY + i * charHeight,
                SKTextAlign.Center, font, textPaint);
        }
    }

    /// <summary>
    /// 日付テキストを円の下部に描画
    /// </summary>
    private void DrawDateText(SKCanvas canvas, string dateText, float cx, float cy,
        float outerR, float innerR, int sizePixels)
    {
        var typeface = FindJapaneseFontTypeface();
        float fontSize = sizePixels * 0.065f;

        using var font = new SKFont(typeface, fontSize);
        using var textPaint = new SKPaint
        {
            IsAntialias = true,
            Color = SealRed,
            Style = SKPaintStyle.Fill
        };

        float y = cy + outerR * 0.75f;
        canvas.DrawText(dateText, cx, y, SKTextAlign.Center, font, textPaint);
    }

    /// <summary>
    /// 日本語対応フォントをSkiaSharpで探す（Windows/Mac両対応）
    /// </summary>
    private SKTypeface FindJapaneseFontTypeface()
    {
        var fontManager = SKFontManager.Default;

        var windowsFonts = new[] { "Yu Gothic", "MS Gothic", "Meiryo", "ＭＳ ゴシック" };
        var macosFonts = new[] { "Hiragino Sans", "Hiragino Kaku Gothic ProN", "Osaka" };
        var genericFonts = new[] { "Noto Sans CJK JP", "Noto Sans JP", "Source Han Sans JP" };

        var candidates = windowsFonts.Concat(macosFonts).Concat(genericFonts);

        foreach (var fontName in candidates)
        {
            var typeface = fontManager.MatchFamily(fontName, SKFontStyle.Normal);
            if (typeface != null && typeface.FamilyName.Length > 0)
                return typeface;
        }

        return SKTypeface.Default;
    }
}
