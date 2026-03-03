using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Aletheia;

public partial class SignatureResultWindow : Window
{
    public SignatureResultWindow(bool valid, string keyId, string signer, string algorithm, string date, string notes = "", string type = "PGP")
    {
        InitializeComponent();

        if (valid)
        {
            ResultBadge.Background = (LinearGradientBrush)Resources["BrushValid"];
            ResultIcon.Text  = "✔";
            ResultText.Text  = "Firma Valida";
        }
        else
        {
            ResultBadge.Background = (LinearGradientBrush)Resources["BrushInvalid"];
            ResultIcon.Text  = "✘";
            ResultText.Text  = "Firma NON Valida";
        }

        TxtKeyId.Text     = keyId;
        TxtSigner.Text    = signer;
        TxtAlgorithm.Text = algorithm;
        TxtDate.Text      = date;
        TxtType.Text      = type;

        if (!string.IsNullOrWhiteSpace(notes))
        {
            TxtNotes.Text       = notes;
            TxtNotes.Visibility = Visibility.Visible;
        }
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
