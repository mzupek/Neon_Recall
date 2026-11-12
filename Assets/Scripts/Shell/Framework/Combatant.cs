using System;

namespace NeonRecall.Shell.Framework
{
    public enum CombatEventType
    {
        DamageHero,
        DamageEnemy,
        HealHero,
        HealEnemy,
        UnlockLock,
        Status
    }

    public sealed class CombatEvent
    {
        public CombatEventType Type;
        public int Amount;
        public string StatusId;
    }

    /// <summary>Data-defined combatant. Gate Drone win ignores enemy HP (locks win).</summary>
    public sealed class Combatant
    {
        public string Id { get; }
        public int MaxHp { get; private set; }
        public int Hp { get; private set; }
        public int Shield { get; private set; }
        public int Energy { get; private set; }

        public event Action<Combatant, CombatEvent> Changed;

        public Combatant(string id, int maxHp)
        {
            Id = id;
            MaxHp = Math.Max(1, maxHp);
            Hp = MaxHp;
        }

        public void Apply(CombatEvent e)
        {
            if (e == null) return;
            switch (e.Type)
            {
                case CombatEventType.DamageHero:
                case CombatEventType.DamageEnemy:
                    Hp = Math.Max(0, Hp - Math.Max(0, e.Amount));
                    break;
                case CombatEventType.HealHero:
                case CombatEventType.HealEnemy:
                    Hp = Math.Min(MaxHp, Hp + Math.Max(0, e.Amount));
                    break;
            }

            Changed?.Invoke(this, e);
        }
    }
}
