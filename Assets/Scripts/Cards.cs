using System;
using System.Collections.Generic;

/// <summary>One line on a card, e.g. "+50% health". Good lines are drawn green, bad lines red.</summary>
public readonly struct CardLine
{
    public readonly string Text;
    public readonly bool Good;
    public CardLine(string text, bool good) { Text = text; Good = good; }
}

/// <summary>An ability card. The description lines and the effect are generated together so they cannot disagree.</summary>
public sealed class Card
{
    public readonly string Name;
    public readonly CardLine[] Lines;
    private readonly Action<PlayerStats> effect;

    public Card(string name, CardLine[] lines, Action<PlayerStats> effect)
    {
        Name = name;
        Lines = lines;
        this.effect = effect;
    }

    public void Apply(PlayerStats stats) { effect(stats); }
}

/// <summary>Fluent helper used by <see cref="CardLibrary"/>; each call adds one effect and one description line.</summary>
public sealed class CardBuilder
{
    private readonly string name;
    private readonly List<CardLine> lines = new List<CardLine>();
    private readonly List<Action<PlayerStats>> effects = new List<Action<PlayerStats>>();

    public CardBuilder(string name) { this.name = name; }

    private CardBuilder Add(Action<PlayerStats> effect, string text, bool good)
    {
        effects.Add(effect);
        lines.Add(new CardLine(text, good));
        return this;
    }

    private static string Percent(float delta, string label)
    {
        int percent = (int)Math.Round(Math.Abs(delta) * 100f);
        return (delta >= 0f ? "+" : "-") + percent + "% " + label;
    }

    public CardBuilder Health(float d) => Add(s => s.HealthMult += d, Percent(d, "health"), d >= 0f);
    public CardBuilder Size(float d) => Add(s => s.SizeMult += d, Percent(d, "size"), d >= 0f);
    public CardBuilder Speed(float d) => Add(s => s.MoveSpeedMult += d, Percent(d, "move speed"), d >= 0f);
    public CardBuilder Jump(float d) => Add(s => s.JumpMult += d, Percent(d, "jump power"), d >= 0f);
    /// <summary>Lower gravity is good for the player.</summary>
    public CardBuilder Gravity(float d) => Add(s => s.GravityMult += d, Percent(d, "gravity"), d <= 0f);
    public CardBuilder FireRate(float d) => Add(s => s.FireRateMult += d, Percent(d, "fire rate"), d >= 0f);
    public CardBuilder BulletSpeed(float d) => Add(s => s.BulletSpeedMult += d, Percent(d, "bullet speed"), d >= 0f);
    public CardBuilder Damage(float d) => Add(s => s.BulletDamageMult += d, Percent(d, "bullet damage"), d >= 0f);
    public CardBuilder BulletSize(float d) => Add(s => s.BulletSizeMult += d, Percent(d, "bullet size"), d >= 0f);
    public CardBuilder Bullets(int n) => Add(s => s.ExtraBullets += n, "+" + n + (n == 1 ? " extra bullet per shot" : " extra bullets per shot"), true);
    public CardBuilder Bounces(int n) => Add(s => s.Bounces += n, "+" + n + " surface bounces", true);
    public CardBuilder Ammo(int n) => Add(s => s.AmmoBonus += n, (n >= 0 ? "+" : "-") + Math.Abs(n) + " ammo", n >= 0);
    public CardBuilder Pierce(int n) => Add(s => s.Pierce += n, "+" + n + " pierce (passes through a target)", true);
    public CardBuilder AirJumps(int n) => Add(s => s.AirJumps += n, "+" + n + " mid-air jump", true);
    public CardBuilder Homing(float degreesPerSecond) => Add(s => s.HomingDegreesPerSecond += degreesPerSecond, "Bullets curve toward enemies", true);
    public CardBuilder Lifesteal(float fraction) => Add(s => s.Lifesteal += fraction, "Heal " + (int)Math.Round(fraction * 100f) + "% of damage dealt", true);
    public CardBuilder Regen(float perSecond) => Add(s => s.RegenPerSecond += perSecond, "+" + perSecond.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " health per second", true);
    public CardBuilder LastStand() => Add(s => s.LastStand = true, "Once per round, survive a lethal hit at 25% health", true);

    public Card Build()
    {
        Action<PlayerStats>[] all = effects.ToArray();
        return new Card(name, lines.ToArray(), s => { foreach (Action<PlayerStats> e in all) e(s); });
    }
}

/// <summary>Every card in the game and the random two-card offer.</summary>
public static class CardLibrary
{
    public static readonly IReadOnlyList<Card> All = new List<Card>
    {
        new CardBuilder("BIG").Health(0.5f).Size(0.4f).Speed(-0.2f).Build(),
        new CardBuilder("TINY").Size(-0.3f).Speed(0.2f).Health(-0.2f).Build(),
        new CardBuilder("SPEEDSTER").Speed(0.3f).Build(),
        new CardBuilder("MOON BOOTS").Jump(0.25f).Gravity(-0.25f).Build(),
        new CardBuilder("SPRINGS").Jump(0.35f).Health(-0.1f).Build(),
        new CardBuilder("WINGS").AirJumps(1).Damage(-0.1f).Build(),
        new CardBuilder("TANK").Health(0.5f).Speed(-0.1f).FireRate(-0.1f).Build(),
        new CardBuilder("JUGGERNAUT").Health(0.3f).Size(0.3f).Damage(0.2f).Speed(-0.25f).Build(),
        new CardBuilder("GLASS CANNON").Damage(0.75f).Health(-0.35f).Build(),
        new CardBuilder("SNIPER").BulletSpeed(0.8f).Damage(0.3f).FireRate(-0.3f).Build(),
        new CardBuilder("VELOCITY").BulletSpeed(0.5f).Build(),
        new CardBuilder("RAPID FIRE").FireRate(0.4f).Damage(-0.15f).Build(),
        new CardBuilder("HEAVY SLUGS").BulletSize(0.6f).Damage(0.2f).BulletSpeed(-0.15f).Build(),
        new CardBuilder("MICRO ROUNDS").BulletSize(-0.4f).BulletSpeed(0.35f).FireRate(0.25f).Build(),
        new CardBuilder("SHOTGUN").Bullets(2).Damage(-0.4f).FireRate(-0.2f).Build(),
        new CardBuilder("TWIN SHOT").Bullets(1).Damage(-0.25f).Build(),
        new CardBuilder("RICOCHET").Bounces(2).BulletSpeed(-0.1f).Build(),
        new CardBuilder("PIERCER").Pierce(1).Damage(-0.2f).Build(),
        new CardBuilder("HEAT SEEKER").Homing(90f).Damage(-0.1f).BulletSpeed(-0.1f).Build(),
        new CardBuilder("VAMPIRE").Lifesteal(0.3f).Health(-0.1f).Build(),
        new CardBuilder("REGEN").Regen(2.5f).Build(),
        new CardBuilder("LAST STAND").LastStand().Build(),
        new CardBuilder("AMMO CRATE").Ammo(8).Build(),
        new CardBuilder("HOARDER").Ammo(12).FireRate(-0.2f).Speed(-0.1f).Build(),
    };

    /// <summary>Two different random cards.</summary>
    public static Card[] DrawTwo(Random rng)
    {
        int first = rng.Next(All.Count);
        int second = rng.Next(All.Count - 1);
        if (second >= first) second++;
        return new[] { All[first], All[second] };
    }
}
