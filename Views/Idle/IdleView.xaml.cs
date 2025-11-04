using System.Windows;
using System.Windows.Controls;
using LunionPhotobooth.Views.Voucher;
using PhotoboothApp.Views.PrintingAmount;

namespace PhotoboothApp.Views.Idle
{
    public partial class IdleView : Page
    {
        public IdleView()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Event handler untuk tombol Start - navigasi ke PrintingAmount
        /// </summary>
        private void StartButton_Click(object sender, RoutedEventArgs e)
        {
            var printingAmountPage = new PhotoboothApp.Views.PrintingAmount.PrintingAmount();

            if (this.NavigationService != null)
            {
                this.NavigationService.Navigate(printingAmountPage);
            }
        }

        /// <summary>
        /// Event handler untuk tombol Use Voucher
        /// Anda bisa menambahkan logika untuk halaman voucher di sini
        /// </summary>
        private void UseVoucherButton_Click(object sender, RoutedEventArgs e)
        {
            // TODO: Implementasi navigasi ke halaman voucher
            // Contoh:
            VoucherPage voucherPage = new VoucherPage();
            this.NavigationService?.Navigate(voucherPage);

        }
    }
}