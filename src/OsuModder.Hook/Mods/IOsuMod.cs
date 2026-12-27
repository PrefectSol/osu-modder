namespace OsuModder.Hook.Mods
{
    public interface IOsuMod
    {
        string Id { get; }
        string DisplayName { get; }
        string Description { get; }
        bool Enabled { get; set; }
        bool Locked { get; }
    }
}
