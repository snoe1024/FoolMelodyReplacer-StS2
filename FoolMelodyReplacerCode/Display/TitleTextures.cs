using Godot;

namespace FoolMelodyReplacer.FoolMelodyReplacerCode.Display;

public static class TitleTextures
{
    public const int Border = 2;
    private static readonly Color[] Colors = [new("4D4B40"),new("005C75"),new("6B4B00"),new("550B9E"),new("7E3E15"),new("4F522F"),new("1B6131")];
    public const int StyleCount = 7;
    public static Color ColorForStyle(int style) => Colors[Math.Clamp(style,0,StyleCount-1)];
    public static int MatchStyle(Color color) => Enumerable.Range(0,StyleCount).MinBy(i=>Math.Pow(Colors[i].R-color.R,2)+Math.Pow(Colors[i].G-color.G,2)+Math.Pow(Colors[i].B-color.B,2));
    public static string Path(int melody,int style=0) => RuntimeTextures.Path(melody, MelodyTextureKind.Title,style);

    public static Image Outline(Image source,int style=0)
    {
        var width = source.GetWidth(); var height = source.GetHeight();
        var border = Border * RuntimeTextures.InlineScale;
        var strokeRadius=(int)Math.Round(1.75f*RuntimeTextures.InlineScale);
        var outputWidth = width + 2 * border;
        var outputHeight = height + 2 * border;
        var input = source.GetData();
        var dilation = new byte[outputWidth * outputHeight];
        var queue = new int[width];
        // Exact circular alpha dilation with sliding row maxima: O(radius * pixels),
        // rather than native GetPixel calls for every point in a large disk.
        for (var dy = -strokeRadius; dy <= strokeRadius; dy++)
        {
            var radius = (int)Math.Floor(Math.Sqrt(strokeRadius * strokeRadius - dy * dy));
            for (var y = 0; y < height; y++)
            {
                var head = 0; var tail = 0; var next = 0;
                var row = y * width * 4;
                var outputRow = (y + border + dy) * outputWidth;
                for (var x = 0; x < outputWidth; x++)
                {
                    var right = x - border + radius;
                    while (next <= right && next < width)
                    {
                        var alpha = input[row + next * 4 + 3];
                        while (head < tail && input[row + queue[tail - 1] * 4 + 3] <= alpha) tail--;
                        queue[tail++] = next++;
                    }
                    var left = x - border - radius;
                    while (head < tail && queue[head] < left) head++;
                    if (head < tail)
                        dilation[outputRow + x] = Math.Max(dilation[outputRow + x], input[row + queue[head] * 4 + 3]);
                }
            }
        }
        var coverage=new float[dilation.Length];for(var i=0;i<coverage.Length;i++)coverage[i]=dilation[i]/255f;
        coverage=TextImageEffects.Blur(coverage,outputWidth,outputHeight,0.65f);
        var ink = new byte[outputWidth * outputHeight * 4];
        for (var y = 0; y < outputHeight; y++)
        for (var x = 0; x < outputWidth; x++)
        {
            var sx = x - border; var sy = y - border;
            if(sx>=0&&sy>=0&&sx<width&&sy<height)Array.Copy(input,(sy*width+sx)*4,ink,(y*outputWidth+x)*4,4);
        }
        return TextImageEffects.Composite(ink,outputWidth,outputHeight,coverage,ColorForStyle(style));
    }
}
