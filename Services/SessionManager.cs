using System;
using System.Windows.Threading;

namespace PhotoboothApp
{
    public static class SessionManager
    {
        private static DispatcherTimer? _sessionTimer;
        private static TimeSpan _remainingTime;

        public static event Action<TimeSpan>? TimerTick;

        // Properti publik untuk mendapatkan waktu tersisa saat ini
        public static TimeSpan RemainingTime => _remainingTime;

        // --- TAMBAHAN BARU: Metode untuk mendapatkan waktu tersisa ---
        /// <summary>
        /// Mengembalikan waktu tersisa saat ini pada timer sesi.
        /// </summary>
        public static TimeSpan GetRemainingTime()
        {
            return _remainingTime;
        }
        // --- AKHIR TAMBAHAN BARU ---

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
        }

        private static void OnTimerTick(object? sender, EventArgs e)
        {
            if (_remainingTime > TimeSpan.Zero)
            {
                _remainingTime = _remainingTime.Subtract(TimeSpan.FromSeconds(1));
            }
            else
            {
                _sessionTimer?.Stop();
                // Opsional: Tambahkan logika jika waktu habis (misal: kembali ke Idle)
            }

            TimerTick?.Invoke(_remainingTime);
        }
    }
}
