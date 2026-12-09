using System;

/// <summary>Engine-independent Sprint 1 run rules, testable outside Unity.</summary>
public sealed class SurvivalRun
{
    public enum Phase { Playing, ChoosingUpgrade, GameOver }
    public enum Upgrade { Speed, Tank }
    public const int StartingHealth = 3;
    public const float DefaultRoundDuration = 30f;
    private const float InvulnerabilityDuration = 0.65f;
    private readonly float baseSpeed;
    private readonly float roundDuration;
    private float invulnerabilityLeft;

    public Phase State { get; private set; }
    public int Round { get; private set; }
    public int Health { get; private set; }
    public int MaxHealth { get; private set; }
    public int SpeedChoices { get; private set; }
    public int TankChoices { get; private set; }
    public float TimeLeft { get; private set; }
    // Clamp only at zero so repeated Tank choices cannot reverse movement.
    public float Speed => Math.Max(0f, baseSpeed * (1f + 0.25f * SpeedChoices - 0.10f * TankChoices));

    public SurvivalRun(float baseSpeed, float roundDuration = DefaultRoundDuration)
    {
        if (baseSpeed <= 0f || roundDuration <= 0f) throw new ArgumentOutOfRangeException();
        this.baseSpeed = baseSpeed;
        this.roundDuration = roundDuration;
        Round = 1;
        Health = MaxHealth = StartingHealth;
        TimeLeft = roundDuration;
        State = Phase.Playing;
    }

    /// <summary>Advance only while playing. Returns true once when a round finishes.</summary>
    public bool Tick(float elapsed)
    {
        if (State != Phase.Playing || elapsed <= 0f) return false;
        invulnerabilityLeft = Math.Max(0f, invulnerabilityLeft - elapsed);
        TimeLeft = Math.Max(0f, TimeLeft - elapsed);
        // Tolerate tiny floating-point residue at the exact 30-second boundary.
        if (TimeLeft > 0.0001f) return false;
        TimeLeft = 0f;
        State = Phase.ChoosingUpgrade;
        return true;
    }

    /// <summary>A hit is consumed only when playing and not invulnerable.</summary>
    public bool Hit()
    {
        if (State != Phase.Playing || invulnerabilityLeft > 0f) return false;
        Health = Math.Max(0, Health - 1);
        invulnerabilityLeft = InvulnerabilityDuration;
        if (Health == 0) State = Phase.GameOver;
        return true;
    }

    /// <summary>Choose once per intermission; the next 30-second round begins.</summary>
    public bool Choose(Upgrade choice)
    {
        if (State != Phase.ChoosingUpgrade) return false;
        switch (choice)
        {
            case Upgrade.Speed: SpeedChoices++; break;
            case Upgrade.Tank: TankChoices++; MaxHealth++; Health++; break;
            default: return false;
        }
        Round++;
        TimeLeft = roundDuration;
        State = Phase.Playing;
        return true;
    }
}
