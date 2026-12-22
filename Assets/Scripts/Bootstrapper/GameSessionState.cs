using System;
using System.Collections.Generic;

namespace Bootstrapper
{
    public enum GameMode { None, OpenWorld, Training }

    public sealed class RunState
    {
        public GameMode Mode { get; }
        public int Hp { get; set; }
        public List<int> UpgradeIds { get; } = new List<int>();

        public RunState(GameMode mode, int hp)
        {
            Mode = mode;
            Hp = hp;
        }
    }

    // Session-only state: never serialized, loaded from disk or resumed after a restart.
    public sealed class GameSessionState
    {
        public int StartingHp { get; }
        public RunState Current { get; private set; }

        public GameSessionState(int startingHp)
        {
            if (startingHp <= 0) throw new ArgumentOutOfRangeException(nameof(startingHp));
            StartingHp = startingHp;
            End();
        }

        public void StartOpenWorld()
        {
            End();
            Current = new RunState(GameMode.OpenWorld, StartingHp);
        }

        public void StartTraining()
        {
            End();
            Current = new RunState(GameMode.Training, StartingHp);
        }

        public void End()
        {
            Current = new RunState(GameMode.None, StartingHp);
        }
    }
}
