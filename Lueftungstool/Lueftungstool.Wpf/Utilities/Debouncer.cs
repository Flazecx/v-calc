using System;
using System.Windows.Threading;

namespace Lueftungstool.Wpf.Utilities
{
    public sealed class Debouncer
    {
        private readonly DispatcherTimer _timer;
        private Action? _action;

        public Debouncer(TimeSpan delay, Dispatcher dispatcher)
        {
            _timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher)
            {
                Interval = delay
            };
            _timer.Tick += (_, _) =>
            {
                _timer.Stop();
                _action?.Invoke();
            };
        }

        public void Debounce(Action action)
        {
            _action = action;
            _timer.Stop();
            _timer.Start();
        }

        public void Cancel()
        {
            _timer.Stop();
            _action = null;
        }
    }
}
