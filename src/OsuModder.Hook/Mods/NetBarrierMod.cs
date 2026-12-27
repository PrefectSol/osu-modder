namespace OsuModder.Hook.Mods
{
    public sealed class NetBarrierMod : IOsuMod
    {
        public string Id => "net-barrier";
        public string DisplayName => "net-barrier";
        public string Description => "blocks osu! network access";
        public bool Locked => true;

        public bool Enabled
        {
            get => true;
            set
            {
            }
        }
    }
}
