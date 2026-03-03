using System;
using System.IO;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;

using Org.BouncyCastle.Bcpg.OpenPgp;
using Org.BouncyCastle.Bcpg;

namespace Aletheia;

public partial class MainWindow : Window
{
    private string _currentFilePath = string.Empty;
    private string _pgpSigFilePath  = string.Empty;
    private string _pgpKeyFilePath  = string.Empty;

    private string _lastHash      = string.Empty;
    private string _lastAlgorithm = string.Empty;
    private string _pgpResult     = string.Empty;

    public MainWindow() => InitializeComponent();

    // ─── Window chrome ────────────────────────────────────────────────────────
    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }
    private void Close_Click(object sender, RoutedEventArgs e) => Close();
    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void About_Click(object sender, RoutedEventArgs e)
    {
        var about = new AboutWindow { Owner = this };
        about.ShowDialog();
    }

    // ─── Drag & drop ─────────────────────────────────────────────────────────
    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop)
            ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void Window_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        var files = (string[])e.Data.GetData(DataFormats.FileDrop)!;
        if (files.Length == 0) return;

        string dropped = files[0];

        if (Directory.Exists(dropped))
        {
            MessageBox.Show("Non è possibile trascinare una cartella.", "Aletheia",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!File.Exists(dropped))
        {
            MessageBox.Show("Il file non esiste o non è accessibile.", "Aletheia",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _currentFilePath = dropped;
        _lastHash        = string.Empty;
        _lastAlgorithm   = string.Empty;
        _pgpResult       = string.Empty;
        AuthenticodeOutput.Text = "—";
        FileText.Text    = _currentFilePath;
        HashOutput.Text  = "computing...";

        await RunHashAsync();
    }

    // ─── Algorithm selector ───────────────────────────────────────────────────
    private void AlgorithmCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (AlgorithmCombo.SelectedItem is ComboBoxItem item)
        {
            bool isSha1 = item.Content?.ToString()?.StartsWith("SHA-1") == true;
            if (Sha1Warning != null)
                Sha1Warning.Visibility = isSha1 ? Visibility.Visible : Visibility.Collapsed;
        }

        if (!string.IsNullOrEmpty(_currentFilePath) && File.Exists(_currentFilePath))
        {
            HashOutput.Text = "computing...";
            _ = RunHashAsync();
        }
    }

    // ─── Hash computation ─────────────────────────────────────────────────────
    private async Task RunHashAsync()
    {
        string filePath  = _currentFilePath;
        string algorithm = GetSelectedAlgorithm();

        try
        {
            string hash = await Task.Run(() => ComputeHash(filePath, algorithm));

            if (_currentFilePath == filePath)
            {
                HashOutput.Text  = hash;
                _lastHash        = hash;
                _lastAlgorithm   = algorithm;
            }
        }
        catch (UnauthorizedAccessException)
        {
            if (_currentFilePath == filePath)
                HashOutput.Text = "Errore: accesso negato al file.";
        }
        catch (IOException ex)
        {
            if (_currentFilePath == filePath)
                HashOutput.Text = "Errore I/O: " + ex.Message;
        }
        catch (Exception ex)
        {
            if (_currentFilePath == filePath)
                HashOutput.Text = "Errore: " + ex.Message;
        }
    }

    private string GetSelectedAlgorithm()
    {
        var content = ((ComboBoxItem)AlgorithmCombo.SelectedItem!).Content?.ToString() ?? "SHA-256";
        if (content.StartsWith("SHA-512")) return "SHA512";
        if (content.StartsWith("SHA-1"))   return "SHA1";
        return "SHA256";
    }

    private static string ComputeHash(string filePath, string algorithm)
    {
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536);
        using HashAlgorithm ha = algorithm switch
        {
            "SHA512" => SHA512.Create(),
            "SHA1"   => SHA1.Create(),
            _        => SHA256.Create()
        };
        byte[] bytes = ha.ComputeHash(stream);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    // ─── Copy ─────────────────────────────────────────────────────────────────
    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(_lastHash))
            Clipboard.SetText(_lastHash);
    }

    // ─── Save report ──────────────────────────────────────────────────────────
    private void SaveReport_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_currentFilePath) || string.IsNullOrEmpty(_lastHash))
        {
            MessageBox.Show("Nessun hash disponibile da salvare.\nAttendi il completamento del calcolo.", "Aletheia",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string safeName = string.Concat(
            Path.GetFileNameWithoutExtension(_currentFilePath)
                .Split(Path.GetInvalidFileNameChars()));

        var dlg = new SaveFileDialog
        {
            Title      = "Salva report",
            Filter     = "File di testo (*.txt)|*.txt",
            FileName   = $"aletheia_report_{safeName}_{DateTime.Now:yyyyMMdd_HHmmss}.txt",
            DefaultExt = ".txt"
        };
        if (dlg.ShowDialog() != true) return;

        string ts = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        long fileSize = 0;
        try { fileSize = new FileInfo(_currentFilePath).Length; } catch { /* best effort */ }

        var sb = new StringBuilder();
        sb.AppendLine("═══════════════════════════════════════════════════");
        sb.AppendLine("                  ALETHEIA REPORT                  ");
        sb.AppendLine("═══════════════════════════════════════════════════");
        sb.AppendLine();
        sb.AppendLine($"Generato il  : {ts}");
        sb.AppendLine();
        sb.AppendLine("─── File ──────────────────────────────────────────");
        sb.AppendLine($"Nome         : {Path.GetFileName(_currentFilePath)}");
        sb.AppendLine($"Percorso     : {_currentFilePath}");
        sb.AppendLine($"Dimensione   : {fileSize:N0} byte");
        sb.AppendLine();
        sb.AppendLine("─── Hash ──────────────────────────────────────────");
        sb.AppendLine($"Algoritmo    : {_lastAlgorithm}");
        sb.AppendLine($"Hash         : {_lastHash}");
        sb.AppendLine();

        string authText = AuthenticodeOutput.Text;
        if (!string.IsNullOrWhiteSpace(authText) && authText != "—")
        {
            sb.AppendLine("─── Authenticode ──────────────────────────────────");
            sb.AppendLine($"Risultato    : {authText}");
            sb.AppendLine();
        }

        if (!string.IsNullOrEmpty(_pgpResult))
        {
            sb.AppendLine("─── PGP ───────────────────────────────────────────");
            sb.AppendLine(_pgpResult);
            if (!string.IsNullOrEmpty(_pgpSigFilePath))
                sb.AppendLine($"File firma   : {_pgpSigFilePath}");
            if (!string.IsNullOrEmpty(_pgpKeyFilePath))
                sb.AppendLine($"Chiave       : {_pgpKeyFilePath}");
            sb.AppendLine();
        }

        sb.AppendLine("═══════════════════════════════════════════════════");

        try
        {
            File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            MessageBox.Show($"Report salvato in:\n{dlg.FileName}", "Aletheia",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Impossibile salvare il file:\n{ex.Message}", "Aletheia",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // ─── Export TXT ──────────────────────────────────────────────────────────
    private async void ExportTxt_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_currentFilePath) || string.IsNullOrEmpty(_lastHash))
        {
            MessageBox.Show("Nessun hash disponibile da esportare.\nAttendi il completamento del calcolo.", "Aletheia",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string fileName   = Path.GetFileName(_currentFilePath);
        string tsIso      = DateTimeOffset.Now.ToString("yyyy-MM-ddTHH:mm:sszzz");
        string algo       = string.IsNullOrEmpty(_lastAlgorithm) ? GetSelectedAlgorithm() : _lastAlgorithm;
        string defaultOut = string.Concat($"{fileName}.{algo}.hash.txt".Split(Path.GetInvalidFileNameChars()));

        var dlg = new SaveFileDialog
        {
            Title           = "Esporta hash in TXT",
            Filter          = "File di testo (*.txt)|*.txt",
            FileName        = defaultOut,
            DefaultExt      = ".txt",
            AddExtension    = true,
            OverwritePrompt = true
        };
        if (dlg.ShowDialog() != true) return;

        var sb = new StringBuilder();
        sb.AppendLine(fileName);
        sb.AppendLine(_lastHash);
        sb.AppendLine(tsIso);

        try
        {
            await File.WriteAllTextAsync(dlg.FileName, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            MessageBox.Show($"File TXT creato:\n{dlg.FileName}", "Aletheia",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Errore export TXT:\n{ex.Message}", "Aletheia",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // ─── Authenticode ─────────────────────────────────────────────────────────
    // FIX v1.0.1: spostato su async/await + Task.Run.
    // X509Chain.Build() fa chiamate di rete (CRL/OCSP online revocation check)
    // che potevano bloccare il thread UI anche per più secondi.
    private async void VerifyAuthenticode_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_currentFilePath) || !File.Exists(_currentFilePath))
        {
            AuthenticodeOutput.Text = "Nessun file caricato.";
            return;
        }

        string ext = Path.GetExtension(_currentFilePath).ToLowerInvariant();
        bool isPe  = ext is ".exe" or ".dll" or ".msi" or ".cab" or ".sys" or ".ocx";
        if (!isPe)
        {
            AuthenticodeOutput.Text = "⚠ Authenticode applicabile solo a file PE (.exe/.dll/…)";
            return;
        }

        var btn = (System.Windows.Controls.Button)sender;
        btn.IsEnabled           = false;
        AuthenticodeOutput.Text = "verifying...";

        string filePath = _currentFilePath;

        try
        {
            var r = await Task.Run(() =>
            {
                var cert  = X509Certificate.CreateFromSignedFile(filePath);
                var cert2 = new X509Certificate2(cert);
                bool chainValid;
                using (var chain = new X509Chain())
                {
                    chain.ChainPolicy.RevocationMode    = X509RevocationMode.Online;
                    chain.ChainPolicy.VerificationFlags = X509VerificationFlags.NoFlag;
                    chainValid = chain.Build(cert2);
                }
                string subject = cert2.GetNameInfo(X509NameType.SimpleName, false);
                string expiry  = cert2.GetExpirationDateString();
                bool expired   = cert2.NotAfter < DateTime.Now;
                bool isValid   = chainValid && !expired;
                string notes   = expired
                    ? "⚠ Il certificato risulta scaduto."
                    : (!chainValid ? "⚠ La catena di certificazione non è valida." : "");
                return (cert2, isValid, subject, expiry, expired, chainValid, notes);
            });

            if (_currentFilePath != filePath) return;

            AuthenticodeOutput.Text = r.isValid
                ? $"✔ Valida — {r.subject} (scade: {r.expiry})"
                : $"⚠ {(r.expired ? "Scaduto" : "Catena non valida")} — {r.subject}";

            var win = new SignatureResultWindow(
                r.isValid,
                r.cert2.Thumbprint,
                r.subject,
                r.cert2.SignatureAlgorithm.FriendlyName ?? "N/A",
                $"scade: {r.expiry}",
                r.notes,
                "Authenticode") { Owner = this };
            win.ShowDialog();
        }
        catch (Exception ex) when (ex is CryptographicException or FileNotFoundException)
        {
            if (_currentFilePath == filePath)
                AuthenticodeOutput.Text = "✘ Nessuna firma Authenticode trovata.";

            var win = new SignatureResultWindow(
                false, "—", "—", "—", "—",
                "Nessuna firma Authenticode trovata nel file.",
                "Authenticode") { Owner = this };
            win.ShowDialog();
        }
        catch (Exception ex)
        {
            if (_currentFilePath == filePath)
                AuthenticodeOutput.Text = "Errore: " + ex.Message;
        }
        finally
        {
            btn.IsEnabled = true;
        }
    }

    // ─── PGP browse ───────────────────────────────────────────────────────────
    private void BrowsePgp_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title  = "Seleziona file firma PGP",
            Filter = "File firma PGP (*.sig;*.asc)|*.sig;*.asc|Tutti i file (*.*)|*.*"
        };
        if (dlg.ShowDialog() == true)
        {
            _pgpSigFilePath = dlg.FileName;
            PgpSigPath.Text = dlg.FileName;
            _pgpResult      = string.Empty;
        }
    }

    private void BrowsePgpKey_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title  = "Seleziona chiave pubblica PGP",
            Filter = "Chiave pubblica PGP (*.asc;*.gpg;*.pgp)|*.asc;*.gpg;*.pgp|Tutti i file (*.*)|*.*"
        };
        if (dlg.ShowDialog() == true)
        {
            _pgpKeyFilePath = dlg.FileName;
            PgpKeyPath.Text = dlg.FileName;
            _pgpResult      = string.Empty;
        }
    }

    // ─── PGP verify ──────────────────────────────────────────────────────────
    // FIX v1.0.1: spostato su async/await + Task.Run.
    // Lettura file, parsing PGP e crypto erano tutti sincroni sul thread UI.
    private async void VerifyPgp_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_currentFilePath) || !File.Exists(_currentFilePath))
        { MessageBox.Show("Trascina prima un file da verificare.", "Aletheia", MessageBoxButton.OK, MessageBoxImage.Warning); return; }

        if (string.IsNullOrEmpty(_pgpSigFilePath) || !File.Exists(_pgpSigFilePath))
        { MessageBox.Show("Seleziona il file firma (.sig/.asc).", "Aletheia", MessageBoxButton.OK, MessageBoxImage.Warning); return; }

        if (string.IsNullOrEmpty(_pgpKeyFilePath) || !File.Exists(_pgpKeyFilePath))
        { MessageBox.Show("Seleziona la chiave pubblica (.asc).", "Aletheia", MessageBoxButton.OK, MessageBoxImage.Warning); return; }

        if (new FileInfo(_pgpKeyFilePath).Length > 10 * 1024 * 1024)
        { MessageBox.Show("Il file della chiave pubblica è troppo grande (max 10 MB).", "Aletheia", MessageBoxButton.OK, MessageBoxImage.Warning); return; }

        var btn = (System.Windows.Controls.Button)sender;
        btn.IsEnabled = false;

        string filePath    = _currentFilePath;
        string sigFilePath = _pgpSigFilePath;
        string keyFilePath = _pgpKeyFilePath;

        try
        {
            var result = await Task.Run(() => RunPgpVerify(filePath, sigFilePath, keyFilePath));

            if (_currentFilePath != filePath) return;

            if (result.WeakAlgorithm)
            {
                MessageBox.Show(
                    $"⚠ La firma usa {result.AlgorithmName}, considerato crittograficamente debole.\n\nLa verifica viene eseguita ma il risultato non è affidabile per scopi di sicurezza.",
                    "Aletheia — Avviso sicurezza",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }

            _pgpResult = $"{(result.Valid ? "✔ VALIDA" : "✘ NON VALIDA")} | Key ID: {result.KeyIdHex} | {result.SignerInfo} | {result.AlgorithmName} | {result.CreationTime:yyyy-MM-dd HH:mm:ss}";

            var win = new SignatureResultWindow(
                result.Valid,
                result.KeyIdHex,
                result.SignerInfo,
                result.AlgorithmName,
                result.CreationTime.ToString("yyyy-MM-dd HH:mm:ss"),
                result.Notes,
                "PGP") { Owner = this };
            win.ShowDialog();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Errore durante la verifica PGP:\n\n" + ex.Message,
                "Aletheia — PGP", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn.IsEnabled = true;
        }
    }

    // ─── PGP core logic (eseguito su background thread) ──────────────────────
    private record PgpVerifyResult(
        bool     Valid,
        string   KeyIdHex,
        string   SignerInfo,
        string   AlgorithmName,
        DateTime CreationTime,
        string   Notes,
        bool     WeakAlgorithm);

    private static PgpVerifyResult RunPgpVerify(string filePath, string sigFilePath, string keyFilePath)
    {
        // 1. Carica la firma
        PgpSignature? sig = null;
        using (var sigStream = PgpUtilities.GetDecoderStream(File.OpenRead(sigFilePath)))
        {
            var pgpFact = new PgpObjectFactory(sigStream);
            var obj     = pgpFact.NextPgpObject();
            if (obj is PgpCompressedData compressed)
            {
                pgpFact = new PgpObjectFactory(compressed.GetDataStream());
                obj     = pgpFact.NextPgpObject();
            }
            if (obj is PgpSignatureList sigList && sigList.Count > 0)
                sig = sigList[0];
        }

        if (sig == null)
            throw new Exception("Nessuna firma trovata nel file .sig/.asc.");

        bool weakAlgorithm = sig.HashAlgorithm is HashAlgorithmTag.MD5 or HashAlgorithmTag.Sha1;

        // 2. Carica tutte le chiavi
        var allKeys = new System.Collections.Generic.List<PgpPublicKey>();
        using (var keyStream = PgpUtilities.GetDecoderStream(File.OpenRead(keyFilePath)))
        {
            var bundle = new PgpPublicKeyRingBundle(keyStream);
            foreach (PgpPublicKeyRing ring in bundle.GetKeyRings())
                foreach (PgpPublicKey key in ring.GetPublicKeys())
                    allKeys.Add(key);
        }

        if (allKeys.Count == 0)
            throw new Exception("Nessuna chiave pubblica trovata nel file.");

        // 3. Trova la chiave corrispondente al Key ID della firma
        PgpPublicKey publicKey =
            allKeys.Find(k => k.KeyId == sig.KeyId) ??
            allKeys.Find(k => !k.IsEncryptionKey) ??
            allKeys[0];

        bool exactMatch = publicKey.KeyId == sig.KeyId;
        bool keyExpired = publicKey.GetValidSeconds() > 0 &&
                          publicKey.CreationTime.AddSeconds(publicKey.GetValidSeconds()) < DateTime.UtcNow;

        // 4. Verifica firma
        sig.InitVerify(publicKey);
        using (var dataStream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536))
        {
            byte[] buf = new byte[65536];
            int read;
            while ((read = dataStream.Read(buf, 0, buf.Length)) > 0)
                sig.Update(buf, 0, read);
        }

        bool valid        = sig.Verify();
        string keyIdHex   = sig.KeyId.ToString("X16");
        string signerInfo = ExtractSignerInfo(keyFilePath, sig.KeyId);
        string algoName   = HashAlgorithmTagToString(sig.HashAlgorithm);

        string notes = (!exactMatch ? "⚠ Key ID non corrisponde esattamente — usata chiave più simile disponibile" : "") +
                       (keyExpired ? (exactMatch ? "" : "\n") + "⚠ La chiave pubblica risulta scaduta" : "");

        return new PgpVerifyResult(valid, keyIdHex, signerInfo, algoName, sig.CreationTime, notes, weakAlgorithm);
    }

    // ─── Helpers ──────────────────────────────────────────────────────────────
    private static string ExtractSignerInfo(string keyFilePath, long keyId)
    {
        try
        {
            using var keyStream = PgpUtilities.GetDecoderStream(File.OpenRead(keyFilePath));
            var bundle = new PgpPublicKeyRingBundle(keyStream);

            foreach (PgpPublicKeyRing ring in bundle.GetKeyRings())
                foreach (PgpPublicKey key in ring.GetPublicKeys())
                    if (key.KeyId == keyId)
                        foreach (string uid in key.GetUserIds())
                            return uid;

            foreach (PgpPublicKeyRing ring in bundle.GetKeyRings())
                foreach (PgpPublicKey key in ring.GetPublicKeys())
                    if (key.IsMasterKey)
                        foreach (string uid in key.GetUserIds())
                            return uid;
        }
        catch { /* best effort */ }
        return "(informazioni non disponibili)";
    }

    private static string HashAlgorithmTagToString(HashAlgorithmTag tag) => tag switch
    {
        HashAlgorithmTag.Sha256    => "SHA-256",
        HashAlgorithmTag.Sha512    => "SHA-512",
        HashAlgorithmTag.Sha384    => "SHA-384",
        HashAlgorithmTag.Sha224    => "SHA-224",
        HashAlgorithmTag.Sha1      => "SHA-1 ⚠",
        HashAlgorithmTag.RipeMD160 => "RIPEMD-160",
        HashAlgorithmTag.MD5       => "MD5 ⚠",
        _                          => tag.ToString()
    };
}
