using System.IO;

namespace Melody.Models
{
    // 歌曲模型：第一版直接使用文件名作为歌曲名称，不读取 ID3 标签。
    public class Song
    {
        public string FilePath { get; private set; }
        public string Title { get { return Path.GetFileNameWithoutExtension(FilePath); } }
        public string Format { get { return Path.GetExtension(FilePath).TrimStart('.').ToUpperInvariant(); } }
        public string Folder { get { return Path.GetDirectoryName(FilePath); } }

        public Song(string filePath)
        {
            FilePath = filePath;
        }
    }
}
