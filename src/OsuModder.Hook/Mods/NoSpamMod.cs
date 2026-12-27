namespace OsuModder.Hook.Mods
{
    public sealed class NoSpamMod : IOsuMod
    {
        public string Id => "no-spam";
        public string DisplayName => "no-spam";
        public string Description => "empty click misses\nnearest visible note";
        public bool Locked => false;
        public bool Enabled { get; set; }
    }
}
