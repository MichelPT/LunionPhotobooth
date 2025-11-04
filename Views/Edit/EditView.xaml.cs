using OpenCvSharp;
using OpenCvSharp.WpfExtensions;
using PhotoboothApp.Views.SendAndPrint;
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace PhotoboothApp.Views.Edit
{
    public partial class EditView : Page
    {
        private readonly string _imageFilePath;
        private Mat? _originalImage;
        private Mat? _currentImage;

        public EditView(string imageFilePath)
        {
            InitializeComponent();
            _imageFilePath = imageFilePath;
            this.Loaded += EditView_Loaded;
            this.Unloaded += EditView_Unloaded;
        }

        private void EditView_Loaded(object sender, RoutedEventArgs e)
        {
            LoadImageFromFile();
        }

        private void LoadImageFromFile()
        {
            try
            {
                if (File.Exists(_imageFilePath))
                {
                    _originalImage = Cv2.ImRead(_imageFilePath, ImreadModes.Color);
                    _currentImage = _originalImage.Clone();
                    FinalPhotoImage.Source = _currentImage.ToBitmapSource();
                }
                else
                {
                    MessageBox.Show("Error: Gagal memuat file gambar yang telah dibuat.");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Terjadi kesalahan saat memuat gambar: {ex.Message}");
            }
        }

        // Fungsi Filter yang sudah ada (Hitam Putih / Grayscale)
        private void GrayscaleButton_Click(object sender, RoutedEventArgs e)
        {
            ApplyFilter(img => img.CvtColor(ColorConversionCodes.BGR2GRAY).CvtColor(ColorConversionCodes.GRAY2BGR));
        }

        // Tombol Normal sekarang memanggil Reset
        private void ResetButton_Click(object sender, RoutedEventArgs e)
        {
            ApplyFilter(null); // Passing null ke ApplyFilter akan mereset
        }

        // --- Filter Baru ---

        private void ColdFilterButton_Click(object sender, RoutedEventArgs e)
        {
            ApplyFilter(ApplyColdEffect);
        }

        private void WarmFilterButton_Click(object sender, RoutedEventArgs e)
        {
            ApplyFilter(ApplyWarmEffect);
        }

        // --- Logika Filter ---

        /// <summary>
        /// Menerapkan fungsi filter ke gambar asli dan menampilkan hasilnya.
        /// Jika filterFunc null, akan mereset ke gambar asli.
        /// </summary>
        private void ApplyFilter(Func<Mat, Mat>? filterFunc)
        {
            if (_originalImage == null) return;

            // Buang gambar saat ini jika bukan gambar asli
            if (_currentImage != _originalImage)
            {
                _currentImage?.Dispose();
            }

            if (filterFunc != null)
            {
                // Terapkan filter dari gambar asli
                _currentImage = filterFunc(_originalImage);
            }
            else
            {
                // Reset ke gambar asli
                _currentImage = _originalImage.Clone();
            }

            FinalPhotoImage.Source = _currentImage?.ToBitmapSource();
        }

        /// <summary>
        /// Menerapkan efek filter dingin (meningkatkan biru, mengurangi merah).
        /// </summary>
        private Mat ApplyColdEffect(Mat input)
        {
            Mat result = input.Clone();
            Mat[] channels = Cv2.Split(result);
            // Saluran BGR: [0]=Blue, [1]=Green, [2]=Red

            // Tingkatkan Biru sedikit
            channels[0] = channels[0] * 1.1; // Gunakan angka > 1 untuk meningkatkan
            Cv2.Threshold(channels[0], channels[0], 255, 255, ThresholdTypes.Trunc); // Batasi nilai maks 255

            // Kurangi Merah sedikit
            channels[2] = channels[2] * 0.9; // Gunakan angka < 1 untuk mengurangi

            Cv2.Merge(channels, result);
            foreach (var ch in channels) ch.Dispose(); // Bersihkan channel
            return result;
        }

        /// <summary>
        /// Menerapkan efek filter hangat (meningkatkan merah & oranye, mengurangi biru).
        /// </summary>
        private Mat ApplyWarmEffect(Mat input)
        {
            Mat result = input.Clone();
            Mat[] channels = Cv2.Split(result);
            // Saluran BGR: [0]=Blue, [1]=Green, [2]=Red

            // Tingkatkan Merah
            channels[2] = channels[2] * 1.1;
            Cv2.Threshold(channels[2], channels[2], 255, 255, ThresholdTypes.Trunc);

            // Tingkatkan Hijau (sedikit untuk efek oranye)
            channels[1] = channels[1] * 1.05;
            Cv2.Threshold(channels[1], channels[1], 255, 255, ThresholdTypes.Trunc);

            // Kurangi Biru
            channels[0] = channels[0] * 0.9;

            Cv2.Merge(channels, result);
            foreach (var ch in channels) ch.Dispose();
            return result;
        }

        // --- Navigasi ---

        private void ContinueButton_Click(object sender, RoutedEventArgs e)
        {
            // TODO: Simpan _currentImage jika ada perubahan, atau gunakan _imageFilePath
            // Untuk saat ini, kita anggap pengguna ingin menyimpan filter yang diterapkan
            string finalPathToPass = _imageFilePath; // Default ke path asli

            if (_currentImage != null && _currentImage != _originalImage)
            {
                // Jika gambar diedit, simpan perubahan ke file baru (atau timpa yang lama)
                try
                {
                    // Membuat nama file baru atau menimpa file lama
                    _currentImage.SaveImage(_imageFilePath);
                    finalPathToPass = _imageFilePath;
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Gagal menyimpan perubahan filter: {ex.Message}");
                    return; // Jangan lanjutkan jika gagal menyimpan
                }
            }

            // Navigasi ke halaman Kirim & Cetak, lewatkan path file yang sudah final
            if (NavigationService != null)
            {
                NavigationService.Navigate(new SendAndPrintView(finalPathToPass));
            }
        }

        private void EditView_Unloaded(object sender, RoutedEventArgs e)
        {
            if (_currentImage != _originalImage) _currentImage?.Dispose();
            _originalImage?.Dispose();
        }
    }
}

