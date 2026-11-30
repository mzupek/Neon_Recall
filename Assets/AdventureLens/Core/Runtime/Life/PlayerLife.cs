using System;
using AdventureLens.Core.Meters;

namespace AdventureLens.Core.Life
{
    /// <summary>Hearts on top of a <see cref="SegmentMeter"/>, configured from manifest playerLife.</summary>
    public sealed class PlayerLife : IPlayerLife
    {
        private readonly SegmentMeter _meter;

        public PlayerLifeConfig Config { get; }

        public int Points => _meter.Points;
        public int MaxPoints => _meter.MaxPoints;
        public int PointsPerHeart => _meter.PointsPerSegment;
        public int Hearts => _meter.Segments;
        public int MaxHearts => _meter.MaxSegmentsCap;
        public bool IsDepleted => _meter.IsDepleted;

        public event Action<IPlayerLife> Changed;
        public event Action<IPlayerLife> Depleted;

        public PlayerLife(PlayerLifeConfig config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            var errors = config.Validate();
            if (errors.Count > 0)
                throw new ArgumentException("Invalid playerLife config: " + string.Join(" ", errors), nameof(config));

            Config = config;
            _meter = new SegmentMeter(config.pointsPerHeart, config.startHearts, config.maxHearts);
            _meter.Changed += _ => Changed?.Invoke(this);
            _meter.Depleted += _ => Depleted?.Invoke(this);
        }

        public int Damage(int points) => _meter.Damage(points);

        public void Refill() => _meter.Fill();

        public int RefillPoints(int points) => _meter.Restore(points);

        public int AddHeartContainer(int count = 1, bool fill = true) => _meter.AddSegments(count, fill);

        public HeartState GetHeart(int index)
        {
            switch (_meter.GetSegment(index, Config.halfHearts))
            {
                case SegmentState.Full: return HeartState.Full;
                case SegmentState.Half: return HeartState.Half;
                default: return HeartState.Empty;
            }
        }

        public void OnEncounterStart()
        {
            if (Config.refillOnEncounterStart) Refill();
        }
    }
}
