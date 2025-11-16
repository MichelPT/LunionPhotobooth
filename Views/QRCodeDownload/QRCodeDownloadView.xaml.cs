using PhotoboothApp.Services;
using PhotoboothApp.Views.Idle;
using QRCoder;
using System;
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
 private static readonly HttpClient client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };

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
     this.Unloaded += QRCodeDownloadView_Unloaded;
   }

     private async void QRCodeDownloadView_Loaded(object sender, RoutedEventArgs e)
 {
  // Show loading indicator, hide QR code initially
        var loadingIndicator = FindName("LoadingIndicator") as StackPanel;
 if (loadingIndicator != null)
    loadingIndicator.Visibility = Visibility.Visible;
         
   var qrPlaceholder = FindName("QRCodePlaceholder") as Border;
     if (qrPlaceholder != null)
   qrPlaceholder.Visibility = Visibility.Collapsed;

   // ✅ Don't subscribe to timer - it was stopped in SendAndPrintView
        // Timer should no longer be running after print
 // SessionManager.TimerTick += OnSessionTimerTick;
   
   // Hide the timer display since session is complete
    var sessionTimer = FindName("SessionTimerText") as TextBlock;
var timerBorder = sessionTimer?.Parent as Border;
  if (timerBorder != null)
        {
     timerBorder.Visibility = Visibility.Collapsed;
        Console.WriteLine("⏹️ Timer hidden - session complete");
   }

 // Upload in background and get Google Drive URL
  await UploadAndUpdateQRCodeAsync();
   }

    private void QRCodeDownloadView_Unloaded(object sender, RoutedEventArgs e)
{
     // Timer already stopped, no need to unsubscribe
        // SessionManager.TimerTick -= OnSessionTimerTick;
   }

 private void OnSessionTimerTick(TimeSpan remainingTime)
        {
       Dispatcher.Invoke(() =>
     {
    var sessionTimer = FindName("SessionTimerText") as TextBlock;
     if (sessionTimer != null)
 {
  sessionTimer.Text = remainingTime.ToString(@"mm\:ss");
        }
 });
}
    private async Task UploadAndUpdateQRCodeAsync()
   {
  if (string.IsNullOrEmpty(_sessionFolderPath))
            {
       return;
       }

      try
     {
  string backendUrl = "http://localhost:5000/api/upload/googledrive";
     
        // Get list of files to upload (exclude hidden metadata file)
        var filesToUpload = Directory.GetFiles(_sessionFolderPath)
    .Where(f => !Path.GetFileName(f).StartsWith(".")) // Exclude hidden files (.photobooth_metadata.json)
     .ToList();

        var requestData = new 
        { 
          LocalFolderPath = _sessionFolderPath,
   ExcludeFiles = new[] { ".photobooth_metadata.json", "session_metadata.json" } // Exclude metadata
        };

 Console.WriteLine($"📤 Uploading folder: {_sessionFolderPath}");
        Console.WriteLine($"   Excluding metadata files from upload");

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

      if (string.IsNullOrEmpty(_googleDriveUrl))
  {
       throw new Exception("No shareable URL received from server");
      }

 Console.WriteLine($"✅ Upload successful! URL: {_googleDriveUrl}");

    // Generate QR code with real download URL
var qrImage = GenerateQRCodeImage(_googleDriveUrl);
 
    // Only show QR code AFTER image is successfully generated
     QrImage.Source = qrImage;
      
// Hide loading indicator and show QR code
    var loadingIndicator = FindName("LoadingIndicator") as StackPanel;
if (loadingIndicator != null)
  loadingIndicator.Visibility = Visibility.Collapsed;
    
   var qrPlaceholder = FindName("QRCodePlaceholder") as Border;
     if (qrPlaceholder != null)
      qrPlaceholder.Visibility = Visibility.Visible;
    
      Console.WriteLine("✅ QR code displayed with Google Drive URL");
  }
   catch (HttpRequestException httpEx)
            {
      Console.WriteLine($"❌ Network error: {httpEx.Message}");
        HandleUploadError("Network error - Backend not running");
    }
    catch (TaskCanceledException)
        {
Console.WriteLine($"❌ Upload timeout");
HandleUploadError("Upload timed out");
 }
  catch (Exception ex)
   {
    Console.WriteLine($"❌ Upload error: {ex.Message}");
  HandleUploadError($"Upload failed: {ex.Message}");
   }
     }

  private void HandleUploadError(string errorMessage)
     {
    try
 {
     Console.WriteLine($"⚠️ {errorMessage}");
  
  // Generate QR code with local folder path as fallback
  string fallbackQrData = $"Photos saved locally:\n{_sessionFolderPath}";
  var qrImage = GenerateQRCodeImage(fallbackQrData);
    
   // Hide loading indicator and show QR code with fallback data
    var loadingIndicator = FindName("LoadingIndicator") as StackPanel;
    if (loadingIndicator != null)
  loadingIndicator.Visibility = Visibility.Collapsed;
    
   var qrPlaceholder = FindName("QRCodePlaceholder") as Border;
   if (qrPlaceholder != null)
       qrPlaceholder.Visibility = Visibility.Visible;
 
 if (QrImage != null)
 QrImage.Source = qrImage;
 }
   catch (Exception ex)
    {
      Console.WriteLine($"Error handling upload failure: {ex.Message}");
    
  // Still hide loading indicator even if fallback fails
 var loadingIndicator = FindName("LoadingIndicator") as StackPanel;
      if (loadingIndicator != null)
      loadingIndicator.Visibility = Visibility.Collapsed;
 }
   }

  // Email input text changed handler
  private void EmailInputBox_TextChanged(object sender, TextChangedEventArgs e)
 {
   string email = EmailInputBox.Text.Trim();

// Hide/show hint text
    if (EmailHintText != null)
  {
  EmailHintText.Visibility = string.IsNullOrEmpty(email) ? Visibility.Visible : Visibility.Collapsed;
 }

   // Show domain suggestions if typing username (no @ yet)
    if (EmailSuggestionsPanel != null)
   {
        bool showSuggestions = !string.IsNullOrEmpty(email) && !email.Contains("@");
  EmailSuggestionsPanel.Visibility = showSuggestions ? Visibility.Visible : Visibility.Collapsed;
        }

      // Validate email
   bool isValid = IsValidEmail(email);

SendEmailButton.IsEnabled = isValid;
      SendEmailButton.Opacity = isValid ? 1.0 : 0.5;
        }

        // Email input got focus - show Windows touch keyboard
 private void EmailInputBox_GotFocus(object sender, RoutedEventArgs e)
  {
     ShowTouchKeyboard();
      }

   // ✅ NEW: Handle text input to ensure valid email characters
    private void EmailInputBox_PreviewTextInput(object sender, System.Windows.Input.TextCompositionEventArgs e)
 {
  // Allow alphanumeric, @, ., _, -, +
  var regex = new Regex(@"^[a-zA-Z0-9@._\-+]$");
       if (!regex.IsMatch(e.Text))
     {
      e.Handled = true; // Block invalid characters
       }
        }

        // ✅ NEW: Handle domain suggestion button clicks
   private void DomainSuggestion_Click(object sender, RoutedEventArgs e)
   {
   if (sender is Button button && button.Tag is string domain)
    {
         string currentText = EmailInputBox.Text.Trim();
 
          // If there's text but no @, add @ and domain
 if (!string.IsNullOrEmpty(currentText) && !currentText.Contains("@"))
   {
       EmailInputBox.Text = $"{currentText}@{domain}";
         EmailInputBox.CaretIndex = EmailInputBox.Text.Length; // Move cursor to end
   Console.WriteLine($"📧 Applied domain suggestion: @{domain}");
    }
    else if (string.IsNullOrEmpty(currentText))
       {
     // If empty, just show the domain
    EmailInputBox.Text = $"@{domain}";
       EmailInputBox.CaretIndex = 0; // Move cursor to start for username input
       Console.WriteLine($"📧 Applied domain suggestion: @{domain}");
     }
        else if (currentText.Contains("@"))
     {
    // If already has @, replace domain part
     int atIndex = currentText.IndexOf("@");
           EmailInputBox.Text = $"{currentText.Substring(0, atIndex)}@{domain}";
        EmailInputBox.CaretIndex = EmailInputBox.Text.Length;
   Console.WriteLine($"📧 Replaced domain with: @{domain}");
     }

 // Hide suggestions after selection
   EmailSuggestionsPanel.Visibility = Visibility.Collapsed;
   
   // Trigger validation
 EmailInputBox_TextChanged(EmailInputBox, new TextChangedEventArgs(TextBox.TextChangedEvent, UndoAction.None));
   }
 }

  // Show Windows on-screen touch keyboard using InputPane (no elevation required)
   private void ShowTouchKeyboard()
 {
 try
  {
 // Method 1: Try using InputPane API (Windows 10+)
var inputPane = InputPaneInterop.GetForWindow(new System.Windows.Interop.WindowInteropHelper(Window.GetWindow(this)).Handle);
      inputPane?.TryShow();
       }
  catch
 {
     try
    {
   // Method 2: Fallback to TabTip.exe without elevation
  var processInfo = new ProcessStartInfo
      {
  FileName = "cmd.exe",
  Arguments = "/c start tabtip.exe",
      CreateNoWindow = true,
   UseShellExecute = false
       };
   Process.Start(processInfo);
  }
  catch (Exception ex)
   {
  Console.WriteLine($"Failed to show touch keyboard: {ex.Message}");
     // Silently fail - keyboard might not be available
}
  }
   }

   // Email validation
        private bool IsValidEmail(string email)
 {
  if (string.IsNullOrWhiteSpace(email)) return false;

 try
 {
// Simple regex for email validation
     var regex = new Regex(@"^[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}$");
   return regex.IsMatch(email);
   }
       catch
  {
   return false;
}
   }

 // Send email button handler
private async void SendEmailButton_Click(object sender, RoutedEventArgs e)
     {
 string recipientEmail = EmailInputBox.Text.Trim();

if (string.IsNullOrEmpty(_googleDriveUrl))
     {
 MessageBox.Show("Photos are still uploading. Please wait...", "Upload in Progress",
 MessageBoxButton.OK, MessageBoxImage.Information);
 return;
}

   if (!IsValidEmail(recipientEmail))
   {
    MessageBox.Show("Please enter a valid email address.", "Invalid Email",
     MessageBoxButton.OK, MessageBoxImage.Warning);
 return;
      }

   // ✅ Add confirmation dialog
        var confirmResult = MessageBox.Show(
         $"Send photos to this email?\n\n{recipientEmail}\n\nPlease double-check it's correct!",
 "Confirm Email Address",
  MessageBoxButton.YesNo,
      MessageBoxImage.Question);
 
      if (confirmResult != MessageBoxResult.Yes)
 {
     Console.WriteLine("📧 Email send cancelled by user");
   return;
 }

    try
   {
 // Disable button and show loading
 SendEmailButton.IsEnabled = false;
   SendEmailButton.Opacity = 0.5;

       // Send email via API
 await SendPhotoEmailAsync(recipientEmail, _googleDriveUrl);

  // Show success message
        MessageBox.Show(
    $"✅ Email sent successfully to:\n{recipientEmail}\n\nThank you for using our photobooth!",
       "Email Sent",
       MessageBoxButton.OK,
     MessageBoxImage.Information);

  // Email sent successfully - stop and reset timer
  SessionManager.StopSessionTimer();
        SessionManager.ResetSessionTimer();
       Console.WriteLine("📧 Email sent - timer stopped");

     // Navigate back to idle after short delay
     await Task.Delay(1500);
   NavigateToIdle();
  }
   catch (Exception ex)
    {
   Console.WriteLine($"Error sending email: {ex.Message}");

    MessageBox.Show($"Failed to send email:\n{ex.Message}\n\nPlease try again or scan the QR code.",
"Error", MessageBoxButton.OK, MessageBoxImage.Error);

    SendEmailButton.IsEnabled = true;
 SendEmailButton.Opacity = 1.0;
      }
  }

  // Send email via API
 private async Task SendPhotoEmailAsync(string recipientEmail, string googleDriveLink)
        {
    string backendUrl = "http://localhost:5000/api/email/send-photos";

  var requestData = new
  {
     recipientEmail = recipientEmail,
 googleDriveLink = googleDriveLink,
  customSubject = "📸 Your Photobooth Memories Are Ready!",
 customMessage = "Thank you for celebrating with us! We hope you had an amazing time.",
        sessionDate = DateTime.Now,
 photoCount = _photoCount,
    videoIncluded = _videoIncluded
};

      Console.WriteLine($"📧 Sending email to: {recipientEmail}");

     var response = await client.PostAsJsonAsync(backendUrl, requestData);

 if (!response.IsSuccessStatusCode)
   {
     var errorContent = await response.Content.ReadAsStringAsync();
  throw new Exception($"Email API failed: {response.StatusCode} - {errorContent}");
  }

   var responseContent = await response.Content.ReadAsStringAsync();
      Console.WriteLine($"✅ Email sent successfully: {responseContent}");
     }

   // Skip button handler
  private void SkipButton_Click(object sender, RoutedEventArgs e)
    {
        // Stop and reset timer
     SessionManager.StopSessionTimer();
    SessionManager.ResetSessionTimer();
   
 Console.WriteLine("⏭️ Skip button clicked - navigating to Idle");
      NavigateToIdle();
 }

  // Navigate to Idle view
        private void NavigateToIdle()
        {
  if (NavigationService != null)
 {
  NavigationService.Navigate(new IdleView());
  }
  }

  // Generate QR Code image from data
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
    Console.WriteLine($"Error generating QR code: {ex.Message}");
 throw;
     }
        }

     // Convert byte array to BitmapImage
        private BitmapImage? ConvertBytesToBitmapImage(byte[] imageData)
  {
if (imageData == null || imageData.Length == 0) return null;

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

    // InputPane interop for Windows 10+ touch keyboard (no elevation required)
    internal static class InputPaneInterop
    {
        [ComImport, Guid("75CF2C57-9195-4931-8332-F0B409E916AF")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IInputPaneInterop
    {
      void GetForWindow([In] IntPtr appWindow, [In] ref Guid riid, [Out, MarshalAs(UnmanagedType.IUnknown)] out object inputPane);
  }

    public static dynamic? GetForWindow(IntPtr hwnd)
        {
   try
  {
   var inputPaneGuid = new Guid("640885CF-4F89-4C2F-9B2F-7F0AE9BC38E7");
var inputPaneType = Type.GetTypeFromCLSID(new Guid("4ce576fa-83dc-4F88-951c-9d0782b4e376"));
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

