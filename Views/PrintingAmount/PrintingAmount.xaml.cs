using PhotoboothApp.Views.Payment;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace PhotoboothApp.Views.PrintingAmount
{
    /// <summary>
    /// Interaction logic for PrintingAmount.xaml
    /// </summary>
    public partial class PrintingAmount : Page
    {
        // Variable to hold the current number of prints
        private int _printAmount = 1;
        private const int MAX_PRINTS = 10; // Sets a maximum limit
        private const int MIN_PRINTS = 1;  // Sets a minimum limit
        private string? _voucherCode;

        public PrintingAmount(string? voucherCode = null)
        {
            InitializeComponent();
            _voucherCode = voucherCode;
            UpdateAmountText();
        }

        private void PlusButton_Click(object sender, RoutedEventArgs e)
        {
            if (_printAmount < MAX_PRINTS)
            {
                _printAmount++;
                UpdateAmountText();
            }
        }

        private void MinusButton_Click(object sender, RoutedEventArgs e)
        {
            if (_printAmount > MIN_PRINTS)
            {
                _printAmount--;
                UpdateAmountText();
            }
        }

        private void NextButton_Click(object sender, RoutedEventArgs e)
        {
            // Instead of showing a message, navigate to the PaymentView
            // and pass the `_printAmount` to its constructor.
            if (_voucherCode != null)
            {
                this.NavigationService?.Navigate(new PaymentView(_printAmount, _voucherCode));
            }
            else
            {
                this.NavigationService?.Navigate(new PaymentView(_printAmount));
            }
        }

        /// <summary>
        /// Updates the TextBlock on the screen with the current amount.
        /// </summary>
        private void UpdateAmountText()
        {
            AmountText.Text = _printAmount.ToString();
        }
    }
}