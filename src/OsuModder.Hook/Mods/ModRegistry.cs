using System.Collections.Generic;

namespace OsuModder.Hook.Mods
{
    public sealed class ModRegistry
    {
        private readonly List<IOsuMod> _mods = new List<IOsuMod>();

        public IReadOnlyList<IOsuMod> Mods => _mods;

        public void Register(IOsuMod mod)
        {
            _mods.Add(mod);
        }
    }
}
