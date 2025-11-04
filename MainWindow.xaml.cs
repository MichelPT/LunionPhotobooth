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
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            // TODO: Sembunyikan kursor mouse untuk pengalaman layar sentuh
            //Mouse.OverrideCursor = Cursors.None;

            // Mulai aplikasi dengan menampilkan halaman pertama
            MainFrame.Navigate(new IdleView());
        }
    }
}
