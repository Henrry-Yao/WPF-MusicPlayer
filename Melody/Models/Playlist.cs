using System.Collections.Generic;

namespace Melody.Models
{
    public class Playlist
    {
        public string Name { get; set; }
        public List<Song> Songs { get; private set; } = new List<Song>();
        public Playlist(string name) { Name = name; }
    }
}
