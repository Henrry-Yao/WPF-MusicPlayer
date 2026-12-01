using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Melody.Models
{
    public class LyricLine
    {
        public double Seconds { get; private set; }
        public string Text { get; private set; }
        public LyricLine(double seconds, string text) { Seconds = seconds; Text = text; }
    }

    // LRC: [分钟:秒.小数]歌词；支持一行多个时间标签和全局 offset（毫秒）。
    public static class LrcLyrics
    {
        private static readonly Regex TimeTag = new Regex(@"\G\s*\[(\d{1,4}):(\d{1,2})(?:[.:](\d{1,3}))?\]");
        private static readonly Regex OffsetTag = new Regex(@"(?im)^\s*\[offset\s*:\s*([+-]?\d{1,9})\s*\]");

        public static List<LyricLine> Read(string path)
        {
            if (new FileInfo(path).Length > 1024 * 1024) throw new InvalidDataException("LRC 文件超过 1 MB。");
            byte[] bytes = File.ReadAllBytes(path);
            string text;
            // StreamReader 识别 UTF-8/UTF-16 BOM；无 BOM 的非 UTF-8 文件尝试 GB18030。
            try
            {
                using (var reader = new StreamReader(new MemoryStream(bytes), new UTF8Encoding(false, true), true))
                    text = reader.ReadToEnd();
            }
            catch (DecoderFallbackException) { text = Encoding.GetEncoding(54936).GetString(bytes); }
            return Parse(text);
        }

        public static List<LyricLine> Parse(string text)
        {
            double offset = 0;
            Match offsetMatch = OffsetTag.Match(text);
            if (offsetMatch.Success) offset = double.Parse(offsetMatch.Groups[1].Value, CultureInfo.InvariantCulture) / 1000.0;
            var result = new List<LyricLine>();
            foreach (string raw in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string line = raw.TrimStart('\uFEFF');
                var times = new List<double>();
                int end = 0;
                foreach (Match m in TimeTag.Matches(line))
                {
                    end = m.Index + m.Length;
                    int minutes = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                    int seconds = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                    if (seconds >= 60) continue;
                    string fraction = m.Groups[3].Value;
                    double subsecond = fraction.Length == 0 ? 0 : int.Parse(fraction, CultureInfo.InvariantCulture) / Math.Pow(10, fraction.Length);
                    times.Add(Math.Max(0, minutes * 60 + seconds + subsecond + offset));
                }
                string words = line.Substring(end).Trim();
                foreach (double time in times) result.Add(new LyricLine(time, words));
                if (result.Count > 5000) throw new InvalidDataException("歌词时间标签超过 5000 条。");
            }
            // 同时间的双语歌词合并显示；空歌词保留为间奏提示。
            return result.GroupBy(x => x.Seconds).OrderBy(g => g.Key)
                .Select(g => new LyricLine(g.Key, string.Join("\n", g.Select(x => x.Text).Where(x => x.Length > 0).Distinct())))
                .ToList();
        }

        public static int FindCurrent(IList<LyricLine> lines, double seconds)
        {
            int low = 0, high = lines.Count - 1, result = -1;
            while (low <= high)
            {
                int mid = low + (high - low) / 2;
                if (lines[mid].Seconds <= seconds) { result = mid; low = mid + 1; }
                else high = mid - 1;
            }
            return result;
        }
    }
}
