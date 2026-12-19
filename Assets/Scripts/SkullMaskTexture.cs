using UnityEngine;

/// <summary>Builds the matte charcoal balaclava texture with a white skull-jaw print.</summary>
public static class SkullMaskTexture
{
    const int Size = 256;

    public static Texture2D Build()
    {
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { name = "SkullJawBalaclava", wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[Size * Size];
        var cloth = new Color32(32, 34, 38, 255);
        var bone = new Color32(222, 222, 214, 255);

        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = x / (float)(Size - 1), v = y / (float)(Size - 1);
                // Face space: u = 0.5 is straight ahead; the front half of the head spans u 0.25..0.75.
                float fx = (u - 0.5f) / 0.16f;
                bool paint = false;

                // Cheekbones sweeping down toward the jaw.
                float cheek = 0.44f - 0.07f * Mathf.Abs(fx);
                if (Mathf.Abs(fx) > 0.45f && Mathf.Abs(fx) < 1.15f && Mathf.Abs(v - cheek) < 0.018f) paint = true;

                // Upper and lower tooth rows with dark gaps between teeth.
                bool gap = Mathf.Repeat(fx * 5f, 1f) < 0.18f;
                if (Mathf.Abs(fx) < 0.62f && !gap && ((v > 0.315f && v < 0.365f) || (v > 0.250f && v < 0.300f))) paint = true;

                // Curved jaw and chin line.
                float jaw = 0.19f + 0.10f * fx * fx;
                if (Mathf.Abs(fx) < 1.05f && Mathf.Abs(v - jaw) < 0.020f) paint = true;

                // Nasal cavity: small inverted triangle.
                float n = (v - 0.385f) / 0.06f;
                if (n > 0f && n < 1f && Mathf.Abs(fx) < 0.16f * n) paint = true;

                float weave = ((x + y) % 4 == 0) ? 0.92f : 1f;
                px[y * Size + x] = paint ? bone : (Color32)((Color)cloth * weave);
            }

        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }
}
