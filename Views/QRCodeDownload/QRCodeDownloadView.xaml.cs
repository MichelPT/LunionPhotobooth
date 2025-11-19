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

            this.Loaded += QRCodeDownloadView_Loaded;
        }

        private async void QRCodeDownloadView_Loaded(object sender, RoutedEventArgs e)
        {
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
                Console.WriteLine("⏹️ Timer hidden - session complete");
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

                // ✅ Get session data from SessionManager
                string orderId = SessionManager.OrderId ?? "";
                List<string> framesUsed = GetFramesUsedInSession();

                Console.WriteLine($"📤 Uploading session to Google Drive:");
                Console.WriteLine($"   Folder: {_sessionFolderPath}");
                Console.WriteLine($"   Order ID: {orderId}");
                Console.WriteLine($"   Frames: {string.Join(", ", framesUsed)}");
                Console.WriteLine($"   Photos: {_photoCount}");
                Console.WriteLine($"   Video: {_videoIncluded}");

                // ✅ Include complete session tracking data
                // Note: User email will be sent later when user provides it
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

                // ✅ Get scheduled deletion date from response
                if (jsonDoc.RootElement.TryGetProperty("scheduledDeletionDate", out var deletionDate))
                {
                    Console.WriteLine($"🗑️ Folder will be auto-deleted on: {deletionDate.GetString()}");
                }

                if (string.IsNullOrEmpty(_googleDriveUrl))
                {
                    throw new Exception("No shareable URL received from server");
                }

                Console.WriteLine($"✅ Upload successful!");
                Console.WriteLine($"   URL: {_googleDriveUrl}");
                Console.WriteLine($"   Session data saved to database");

                // ✅ Store Google Drive URL in SessionManager
                SessionManager.GoogleDriveUrl = _googleDriveUrl;

                // Generate and display QR code
                await DisplayQRCodeAsync(_googleDriveUrl);
            }
            catch (HttpRequestException httpEx)
            {
                Console.WriteLine($"❌ Network error: {httpEx.Message}");
                HandleUploadError("Network error - Backend not running");
            }
            catch (TaskCanceledException)
            {
                Console.WriteLine($"❌ Upload timeout");
                HandleUploadError("Upload timed out - please try again");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Upload error: {ex.Message}");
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

                Console.WriteLine("✅ QR code displayed with Google Drive URL");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error displaying QR code: {ex.Message}");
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
                Console.WriteLine("✅ Skip button enabled - QR code ready");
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
                    Console.WriteLine($"✓ Read {framesUsed.Count} frames from SessionManager: {string.Join(", ", framesUsed)}");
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
                                Console.WriteLine($"✓ Read frame from metadata FramePath: {frameName}");
                                return framesUsed;
                            }
                        }
                    }
                }

                // PRIORITY 3: Fallback to generic name
                framesUsed.Add("Standard Frame");
                Console.WriteLine("⚠️ No frame info found, using 'Standard Frame'");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️ Error reading frames: {ex.Message}");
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
                Console.WriteLine($"⚠️ {errorMessage}");

                // Generate QR code with local folder path as fallback
                string fallbackQrData = $"Photos saved locally:\n{_sessionFolderPath}";
                var qrImage = GenerateQRCodeImage(fallbackQrData);

                SetLoadingState(false);

                if (QrImage != null)
                    QrImage.Source = qrImage;

                EnableSkipButton();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error handling upload failure: {ex.Message}");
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

            // Toggle hint text visibility
            if (EmailHintText != null)
            {
                EmailHintText.Visibility = string.IsNullOrEmpty(email) ? Visibility.Visible : Visibility.Collapsed;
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
        /// Update send button state based on email validity
        /// </summary>
        private void UpdateSendButtonState(string email)
        {
            bool isValid = IsValidEmail(email);
            SendEmailButton.IsEnabled = isValid;
            SendEmailButton.Opacity = isValid ? 1.0 : 0.5;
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

            Console.WriteLine($"📧 Applied domain: @{domain}");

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
                    Console.WriteLine($"⚠️ Failed to show touch keyboard: {ex.Message}");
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
            string recipientEmail = EmailInputBox.Text.Trim();

            // Validate prerequisites
            if (string.IsNullOrEmpty(_googleDriveUrl))
            {
                ShowInfoMessage("Photos are still uploading. Please wait...", "Upload in Progress");
                return;
            }

            if (!IsValidEmail(recipientEmail))
            {
                ShowWarningMessage("Please enter a valid email address.", "Invalid Email");
                return;
            }

            // Confirm email address
            if (!ConfirmEmailAddress(recipientEmail))
            {
                Console.WriteLine("📧 Email send cancelled by user");
                return;
            }

            // Send email
            await SendEmailAsync(recipientEmail);

            e.Handled = true;
        }

        /// <summary>
        /// Confirm email address with user
        /// </summary>
        private bool ConfirmEmailAddress(string email)
        {
            var result = MessageBox.Show(
                $"Send photos to this email?\n\n{email}\n\nPlease double-check it's correct!",
                "Confirm Email Address",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            return result == MessageBoxResult.Yes;
        }

        /// <summary>
        /// Send email with photos
        /// </summary>
        private async Task SendEmailAsync(string recipientEmail)
        {
            try
            {
                // Disable button and show loading
                SetSendButtonState(false);

                // ✅ Store recipient email in SessionManager for database tracking
                SessionManager.RecipientEmail = recipientEmail;

                // Send email via API
                await SendPhotoEmailAsync(recipientEmail, _googleDriveUrl!);

                // Show success and navigate to idle
                ShowSuccessMessage(recipientEmail);

                // Stop timer and navigate
                SessionManager.StopSessionTimer();
                SessionManager.ResetSessionTimer();
                Console.WriteLine("📧 Email sent - timer stopped");

                await Task.Delay(1500);
                NavigateToIdle();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error sending email: {ex.Message}");
                ShowErrorMessage($"Failed to send email:\n{ex.Message}\n\nPlease try again or scan the QR code.");
                SetSendButtonState(true);
            }
        }

        /// <summary>
        /// Set send button enabled state
        /// </summary>
        private void SetSendButtonState(bool enabled)
        {
            SendEmailButton.IsEnabled = enabled;
            SendEmailButton.Opacity = enabled ? 1.0 : 0.5;
        }

        /// <summary>
        /// Send photo email via API
        /// </summary>
        private async Task SendPhotoEmailAsync(string recipientEmail, string googleDriveLink)
        {
            string backendUrl = "http://localhost:5000/api/email/send-photos";

            // ✅ Get session data to include in email request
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
                // ✅ Include session tracking data
                orderId = orderId,
                framesUsed = framesUsed
            };

            Console.WriteLine($"📧 Sending email to: {recipientEmail}");
            Console.WriteLine($"   Order ID: {orderId}");
            Console.WriteLine($"   Frames: {string.Join(", ", framesUsed)}");

            var response = await client.PostAsJsonAsync(backendUrl, requestData);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                throw new Exception($"Email API failed: {response.StatusCode} - {errorContent}");
            }

            var responseContent = await response.Content.ReadAsStringAsync();
            Console.WriteLine($"✅ Email sent successfully with session data");
            Console.WriteLine($"   Response: {responseContent}");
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
            SessionManager.StopSessionTimer();
            SessionManager.ResetSessionTimer();

            Console.WriteLine("⏭️ Skip button clicked - navigating to Idle");
            NavigateToIdle();

            e.Handled = true;
        }

        /// <summary>
        /// Navigate to idle view
        /// </summary>
        private void NavigateToIdle()
        {
            NavigationService?.Navigate(new IdleView());
        }

        // ===== TOUCH EVENT HANDLERS =====

        private void SendEmailButton_TouchDown(object sender, TouchEventArgs e)
        {
            SendEmailButton_Click(sender, e);
            e.Handled = true;
        }

        private void SkipButton_TouchDown(object sender, TouchEventArgs e)
        {
            SkipButton_Click(sender, e);
            e.Handled = true;
        }

        private void DomainSuggestion_TouchDown(object sender, TouchEventArgs e)
        {
            DomainSuggestion_Click(sender, e);
            e.Handled = true;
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
                Console.WriteLine($"❌ Error generating QR code: {ex.Message}");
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
