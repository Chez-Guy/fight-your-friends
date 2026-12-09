using System;
using System.Collections.Generic;

/// <summary>Engine-independent checks for the v0.7 versus rules, cards and stat limits.</summary>
internal static class VersusChecks
{
    private static int checks;
    private static void Check(bool condition, string what)
    {
        checks++;
        if (!condition) throw new Exception("FAILED: " + what);
    }
    private static void Near(float actual, float expected, string what) =>
        Check(Math.Abs(actual - expected) < 0.001f, what + ": " + actual + " expected " + expected);

    private static Card Find(string name)
    {
        foreach (Card c in CardLibrary.All) if (c.Name == name) return c;
        throw new Exception("missing card " + name);
    }

    private static VersusMatch Fighting(int players, int winsNeeded = 5, int seed = 1)
    {
        var m = new VersusMatch(players, winsNeeded, new Random(seed));
        Check(m.State == VersusMatch.Phase.Countdown && m.Round == 1 && m.AliveCount == players, "starts in countdown, everyone alive");
        Check(!m.Tick(VersusMatch.CountdownDuration - 0.1f) && m.State == VersusMatch.Phase.Countdown, "countdown not finished early");
        Check(m.Tick(0.2f) && m.State == VersusMatch.Phase.Fighting, "countdown ends into fighting");
        return m;
    }

    private static void FinishRoundWithWinner(VersusMatch m, int winner)
    {
        for (int i = 0; i < m.PlayerCount; i++)
            if (i != winner && m.IsAlive(i)) m.Eliminate(i);
    }

    private static void PickAll(VersusMatch m, int slot = 0)
    {
        Check(m.Tick(VersusMatch.RoundOverDuration + 0.01f) && m.State == VersusMatch.Phase.PickingCards, "round over leads to card picking");
        for (int i = 0; i < m.PlayerCount; i++)
        {
            Check(m.State == VersusMatch.Phase.PickingCards && m.CurrentPicker == i, "pickers go one by one in order: Player" + (i + 1));
            Check(m.Offer != null && m.Offer.Length == 2 && m.Offer[0] != m.Offer[1], "two different cards offered");
            Check(m.Pick(slot), "pick accepted");
        }
    }

    public static void Run()
    {
        // ---- rounds: last player standing wins
        var m = Fighting(3);
        Check(!m.Pick(0), "cannot pick while fighting");
        Check(m.Eliminate(2) && m.State == VersusMatch.Phase.Fighting && m.AliveCount == 2, "round continues with two alive");
        Check(!m.Eliminate(2), "cannot eliminate twice");
        Check(m.Eliminate(0) && m.State == VersusMatch.Phase.RoundOver, "last player standing ends the round");
        Check(m.RoundWinner == 1 && m.Wins[1] == 1 && m.Wins[0] == 0 && m.Wins[2] == 0, "Player2 credited with the win");
        Check(!m.Eliminate(1), "no eliminations after round over");
        Check(!m.Tick(1f) && m.State == VersusMatch.Phase.RoundOver, "round-over banner lasts a while");
        PickAll(m);
        Check(m.State == VersusMatch.Phase.Countdown && m.Round == 2 && m.AliveCount == 3 && m.RoundWinner == -1, "next round: everyone alive again");
        for (int i = 0; i < 3; i++) Check(m.PicksFor(i).Count == 1, "each player picked exactly one card");

        // ---- two players: the first death ends the round for the survivor
        m = Fighting(2);
        m.Eliminate(0);
        Check(m.State == VersusMatch.Phase.RoundOver && m.RoundWinner == 1, "two players: one death ends round");
        m = Fighting(2);
        Check(m.Eliminate(1) && m.RoundWinner == 0, "winner is the survivor");
        Check(!m.Eliminate(0) && m.Wins[0] == 1, "a second death in the same instant is ignored (first kill wins the trade)");

        // ---- match end
        m = Fighting(2, winsNeeded: 2);
        FinishRoundWithWinner(m, 0);
        PickAll(m);
        m.Tick(VersusMatch.CountdownDuration + 0.01f);
        Check(m.State == VersusMatch.Phase.Fighting && m.Round == 2, "round 2 fighting");
        FinishRoundWithWinner(m, 0);
        Check(m.MatchWinner == 0 && m.Wins[0] == 2, "first to 2 wins the match");
        Check(m.Tick(VersusMatch.RoundOverDuration + 0.01f) && m.State == VersusMatch.Phase.MatchOver, "match over, no card picking after the final round");
        Check(!m.Pick(0) && !m.Eliminate(1) && !m.Tick(10f), "match over locks everything");

        // ---- solo practice only ends when the player dies
        m = Fighting(1);
        Check(m.State == VersusMatch.Phase.Fighting && m.AliveCount == 1, "solo fighting keeps going");
        m.Eliminate(0);
        Check(m.State == VersusMatch.Phase.RoundOver && m.RoundWinner == -1 && m.Wins[0] == 0, "solo death is a draw, no win");

        // ---- four players pick in order and invalid input is rejected
        m = Fighting(4);
        FinishRoundWithWinner(m, 3);
        Check(m.Tick(VersusMatch.RoundOverDuration + 0.01f), "to picking");
        Check(!m.Pick(2) && !m.Pick(-1), "only slot 0 or 1 is valid");
        Check(m.CurrentPicker == 0, "invalid picks do not advance");
        Check(m.Pick(1) && m.CurrentPicker == 1 && m.State == VersusMatch.Phase.PickingCards, "after Player1 comes Player2");
        Check(m.Pick(0) && m.Pick(0) && m.CurrentPicker == 3, "Player4 is last");
        Check(m.Pick(0) && m.State == VersusMatch.Phase.Countdown, "after the last pick the next round starts");

        bool bad = false;
        try { new VersusMatch(0); } catch (ArgumentOutOfRangeException) { bad = true; }
        Check(bad, "zero players rejected");
        bad = false;
        try { new VersusMatch(5); } catch (ArgumentOutOfRangeException) { bad = true; }
        Check(bad, "more than four players rejected");

        // ---- cards
        Check(CardLibrary.All.Count >= 20, "a bunch of cards: " + CardLibrary.All.Count);
        var names = new HashSet<string>();
        foreach (Card c in CardLibrary.All)
        {
            Check(names.Add(c.Name), "unique card name " + c.Name);
            Check(c.Lines.Length >= 1, "card has description lines " + c.Name);
            var s = new PlayerStats();
            c.Apply(s);
            Check(s.MaxHealth >= 20f && s.FireInterval >= 0.07f && s.BulletDamage >= 2f, "stats sane after " + c.Name);
        }
        var rng = new Random(7);
        for (int i = 0; i < 2000; i++)
        {
            Card[] two = CardLibrary.DrawTwo(rng);
            Check(two.Length == 2 && two[0] != two[1], "DrawTwo gives two different cards");
        }
        var seen = new HashSet<string>();
        for (int i = 0; i < 2000; i++) foreach (Card c in CardLibrary.DrawTwo(rng)) seen.Add(c.Name);
        Check(seen.Count == CardLibrary.All.Count, "every card can be offered");

        // BIG: more health and size, lower speed (the example from the request)
        var big = new PlayerStats();
        Find("BIG").Apply(big);
        Near(big.MaxHealth, 150f, "BIG health");
        Near(big.SizeScale, 1.4f, "BIG size");
        Near(big.MoveSpeedFactor, 0.8f, "BIG speed");
        Check(Find("BIG").Lines.Length == 3 && Find("BIG").Lines[0].Text == "+50% health" && Find("BIG").Lines[0].Good
              && Find("BIG").Lines[2].Text == "-20% move speed" && !Find("BIG").Lines[2].Good, "BIG description matches its effect");

        var sniper = new PlayerStats(); Find("SNIPER").Apply(sniper);
        Near(sniper.BulletSpeed, 14f * 1.8f, "SNIPER bullet speed");
        Near(sniper.BulletDamage, 25f * 1.3f, "SNIPER damage");
        Near(sniper.FireInterval, 0.35f / 0.7f, "SNIPER fire interval");

        var shotgun = new PlayerStats(); Find("SHOTGUN").Apply(shotgun);
        Check(shotgun.BulletsPerShot == 3, "SHOTGUN fires 3");
        Near(shotgun.BulletDamage, 15f, "SHOTGUN pellet damage");

        var heavy = new PlayerStats(); Find("HEAVY SLUGS").Apply(heavy);
        Near(heavy.BulletRadius, 0.11f * 1.6f, "HEAVY SLUGS size");
        var moon = new PlayerStats(); Find("MOON BOOTS").Apply(moon);
        Near(moon.GravityFactor, 0.75f, "MOON BOOTS gravity");
        Check(Find("MOON BOOTS").Lines[1].Good, "lower gravity is shown as good");
        var wings = new PlayerStats(); Find("WINGS").Apply(wings);
        Check(wings.AirJumpCount == 1, "WINGS air jump");
        var rico = new PlayerStats(); Find("RICOCHET").Apply(rico);
        Check(rico.BounceCount == 2, "RICOCHET bounces");
        var vamp = new PlayerStats(); Find("VAMPIRE").Apply(vamp);
        Near(vamp.LifestealFraction, 0.3f, "VAMPIRE lifesteal");
        var last = new PlayerStats(); Find("LAST STAND").Apply(last);
        Check(last.LastStand, "LAST STAND flag");

        // stacking and safety limits
        var stack = new PlayerStats();
        for (int i = 0; i < 40; i++) { Find("TINY").Apply(stack); Find("GLASS CANNON").Apply(stack); Find("SNIPER").Apply(stack); Find("TANK").Apply(stack); Find("MICRO ROUNDS").Apply(stack); Find("SHOTGUN").Apply(stack); }
        Check(stack.SizeScale >= 0.5f && stack.MoveSpeedFactor >= 0.35f && stack.MaxHealth >= 20f, "player limits hold");
        Check(stack.FireInterval >= 0.07f && stack.BulletSpeed <= 40f && stack.BulletSpeed >= 5f, "gun limits hold");
        Check(stack.BulletRadius >= 0.05f && stack.BulletRadius <= 0.6f && stack.BulletDamage >= 2f, "bullet limits hold");
        var grow = new PlayerStats();
        for (int i = 0; i < 40; i++) { Find("BIG").Apply(grow); Find("HEAVY SLUGS").Apply(grow); Find("MOON BOOTS").Apply(grow); Find("SPRINGS").Apply(grow); }
        Check(grow.SizeScale <= 2.2f && grow.BulletRadius <= 0.6f && grow.JumpFactor <= 2f && grow.GravityFactor >= 0.3f, "upper limits hold");

        // each player's stats are independent
        m = Fighting(2);
        FinishRoundWithWinner(m, 1);
        m.Tick(VersusMatch.RoundOverDuration + 0.01f);
        Card firstOffer = m.Offer[1];
        m.Pick(1);
        Check(m.PicksFor(0).Count == 1 && m.PicksFor(0)[0] == firstOffer && m.PicksFor(1).Count == 0, "pick recorded only for Player1");
        var untouched = new PlayerStats();
        firstOffer.Apply(untouched);
        Near(m.StatsFor(0).MaxHealth, untouched.MaxHealth, "Player1 stats changed by the card");
        Near(m.StatsFor(1).MaxHealth, 100f, "Player2 stats untouched");

        Console.WriteLine("PASS: " + checks + " checks on VersusMatch, CardLibrary and PlayerStats.");
        // Set PRINT_CARDS=1 to list every card as markdown (used for the README).
        if (Environment.GetEnvironmentVariable("PRINT_CARDS") == "1")
            foreach (Card c in CardLibrary.All)
            {
                var parts = new List<string>();
                foreach (CardLine l in c.Lines) parts.Add(l.Text.TrimStart('+', ' ') == l.Text ? l.Text : l.Text);
                Console.WriteLine("- **" + c.Name + "**: " + string.Join("; ", parts));
            }
    }
}
