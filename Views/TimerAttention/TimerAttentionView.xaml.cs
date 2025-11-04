using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;
using PhotoboothApp.Views.SelectFrame;

namespace PhotoboothApp.Views.TimerAttention
{
    public partial class TimerAttentionView : Page
    {
        public TimerAttentionView()
        {
            InitializeComponent();
            this.Loaded += TimerAttentionView_Loaded;
            this.Unloaded += TimerAttentionView_Unloaded;
        }

        private void TimerAttentionView_Loaded(object sender, RoutedEventArgs e)
        {
            // Subscribe to the global timer's tick event
            SessionManager.TimerTick += OnSessionTimerTick;

            // Start the 5-minute session timer
            SessionManager.StartSessionTimer();

            // ✅ AUTOMATIC NAVIGATION REMOVED FROM HERE
        }

        // ✅ NEW: This method is called when the Next button is clicked
        private void NextButton_Click(object sender, RoutedEventArgs e)
        {
            // Navigate to the SelectFrameView page
            this.NavigationService?.Navigate(new SelectFrameView());
        }

        private void TimerAttentionView_Unloaded(object sender, RoutedEventArgs e)
        {
            // Unsubscribe when leaving the page to prevent memory leaks
            SessionManager.TimerTick -= OnSessionTimerTick;
        }

        private void OnSessionTimerTick(TimeSpan remainingTime)
        {
            // Format the time as MM:SS
            string timeString = remainingTime.ToString(@"mm\:ss");

            // Update the text on the screen
            IndonesianTimerText.Text = timeString;
            EnglishTimerText.Text = timeString;
        }
    }
}