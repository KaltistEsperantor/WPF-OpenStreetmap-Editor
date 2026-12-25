using WPF_OpenStreetmap_Editor.Services;

namespace WPF_OpenStreetmap_Editor.Tests.Services;

public sealed class SeasonalAnimationFieldTests {
    [Fact]
    public void Configure_None_LeavesNoParticles() {
        var field = new SeasonalAnimationField(new Random(7));

        field.Configure(800, 600, SeasonalEventKind.None);

        Assert.Empty(field.Particles);
    }

    [Fact]
    public void Configure_EmptySize_LeavesNoParticles() {
        var field = new SeasonalAnimationField(new Random(7));

        field.Configure(0, 600, SeasonalEventKind.Christmas);

        Assert.Empty(field.Particles);
    }

    [Fact]
    public void Configure_Christmas_CreatesBoundedParticles() {
        var field = new SeasonalAnimationField(new Random(7));

        field.Configure(800, 600, SeasonalEventKind.Christmas);

        Assert.InRange(field.Particles.Count, 8, 32);
        Assert.All(field.Particles, particle => {
            Assert.InRange(particle.X, 0, 800);
            Assert.InRange(particle.Y, 0, 600);
            Assert.InRange(particle.Size, 8, 15);
            Assert.InRange(particle.FallSpeed, 35, 70);
            Assert.NotEqual(SeasonalParticleKind.Lantern, particle.Kind);
        });
    }

    [Fact]
    public void Configure_ChineseNewYear_UsesOnlyChineseNewYearParticles() {
        var field = new SeasonalAnimationField(new Random(11));

        field.Configure(800, 600, SeasonalEventKind.ChineseNewYear);

        Assert.NotEmpty(field.Particles);
        Assert.All(field.Particles, particle => Assert.True(
            particle.Kind is SeasonalParticleKind.Blessing or SeasonalParticleKind.Lantern));
        Assert.Contains(field.Particles, particle => particle.Kind == SeasonalParticleKind.Blessing);
    }

    [Fact]
    public void Configure_ChineseNewYear_BlessingParticlesCoverAllFontVariants() {
        var field = new SeasonalAnimationField(new Random(11));

        field.Configure(800, 600, SeasonalEventKind.ChineseNewYear);

        var blessingParticles = field.Particles
            .Where(particle => particle.Kind == SeasonalParticleKind.Blessing)
            .ToList();
        Assert.True(blessingParticles.Count >= 4);
        Assert.Equal(4, blessingParticles.Select(particle => particle.Variant % 4).Distinct().Count());
    }

    [Fact]
    public void Configure_EventChange_RecreatesParticlesForNewEvent() {
        var field = new SeasonalAnimationField(new Random(5));
        field.Configure(800, 600, SeasonalEventKind.Christmas);
        var previous = field.Particles[0];

        field.Configure(800, 600, SeasonalEventKind.ChineseNewYear);

        Assert.NotSame(previous, field.Particles[0]);
        Assert.All(field.Particles, particle => Assert.NotEqual(SeasonalParticleKind.Snowflake, particle.Kind));
    }

    [Fact]
    public void Advance_MovesParticlesWithSpeedAndDrift() {
        var field = new SeasonalAnimationField(new Random(3));
        field.Configure(800, 600, SeasonalEventKind.Christmas);
        var particle = field.Particles[0];
        particle.X = 400;
        particle.Y = 100;
        particle.FallSpeed = 50;
        particle.Drift = 4;

        field.Advance(1);

        Assert.Equal(150, particle.Y, 3);
        Assert.Equal(404, particle.X, 3);
    }

    [Fact]
    public void Advance_PastBottom_RespawnsAboveTop() {
        var field = new SeasonalAnimationField(new Random(3));
        field.Configure(800, 600, SeasonalEventKind.Christmas);
        var particle = field.Particles[0];
        particle.X = 400;
        particle.Y = 640;

        field.Advance(0.1);

        Assert.True(particle.Y < 0);
    }

    [Fact]
    public void Advance_NoneOrInvalidElapsed_DoesNothing() {
        var field = new SeasonalAnimationField(new Random(3));
        field.Configure(800, 600, SeasonalEventKind.Christmas);
        var particle = field.Particles[0];
        particle.X = 400;
        particle.Y = 100;

        field.Advance(0);
        field.Advance(double.NaN);

        Assert.Equal(400, particle.X);
        Assert.Equal(100, particle.Y);
    }
}
