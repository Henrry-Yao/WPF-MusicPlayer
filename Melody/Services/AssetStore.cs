using Melody.Models;
using System;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Melody.Services
{
    // 只管理播放器自己的资源副本，不修改音乐和原始素材。
    public sealed class AssetStore
    {
        public string Root { get; private set; }
        public AssetStore(string root) { Root = Path.GetFullPath(root); }

        public string Resolve(string relative)
        {
            if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative)) return null;
            try
            {
                string path = Path.GetFullPath(Path.Combine(Root, relative));
                string assetsRoot = Path.Combine(Root, "Assets") + Path.DirectorySeparatorChar;
                return path.StartsWith(assetsRoot, StringComparison.OrdinalIgnoreCase) && File.Exists(path) ? path : null;
            }
            catch (ArgumentException) { return null; }
            catch (NotSupportedException) { return null; }
            catch (PathTooLongException) { return null; }
        }

        private string NewRelative(Song song, string extension)
        {
            Guid id;
            if (!Guid.TryParse(song.Id, out id)) throw new InvalidDataException("歌曲标识无效。");
            string relative = Path.Combine("Assets", id.ToString("N"), Guid.NewGuid().ToString("N") + extension);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(Root, relative)));
            return relative;
        }

        public string StoreLyrics(Song song, string source)
        {
            if (LrcLyrics.Read(source).Count == 0) throw new InvalidDataException("歌词没有可用的时间标签，原歌词已保留。");
            string relative = NewRelative(song, ".lrc");
            File.Copy(source, Path.Combine(Root, relative), false);
            return relative;
        }

        public string StoreCover(Song song, string source)
        {
            var bitmap = ReadImage(source, 1200);
            string relative = NewRelative(song, ".png");
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream = File.Create(Path.Combine(Root, relative))) encoder.Save(stream);
            return relative;
        }

        public static BitmapSource ReadImage(string source, int width = 900)
        {
            if (new FileInfo(source).Length > 20 * 1024 * 1024) throw new InvalidDataException("封面图片请小于 20 MB。");
            using (var stream = File.OpenRead(source)) return DecodeImage(stream, width);
        }

        private static BitmapSource DecodeImage(Stream stream, int width)
        {
            var image = new BitmapImage();
            image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = width; image.StreamSource = stream; image.EndInit(); image.Freeze();
            if (image.PixelHeight > 12000) throw new InvalidDataException("图片比例过长，请使用专辑封面图片。");
            return image;
        }

        public string GetLyricsPath(Song song)
        {
            string cached = Resolve(song.LyricsAsset);
            if (cached != null) return cached;
            string beside = Path.ChangeExtension(song.FilePath, ".lrc");
            return File.Exists(beside) ? beside : null;
        }

        private BitmapSource CachedCover(Song song)
        {
            try { string path = Resolve(song.CoverAsset); return path == null ? null : ReadImage(path); }
            catch (Exception) { return null; }
        }

        public BitmapSource GetCover(Song song)
        {
            BitmapSource cached = null;
            if (song.CoverIsCustom) { cached = CachedCover(song); if (cached != null) return cached; }
            try
            {
                using (var audio = TagLib.File.Create(song.FilePath))
                {
                    var picture = audio.Tag.Pictures.FirstOrDefault(p => p.Type == TagLib.PictureType.FrontCover) ?? audio.Tag.Pictures.FirstOrDefault();
                    if (picture != null && picture.Data.Count > 0 && picture.Data.Count <= 20 * 1024 * 1024)
                        using (var stream = new MemoryStream(picture.Data.Data)) return DecodeImage(stream, 900);
                }
            }
            catch (Exception) { /* 内嵌封面不可用时继续尝试本地封面。 */ }
            cached = CachedCover(song); if (cached != null) return cached;
            var candidates = new[] { ".jpg", ".jpeg", ".png" }.Select(ext => Path.ChangeExtension(song.FilePath, ext)).Where(File.Exists).ToArray();
            if (candidates.Length == 1) { try { return ReadImage(candidates[0]); } catch (Exception) { } }
            return null;
        }
    }

    public sealed class CoverPalette
    {
        public Color Background { get; private set; }
        public Color Secondary { get; private set; }
        public Color Accent { get; private set; }
        private static Color Mix(Color a, Color b, double amount)
        { return Color.FromRgb((byte)(a.R*(1-amount)+b.R*amount), (byte)(a.G*(1-amount)+b.G*amount), (byte)(a.B*(1-amount)+b.B*amount)); }

        public static CoverPalette FromImage(BitmapSource source)
        {
            Color dominant = Color.FromRgb(73, 144, 130);
            if (source != null)
            {
                try
                {
                    double scale = Math.Min(1, 48.0 / Math.Max(source.PixelWidth, source.PixelHeight));
                    var small = new TransformedBitmap(source, new ScaleTransform(scale, scale));
                    var pixels = new FormatConvertedBitmap(small, PixelFormats.Bgra32, null, 0);
                    byte[] data = new byte[pixels.PixelWidth * pixels.PixelHeight * 4]; pixels.CopyPixels(data, pixels.PixelWidth*4, 0);
                    var weights = new double[4096]; var red = new long[4096]; var green = new long[4096]; var blue = new long[4096]; var counts = new int[4096];
                    for (int i=0; i<data.Length; i+=4)
                    {
                        if (data[i+3]<128) continue;
                        int r=data[i+2],g=data[i+1],b=data[i]; int max=Math.Max(r,Math.Max(g,b)),min=Math.Min(r,Math.Min(g,b));
                        if (max<28 || min>235) continue;
                        int bin=((r>>4)<<8)|((g>>4)<<4)|(b>>4);
                        weights[bin]+=1+(max-min)/128.0;red[bin]+=r;green[bin]+=g;blue[bin]+=b;counts[bin]++;
                    }
                    int best=0;for(int i=1;i<weights.Length;i++) if(weights[i]>weights[best]) best=i;
                    if(counts[best]>0) dominant=Color.FromRgb((byte)(red[best]/counts[best]),(byte)(green[best]/counts[best]),(byte)(blue[best]/counts[best]));
                }
                catch (Exception) { /* 使用默认色，不影响播放。 */ }
            }
            return new CoverPalette { Background=Mix(dominant,Color.FromRgb(7,12,20),0.78), Secondary=Mix(dominant,Color.FromRgb(14,22,34),0.55), Accent=Mix(dominant,Colors.White,0.70) };
        }
    }
}
