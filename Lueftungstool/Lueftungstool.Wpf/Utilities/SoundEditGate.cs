using System.Threading;

namespace Lueftungstool.Wpf.Utilities
{
    public static class SoundEditGate
    {
        private static int _depth;
        public static bool IsEditing => _depth > 0;

        public static void Enter() => Interlocked.Increment(ref _depth);
        public static void Exit()
        {
            if (Interlocked.Decrement(ref _depth) < 0)
                Interlocked.Exchange(ref _depth, 0);
        }
    }
}
