using RimWorld;
using Verse;

namespace TwitchColonists
{
    public class SpawnOptions
    {
        public int count = 5;
        public string nick = "";      // base that identifies the name for numbering
        public string fullNick;       // optional longer name the nickname is built from (as much as fits); default: nick
        public bool numbered = true;
        public bool selfTend;
        public HostilityResponseMode? hostilityResponse; // null = leave the game's default
        public ColorDef favoriteColor; // null = leave the generated favorite color and apparel colors
        public PawnKindDef gearKind;   // null = keep the generated colonist gear; see ProgressionGear
        public bool gearWeapons;       // with gearKind: also generate a weapon
        public bool dropPods;          // arrive by drop pod near the center instead of appearing scattered
        public bool anyXenotype;       // random xenotype per colonist instead of only baseliners (mod setting)
        public const int MaxDropPods = 50; // larger batches always appear directly: that many pods is too slow and crowded

        public bool UseDropPods => dropPods && count <= MaxDropPods;

        public bool HasNick => !nick.NullOrEmpty();
    }
}
