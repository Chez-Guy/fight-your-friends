using System;

internal static class Program
{
    private static int checks;
    private static void Check(bool condition, string what)
    {
        checks++;
        if (!condition) throw new Exception("FAILED: " + what);
    }
    private static void Near(float actual, float expected, string what) => Check(Math.Abs(actual - expected) < 0.0001f, what + ": " + actual + " expected " + expected);
    private static void Finish(SurvivalRun r)
    {
        Check(r.Tick(30f), "round should finish");
        Check(r.State == SurvivalRun.Phase.ChoosingUpgrade, "upgrade state");
        Near(r.TimeLeft, 0, "clock stops at zero");
    }
    private static void Main()
    {
        var r = new SurvivalRun(4.5f);
        Check(r.Round == 1 && r.Health == 3 && r.MaxHealth == 3, "initial values");
        Near(r.Speed, 4.5f, "base speed");
        Check(!r.Choose(SurvivalRun.Upgrade.Speed), "cannot choose while playing");
        Check(!r.Tick(29.99f), "not finished early");
        Check(r.Tick(0.01f), "finishes at 30 seconds");
        Check(r.State == SurvivalRun.Phase.ChoosingUpgrade, "choice opens");
        Check(!r.Tick(100f) && r.Round == 1, "timer and round frozen during choice");
        Check(!r.Hit(), "cannot be damaged during choice");
        Check(!r.Choose((SurvivalRun.Upgrade)99), "invalid choice rejected");
        Check(r.Choose(SurvivalRun.Upgrade.Speed), "speed choice accepted");
        Check(r.Round == 2 && r.Health == 3 && r.MaxHealth == 3, "next round after speed");
        Near(r.TimeLeft, 30, "next round timer");
        Near(r.Speed, 5.625f, "speed adds 25% base");
        Check(!r.Choose(SurvivalRun.Upgrade.Tank), "only one choice per round");
        Check(r.Hit() && r.Health == 2, "damage");
        Check(!r.Hit() && r.Health == 2, "invulnerability");
        Finish(r);
        Check(r.Choose(SurvivalRun.Upgrade.Tank), "tank choice accepted");
        Check(r.Round == 3 && r.Health == 3 && r.MaxHealth == 4, "tank adds one current and max, not full heal");
        Near(r.Speed, 5.175f, "mixed speed +25% -10% of base");
        Finish(r); Check(r.Choose(SurvivalRun.Upgrade.Speed), "second speed");
        Near(r.Speed, 6.3f, "repeated speed stacks additively");
        Finish(r); Check(r.Choose(SurvivalRun.Upgrade.Tank), "second tank");
        Near(r.Speed, 5.85f, "repeated tank stacks additively");
        Check(r.Health == 4 && r.MaxHealth == 5 && r.Round == 5, "mixed health stacking and round count");
        while (r.Health > 0)
        {
            r.Tick(0.66f);
            Check(r.Hit(), "hit after invulnerability");
        }
        Check(r.State == SurvivalRun.Phase.GameOver, "zero health is game over");
        Check(!r.Tick(100f) && !r.Choose(SurvivalRun.Upgrade.Speed) && !r.Hit(), "game-over locks run");
        var restarted = new SurvivalRun(4.5f);
        Check(restarted.Round == 1 && restarted.Health == 3 && restarted.MaxHealth == 3 && restarted.SpeedChoices == 0 && restarted.TankChoices == 0, "new run resets state");
        Near(restarted.Speed, 4.5f, "new run resets speed");
        Near(restarted.TimeLeft, 30f, "new run resets timer");
        var tank = new SurvivalRun(4.5f);
        for (int i=0; i<12; i++) { Finish(tank); Check(tank.Choose(SurvivalRun.Upgrade.Tank), "repeated tank"); }
        Near(tank.Speed, 0f, "speed floor prevents reversed controls");
        Check(tank.Health == 15 && tank.MaxHealth == 15, "many tank upgrades stack health");
        Console.WriteLine("PASS: " + checks + " checks on the actual SurvivalRun C# class.");
        VersusChecks.Run();
        MapChecks.Run();
    }
}
