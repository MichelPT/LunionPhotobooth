using PhotoboothApp.Views.Idle;
using System.Windows;
using System.Windows.Input; // Diperlukan untuk Mouse dan Cursors

namespace PhotoboothApp
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            this.Loaded += MainWindow_Loaded;
            
            // ✅ Subscribe to timer expiration event
            SessionManager.TimerExpired += OnSessionTimerExpired;
         }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            // TODO: Sembunyikan kursor mouse untuk pengalaman layar sentuh
            //Mouse.OverrideCursor = Cursors.None;

            // Mulai aplikasi dengan menampilkan halaman pertama
            MainFrame.Navigate(new IdleView());
        }

        private void OnSessionTimerExpired()
        {
            // Timer reached 00:00 - navigate back to IdleView
            Dispatcher.Invoke(() =>
             {
                Console.WriteLine("⏰ Session expired - resetting to IdleView");
                
                // Reset session timer
                SessionManager.ResetSessionTimer();
                
                // Navigate to IdleView
                MainFrame.Navigate(new IdleView());
                
                // Show message to user
                MessageBox.Show("Your session has expired. Please start a new session.",
                "Session Expired", MessageBoxButton.OK, MessageBoxImage.Information);
             });
        }

        protected override void OnClosed(EventArgs e)
        {
            // Unsubscribe from timer event
            SessionManager.TimerExpired -= OnSessionTimerExpired;
            base.OnClosed(e);
        }
    }
}
