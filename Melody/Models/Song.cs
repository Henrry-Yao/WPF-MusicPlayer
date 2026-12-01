using System;
using System.IO;
using System.Linq;

namespace Melody.Models
{
    // 音乐库只记录文件路径和信息，不复制音频，也不修改原文件。
    public class Song
    {
        public string FilePath { get; private set; }
        public string Title { get; private set; }
        public string Artist { get; private set; }
        public string Album { get; private set; }
        public string DurationText { get; private set; }
        public bool IsFavorite { get; set; }
        public string FavoriteText { get { return IsFavorite ? "♥" : ""; } }
        public DateTime LastPlayedUtc { get; set; }
        public string Format { get { return Path.GetExtension(FilePath).TrimStart('.').ToUpperInvariant(); } }
        public string Folder { get { return Path.GetDirectoryName(FilePath); } }

        public Song(string filePath)
        {
            FilePath = filePath;
            Title = Path.GetFileNameWithoutExtension(filePath);
            Artist = "未知歌手";
            Album = "未知专辑";
            DurationText = "--:--";
            try
            {
                using (var audio = TagLib.File.Create(filePath))
                {
                    if (!string.IsNullOrWhiteSpace(audio.Tag.Title)) Title = audio.Tag.Title;
                    string artists = string.Join(" / ", audio.Tag.Performers.Where(x => !string.IsNullOrWhiteSpace(x)));
                    if (!string.IsNullOrWhiteSpace(artists)) Artist = artists;
                    if (!string.IsNullOrWhiteSpace(audio.Tag.Album)) Album = audio.Tag.Album;
                    TimeSpan d = audio.Properties.Duration;
                    if (d.TotalSeconds > 0) DurationText = string.Format("{0:00}:{1:00}", (int)d.TotalMinutes, d.Seconds);
                }
            }
            catch (Exception) { /* 无标签、文件缺失或解析失败：仍可尝试播放。 */ }
        }
    }
}
