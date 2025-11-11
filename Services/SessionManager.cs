using System;
using System.Windows;
using System.Windows.Threading;

namespace PhotoboothApp
{
    public static class SessionManager
    {
        private static DispatcherTimer? _sessionTimer;
        private static TimeSpan _remainingTime;

        public static event Action<TimeSpan>? TimerTick;
        public static event Action? TimerExpired; // ✅ NEW: Event when timer reaches 00:00

        // Properti publik untuk mendapatkan waktu tersisa saat ini
        public static TimeSpan RemainingTime => _remainingTime;

        /// <summary>
        /// Mengembalikan waktu tersisa saat ini pada timer sesi.
        /// </summary>
        public static TimeSpan GetRemainingTime()
        {
            return _remainingTime;
        }

        public static void StartSessionTimer()
        {
            if (_sessionTimer != null && _sessionTimer.IsEnabled)
            {
                return;
            }

            _remainingTime = TimeSpan.FromMinutes(5); // Atur durasi sesi di sini

            _sessionTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };

            _sessionTimer.Tick += OnTimerTick;
            _sessionTimer.Start();

            // Panggil tick pertama kali agar UI langsung update
            TimerTick?.Invoke(_remainingTime);
        }

        public static void StopSessionTimer()
        {
            _sessionTimer?.Stop();
            _sessionTimer = null;
            Console.WriteLine("⏹️ Session timer stopped");
        }

        public static void ResetSessionTimer()
        {
            StopSessionTimer();
            _remainingTime = TimeSpan.Zero;
            Console.WriteLine("🔄 Session timer reset");
        }

        private static void OnTimerTick(object? sender, EventArgs e)
        {
            if (_remainingTime > TimeSpan.Zero)
            {
                _remainingTime = _remainingTime.Subtract(TimeSpan.FromSeconds(1));
                TimerTick?.Invoke(_remainingTime);
            }
            else
            {
                // Timer reached 00:00
                _sessionTimer?.Stop();
                Console.WriteLine("⏰ Session timer expired - navigating to Idle");

                // Trigger expiration event
                TimerExpired?.Invoke();
            }
        }
    }
}
