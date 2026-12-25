namespace WPF_OpenStreetmap_Editor.Services;

public enum SeasonalParticleKind {
    Star,
    Snowflake,
    Blessing,
    Lantern
}

public sealed class SeasonalParticle {
    internal SeasonalParticle(double x, double y, double size, double fallSpeed, double drift, double phase, SeasonalParticleKind kind) {
        X = x;
        Y = y;
        Size = size;
        FallSpeed = fallSpeed;
        Drift = drift;
        Phase = phase;
        Kind = kind;
    }

    public int Variant { get; internal set; }

    public double X { get; internal set; }
    public double Y { get; internal set; }
    public double Size { get; internal set; }
    public double FallSpeed { get; internal set; }
    public double Drift { get; internal set; }
    public double Phase { get; internal set; }
    public SeasonalParticleKind Kind { get; internal set; }
}

public sealed class SeasonalAnimationField {
    private const double MaxParticleSize = 15;
    private const double MinFallSpeed = 35;
    private const double MaxFallSpeed = 70;
    private const double MaxDrift = 8;

    private readonly List<SeasonalParticle> _particles = [];
    private readonly Random _random;
    private int _nextBlessingVariant;

    public SeasonalAnimationField(Random? random = null) {
        _random = random ?? new Random();
    }

    public SeasonalEventKind EventKind { get; private set; }
    public double Width { get; private set; }
    public double Height { get; private set; }
    public IReadOnlyList<SeasonalParticle> Particles => _particles;

    public void Configure(double width, double height, SeasonalEventKind eventKind) {
        width = Math.Max(0, width);
        height = Math.Max(0, height);
        if (eventKind != EventKind) {
            EventKind = eventKind;
            _particles.Clear();
            _nextBlessingVariant = 0;
        }

        Width = width;
        Height = height;
        if (eventKind == SeasonalEventKind.None || width <= 0 || height <= 0) {
            _particles.Clear();
            return;
        }

        var targetCount = Math.Clamp((int)(width / 40), 8, 32);
        while (_particles.Count > targetCount) {
            _particles.RemoveAt(_particles.Count - 1);
        }

        foreach (var particle in _particles) {
            if (particle.X > width || particle.Y > height) {
                Respawn(particle, startAboveTop: true);
            }
        }

        while (_particles.Count < targetCount) {
            var particle = new SeasonalParticle(0, 0, 0, 0, 0, 0, SeasonalParticleKind.Star);
            Respawn(particle, startAboveTop: false);
            _particles.Add(particle);
        }
    }

    public void Advance(double elapsedSeconds) {
        if (EventKind == SeasonalEventKind.None || elapsedSeconds <= 0 || !double.IsFinite(elapsedSeconds)) {
            return;
        }

        foreach (var particle in _particles) {
            particle.Y += particle.FallSpeed * elapsedSeconds;
            particle.X += particle.Drift * elapsedSeconds;
            particle.Phase += elapsedSeconds;
            if (particle.Y > Height + MaxParticleSize * 2 ||
                particle.X < -MaxParticleSize * 2 ||
                particle.X > Width + MaxParticleSize * 2) {
                Respawn(particle, startAboveTop: true);
            }
        }
    }

    private void Respawn(SeasonalParticle particle, bool startAboveTop) {
        particle.Size = 8 + _random.NextDouble() * (MaxParticleSize - 8);
        particle.FallSpeed = MinFallSpeed + _random.NextDouble() * (MaxFallSpeed - MinFallSpeed);
        particle.Drift = (_random.NextDouble() - 0.5) * 2 * MaxDrift;
        particle.Phase = _random.NextDouble() * Math.PI * 2;
        particle.Kind = ResolveKind();
        if (particle.Kind == SeasonalParticleKind.Blessing) {
            particle.Variant = _nextBlessingVariant++;
        }
        particle.X = _random.NextDouble() * Width;
        particle.Y = startAboveTop
            ? -particle.Size
            : _random.NextDouble() * Height;
    }

    private SeasonalParticleKind ResolveKind() {
        if (_random.Next(5) != 0) {
            return EventKind == SeasonalEventKind.ChineseNewYear
                ? SeasonalParticleKind.Blessing
                : SeasonalParticleKind.Star;
        }

        return EventKind == SeasonalEventKind.Christmas
            ? SeasonalParticleKind.Snowflake
            : SeasonalParticleKind.Lantern;
    }
}
