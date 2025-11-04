using PhotoboothApp.Services;
using PhotoboothApp.Windows;
using System.Threading.Tasks;
using System.Windows;

namespace PhotoboothApp
{
    public partial class App : Application
    {
        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // 1. Atur ShutdownMode seperti sebelumnya.
            Application.Current.ShutdownMode = ShutdownMode.OnMainWindowClose;

            // --- PERBAIKAN: Ubah Urutan ---

            // 2. Buat instance MainWindow Anda terlebih dahulu, tapi JANGAN TAMPILKAN.
            MainWindow mainWindow = new MainWindow();

            // 3. Tetapkan sebagai MainWindow EKSPLISIT sebelum jendela lain muncul.
            Application.Current.MainWindow = mainWindow;

            // 4. SEKARANG, tampilkan downloadWindow. 
            //    Karena MainWindow sudah ditetapkan, jendela ini hanya dialog biasa.
            var downloadWindow = new DownloadFramesWindow();
            downloadWindow.ShowDialog();

            // 5. Setelah downloadWindow ditutup, barulah tampilkan MainWindow yang asli.
            mainWindow.Show();

            // 6. Inisialisasi kamera di latar belakang.
            await Task.Run(() => CameraService.Instance.InitializeAsync(0));
        }

        protected override void OnExit(ExitEventArgs e)
        {
            CameraService.Instance.Stop();
            base.OnExit(e);
        }
    }
}
