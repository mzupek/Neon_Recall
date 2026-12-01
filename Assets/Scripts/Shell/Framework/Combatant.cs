using System;
using AdventureLens.Core.Life;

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
        private readonly IPlayerLife _life;
        private readonly int _maxHp;
        private int _hp;

        public string Id { get; }
        public int MaxHp => _life != null ? _life.MaxPoints : _maxHp;
        public int Hp => _life != null ? _life.Points : _hp;
        public int Shield { get; private set; }
        public int Energy { get; private set; }

        public event Action<Combatant, CombatEvent> Changed;

        public Combatant(string id, int maxHp)
        {
            Id = id;
            _maxHp = Math.Max(1, maxHp);
            _hp = _maxHp;
        }

        /// <summary>Hero backed by the shared PlayerLife (Step 3): Hp and MaxHp read the life's points.</summary>
        public Combatant(string id, IPlayerLife life)
        {
            Id = id;
            _life = life ?? throw new ArgumentNullException(nameof(life));
        }

        public void Apply(CombatEvent e)
        {
            if (e == null) return;
            switch (e.Type)
            {
                case CombatEventType.DamageHero:
                case CombatEventType.DamageEnemy:
                    if (_life != null) _life.Damage(Math.Max(0, e.Amount));
                    else _hp = Math.Max(0, _hp - Math.Max(0, e.Amount));
                    break;
                case CombatEventType.HealHero:
                case CombatEventType.HealEnemy:
                    if (_life != null) _life.RefillPoints(Math.Max(0, e.Amount));
                    else _hp = Math.Min(_maxHp, _hp + Math.Max(0, e.Amount));
                    break;
            }

            Changed?.Invoke(this, e);
        }
    }
}
