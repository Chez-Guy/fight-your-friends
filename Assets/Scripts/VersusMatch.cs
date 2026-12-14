using System;
using System.Collections.Generic;

/// <summary>
/// Engine-independent rules for a local versus match: last player standing wins the round,
/// then every player in turn picks one of two cards before the next round starts.
/// Players are identified by index 0..N-1 (shown as "Player1".."PlayerN").
/// </summary>
public sealed class VersusMatch
{
    public enum Phase { Countdown, Fighting, RoundOver, PickingCards, MatchOver }

    public const float CountdownDuration = 1.5f;
    public const float RoundOverDuration = 2.2f;
    public const int MinPlayers = 1;
    public const int MaxPlayers = 4;

    private readonly Random rng;
    private readonly bool[] alive;
    private readonly PlayerStats[] stats;
    private readonly List<Card>[] picks;
    private float timer;

    public int PlayerCount { get; }
    public int WinsToWinMatch { get; }
    public Phase State { get; private set; }
    public int Round { get; private set; }
    public int AliveCount { get; private set; }
    /// <summary>Round winner's index, or -1 for a draw / round still running.</summary>
    public int RoundWinner { get; private set; }
    /// <summary>True if the last round was ended by running out of ammo instead of by a knockout.</summary>
    public bool RoundEndedOutOfAmmo { get; private set; }
    /// <summary>Match winner's index, or -1 while the match is still going.</summary>
    public int MatchWinner { get; private set; }
    public int CurrentPicker { get; private set; }
    public Card[] Offer { get; private set; }
    public int[] Wins { get; }
    public float PhaseTimeLeft => timer;

    public VersusMatch(int playerCount, int winsToWinMatch = 5, Random random = null)
    {
        if (playerCount < MinPlayers || playerCount > MaxPlayers) throw new ArgumentOutOfRangeException(nameof(playerCount));
        if (winsToWinMatch < 1) throw new ArgumentOutOfRangeException(nameof(winsToWinMatch));
        PlayerCount = playerCount;
        WinsToWinMatch = winsToWinMatch;
        rng = random ?? new Random();
        alive = new bool[playerCount];
        stats = new PlayerStats[playerCount];
        picks = new List<Card>[playerCount];
        Wins = new int[playerCount];
        for (int i = 0; i < playerCount; i++)
        {
            stats[i] = new PlayerStats();
            picks[i] = new List<Card>();
        }
        MatchWinner = -1;
        Round = 0;
        BeginRound();
    }

    public bool IsAlive(int player) => player >= 0 && player < PlayerCount && alive[player];
    public PlayerStats StatsFor(int player) => stats[player];
    public IReadOnlyList<Card> PicksFor(int player) => picks[player];

    private void BeginRound()
    {
        Round++;
        for (int i = 0; i < PlayerCount; i++) alive[i] = true;
        AliveCount = PlayerCount;
        RoundWinner = -1;
        RoundEndedOutOfAmmo = false;
        Offer = null;
        State = Phase.Countdown;
        timer = CountdownDuration;
    }

    /// <summary>Advances the timed phases. Returns true if the phase changed.</summary>
    public bool Tick(float elapsed)
    {
        if (elapsed <= 0f) return false;
        Phase before = State;
        if (State == Phase.Countdown)
        {
            timer -= elapsed;
            if (timer <= 0f) { timer = 0f; State = Phase.Fighting; }
        }
        else if (State == Phase.RoundOver)
        {
            timer -= elapsed;
            if (timer <= 0f)
            {
                timer = 0f;
                if (MatchWinner >= 0) State = Phase.MatchOver;
                else StartPicking();
            }
        }
        return State != before;
    }

    /// <summary>Marks a player as eliminated. The round ends when one player (or nobody) is left.</summary>
    public bool Eliminate(int player)
    {
        if (State != Phase.Fighting || !IsAlive(player)) return false;
        alive[player] = false;
        AliveCount--;
        // A solo practice run only ends when that player dies.
        int survivorsNeeded = PlayerCount > 1 ? 1 : 0;
        if (AliveCount <= survivorsNeeded)
        {
            int winner = -1;
            if (PlayerCount > 1 && AliveCount == 1)
                for (int i = 0; i < PlayerCount; i++)
                    if (alive[i]) winner = i;
            EndRound(winner);
        }
        return true;
    }

    /// <summary>
    /// Ends a round in which every living player has run out of ammo. The living player with the most
    /// health wins; equal health (or a solo practice run) is a draw. <paramref name="health"/> holds one
    /// value per player (any scale, e.g. current health divided by maximum); only living players count.
    /// </summary>
    public bool ResolveOutOfAmmo(IReadOnlyList<float> health)
    {
        if (State != Phase.Fighting) return false;
        if (health == null || health.Count < PlayerCount) throw new ArgumentException("one health value per player is required", nameof(health));
        int winner = -1;
        float best = float.MinValue;
        bool tie = false;
        for (int i = 0; i < PlayerCount; i++)
        {
            if (!alive[i]) continue;
            if (health[i] > best + 0.0001f) { best = health[i]; winner = i; tie = false; }
            else if (Math.Abs(health[i] - best) <= 0.0001f) tie = true;
        }
        if (tie || PlayerCount < 2) winner = -1;
        RoundEndedOutOfAmmo = true;
        EndRound(winner);
        return true;
    }

    private void EndRound(int winner)
    {
        State = Phase.RoundOver;
        timer = RoundOverDuration;
        RoundWinner = winner;
        if (winner >= 0)
        {
            Wins[winner]++;
            if (Wins[winner] >= WinsToWinMatch) MatchWinner = winner;
        }
    }

    private void StartPicking()
    {
        State = Phase.PickingCards;
        CurrentPicker = 0;
        Offer = CardLibrary.DrawTwo(rng);
    }

    /// <summary>The current picker takes card 0 or 1 of the offer. After the last player, the next round begins.</summary>
    public bool Pick(int slot)
    {
        if (State != Phase.PickingCards || Offer == null || slot < 0 || slot >= Offer.Length) return false;
        Card card = Offer[slot];
        picks[CurrentPicker].Add(card);
        card.Apply(stats[CurrentPicker]);
        CurrentPicker++;
        if (CurrentPicker >= PlayerCount) BeginRound();
        else Offer = CardLibrary.DrawTwo(rng);
        return true;
    }
}
