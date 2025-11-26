using PhotoboothApp.Extensions;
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
            
            this.LogInfo("TimerAttentionView created");
        }

        private void TimerAttentionView_Loaded(object sender, RoutedEventArgs e)
        {
            this.LogInfo("⏰ TimerAttentionView loading...");
            this.LogSessionEvent("PageLoaded", "TimerAttentionView");

            try
            {
                SessionManager.TimerTick += OnSessionTimerTick;
                this.LogInfo("✅ Subscribed to timer tick events");

                SessionManager.StartSessionTimer();
                this.LogInfo("✅ Session timer started (5 minutes)");
                this.LogSessionEvent("SessionTimerStarted", "5 minute countdown");
            }
            catch (Exception ex)
            {
                this.LogError("Failed to initialize timer", ex);
            }
        }

        private async void NextButton_Click(object sender, RoutedEventArgs e)
        {
            this.LogUserAction("ButtonClicked", "NextButton");
            this.LogInfo("User proceeding to frame selection");

            NextButton.IsEnabled = false;
            this.LogInfo("Next button disabled");

            ShowLoadingOverlay();

            // ✅ Small delay to allow UI to update and show the overlay
            await Task.Delay(100);

            try
            {
                this.LogInfo("⏳ Navigating to SelectFrameView...");
                
                if (this.NavigationService != null)
                {
                    this.NavigationService.Navigate(new SelectFrameView());
                    this.LogInfo("✅ Navigation to SelectFrameView completed");
                }
                else
                {
                    this.LogWarning("NavigationService is null");
                    throw new InvalidOperationException("NavigationService is not available");
                }
            }
            catch (Exception ex)
            {
                this.LogError("Failed to navigate to SelectFrameView", ex);
                HideLoadingOverlay();
                NextButton.IsEnabled = true;
                this.LogInfo("Next button re-enabled after error");
                
                MessageBox.Show($"Failed to load frame selection: {ex.Message}",
                            "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void TimerAttentionView_Unloaded(object sender, RoutedEventArgs e)
        {
            this.LogInfo("TimerAttentionView unloading...");

            try
            {
                SessionManager.TimerTick -= OnSessionTimerTick;
                this.LogInfo("✅ Unsubscribed from timer events");
            }
            catch (Exception ex)
            {
                this.LogError("Error during unload", ex);
            }
        }

        private void OnSessionTimerTick(TimeSpan remainingTime)
        {
            try
            {
                // Format the time as MM:SS
                string timeString = remainingTime.ToString(@"mm\:ss");

                // Update the text on the screen
                IndonesianTimerText.Text = timeString;
                EnglishTimerText.Text = timeString;

                // Log every 30 seconds to avoid log spam
                if (remainingTime.TotalSeconds % 30 == 0)
                {
                    this.LogInfo($"⏱️ Timer: {timeString} remaining");
                }
            }
            catch (Exception ex)
            {
                this.LogError("Error updating timer display", ex);
            }
        }

        private void ShowLoadingOverlay()
        {
            try
            {
                if (LoadingOverlay != null)
                {
                    LoadingOverlay.Visibility = Visibility.Visible;
                    this.LogInfo("🔄 Loading overlay shown");
                }
            }
            catch (Exception ex)
            {
                this.LogError("Error showing loading overlay", ex);
            }
        }

        private void HideLoadingOverlay()
        {
            try
            {
                if (LoadingOverlay != null)
                {
                    LoadingOverlay.Visibility = Visibility.Collapsed;
                    this.LogInfo("✅ Loading overlay hidden");
                }
            }
            catch (Exception ex)
            {
                this.LogError("Error hiding loading overlay", ex);
            }
        }
    }
}