using PhotoboothApp.Views.Idle;
using QRCoder; // Pastikan Anda sudah menginstal paket NuGet QRCoder
using System;
using System.IO; // Diperlukan untuk Path.GetDirectoryName
using System.Net.Http;
using System.Net.Http.Json; // Membutuhkan paket System.Net.Http.Json
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace PhotoboothApp.Views.QRCodeDownload
{
    public partial class QRCodeDownloadView : Page
    {
        private readonly string _sessionFolderPath; // Ini akan menyimpan "C:/folder/12013980512"
        private static readonly HttpClient client = new HttpClient();

        // Konstruktor sekarang menerima path file lengkap
        public QRCodeDownloadView(string imageFilePath) // Ini menerima "C:/folder/12013980512/final.png"
        {
            InitializeComponent();

            // --- INI PERBAIKANNYA ---
            // Ekstrak path direktori (folder) dari path file lengkap
            _sessionFolderPath = System.IO.Path.GetDirectoryName(imageFilePath) ?? "";
            // --- AKHIR PERBAIKAN ---

            this.Loaded += QRCodeDownloadView_Loaded;
        }

        private async void QRCodeDownloadView_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadAndGenerateQRCodeAsync();
        }

        private async Task LoadAndGenerateQRCodeAsync()
        {
            // Pastikan UI dalam keadaan loading
            LoadingText.Visibility = Visibility.Visible;
            QRCodePlaceholder.Visibility = Visibility.Collapsed;
            FinishButton.Visibility = Visibility.Collapsed;

            // Periksa apakah path folder valid setelah diekstrak
            if (string.IsNullOrEmpty(_sessionFolderPath))
            {
                LoadingText.Text = "Error: Path folder tidak valid.";
                MessageBox.Show("Tidak dapat menemukan folder sesi dari path file yang diberikan.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                FinishButton.Visibility = Visibility.Visible;
                return;
            }

            try
            {
                // 1. Panggil backend Anda untuk mengunggah folder
                // !!! PENTING: Ganti '5000' dengan port backend Anda yang benar
                string backendUrl = "http://localhost:5000/api/upload/googledrive";
                var requestData = new { LocalFolderPath = _sessionFolderPath };

                var response = await client.PostAsJsonAsync(backendUrl, requestData);

                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    throw new Exception($"Gagal mengunggah ke server: {errorContent}");
                }

                var responseContent = await response.Content.ReadAsStringAsync();
                using var jsonDoc = JsonDocument.Parse(responseContent);
                var shareableUrl = jsonDoc.RootElement.GetProperty("shareableUrl").GetString();

                if (string.IsNullOrEmpty(shareableUrl))
                {
                    throw new Exception("URL berbagi tidak diterima dari server.");
                }

                // 2. Buat QR code dari URL
                QRCodeGenerator qrGenerator = new QRCodeGenerator();
                QRCodeData qrCodeData = qrGenerator.CreateQrCode(shareableUrl, QRCodeGenerator.ECCLevel.Q);
                PngByteQRCode qrCode = new PngByteQRCode(qrCodeData);
                byte[] qrCodeBytes = qrCode.GetGraphic(20);

                // 3. Tampilkan QR code
                QrImage.Source = ConvertBytesToBitmapImage(qrCodeBytes);

                // Tampilkan hasilnya
                LoadingText.Visibility = Visibility.Collapsed;
                QRCodePlaceholder.Visibility = Visibility.Visible;
                FinishButton.Visibility = Visibility.Visible;
            }
            catch (Exception ex)
            {
                // Tampilkan error jika terjadi
                LoadingText.Text = "Gagal membuat QR Code.";
                MessageBox.Show($"Terjadi kesalahan: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                FinishButton.Visibility = Visibility.Visible;
            }
        }

        private BitmapImage ConvertBytesToBitmapImage(byte[] imageData)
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

        private void FinishButton_Click(object sender, RoutedEventArgs e)
        {
            if (NavigationService != null)
            {
                // Hapus sesi timer global saat kembali ke Idle
                SessionManager.StopSessionTimer();
                NavigationService.Navigate(new IdleView());
            }
        }
    }
}

