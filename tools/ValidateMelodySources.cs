using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class MelodySourceValidator
{
    public static void Check(string path)
    {
        using (var bitmap = new Bitmap(path))
        {
            if (bitmap.Width != bitmap.Height || bitmap.Width < 24 || bitmap.Width > 2048)
                throw new Exception("Expected square PNG (24..2048px): " + path);
            bool ink = false, transparency = false;
            var bits = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                var bytes = new byte[Math.Abs(bits.Stride) * bitmap.Height];
                var pointer = bits.Stride < 0 ? IntPtr.Add(bits.Scan0, bits.Stride * (bitmap.Height - 1)) : bits.Scan0;
                Marshal.Copy(pointer, bytes, 0, bytes.Length);
                for (var y = 0; y < bitmap.Height; y++) for (var x = 0; x < bitmap.Width; x++)
                {
                    int i = y * Math.Abs(bits.Stride) + x * 4;
                    if (bytes[i + 3] < 255) transparency = true;
                    if (bytes[i + 3] == 0) continue;
                    ink = true;
                    if (bytes[i] != 255 || bytes[i + 1] != 255 || bytes[i + 2] != 255)
                        throw new Exception("Non-white artwork: " + path);
                }
            }
            finally { bitmap.UnlockBits(bits); }
            if (!ink || !transparency) throw new Exception("Expected white artwork on transparent background: " + path);
        }
    }
}
