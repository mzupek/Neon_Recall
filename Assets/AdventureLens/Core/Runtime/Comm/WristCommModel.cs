using System.Collections.Generic;
using AdventureLens.Core.Content;

namespace AdventureLens.Core.Comm
{
    public sealed class WristCommPadView
    {
        public int Index;
        public bool Unlocked;
        /// <summary>The locked shard's colour when its shard is locked, else the pad's own colour (hex).</summary>
        public string Color;
        public string ShardId;
        public bool ShardLocked;
        /// <summary>The locked shard's symbol (visualAssets id), or null.</summary>
        public string SymbolAssetId;
    }

    public sealed class WristCommPowerView
    {
        public string Id;
        public string Name;
        public string Behavior;
        public string IconAssetId;
        public bool Available;
        public int Charges;
        public int Cap;
    }

    /// <summary>
    /// SW9: what the Wrist Comm HUD face shows, from the session's CommState: unlocked pads (up to max),
    /// locked shard symbols and colours, and available powers with charges. Bound to the themeSlot keyed
    /// wrist_comm_hud (else named "Wrist Comm HUD"). Hearts stay on the shared life HUD: this model has
    /// no life of its own. Not visible without a slot or without settings.commBoard (today's export).
    /// </summary>
    public sealed class WristCommModel
    {
        public const string ThemeSlotKey = "wrist_comm_hud";
        public const string ThemeSlotName = "Wrist Comm HUD";

        public ThemeSlotRecord Slot;
        public bool Visible;
        public int MaxPads;
        public readonly List<WristCommPadView> Pads = new List<WristCommPadView>();
        public readonly List<WristCommPowerView> Powers = new List<WristCommPowerView>();

        public int UnlockedPadCount
        {
            get
            {
                int n = 0;
                foreach (var p in Pads) if (p.Unlocked) n++;
                return n;
            }
        }

        public static ThemeSlotRecord FindSlot(ContentDatabase db)
        {
            if (db?.themeSlots == null) return null;
            foreach (var t in db.themeSlots) if (t != null && t.key == ThemeSlotKey) return t;
            foreach (var t in db.themeSlots) if (t != null && t.name == ThemeSlotName) return t;
            return null;
        }

        public static WristCommModel Build(CommState comm)
        {
            var m = new WristCommModel();
            if (comm == null) return m;
            var db = comm.Database;
            m.Slot = FindSlot(db);
            m.Visible = m.Slot != null && comm.HasBoardData;
            m.MaxPads = comm.MaxPadCount;
            for (int i = 1; i <= m.MaxPads; i++)
            {
                var pad = comm.Board?.FindPad(i);
                var shard = db?.FindShardOnPad(i);
                var view = new WristCommPadView
                {
                    Index = i,
                    Unlocked = comm.IsPadUnlocked(i),
                    Color = pad?.color,
                    ShardId = shard?.id
                };
                if (shard != null && comm.IsShardLocked(shard.id))
                {
                    view.ShardLocked = true;
                    if (!string.IsNullOrEmpty(shard.color)) view.Color = shard.color;
                    view.SymbolAssetId = string.IsNullOrEmpty(shard.symbolAssetId) ? null : shard.symbolAssetId;
                }

                m.Pads.Add(view);
            }

            foreach (var p in comm.Powers)
            {
                if (p == null) continue;
                m.Powers.Add(new WristCommPowerView
                {
                    Id = p.id,
                    Name = p.name,
                    Behavior = p.behavior,
                    IconAssetId = p.iconAssetId,
                    Available = comm.IsPowerAvailable(p.id),
                    Charges = comm.PowerCharges(p.id),
                    Cap = comm.PowerCap(p.id)
                });
            }

            return m;
        }
    }
}
