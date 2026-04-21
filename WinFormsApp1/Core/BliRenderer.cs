using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace WinFormsApp1.Core
{
    public static class BliRenderer
    {
        public static Bitmap RenderBand(HyperspectralCube cubo, int banda, BliRenderOptions opciones)
        {
            if (cubo == null || banda < 0 || banda >= cubo.Bands) return null;

            int w = cubo.Samples; int h = cubo.Lines;
            Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            float[,] data = cubo.GetBand(banda);

            GetMinMax(data, out float min, out float max);

            BitmapData bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, bmp.PixelFormat);
            int[] pixels = new int[w * h];

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float val = data[y, x];
                    if (float.IsNaN(val)) { pixels[y * w + x] = 0; continue; }

                    float norm = Math.Clamp((val - min) / (max - min), 0f, 1f);

                    if (opciones.Colormap == BliColormap.Grayscale)
                    {
                        int intensity = (int)(norm * 255f);
                        pixels[y * w + x] = (255 << 24) | (intensity << 16) | (intensity << 8) | intensity;
                    }
                    else if (opciones.Colormap == BliColormap.Jet) pixels[y * w + x] = GetJetColorInt(norm);
                    else if (opciones.Colormap == BliColormap.Hot) pixels[y * w + x] = GetHotColorInt(norm);
                    else if (opciones.Colormap == BliColormap.Rainbow) pixels[y * w + x] = GetRainbowColorInt(norm);
                }
            }

            Marshal.Copy(pixels, 0, bd.Scan0, pixels.Length);
            bmp.UnlockBits(bd);
            return bmp;
        }

        // CORRECCIÓN: Ecualización de histograma independiente por canal
        public static Bitmap RenderRGB(HyperspectralCube cubo, int rBanda, int gBanda, int bBanda)
        {
            if (cubo == null) return null;

            int w = cubo.Samples; int h = cubo.Lines;
            Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);

            float[,] rData = cubo.GetBand(Math.Clamp(rBanda, 0, cubo.Bands - 1));
            float[,] gData = cubo.GetBand(Math.Clamp(gBanda, 0, cubo.Bands - 1));
            float[,] bData = cubo.GetBand(Math.Clamp(bBanda, 0, cubo.Bands - 1));

            GetMinMax(rData, out float minR, out float maxR);
            GetMinMax(gData, out float minG, out float maxG);
            GetMinMax(bData, out float minB, out float maxB);

            BitmapData bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, bmp.PixelFormat);
            int[] pixels = new int[w * h];

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float vr = rData[y, x]; float vg = gData[y, x]; float vb = bData[y, x];
                    if (float.IsNaN(vr) || float.IsNaN(vg) || float.IsNaN(vb)) { pixels[y * w + x] = 0; continue; }

                    int r = (int)(Math.Clamp((vr - minR) / (maxR - minR), 0, 1) * 255);
                    int g = (int)(Math.Clamp((vg - minG) / (maxG - minG), 0, 1) * 255);
                    int b = (int)(Math.Clamp((vb - minB) / (maxB - minB), 0, 1) * 255);

                    pixels[y * w + x] = (255 << 24) | (r << 16) | (g << 8) | b;
                }
            }

            Marshal.Copy(pixels, 0, bd.Scan0, pixels.Length);
            bmp.UnlockBits(bd);
            return bmp;
        }

        public static Bitmap RenderIndex(HyperspectralCube cubo, int banda1, int banda2, string tipoOperacion)
        {
            if (cubo == null) return null;

            int w = cubo.Samples; int h = cubo.Lines;
            Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);

            float[,] d1 = cubo.GetBand(Math.Clamp(banda1, 0, cubo.Bands - 1));
            float[,] d2 = cubo.GetBand(Math.Clamp(banda2, 0, cubo.Bands - 1));

            float[,] resultData = new float[h, w];
            GetMinMax(d1, out float min, out float max); // Dummy init
            min = float.MaxValue; max = float.MinValue;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float v1 = d1[y, x]; float v2 = d2[y, x];
                    if (float.IsNaN(v1) || float.IsNaN(v2)) { resultData[y, x] = float.NaN; continue; }

                    float val = 0;
                    if (tipoOperacion == "NDVI") val = (v1 + v2) == 0 ? 0 : (v1 - v2) / (v1 + v2);
                    else if (tipoOperacion == "Ratio") val = v2 == 0 ? 0 : v1 / v2;

                    resultData[y, x] = val;
                    if (val < min) min = val;
                    if (val > max) max = val;
                }
            }

            if (max == min) max = min + 1;

            BitmapData bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, bmp.PixelFormat);
            int[] pixels = new int[w * h];

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float val = resultData[y, x];
                    if (float.IsNaN(val)) { pixels[y * w + x] = 0; continue; }
                    float norm = (val - min) / (max - min);
                    pixels[y * w + x] = GetJetColorInt(norm);
                }
            }

            Marshal.Copy(pixels, 0, bd.Scan0, pixels.Length);
            bmp.UnlockBits(bd);
            return bmp;
        }

        private static void GetMinMax(float[,] data, out float min, out float max)
        {
            min = float.MaxValue; max = float.MinValue;
            foreach (float v in data) if (!float.IsNaN(v)) { if (v < min) min = v; if (v > max) max = v; }
            if (max == min) max = min + 1;
        }

        public static int GetJetColorInt(float v)
        {
            v = Math.Clamp(v, 0f, 1f);
            float r = Math.Clamp(1.5f - Math.Abs(4f * v - 3f), 0f, 1f);
            float g = Math.Clamp(1.5f - Math.Abs(4f * v - 2f), 0f, 1f);
            float b = Math.Clamp(1.5f - Math.Abs(4f * v - 1f), 0f, 1f);
            return (255 << 24) | ((int)(r * 255) << 16) | ((int)(g * 255) << 8) | ((int)(b * 255));
        }

        public static int GetHotColorInt(float v)
        {
            v = Math.Clamp(v, 0f, 1f);
            float r = Math.Clamp(v * 3f, 0f, 1f);
            float g = Math.Clamp(v * 3f - 1f, 0f, 1f);
            float b = Math.Clamp(v * 3f - 2f, 0f, 1f);
            return (255 << 24) | ((int)(r * 255) << 16) | ((int)(g * 255) << 8) | ((int)(b * 255));
        }

        public static int GetRainbowColorInt(float v)
        {
            v = Math.Clamp(v, 0f, 1f);
            float r = Math.Clamp(Math.Abs(2f * v - 0.5f) * 2f - 1f, 0f, 1f) > 0 ? Math.Clamp(1.5f - Math.Abs(4f * v - 3f), 0f, 1f) : Math.Clamp(1f - Math.Abs(4f * v - 3f), 0f, 1f);
            return GetJetColorInt(v);
        }
    }

    public class BliRenderOptions { public BliColormap Colormap { get; set; } }
    public enum BliColormap { Grayscale, Jet, Hot, Rainbow }
}