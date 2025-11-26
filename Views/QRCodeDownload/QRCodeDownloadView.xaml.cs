using PhotoboothApp.Extensions;
using PhotoboothApp.Services;
using PhotoboothApp.Views.Idle;
using QRCoder;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace PhotoboothApp.Views.QRCodeDownload
{
    public partial class QRCodeDownloadView : Page
    {
        private readonly string _sessionFolderPath;
        private readonly string _sessionId;
        private string? _googleDriveUrl;
        private int _photoCount = 0;
        private bool _videoIncluded = false;

        // ✅ Use shared HttpClient with reasonable timeout
        private static readonly HttpClient client = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };

        public QRCodeDownloadView(string imageFilePath)
        {
            InitializeComponent();

            _sessionFolderPath = Path.GetDirectoryName(imageFilePath) ?? "";
            _sessionId = Path.GetFileName(_sessionFolderPath);

            // Count photos and check for video
            if (Directory.Exists(_sessionFolderPath))
            {
                _photoCount = Directory.GetFiles(_sessionFolderPath, "photo_*.jpg").Length;
                _videoIncluded = File.Exists(Path.Combine(_sessionFolderPath, "animation.mp4"));
            }

            this.LogInfo($"📥 QRCodeDownloadView created");
            this.LogInfo($" Session: {_sessionId}");
            this.LogInfo($"   Photos: {_photoCount}, Video: {_videoIncluded}");

            this.Loaded += QRCodeDownloadView_Loaded;
        }

        private async void QRCodeDownloadView_Loaded(object sender, RoutedEventArgs e)
        {
            this.LogInfo("📥 QRCodeDownloadView loading...");
            this.LogSessionEvent("PageLoaded", "QRCodeDownloadView");

            // Show loading indicator, hide QR code initially
            SetLoadingState(true);

            // Hide the timer display since session is complete
            HideTimer();

            // Upload in background and get Google Drive URL
            await UploadAndUpdateQRCodeAsync();
        }

        /// <summary>
        /// Set loading state for UI
        /// </summary>
        private void SetLoadingState(bool isLoading)
        {
            var loadingIndicator = FindName("LoadingIndicator") as StackPanel;
            var qrPlaceholder = FindName("QRCodePlaceholder") as Border;

            if (loadingIndicator != null)
                loadingIndicator.Visibility = isLoading ? Visibility.Visible : Visibility.Collapsed;

            if (qrPlaceholder != null)
                qrPlaceholder.Visibility = isLoading ? Visibility.Collapsed : Visibility.Visible;
        }

        /// <summary>
        /// Hide timer since session is complete
        /// </summary>
        private void HideTimer()
        {
            var sessionTimer = FindName("SessionTimerText") as TextBlock;
            var timerBorder = sessionTimer?.Parent as Border;
            if (timerBorder != null)
            {
                timerBorder.Visibility = Visibility.Collapsed;
                this.LogInfo("⏹️ Timer hidden - session complete");
            }
        }

        /// <summary>
        /// Upload session to Google Drive with session tracking data
        /// </summary>
        private async Task UploadAndUpdateQRCodeAsync()
        {
            if (string.IsNullOrEmpty(_sessionFolderPath))
            {
                HandleUploadError("Invalid session folder path");
                return;
            }

            try
            {
                string backendUrl = "http://localhost:5000/api/upload/googledrive";

                // Get session data from SessionManager
                string orderId = SessionManager.OrderId ?? "";
                List<string> framesUsed = GetFramesUsedInSession();

                this.LogInfo($"📤 Uploading session to Google Drive:");
                this.LogInfo($"   Folder: {_sessionFolderPath}");
                this.LogInfo($"   Order ID: {orderId}");
                this.LogInfo($"   Frames: {string.Join(", ", framesUsed)}");
                this.LogInfo($"   Photos: {_photoCount}");
                this.LogInfo($"   Video: {_videoIncluded}");

                // Include complete session tracking data
                var requestData = new
                {
                    LocalFolderPath = _sessionFolderPath,
                    OrderId = orderId,
                    FramesUsed = framesUsed
                };

                var response = await client.PostAsJsonAsync(backendUrl, requestData);

                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    throw new Exception($"Upload failed: {response.StatusCode} - {errorContent}");
                }

                // Parse response
                var responseContent = await response.Content.ReadAsStringAsync();
                using var jsonDoc = JsonDocument.Parse(responseContent);
                _googleDriveUrl = jsonDoc.RootElement.GetProperty("shareableUrl").GetString();

                // Get scheduled deletion date from response
                if (jsonDoc.RootElement.TryGetProperty("scheduledDeletionDate", out var deletionDate))
                {
                    this.LogInfo($"🗑️ Folder will be auto-deleted on: {deletionDate.GetString()}");
                }

                if (string.IsNullOrEmpty(_googleDriveUrl))
                {
                    throw new Exception("No shareable URL received from server");
                }

                this.LogInfo($"✅ Upload successful!");
                this.LogInfo($"   URL: {_googleDriveUrl}");
                this.LogInfo($"   Session data saved to database");
                this.LogSessionEvent("GoogleDriveUpload", $"Order: {orderId}");

                // Store Google Drive URL in SessionManager
                SessionManager.GoogleDriveUrl = _googleDriveUrl;

                // Generate and display QR code
                await DisplayQRCodeAsync(_googleDriveUrl);
            }
            catch (HttpRequestException httpEx)
            {
                this.LogError("Network error during upload", httpEx);
                HandleUploadError("Network error - Backend not running");
            }
            catch (TaskCanceledException)
            {
                this.LogWarning("Upload timeout");
                HandleUploadError("Upload timed out - please try again");
            }
            catch (Exception ex)
            {
                this.LogError("Upload error", ex);
                HandleUploadError($"Upload failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Display QR code with the given data
        /// </summary>
        private async Task DisplayQRCodeAsync(string data)
        {
            try
            {
                // Generate QR code on background thread to avoid UI freeze
                var qrImage = await Task.Run(() => GenerateQRCodeImage(data));

                // Update UI on main thread
                QrImage.Source = qrImage;
                SetLoadingState(false);

                // Enable skip button
                EnableSkipButton();

                // Re-validate email button state now that upload is complete
                UpdateSendButtonState(EmailInputBox?.Text?.Trim() ?? "");

                this.LogInfo("✅ QR code displayed with Google Drive URL");
            }
            catch (Exception ex)
            {
                this.LogError("Error displaying QR code", ex);
                HandleUploadError("Failed to generate QR code");
            }
        }

        /// <summary>
        /// Enable the skip button after QR code is ready
        /// </summary>
        private void EnableSkipButton()
        {
            if (SkipButton != null)
            {
                SkipButton.IsEnabled = true;
                SkipButton.Opacity = 1.0;
                this.LogInfo("✅ Skip button enabled - QR code ready");
            }
        }

        /// <summary>
        /// Get list of frame names that were used in this session
        /// Priority: SessionManager > Metadata file > Fallback
        /// </summary>
        private List<string> GetFramesUsedInSession()
        {
            var framesUsed = new List<string>();

            try
            {
                // ✅ PRIORITY 1: Get from SessionManager (most reliable)
                var sessionFrames = SessionManager.FramesUsed;
                if (sessionFrames != null && sessionFrames.Count > 0)
                {
                    framesUsed.AddRange(sessionFrames);
                    this.LogInfo($"✓ Read {framesUsed.Count} frames from SessionManager: {string.Join(", ", framesUsed)}");
                    return framesUsed;
                }

                // PRIORITY 2: Try to read from metadata file
                string metadataPath = Path.Combine(_sessionFolderPath, ".photobooth_metadata.json");
                if (File.Exists(metadataPath))
                {
                    var json = File.ReadAllText(metadataPath);
                    using var jsonDoc = JsonDocument.Parse(json);

                    // Try to get FramePath (single frame)
                    if (jsonDoc.RootElement.TryGetProperty("FramePath", out var framePathElement))
                    {
                        string? framePath = framePathElement.GetString();
                        if (!string.IsNullOrEmpty(framePath))
                        {
                            string frameName = Path.GetFileNameWithoutExtension(framePath);
                            if (!string.IsNullOrEmpty(frameName))
                            {
                                framesUsed.Add(frameName);
                                this.LogInfo($"✓ Read frame from metadata FramePath: {frameName}");
                                return framesUsed;
                            }
                        }
                    }
                }

                // PRIORITY 3: Fallback to generic name
                framesUsed.Add("Standard Frame");
                this.LogWarning("No frame info found, using 'Standard Frame'");
            }
            catch (Exception ex)
            {
                this.LogWarning($"Error reading frames: {ex.Message}");
                framesUsed.Add("Standard Frame");
            }

            return framesUsed;
        }

        /// <summary>
        /// Handle upload errors gracefully
        /// </summary>
        private void HandleUploadError(string errorMessage)
        {
            try
            {
                this.LogWarning($"Upload error: {errorMessage}");

                // Generate QR code with local folder path as fallback
                string fallbackQrData = $"Photos saved locally:\n{_sessionFolderPath}";
                var qrImage = GenerateQRCodeImage(fallbackQrData);

                SetLoadingState(false);

                if (QrImage != null)
                    QrImage.Source = qrImage;

                // Only enable Skip button on error
                // DON'T enable Send Email button since upload failed
                EnableSkipButton();

                this.LogWarning("Upload failed - Send Email button will remain disabled");
            }
            catch (Exception ex)
            {
                this.LogError("Error handling upload failure", ex);
                SetLoadingState(false);
                EnableSkipButton();
            }
        }

        // ===== EMAIL FUNCTIONALITY =====

        /// <summary>
        /// Email input text changed handler
        /// </summary>
        private void EmailInputBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            string email = EmailInputBox.Text.Trim();

            // ✅ Reset hint text to normal when user types
            if (EmailHintText != null)
            {
                if (string.IsNullOrEmpty(email))
                {
                    EmailHintText.Visibility = Visibility.Visible;
                    EmailHintText.Text = "yourname@gmail.com";
                    EmailHintText.Foreground = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#FFAFAFAF"));
                }
                else
                {
                    EmailHintText.Visibility = Visibility.Collapsed;
                }
            }

            // Show domain suggestions when typing username (no @ yet)
            if (EmailSuggestionsPanel != null)
            {
                bool showSuggestions = !string.IsNullOrEmpty(email) && !email.Contains("@");
                EmailSuggestionsPanel.Visibility = showSuggestions ? Visibility.Visible : Visibility.Collapsed;
            }

            // Validate and enable/disable send button
            UpdateSendButtonState(email);
        }

        /// <summary>
        /// Update send button state based on email validity AND upload status
        /// </summary>
        private void UpdateSendButtonState(string email)
        {
            // ✅ Button should only be enabled if:
            // 1. Email is valid
            // 2. Google Drive upload is complete (has URL)
            bool isEmailValid = IsValidEmail(email);
            bool isUploadComplete = !string.IsNullOrEmpty(_googleDriveUrl);

            bool shouldEnable = isEmailValid && isUploadComplete;

            SendEmailButton.IsEnabled = shouldEnable;
            SendEmailButton.Opacity = shouldEnable ? 1.0 : 0.5;

            // Debug logging
            if (!isUploadComplete && isEmailValid)
            {
                this.LogInfo("Send button disabled - Upload not complete yet");
            }
        }

        /// <summary>
        /// Show touch keyboard when email input gets focus
        /// </summary>
        private void EmailInputBox_GotFocus(object sender, RoutedEventArgs e)
        {
            ShowTouchKeyboard();
        }

        /// <summary>
        /// Validate email characters on input
        /// </summary>
        private void EmailInputBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            // Allow alphanumeric, @, ., _, -, +
            if (!Regex.IsMatch(e.Text, @"^[a-zA-Z0-9@._\-+]$"))
            {
                e.Handled = true; // Block invalid characters
            }
        }

        /// <summary>
        /// Handle domain suggestion button clicks
        /// </summary>
        private void DomainSuggestion_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string domain)
            {
                ApplyDomainSuggestion(domain);
            }

            e.Handled = true;
        }

        /// <summary>
        /// Apply domain suggestion to email input
        /// </summary>
        private void ApplyDomainSuggestion(string domain)
        {
            string currentText = EmailInputBox.Text.Trim();

            if (!string.IsNullOrEmpty(currentText) && !currentText.Contains("@"))
            {
                // Add @ and domain
                EmailInputBox.Text = $"{currentText}@{domain}";
                EmailInputBox.CaretIndex = EmailInputBox.Text.Length;
            }
            else if (string.IsNullOrEmpty(currentText))
            {
                // Just show the domain
                EmailInputBox.Text = $"@{domain}";
                EmailInputBox.CaretIndex = 0;
            }
            else if (currentText.Contains("@"))
            {
                // Replace domain part
                int atIndex = currentText.IndexOf("@");
                EmailInputBox.Text = $"{currentText.Substring(0, atIndex)}@{domain}";
                EmailInputBox.CaretIndex = EmailInputBox.Text.Length;
            }

            this.LogUserAction("DomainSuggestionApplied", $"@{domain}");

            // Hide suggestions and trigger validation
            EmailSuggestionsPanel.Visibility = Visibility.Collapsed;
            EmailInputBox_TextChanged(EmailInputBox, new TextChangedEventArgs(TextBox.TextChangedEvent, UndoAction.None));
        }

        /// <summary>
        /// Show Windows on-screen touch keyboard
        /// </summary>
        private void ShowTouchKeyboard()
        {
            try
            {
                // Try InputPane API first (Windows 10+)
                var inputPane = InputPaneInterop.GetForWindow(
                    new System.Windows.Interop.WindowInteropHelper(Window.GetWindow(this)).Handle);
                inputPane?.TryShow();
            }
            catch
            {
                try
                {
                    // Fallback to TabTip.exe
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "cmd.exe",
                        Arguments = "/c start tabtip.exe",
                        CreateNoWindow = true,
                        UseShellExecute = false
                    });
                }
                catch (Exception ex)
                {
                    this.LogWarning($"Failed to show touch keyboard: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// Validate email format
        /// </summary>
        private bool IsValidEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email)) return false;

            try
            {
                return Regex.IsMatch(email, @"^[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}$");
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Send email button click handler
        /// </summary>
        private async void SendEmailButton_Click(object sender, RoutedEventArgs e)
        {
            this.LogUserAction("ButtonClicked", "SendEmailButton");
      
  string recipientEmail = EmailInputBox.Text.Trim();

 // Check upload status first
 if (string.IsNullOrEmpty(_googleDriveUrl))
            {
         this.LogWarning("Send email blocked - Google Drive URL is null or empty");
    this.LogWarning("Upload may have failed or still in progress");
    // Show inline error instead of dialog
ShowInlineEmailError("Upload in progress...");
      return;
       }

   // Check email validity
    if (!IsValidEmail(recipientEmail))
   {
    this.LogWarning($"Send email blocked - Invalid email: '{recipientEmail}'");
    // Show inline error instead of dialog
      ShowInlineEmailError("Invalid email address");
     return;
       }

  this.LogInfo($"📧 Sending email to: {recipientEmail}");

   // Send email
 await SendEmailAsync(recipientEmail);

e.Handled = true;
        }

     private void ShowInlineEmailError(string errorMessage)
        {
if (EmailHintText != null)
 {
EmailHintText.Text = errorMessage;
         EmailHintText.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.Red);
   EmailHintText.Visibility = Visibility.Visible;
   }
   this.LogWarning($"Email error: {errorMessage}");
  }

   private void ShowInlineEmailSuccess()
     {
     if (EmailHintText != null)
 {
  EmailHintText.Text = "✅ Email sent successfully!";
  EmailHintText.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.Green);
    EmailHintText.Visibility = Visibility.Visible;
   }
     this.LogInfo("Email sent - showing inline success message");
}

private async Task SendEmailAsync(string recipientEmail)
    {
       try
  {
  // Disable button and show loading
   SetSendButtonState(false);

// Store recipient email in SessionManager for database tracking
   SessionManager.RecipientEmail = recipientEmail;

    // Send email via API
 await SendPhotoEmailAsync(recipientEmail, _googleDriveUrl!);

  // NO SUCCESS DIALOG - Show inline message and reset form
      ShowInlineEmailSuccess();
     
       // Reset email input box
 EmailInputBox.Text = "";
       
     // DO NOT stop timer or navigate - keep session active
 // User must click "End Session" button to finish
this.LogInfo("📧 Email sent - Session remains active");
this.LogInfo("   User can send to another email or click 'End Session'");
        
         // Re-enable send button after short delay
await Task.Delay(2000);
SetSendButtonState(false); // Keep disabled until user enters new email
   }
          catch (Exception ex)
   {
    this.LogError("Error sending email", ex);
 // Show inline error instead of dialog
  ShowInlineEmailError($"Failed: {ex.Message}");
    SetSendButtonState(true);
  }
        }

        private void SetSendButtonState(bool enabled)
        {
            SendEmailButton.IsEnabled = enabled;
SendEmailButton.Opacity = enabled ? 1.0 : 0.5;
        }

    private async Task SendPhotoEmailAsync(string recipientEmail, string googleDriveLink)
    {
       string backendUrl = "http://localhost:5000/api/email/send-photos";

   // Get session data to include in email request
 string orderId = SessionManager.OrderId ?? "";
      List<string> framesUsed = GetFramesUsedInSession();

   var requestData = new
  {
       recipientEmail = recipientEmail,
    googleDriveLink = googleDriveLink,
      customSubject = "📸 Your Photobooth Memories Are Ready!",
     customMessage = "Thank you for celebrating with us! We hope you had an amazing time.",
    sessionDate = DateTime.Now,
    photoCount = _photoCount,
   videoIncluded = _videoIncluded,
  // Include session tracking data
     orderId = orderId,
   framesUsed = framesUsed
     };

      this.LogInfo($"📧 Sending email request:");
   this.LogInfo($"   Recipient: {recipientEmail}");
      this.LogInfo($"   Order ID: {orderId}");
   this.LogInfo($"   Frames: {string.Join(", ", framesUsed)}");

    var response = await client.PostAsJsonAsync(backendUrl, requestData);

 if (!response.IsSuccessStatusCode)
 {
    var errorContent = await response.Content.ReadAsStringAsync();
   throw new Exception($"Email API failed: {response.StatusCode} - {errorContent}");
     }

         var responseContent = await response.Content.ReadAsStringAsync();
  this.LogInfo($"✅ Email sent successfully with session data");
this.LogInfo($"   Response: {responseContent}");
        this.LogSessionEvent("EmailSent", $"To: {recipientEmail}, Order: {orderId}");
}
        // ===== MESSAGE BOXES =====

        private void ShowInfoMessage(string message, string title) =>
            MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);

        private void ShowWarningMessage(string message, string title) =>
            MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Warning);

        private void ShowErrorMessage(string message) =>
            MessageBox.Show(message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);

        private void ShowSuccessMessage(string email) =>
            MessageBox.Show(
                $"✅ Email sent successfully to:\n{email}\n\nThank you for using our photobooth!",
                "Email Sent",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

        // ===== NAVIGATION =====

        /// <summary>
        /// Skip button click handler
        /// </summary>
        private void SkipButton_Click(object sender, RoutedEventArgs e)
        {
            this.LogUserAction("ButtonClicked", "SkipButton");
      
       SessionManager.StopSessionTimer();
      SessionManager.ResetSessionTimer();

       this.LogInfo("⏭️ Skip button clicked - navigating to Idle");
      this.LogSessionEvent("SessionEnded", "User skipped email");
      NavigateToIdle();

e.Handled = true;
        }

        /// <summary>
        /// Navigate to idle view
        /// </summary>
        private void NavigateToIdle()
        {
            this.LogInfo("Navigating to IdleView");
  NavigationService?.Navigate(new IdleView());
        }

        // ===== TOUCH EVENT HANDLERS =====

        private void SendEmailButton_TouchDown(object sender, TouchEventArgs e)
        {
            // ✅ FIX: Don't call Click handler - just handle the touch event
            e.Handled = true; // Let WPF's automatic promotion call Click
        }

        private void SkipButton_TouchDown(object sender, TouchEventArgs e)
        {
            // ✅ FIX: Don't call Click handler - just handle the touch event
            e.Handled = true; // Let WPF's automatic promotion call Click
        }

        private void DomainSuggestion_TouchDown(object sender, TouchEventArgs e)
        {
            // ✅ FIX: Don't call Click handler - just handle the touch event
            e.Handled = true; // Let WPF's automatic promotion call Click
        }

        // ===== QR CODE GENERATION =====

        /// <summary>
        /// Generate QR code image from data
        /// </summary>
        private BitmapImage GenerateQRCodeImage(string data)
        {
            try
            {
                QRCodeGenerator qrGenerator = new QRCodeGenerator();
                QRCodeData qrCodeData = qrGenerator.CreateQrCode(data, QRCodeGenerator.ECCLevel.Q);
                PngByteQRCode qrCode = new PngByteQRCode(qrCodeData);
                byte[] qrCodeBytes = qrCode.GetGraphic(20);

                return ConvertBytesToBitmapImage(qrCodeBytes);
            }
            catch (Exception ex)
            {
                this.LogError("Error generating QR code", ex);
                throw;
            }
        }

        /// <summary>
        /// Convert byte array to BitmapImage
        /// </summary>
        private BitmapImage ConvertBytesToBitmapImage(byte[] imageData)
        {
            if (imageData == null || imageData.Length == 0)
                throw new ArgumentException("Image data is null or empty");

            var image = new BitmapImage();
            using (var mem = new MemoryStream(imageData))
            {
                mem.Position = 0;
                image.BeginInit();
                image.CreateOptions = BitmapCreateOptions.PreservePixelFormat;
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.UriSource = null;
                image.StreamSource = mem;
                image.EndInit();
            }
            image.Freeze();
            return image;
        }
    }

    // ===== INPUT PANE INTEROP =====

    /// <summary>
    /// InputPane interop for Windows 10+ touch keyboard
    /// </summary>
    internal static class InputPaneInterop
    {
        [ComImport, Guid("75CF2C57-9195-4931-8332-F0B409E916AF")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface IInputPaneInterop
        {
            void GetForWindow([In] IntPtr appWindow, [In] ref Guid riid,
                [Out, MarshalAs(UnmanagedType.IUnknown)] out object inputPane);
        }

        public static dynamic? GetForWindow(IntPtr hwnd)
        {
            try
            {
                var inputPaneGuid = new Guid("640885CF-4F89-4C2F-9B2F-7F0AE9BC38E7");
                var inputPaneType = Type.GetTypeFromCLSID(new Guid("4ce576fa-83dc-4f88-951c-9d0782b4e376"));
                if (inputPaneType == null) return null;

                var inputPaneInterop = Activator.CreateInstance(inputPaneType) as IInputPaneInterop;
                if (inputPaneInterop == null) return null;

                inputPaneInterop.GetForWindow(hwnd, ref inputPaneGuid, out var inputPane);
                return inputPane;
            }
            catch
            {
                return null;
            }
        }
    }
}
