using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace QingBi
{
    /// <summary>图片工具核心算法：本地 Lanczos 超分、细节增强、多尺度内容识别去水印。</summary>
    public static class ImageToolsCore
    {
        public static Bitmap LoadImage(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            using (MemoryStream ms = new MemoryStream(data))
            using (Image img = Image.FromStream(ms))
            {
                int w = img.Width, h = img.Height;
                Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(b))
                {
                    g.Clear(Color.White);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(img, new Rectangle(0, 0, w, h));
                }
                return b;
            }
        }

        public static Bitmap CloneBitmap(Bitmap src)
        {
            if (src == null) return null;
            return src.Clone(new Rectangle(0, 0, src.Width, src.Height), PixelFormat.Format32bppArgb);
        }

        public static void SaveImage(Bitmap bmp, string path)
        {
            string ext = (Path.GetExtension(path) ?? "").ToLowerInvariant();
            if (ext == ".jpg" || ext == ".jpeg")
            {
                SaveJpeg(bmp, path, 95);
                return;
            }
            ImageFormat fmt = ImageFormat.Png;
            if (ext == ".bmp") fmt = ImageFormat.Bmp;
            else if (ext == ".tif" || ext == ".tiff") fmt = ImageFormat.Tiff;
            bmp.Save(path, fmt);
        }

        public static void SaveJpeg(Bitmap bmp, string path, int quality)
        {
            ImageCodecInfo jpeg = null;
            foreach (ImageCodecInfo ci in ImageCodecInfo.GetImageEncoders())
            {
                if (ci.FormatID == ImageFormat.Jpeg.Guid) { jpeg = ci; break; }
            }
            if (jpeg == null) { bmp.Save(path, ImageFormat.Jpeg); return; }
            using (EncoderParameters ep = new EncoderParameters(1))
            using (EncoderParameter q = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)quality))
            {
                ep.Param[0] = q;
                bmp.Save(path, jpeg, ep);
            }
        }

        static byte[] ReadPixels(Bitmap bmp, out int stride)
        {
            BitmapData bd = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            stride = bd.Stride;
            byte[] buf = new byte[stride * bmp.Height];
            Marshal.Copy(bd.Scan0, buf, 0, buf.Length);
            bmp.UnlockBits(bd);
            return buf;
        }

        static Bitmap FromPixels(byte[] buf, int w, int h, int stride)
        {
            Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            BitmapData bd = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            if (stride == bd.Stride) Marshal.Copy(buf, 0, bd.Scan0, stride * h);
            else
            {
                for (int y = 0; y < h; y++)
                    Marshal.Copy(buf, y * stride, new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), Math.Min(stride, Math.Abs(bd.Stride)));
            }
            b.UnlockBits(bd);
            return b;
        }

        static byte ClampByte(float v)
        {
            int i = (int)Math.Round(v);
            if (i < 0) return 0;
            if (i > 255) return 255;
            return (byte)i;
        }

        // ====================== Lanczos 超分 ======================

        static double Sinc(double x)
        {
            if (Math.Abs(x) < 1e-9) return 1.0;
            double px = Math.PI * x;
            return Math.Sin(px) / px;
        }

        static double Lanczos(double x)
        {
            if (x < 0) x = -x;
            if (x >= 3.0) return 0.0;
            return Sinc(x) * Sinc(x / 3.0);
        }

        static void BuildContrib(int srcLen, int dstLen, out int[][] idxs, out float[][] wts)
        {
            idxs = new int[dstLen][];
            wts = new float[dstLen][];
            double scale = (double)dstLen / srcLen;
            double fscale = scale < 1.0 ? scale : 1.0;
            double support = 3.0 / fscale;
            for (int d = 0; d < dstLen; d++)
            {
                double center = (d + 0.5) / scale - 0.5;
                int left = (int)Math.Ceiling(center - support);
                int right = (int)Math.Floor(center + support);
                if (right < left) right = left;
                int n = right - left + 1;
                int[] ii = new int[n];
                double[] ww = new double[n];
                double sum = 0;
                for (int k = 0; k < n; k++)
                {
                    int s = left + k;
                    double w = Lanczos((s - center) * fscale);
                    int sc = s;
                    if (sc < 0) sc = 0;
                    else if (sc >= srcLen) sc = srcLen - 1;
                    ii[k] = sc;
                    ww[k] = w;
                    sum += w;
                }
                if (Math.Abs(sum) < 1e-9)
                {
                    int nearest = (int)Math.Round(center);
                    if (nearest < 0) nearest = 0;
                    if (nearest >= srcLen) nearest = srcLen - 1;
                    ii[0] = nearest;
                    ww[0] = 1.0;
                    n = 1;
                    idxs[d] = new int[] { nearest };
                    wts[d] = new float[] { 1f };
                    continue;
                }
                int[] ri = new int[n];
                float[] rw = new float[n];
                for (int k = 0; k < n; k++) { ri[k] = ii[k]; rw[k] = (float)(ww[k] / sum); }
                idxs[d] = ri;
                wts[d] = rw;
            }
        }

        public static Bitmap ResizeLanczos(Bitmap src, int dstW, int dstH, Action<int> progress)
        {
            if (dstW < 1) dstW = 1;
            if (dstH < 1) dstH = 1;
            if (dstW == src.Width && dstH == src.Height)
            {
                if (progress != null) progress(80);
                return CloneBitmap(src);
            }
            int srcW = src.Width, srcH = src.Height, sstride;
            byte[] s = ReadPixels(src, out sstride);

            int[][] hIdx; float[][] hWt;
            BuildContrib(srcW, dstW, out hIdx, out hWt);
            int tstride = dstW * 4;
            byte[] tmp = new byte[tstride * srcH];
            for (int y = 0; y < srcH; y++)
            {
                int rs = y * sstride;
                int rt = y * tstride;
                for (int dx = 0; dx < dstW; dx++)
                {
                    int[] ii = hIdx[dx];
                    float[] ww = hWt[dx];
                    float b = 0, g = 0, r = 0;
                    for (int k = 0; k < ii.Length; k++)
                    {
                        int p = rs + ii[k] * 4;
                        float w = ww[k];
                        b += s[p] * w;
                        g += s[p + 1] * w;
                        r += s[p + 2] * w;
                    }
                    int q = rt + dx * 4;
                    tmp[q] = ClampByte(b);
                    tmp[q + 1] = ClampByte(g);
                    tmp[q + 2] = ClampByte(r);
                    tmp[q + 3] = 255;
                }
                if (progress != null && (y & 31) == 0) progress(y * 55 / Math.Max(1, srcH));
            }

            int[][] vIdx; float[][] vWt;
            BuildContrib(srcH, dstH, out vIdx, out vWt);
            byte[] d = new byte[tstride * dstH];
            for (int dy = 0; dy < dstH; dy++)
            {
                int[] ii = vIdx[dy];
                float[] ww = vWt[dy];
                int rd = dy * tstride;
                for (int dx = 0; dx < dstW; dx++)
                {
                    float b = 0, g = 0, r = 0;
                    int xo = dx * 4;
                    for (int k = 0; k < ii.Length; k++)
                    {
                        int p = ii[k] * tstride + xo;
                        float w = ww[k];
                        b += tmp[p] * w;
                        g += tmp[p + 1] * w;
                        r += tmp[p + 2] * w;
                    }
                    int q = rd + xo;
                    d[q] = ClampByte(b);
                    d[q + 1] = ClampByte(g);
                    d[q + 2] = ClampByte(r);
                    d[q + 3] = 255;
                }
                if (progress != null && (dy & 31) == 0) progress(55 + dy * 25 / Math.Max(1, dstH));
            }
            return FromPixels(d, dstW, dstH, tstride);
        }

        // ====================== 细节增强（锐化 + 对比 + 饱和度） ======================

        public static Bitmap Enhance(Bitmap src, float sharpen, float contrast, float saturation, Action<int> progress)
        {
            int w = src.Width, h = src.Height, stride;
            byte[] s = ReadPixels(src, out stride);
            int hstride = w * 3;
            byte[] hb = new byte[hstride * h];
            for (int y = 0; y < h; y++)
            {
                int rs = y * stride;
                int rh = y * hstride;
                for (int x = 0; x < w; x++)
                {
                    int xl = x > 0 ? x - 1 : 0;
                    int xr = x < w - 1 ? x + 1 : w - 1;
                    int p0 = rs + xl * 4, p1 = rs + x * 4, p2 = rs + xr * 4;
                    int q = rh + x * 3;
                    hb[q] = (byte)((s[p0] + 2 * s[p1] + s[p2] + 2) >> 2);
                    hb[q + 1] = (byte)((s[p0 + 1] + 2 * s[p1 + 1] + s[p2 + 1] + 2) >> 2);
                    hb[q + 2] = (byte)((s[p0 + 2] + 2 * s[p1 + 2] + s[p2 + 2] + 2) >> 2);
                }
                if (progress != null && (y & 63) == 0) progress(y * 35 / Math.Max(1, h));
            }

            byte[] d = new byte[stride * h];
            for (int y = 0; y < h; y++)
            {
                int y0 = y > 0 ? y - 1 : 0;
                int y1 = y;
                int y2 = y < h - 1 ? y + 1 : h - 1;
                int r0 = y0 * hstride, r1 = y1 * hstride, r2 = y2 * hstride;
                int rs = y * stride;
                for (int x = 0; x < w; x++)
                {
                    int qh = x * 3;
                    float bb = (hb[r0 + qh] + 2 * hb[r1 + qh] + hb[r2 + qh] + 2) >> 2;
                    float bg = (hb[r0 + qh + 1] + 2 * hb[r1 + qh + 1] + hb[r2 + qh + 1] + 2) >> 2;
                    float br = (hb[r0 + qh + 2] + 2 * hb[r1 + qh + 2] + hb[r2 + qh + 2] + 2) >> 2;
                    int p = rs + x * 4;
                    float b = s[p], g = s[p + 1], r = s[p + 2];
                    b = b + sharpen * (b - bb);
                    g = g + sharpen * (g - bg);
                    r = r + sharpen * (r - br);
                    if (Math.Abs(contrast - 1f) > 0.0001f)
                    {
                        b = (b - 128f) * contrast + 128f;
                        g = (g - 128f) * contrast + 128f;
                        r = (r - 128f) * contrast + 128f;
                    }
                    if (Math.Abs(saturation - 1f) > 0.0001f)
                    {
                        float luma = 0.299f * r + 0.587f * g + 0.114f * b;
                        r = luma + (r - luma) * saturation;
                        g = luma + (g - luma) * saturation;
                        b = luma + (b - luma) * saturation;
                    }
                    d[p] = ClampByte(b);
                    d[p + 1] = ClampByte(g);
                    d[p + 2] = ClampByte(r);
                    d[p + 3] = 255;
                }
                if (progress != null && (y & 63) == 0) progress(35 + y * 65 / Math.Max(1, h));
            }
            return FromPixels(d, w, h, stride);
        }

        /// <summary>本地高清修复：Lanczos 超分 + 适度锐化/对比/饱和度增强。</summary>
        public static Bitmap UpscaleAndEnhance(Bitmap src, int dstW, int dstH, Action<int> progress)
        {
            Bitmap up = null;
            bool sameSize = (dstW == src.Width && dstH == src.Height);
            if (sameSize) up = CloneBitmap(src);
            else up = ResizeLanczos(src, dstW, dstH, delegate(int p) { if (progress != null) progress(p * 80 / 100); });
            if (progress != null) progress(82);
            Bitmap enh = Enhance(up, 0.62f, 1.035f, 1.05f, delegate(int p) { if (progress != null) progress(82 + p * 18 / 100); });
            up.Dispose();
            if (progress != null) progress(100);
            return enh;
        }

        // ====================== 多尺度内容识别去水印 ======================

        class Level
        {
            public int W, H;
            public float[] R, G, B;
            public bool[] K;
            public int Unknown;
        }

        public static Bitmap Inpaint(Bitmap src, Bitmap mask, Action<int> progress)
        {
            if (mask == null) throw new InvalidOperationException("请先用画笔涂抹水印区域");
            int mstride;
            byte[] mb = ReadPixels(mask, out mstride);
            int w = src.Width, h = src.Height;
            int minX = w, minY = h, maxX = -1, maxY = -1, mcount = 0;
            for (int y = 0; y < h; y++)
            {
                int row = y * mstride;
                for (int x = 0; x < w; x++)
                {
                    if (mb[row + x * 4 + 3] > 18)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                        mcount++;
                    }
                }
            }
            if (mcount == 0) throw new InvalidOperationException("还没有涂抹水印区域");

            int margin = Math.Max(28, Math.Min(64, (int)(Math.Sqrt(mcount) * 0.22)));
            Rectangle roi = Rectangle.FromLTRB(Math.Max(0, minX - margin), Math.Max(0, minY - margin), Math.Min(w, maxX + margin + 1), Math.Min(h, maxY + margin + 1));
            int rw = roi.Width, rh = roi.Height;
            int sstride;
            byte[] sb = ReadPixels(src, out sstride);

            Level l0 = new Level();
            l0.W = rw; l0.H = rh;
            l0.R = new float[rw * rh]; l0.G = new float[rw * rh]; l0.B = new float[rw * rh];
            l0.K = new bool[rw * rh];
            int knownCount = 0;
            for (int y = 0; y < rh; y++)
            {
                int srow = (roi.Y + y) * sstride;
                int mrow = (roi.Y + y) * mstride;
                for (int x = 0; x < rw; x++)
                {
                    int i = y * rw + x;
                    int p = srow + (roi.X + x) * 4;
                    bool unknown = mb[mrow + (roi.X + x) * 4 + 3] > 18;
                    l0.K[i] = !unknown;
                    if (unknown) l0.Unknown++;
                    else knownCount++;
                    l0.R[i] = sb[p + 2];
                    l0.G[i] = sb[p + 1];
                    l0.B[i] = sb[p];
                }
            }
            // 先尝试无缝纹理填充：从附近复制最匹配的背景纹理，按泊松融合匹配边界颜色
            if (progress != null) progress(3);
            bool filledOk = SeamlessFill(l0, mb, mstride, sb, sstride, roi.X, roi.Y, progress);
            if (!filledOk)
            {
                // 回退：多尺度扩散补全（水印紧贴图片边缘等供体不足的情况）
                BuildPyramidAndDiffuse(l0, progress);
            }

            byte[] roiBuf = new byte[rw * 4 * rh];
            for (int y = 0; y < rh; y++)
            {
                for (int x = 0; x < rw; x++)
                {
                    int i = y * rw + x;
                    int q = (y * rw + x) * 4;
                    roiBuf[q] = ClampByte(l0.B[i]);
                    roiBuf[q + 1] = ClampByte(l0.G[i]);
                    roiBuf[q + 2] = ClampByte(l0.R[i]);
                    roiBuf[q + 3] = 255;
                }
            }
            Bitmap roiBmp = FromPixels(roiBuf, rw, rh, rw * 4);
            Bitmap result = new Bitmap(src);
            using (Graphics g = Graphics.FromImage(result))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                using (ImageAttributes ia = new ImageAttributes())
                {
                    ia.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(roiBmp, new Rectangle(roi.X, roi.Y, rw, rh), 0, 0, rw, rh, GraphicsUnit.Pixel, ia);
                }
            }
            roiBmp.Dispose();
            if (progress != null) progress(100);
            return result;
        }

        static float EstimateGrain(Level l)
        {
            int w = l.W, h = l.H;
            double sum = 0; int cnt = 0;
            int step = Math.Max(1, Math.Min(w, h) / 60);
            for (int y = 1; y < h - 1; y += step)
            {
                for (int x = 1; x < w - 1; x += step)
                {
                    int i = y * w + x;
                    if (!l.K[i]) continue;
                    int c = 0; float ar = 0, ag = 0, ab = 0;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int j = (y + dy) * w + (x + dx);
                            if (!l.K[j]) continue;
                            ar += l.R[j]; ag += l.G[j]; ab += l.B[j]; c++;
                        }
                    }
                    if (c < 6) continue;
                    ar /= c; ag /= c; ab /= c;
                    sum += Math.Abs(l.R[i] - ar) + Math.Abs(l.G[i] - ag) + Math.Abs(l.B[i] - ab);
                    cnt++;
                }
            }
            if (cnt == 0) return 0;
            float a = (float)(sum / cnt / 3.0);
            if (a > 2.4f) a = 2.4f;
            return a;
        }

        static void BuildPyramidAndDiffuse(Level l0, Action<int> progress)
        {
            System.Collections.Generic.List<Level> levels = new System.Collections.Generic.List<Level>();
            levels.Add(l0);
            while (levels.Count < 9)
            {
                Level prev = levels[levels.Count - 1];
                if (prev.Unknown == 0) break;
                if (prev.W <= 8 && prev.H <= 8) break;
                int cw = (prev.W + 1) / 2, ch = (prev.H + 1) / 2;
                Level c = new Level();
                c.W = cw; c.H = ch;
                c.R = new float[cw * ch]; c.G = new float[cw * ch]; c.B = new float[cw * ch];
                c.K = new bool[cw * ch];
                for (int cy = 0; cy < ch; cy++)
                {
                    for (int cx = 0; cx < cw; cx++)
                    {
                        int ci = cy * cw + cx;
                        bool all = true;
                        float sr = 0, sg = 0, sb2 = 0;
                        int cnt = 0;
                        for (int dy = 0; dy < 2; dy++)
                        {
                            int y = cy * 2 + dy;
                            if (y >= prev.H) continue;
                            for (int dx = 0; dx < 2; dx++)
                            {
                                int x = cx * 2 + dx;
                                if (x >= prev.W) continue;
                                int pi = y * prev.W + x;
                                if (!prev.K[pi]) all = false;
                                else { sr += prev.R[pi]; sg += prev.G[pi]; sb2 += prev.B[pi]; cnt++; }
                            }
                        }
                        if (all && cnt > 0)
                        {
                            c.K[ci] = true;
                            c.R[ci] = sr / cnt; c.G[ci] = sg / cnt; c.B[ci] = sb2 / cnt;
                        }
                        else
                        {
                            c.K[ci] = false;
                            c.Unknown++;
                        }
                    }
                }
                levels.Add(c);
                if (c.Unknown == 0) break;
            }
            Level coarsest = levels[levels.Count - 1];
            FillUnknown(coarsest, 140, progress == null ? null : (Action<int>)delegate(int p) { progress(5 + p * 15 / 100); });
            for (int li = levels.Count - 2; li >= 0; li--)
            {
                Level cur = levels[li];
                Level co = levels[li + 1];
                for (int y = 0; y < cur.H; y++)
                {
                    for (int x = 0; x < cur.W; x++)
                    {
                        int i = y * cur.W + x;
                        if (cur.K[i]) continue;
                        double fx = (x + 0.5) * 0.5 - 0.5;
                        double fy = (y + 0.5) * 0.5 - 0.5;
                        if (fx < 0) fx = 0; else if (fx > co.W - 1) fx = co.W - 1;
                        if (fy < 0) fy = 0; else if (fy > co.H - 1) fy = co.H - 1;
                        int x0 = (int)Math.Floor(fx), y0 = (int)Math.Floor(fy);
                        int x1 = Math.Min(co.W - 1, x0 + 1), y1 = Math.Min(co.H - 1, y0 + 1);
                        float tx = (float)(fx - x0), ty = (float)(fy - y0);
                        int i00 = y0 * co.W + x0, i01 = y0 * co.W + x1, i10 = y1 * co.W + x0, i11 = y1 * co.W + x1;
                        float w00 = (1 - tx) * (1 - ty), w01 = tx * (1 - ty), w10 = (1 - tx) * ty, w11 = tx * ty;
                        cur.R[i] = co.R[i00] * w00 + co.R[i01] * w01 + co.R[i10] * w10 + co.R[i11] * w11;
                        cur.G[i] = co.G[i00] * w00 + co.G[i01] * w01 + co.G[i10] * w10 + co.G[i11] * w11;
                        cur.B[i] = co.B[i00] * w00 + co.B[i01] * w01 + co.B[i10] * w10 + co.B[i11] * w11;
                    }
                }
                int basePct = 20 + (levels.Count - 1 - li) * 65 / Math.Max(1, levels.Count - 1);
                int span = Math.Max(1, 65 / Math.Max(1, levels.Count - 1));
                FillUnknown(cur, 28, progress == null ? null : (Action<int>)delegate(int p) { progress(basePct + p * span / 100); });
            }
            float amp = EstimateGrain(l0);
            if (amp > 0.2f)
            {
                Random rnd = new Random(20261230);
                for (int i = 0; i < l0.R.Length; i++)
                {
                    if (l0.K[i]) continue;
                    l0.R[i] += ((float)rnd.NextDouble() - 0.5f) * 2f * amp;
                    l0.G[i] += ((float)rnd.NextDouble() - 0.5f) * 2f * amp;
                    l0.B[i] += ((float)rnd.NextDouble() - 0.5f) * 2f * amp;
                }
            }
        }

        class Donor
        {
            public int Mode; // 0 translate, 1 mirror-top, 2 mirror-bottom, 3 mirror-left, 4 mirror-right
            public int DX, DY, C;
        }

        static void MapDonor(Donor d, int x, int y, out int sx, out int sy)
        {
            if (d.Mode == 0) { sx = x + d.DX; sy = y + d.DY; }
            else if (d.Mode == 1) { sx = x; sy = 2 * d.C - y; }
            else if (d.Mode == 2) { sx = x; sy = 2 * d.C - y; }
            else if (d.Mode == 3) { sx = 2 * d.C - x; sy = y; }
            else { sx = 2 * d.C - x; sy = y; }
        }

        static bool IsMaskedAt(byte[] mb, int mstride, int x, int y)
        {
            return mb[y * mstride + x * 4 + 3] > 18;
        }

        /// <summary>从水印周围寻找最相似的背景纹理，通过泊松融合无缝补全。</summary>
        static bool SeamlessFill(Level l, byte[] mb, int mstride, byte[] sb, int sstride, int roiX, int roiY, Action<int> progress)
        {
            int W = l.W, H = l.H;
            int minX = W, minY = H, maxX = -1, maxY = -1;
            for (int y = 0; y < H; y++)
            {
                int row = y * W;
                for (int x = 0; x < W; x++)
                {
                    if (!l.K[row + x])
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }
            if (maxX < 0) return false;
            int gMinX = roiX + minX, gMaxX = roiX + maxX, gMinY = roiY + minY, gMaxY = roiY + maxY;
            // 原图尺寸
            int imgW = 0, imgH = 0;
            // 通过 mask 的 stride 无法得知宽度，从 ROI 映射边界尝试；改由外层传入
            // 这里用反射/传参不方便，改用 mask 位数估算：由 mb 每行有效像素数 = mstride/4
            imgW = mstride / 4;
            // 高度需要外层传入，改用扫描 sb 长度
            imgH = sb.Length / sstride;
            int bw = gMaxX - gMinX + 1, bh = gMaxY - gMinY + 1;

            System.Collections.Generic.List<Donor> donors = new System.Collections.Generic.List<Donor>();
            int gap = 6;
            donors.Add(new Donor { Mode = 0, DX = 0, DY = -(bh + gap) });
            donors.Add(new Donor { Mode = 0, DX = 0, DY = bh + gap });
            donors.Add(new Donor { Mode = 0, DX = -(bw + gap), DY = 0 });
            donors.Add(new Donor { Mode = 0, DX = bw + gap, DY = 0 });
            int mg = 3;
            donors.Add(new Donor { Mode = 1, C = gMinY - mg });
            donors.Add(new Donor { Mode = 2, C = gMaxY + mg });
            donors.Add(new Donor { Mode = 3, C = gMinX - mg });
            donors.Add(new Donor { Mode = 4, C = gMaxX + mg });

            int[] unknownIdx = new int[l.Unknown];
            int uc = 0;
            for (int y = minY; y <= maxY; y++)
            {
                int row = y * W;
                for (int x = minX; x <= maxX; x++)
                {
                    int i = row + x;
                    if (!l.K[i]) unknownIdx[uc++] = i;
                }
            }

            // 水印边缘外侧 2 像素的参考环，用于挑选最匹配的供体
            bool[] ringMark = new bool[W * H];
            int[] ring = new int[W * H];
            int ringCount = 0;
            for (int k = 0; k < uc; k++)
            {
                int i = unknownIdx[k];
                int x = i % W, y = i / W;
                for (int dy = -2; dy <= 2; dy++)
                {
                    int ny = y + dy;
                    if (ny < 0 || ny >= H) continue;
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        int nx = x + dx;
                        if (nx < 0 || nx >= W) continue;
                        int ni = ny * W + nx;
                        if (l.K[ni] && !ringMark[ni]) { ringMark[ni] = true; ring[ringCount++] = ni; }
                    }
                }
            }

            Donor bestDonor = null;
            double bestScore = double.MaxValue;
            foreach (Donor d in donors)
            {
                bool valid = true;
                // 检查水印像素及其四邻域映射后都在原图内且不是水印
                for (int k = 0; k < uc && valid; k++)
                {
                    int i = unknownIdx[k];
                    int x = roiX + i % W, y = roiY + i / W;
                    int sx, sy;
                    MapDonor(d, x, y, out sx, out sy);
                    if (sx < 1 || sy < 1 || sx >= imgW - 1 || sy >= imgH - 1 || IsMaskedAt(mb, mstride, sx, sy)) { valid = false; break; }
                    int[] nx = { sx - 1, sx + 1, sx, sx };
                    int[] ny = { sy, sy, sy - 1, sy + 1 };
                    for (int q = 0; q < 4; q++)
                    {
                        if (IsMaskedAt(mb, mstride, nx[q], ny[q])) { valid = false; break; }
                    }
                }
                if (!valid) continue;
                double score = 0; int cnt = 0;
                for (int k = 0; k < ringCount; k++)
                {
                    int i = ring[k];
                    int x = roiX + i % W, y = roiY + i / W;
                    int sx, sy;
                    MapDonor(d, x, y, out sx, out sy);
                    if (sx < 0 || sy < 0 || sx >= imgW || sy >= imgH) continue;
                    if (IsMaskedAt(mb, mstride, sx, sy)) { score += 60000; cnt++; continue; }
                    int sp = sy * sstride + sx * 4;
                    int db = sb[sp] - (int)l.B[i];
                    int dg = sb[sp + 1] - (int)l.G[i];
                    int dr = sb[sp + 2] - (int)l.R[i];
                    score += db * db + dg * dg + dr * dr;
                    cnt++;
                }
                if (cnt > 0) score /= cnt;
                if (score < bestScore) { bestScore = score; bestDonor = d; }
            }
            if (bestDonor == null) return false;

            // 生成供体颜色场
            float[] dR = new float[W * H];
            float[] dG = new float[W * H];
            float[] dB = new float[W * H];
            for (int y = 0; y < H; y++)
            {
                int gx0 = roiX, gy = roiY + y;
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    int sx, sy;
                    MapDonor(bestDonor, gx0 + x, gy, out sx, out sy);
                    if (sx < 0 || sy < 0 || sx >= imgW || sy >= imgH) continue;
                    int sp = sy * sstride + sx * 4;
                    dB[i] = sb[sp];
                    dG[i] = sb[sp + 1];
                    dR[i] = sb[sp + 2];
                }
            }
            // 初始化：未知像素直接用供体颜色
            for (int k = 0; k < uc; k++)
            {
                int i = unknownIdx[k];
                l.R[i] = dR[i]; l.G[i] = dG[i]; l.B[i] = dB[i];
            }

            // 红黑/逐点 SOR 求解泊松方程：保留供体梯度，边界颜色自动融合
            int maxDim = Math.Max(bw, bh);
            int iters = Math.Min(800, Math.Max(180, (int)(maxDim * 0.9)));
            float omega = 1.88f;
            if (progress != null) progress(8);
            for (int it = 0; it < iters; it++)
            {
                float maxDelta = 0;
                for (int k = 0; k < uc; k++)
                {
                    int i = unknownIdx[k];
                    int x = i % W, y = i / W;
                    int n, s, e, w;
                    if (x > 0) w = i - 1; else w = i;
                    if (x < W - 1) e = i + 1; else e = i;
                    if (y > 0) n = i - W; else n = i;
                    if (y < H - 1) s = i + W; else s = i;

                    float sumB = l.B[w] + l.B[e] + l.B[n] + l.B[s];
                    float lapB = 4f * dB[i] - dB[w] - dB[e] - dB[n] - dB[s];
                    float nb = (sumB + lapB) * 0.25f;
                    float delta = (nb - l.B[i]) * omega;
                    l.B[i] += delta;

                    float sumG = l.G[w] + l.G[e] + l.G[n] + l.G[s];
                    float lapG = 4f * dG[i] - dG[w] - dG[e] - dG[n] - dG[s];
                    float ng = (sumG + lapG) * 0.25f;
                    float dg = (ng - l.G[i]) * omega;
                    l.G[i] += dg;

                    float sumR = l.R[w] + l.R[e] + l.R[n] + l.R[s];
                    float lapR = 4f * dR[i] - dR[w] - dR[e] - dR[n] - dR[s];
                    float nr = (sumR + lapR) * 0.25f;
                    float dr = (nr - l.R[i]) * omega;
                    l.R[i] += dr;

                    float ad = Math.Abs(delta) + Math.Abs(dg) + Math.Abs(dr);
                    if (ad > maxDelta) maxDelta = ad;
                }
                if (progress != null && (it % 20 == 0 || it == iters - 1))
                    progress(8 + (it + 1) * 86 / iters);
                if (maxDelta < 0.08f && it > 40) break;
            }
            return true;
        }
        static void FillUnknown(Level l, int iterations, Action<int> progress)
        {
            int w = l.W, h = l.H;
            int n = w * h;
            double sr = 0, sg = 0, sb = 0; int cnt = 0;
            for (int i = 0; i < n; i++)
            {
                if (l.K[i]) { sr += l.R[i]; sg += l.G[i]; sb += l.B[i]; cnt++; }
            }
            float ar = cnt > 0 ? (float)(sr / cnt) : 128f;
            float ag = cnt > 0 ? (float)(sg / cnt) : 128f;
            float ab = cnt > 0 ? (float)(sb / cnt) : 128f;
            for (int i = 0; i < n; i++)
            {
                if (!l.K[i]) { l.R[i] = ar; l.G[i] = ag; l.B[i] = ab; }
            }
            if (l.Unknown == 0)
            {
                if (progress != null) progress(100);
                return;
            }
            for (int it = 0; it < iterations; it++)
            {
                for (int y = 0; y < h; y++)
                {
                    int row = y * w;
                    for (int x = 0; x < w; x++)
                    {
                        int i = row + x;
                        if (l.K[i]) continue;
                        float r = 0, g = 0, b = 0, ws = 0;
                        if (x > 0) { int j = i - 1; float wt = 1f; r += l.R[j] * wt; g += l.G[j] * wt; b += l.B[j] * wt; ws += wt; }
                        if (x < w - 1) { int j = i + 1; float wt = 1f; r += l.R[j] * wt; g += l.G[j] * wt; b += l.B[j] * wt; ws += wt; }
                        if (y > 0) { int j = i - w; float wt = 1f; r += l.R[j] * wt; g += l.G[j] * wt; b += l.B[j] * wt; ws += wt; }
                        if (y < h - 1) { int j = i + w; float wt = 1f; r += l.R[j] * wt; g += l.G[j] * wt; b += l.B[j] * wt; ws += wt; }
                        if (x > 0 && y > 0) { int j = i - w - 1; float wt = 0.55f; r += l.R[j] * wt; g += l.G[j] * wt; b += l.B[j] * wt; ws += wt; }
                        if (x < w - 1 && y > 0) { int j = i - w + 1; float wt = 0.55f; r += l.R[j] * wt; g += l.G[j] * wt; b += l.B[j] * wt; ws += wt; }
                        if (x > 0 && y < h - 1) { int j = i + w - 1; float wt = 0.55f; r += l.R[j] * wt; g += l.G[j] * wt; b += l.B[j] * wt; ws += wt; }
                        if (x < w - 1 && y < h - 1) { int j = i + w + 1; float wt = 0.55f; r += l.R[j] * wt; g += l.G[j] * wt; b += l.B[j] * wt; ws += wt; }
                        if (ws > 0) { l.R[i] = r / ws; l.G[i] = g / ws; l.B[i] = b / ws; }
                    }
                }
                if (progress != null && ((it & 3) == 0 || it == iterations - 1))
                    progress((it + 1) * 100 / iterations);
            }
        }
    }
}
