using System;

namespace BattlePets
{
    // Time is supplied by the UI timer. Combat time accelerates while real-world input
    // deadlines and idle intervals remain independent of the selected animation speed.
    internal sealed class Duel
    {
        public enum Phase { Ready, Greeting, Volley, Knockout, Draw }

        public const double ReleaseTime = .50;
        public const double ImpactTime = .92;
        private const double TurnDuration = 1.55;
        private readonly Random dice;
        private readonly Action<int, int> hit;
        private readonly Action newRound;
        private readonly Func<int, int?> hp;
        private readonly Action<int> sound;
        private int turns, taps;
        private bool landed;
        private double charge, nextDuel, nextGreeting;

        public Duel(Random random, Action<int, int> applyHit, Action reset,
                    Func<int, int?> getPercent, Action<int> play)
        {
            dice = random;
            hit = applyHit;
            newRound = reset;
            hp = getPercent;
            sound = play;
            Schedule();
        }

        public Phase State { get; private set; }
        public int Attacker { get; private set; }
        public double Age { get; private set; }
        public double Time { get; private set; }
        public bool Paused { get; set; }
        public double Boost { get { return 1 + taps * .5; } }

        private void Schedule()
        {
            State = Phase.Ready;
            Age = 0;
            taps = 0;
            nextDuel = dice.Next(90, 181);
            nextGreeting = dice.Next(25, 46);
        }

        private void Launch(int side)
        {
            newRound();
            State = Phase.Volley;
            turns = 1;
            Attacker = side < 0 ? dice.Next(2) : side;
            Age = 0;
            landed = false;
        }

        public void Tap(int side)
        {
            if (Paused || State == Phase.Draw || State == Phase.Knockout) return;
            if (State != Phase.Volley) Launch(side);
            taps = Math.Min(taps + 1, 4);
            charge = 3;
        }

        public void Advance(double delta, double speed, bool autoBattle)
        {
            if (Paused) return;
            if ((charge -= delta) <= 0) taps = 0;
            Time += delta;
            Age += State == Phase.Volley ? delta * speed * Boost : delta;
            if (State == Phase.Ready)
            {
                if (autoBattle && (nextDuel -= delta) <= 0) Launch(-1);
                else if ((nextGreeting -= delta) <= 0)
                {
                    State = Phase.Greeting;
                    Age = 0;
                }
                return;
            }
            if (State == Phase.Greeting)
            {
                if (Age >= 3.6)
                {
                    State = Phase.Ready;
                    nextGreeting = dice.Next(25, 46);
                    Age = 0;
                }
                return;
            }
            if (State == Phase.Volley)
            {
                if (!landed && Age >= ImpactTime)
                {
                    landed = true;
                    hit(1 - Attacker, dice.Next(18, 36));
                    sound(Attacker);
                }
                bool defeated = landed && hp(1 - Attacker) == 0;
                if (defeated && Age >= ImpactTime + .36)
                {
                    State = Phase.Knockout;
                    Age = 0;
                    taps = 0;
                }
                else if (Age >= TurnDuration)
                {
                    Age -= TurnDuration;
                    if (turns >= 5)
                    {
                        State = Phase.Draw;
                        Age = 0;
                        taps = 0;
                    }
                    else
                    {
                        Attacker = 1 - Attacker;
                        landed = false;
                        turns++;
                    }
                }
                return;
            }
            if (Age >= (State == Phase.Knockout ? 3.4 : 1.6)) Schedule();
        }
    }
}
