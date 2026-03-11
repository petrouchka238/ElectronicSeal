using SkiaSharp;

namespace ElectronicSeal.Core.Services;

/// <summary>
/// SkiaSharpで本格的な朱肉印鑑（認印）を生成するサービス
/// インクのにじみ・明朝体・太い枠線で本物らしい仕上がりを実現
/// </summary>
public class SealImageService
{
    // 朱肉の赤（本物の印鑑に近い鮮やかな朱色）
    private static readonly SKColor SealRed = new(215, 42, 32);

    public byte[] GeneratePersonalSeal(string surnameText, int sizePixels = 200,
        bool showDate = false, DateTime? sealDate = null, string? sealId = null)
    {
        // 2倍解像度でレンダリング後に縮小（アンチエイリアス品質向上）
        int renderSize = sizePixels * 2;

        using var bitmap = new SKBitmap(renderSize, renderSize, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);

        float cx = renderSize / 2f;
        float cy = renderSize / 2f;
        float outerR = renderSize * 0.435f;
        float innerR = renderSize * 0.375f;

        // インクにじみ量（renderSizeに比例）
        float blurSigma = renderSize * 0.007f;

        DrawCircles(canvas, cx, cy, outerR, innerR, renderSize, blurSigma);
        DrawSurnameText(canvas, surnameText, cx, cy, innerR * 0.86f, renderSize, blurSigma, showDate);

        if (showDate)
        {
            var date = (sealDate ?? DateTime.Today).ToString("yy.MM.dd");
            DrawDateText(canvas, date, cx, cy, outerR, innerR, renderSize, blurSigma);
        }

        if (!string.IsNullOrEmpty(sealId))
        {
            var shortId = sealId.Length >= 8 ? sealId[..8] : sealId;
            DrawWatermarkId(canvas, shortId, cx, cy, outerR, renderSize);
        }

        // 2xから1xに縮小（高品質ダウンサンプリング）
        using var finalBitmap = new SKBitmap(sizePixels, sizePixels, SKColorType.Rgba8888, SKAlphaType.Premul);
        bitmap.ScalePixels(finalBitmap, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));

        using var image = SKImage.FromBitmap(finalBitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private void DrawCircles(SKCanvas canvas, float cx, float cy,
        float outerR, float innerR, int renderSize, float blurSigma)
    {
        // 外円（太い）
        using var outerPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            Color = SealRed,
            StrokeWidth = renderSize * 0.052f,
            MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, blurSigma)
        };
        canvas.DrawCircle(cx, cy, outerR, outerPaint);

        // 内円（細め）
        using var innerPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            Color = SealRed,
            StrokeWidth = renderSize * 0.022f,
            MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, blurSigma)
        };
        canvas.DrawCircle(cx, cy, innerR, innerPaint);
    }

    private void DrawSurnameText(SKCanvas canvas, string text, float cx, float cy,
        float maxRadius, int renderSize, float blurSigma, bool showDate)
    {
        if (string.IsNullOrEmpty(text)) return;

        var typeface = FindSealFontTypeface();
        int charCount = text.Length;
        float availableHeight = maxRadius * 2f * (showDate ? 0.70f : 0.82f);
        float availableWidth = maxRadius * 2f * 0.58f;

        float fontSize = charCount switch
        {
            1 => availableHeight * 0.92f,
            2 => availableHeight * 0.56f,
            3 => availableHeight * 0.38f,
            _ => availableHeight * 0.30f
        };

        // 幅制限
        float widthBased = availableWidth * 0.90f;
        if (charCount == 1 && fontSize > widthBased) fontSize = widthBased;

        using var font = new SKFont(typeface, fontSize);
        using var textPaint = new SKPaint
        {
            IsAntialias = true,
            Color = SealRed,
            Style = SKPaintStyle.Fill,
            MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, blurSigma * 0.7f)
        };

        if (charCount == 3)
        {
            // 3文字：横線を引いて上1文字・下2文字（伝統的な認印スタイル）
            DrawThreeCharSeal(canvas, text, cx, cy, maxRadius, fontSize, font, textPaint, renderSize, blurSigma);
        }
        else if (charCount == 4)
        {
            // 4文字：横線を引いて上2文字・下2文字
            DrawFourCharSeal(canvas, text, cx, cy, maxRadius, fontSize, font, textPaint, renderSize, blurSigma);
        }
        else
        {
            // 1〜2文字：縦に並べる
            float charHeight = fontSize * 1.15f;
            float totalHeight = charCount * charHeight;
            float startY = cy - totalHeight / 2f + fontSize * 0.82f;
            for (int i = 0; i < charCount; i++)
                canvas.DrawText(text[i].ToString(), cx, startY + i * charHeight, SKTextAlign.Center, font, textPaint);
        }
    }

    private void DrawThreeCharSeal(SKCanvas canvas, string text, float cx, float cy,
        float maxRadius, float fontSize, SKFont font, SKPaint textPaint,
        int renderSize, float blurSigma)
    {
        float dividerY = cy;
        float sectionHeight = maxRadius * 0.82f;

        // 横線（仕切り）
        using var linePaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            Color = SealRed,
            StrokeWidth = renderSize * 0.018f,
            MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, blurSigma * 0.5f)
        };
        float lineHalf = maxRadius * 0.70f;
        canvas.DrawLine(cx - lineHalf, dividerY, cx + lineHalf, dividerY, linePaint);

        // 上：1文字（大きめ）
        float upperFontSize = fontSize * 1.35f;
        using var upperFont = new SKFont(font.Typeface, upperFontSize);
        float upperY = cy - sectionHeight * 0.15f;
        canvas.DrawText(text[0].ToString(), cx, upperY, SKTextAlign.Center, upperFont, textPaint);

        // 下：2文字（横並び）
        float lowerFontSize = fontSize * 0.95f;
        using var lowerFont = new SKFont(font.Typeface, lowerFontSize);
        float lowerY = cy + sectionHeight * 0.72f;
        float xGap = maxRadius * 0.45f;
        canvas.DrawText(text[1].ToString(), cx - xGap, lowerY, SKTextAlign.Center, lowerFont, textPaint);
        canvas.DrawText(text[2].ToString(), cx + xGap, lowerY, SKTextAlign.Center, lowerFont, textPaint);
    }

    private void DrawFourCharSeal(SKCanvas canvas, string text, float cx, float cy,
        float maxRadius, float fontSize, SKFont font, SKPaint textPaint,
        int renderSize, float blurSigma)
    {
        float dividerY = cy;

        // 横線（仕切り）
        using var linePaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            Color = SealRed,
            StrokeWidth = renderSize * 0.018f,
            MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, blurSigma * 0.5f)
        };
        float lineHalf = maxRadius * 0.70f;
        canvas.DrawLine(cx - lineHalf, dividerY, cx + lineHalf, dividerY, linePaint);

        float xGap = maxRadius * 0.42f;
        float upperY = cy - maxRadius * 0.15f;
        float lowerY = cy + maxRadius * 0.72f;

        using var charFont = new SKFont(font.Typeface, fontSize);
        // 上：2文字
        canvas.DrawText(text[0].ToString(), cx - xGap, upperY, SKTextAlign.Center, charFont, textPaint);
        canvas.DrawText(text[1].ToString(), cx + xGap, upperY, SKTextAlign.Center, charFont, textPaint);
        // 下：2文字
        canvas.DrawText(text[2].ToString(), cx - xGap, lowerY, SKTextAlign.Center, charFont, textPaint);
        canvas.DrawText(text[3].ToString(), cx + xGap, lowerY, SKTextAlign.Center, charFont, textPaint);
    }

    private void DrawDateText(SKCanvas canvas, string dateText, float cx, float cy,
        float outerR, float innerR, int renderSize, float blurSigma)
    {
        var typeface = FindSealFontTypeface();
        float fontSize = renderSize * 0.058f;

        using var font = new SKFont(typeface, fontSize);
        using var textPaint = new SKPaint
        {
            IsAntialias = true,
            Color = SealRed,
            Style = SKPaintStyle.Fill,
            MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, blurSigma * 0.6f)
        };

        float y = cy + outerR * 0.72f;
        canvas.DrawText(dateText, cx, y, SKTextAlign.Center, font, textPaint);
    }

    private void DrawWatermarkId(SKCanvas canvas, string idText, float cx, float cy,
        float outerR, int renderSize)
    {
        var typeface = FindSealFontTypeface();
        float fontSize = renderSize * 0.040f;

        using var font = new SKFont(typeface, fontSize);
        using var textPaint = new SKPaint
        {
            IsAntialias = true,
            Color = new SKColor(215, 42, 32, 70),
            Style = SKPaintStyle.Fill
        };

        float y = cy + outerR + fontSize * 1.0f;
        canvas.DrawText(idText, cx, y, SKTextAlign.Center, font, textPaint);
    }

    private SKTypeface FindSealFontTypeface()
    {
        var fontManager = SKFontManager.Default;

        // 印鑑向け書体を優先（行書体 > 楷書体 > 明朝体 > ゴシック体）
        var candidates = new[]
        {
            // 行書体（最も印鑑らしい）
            "HGS行書体", "HG行書体", "HGP行書体",
            // 楷書体
            "HGS楷書体", "HG楷書体",
            // 明朝体（格調あり）
            "游明朝", "Yu Mincho", "ＭＳ 明朝", "MS Mincho", "MS PMincho",
            // macOS 明朝体
            "Hiragino Mincho ProN", "Hiragino Mincho Pro",
            // Windows ゴシック（フォールバック）
            "Yu Gothic", "ＭＳ ゴシック",
            // 汎用
            "Noto Serif CJK JP", "Noto Sans CJK JP"
        };

        foreach (var fontName in candidates)
        {
            var tf = fontManager.MatchFamily(fontName, SKFontStyle.Bold);
            if (tf != null && tf.FamilyName.Length > 0
                && tf.FamilyName != "serif" && tf.FamilyName != "sans-serif"
                && !tf.FamilyName.Equals("Segoe UI", StringComparison.OrdinalIgnoreCase))
                return tf;
        }

        foreach (var fontName in candidates)
        {
            var tf = fontManager.MatchFamily(fontName, SKFontStyle.Normal);
            if (tf != null && tf.FamilyName.Length > 0)
                return tf;
        }

        return SKTypeface.Default;
    }
}
