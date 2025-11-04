// DownloadFramesWindow.xaml.cs
using PhotoboothApp.Services;
using System;
using System.Windows;
using System.Windows.Controls;

namespace PhotoboothApp.Windows
{
    public partial class DownloadFramesWindow : Window
    {
        private readonly FrameService _frameService;
        private bool _isDownloading = false;

        public bool DownloadSuccess { get; private set; }

        public DownloadFramesWindow()
        {
            InitializeComponent();
            _frameService = FrameService.Instance;
            _frameService.DownloadProgress += OnDownloadProgress;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await StartDownload();
        }

        private async System.Threading.Tasks.Task StartDownload()
        {
            if (_isDownloading)
                return;

            _isDownloading = true;
            DownloadSuccess = false;

            try
            {
                var result = await _frameService.DownloadFramesAsync();

                if (result.Success)
                {
                    DownloadSuccess = true;
                    StatusText.Text = result.Message;
                    ProgressBar.Value = 100;

                    if (result.FailedFiles.Count > 0)
                    {
                        StatusText.Text += $"\n\nGagal mengunduh {result.FailedFiles.Count} file";
                    }

                    // Auto close after 2 seconds
                    await System.Threading.Tasks.Task.Delay(2000);
                    DialogResult = true;
                    Close();
                }
                else
                {
                    StatusText.Text = $"Error: {result.ErrorMessage}";
                    RetryButton.Visibility = Visibility.Visible;
                    SkipButton.Visibility = Visibility.Visible;
                }
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Error: {ex.Message}";
                RetryButton.Visibility = Visibility.Visible;
                SkipButton.Visibility = Visibility.Visible;
            }
            finally
            {
                _isDownloading = false;
            }
        }

        private void OnDownloadProgress(object? sender, DownloadProgressEventArgs e)
        {
            Dispatcher.Invoke(() =>
            {
                StatusText.Text = e.Message;
                ProgressBar.Value = e.Percentage;
                ProgressText.Text = e.Total > 0
                    ? $"{e.Current} / {e.Total} ({e.Percentage}%)"
                    : $"{e.Percentage}%";
            });
        }

        private async void RetryButton_Click(object sender, RoutedEventArgs e)
        {
            RetryButton.Visibility = Visibility.Collapsed;
            SkipButton.Visibility = Visibility.Collapsed;
            await StartDownload();
        }

        private void SkipButton_Click(object sender, RoutedEventArgs e)
        {
            DownloadSuccess = false;
            DialogResult = false;
            Close();
        }

        protected override void OnClosed(EventArgs e)
        {
            _frameService.DownloadProgress -= OnDownloadProgress;
            base.OnClosed(e);
        }
    }
}