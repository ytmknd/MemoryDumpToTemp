using System.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using SevenZipSharper;
using SevenZipSharper.Compression;

namespace CompressMemoryDumpToTemp;

public sealed class MainForm : Form
{
    private const string SourcePath = @"C:\Windows\MEMORY.DMP";

    private readonly Label _lblFile;
    private readonly ProgressBar _progressBar;
    private readonly Label _lblStatus;
    private readonly Button _btnOpenFolder;
    private readonly Button _btnClose;

    private string? _destPath;
    private bool _isRunning = true;

    public MainForm()
    {
        Text = "CompressMemoryDumpToTemp";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(480, 170);

        _lblFile = new Label
        {
            Text = $"圧縮対象: {SourcePath}",
            AutoEllipsis = true,
            Location = new Point(16, 16),
            Size = new Size(448, 20),
        };

        _progressBar = new ProgressBar
        {
            Style = ProgressBarStyle.Marquee,
            MarqueeAnimationSpeed = 30,
            Minimum = 0,
            Maximum = 100,
            Location = new Point(16, 44),
            Size = new Size(448, 24),
        };

        _lblStatus = new Label
        {
            Text = "圧縮を開始しています...",
            AutoEllipsis = true,
            Location = new Point(16, 76),
            Size = new Size(448, 40),
        };

        _btnOpenFolder = new Button
        {
            Text = "エクスプローラーで開く",
            Enabled = false,
            Location = new Point(16, 128),
            Size = new Size(170, 28),
        };
        _btnOpenFolder.Click += BtnOpenFolder_Click;

        _btnClose = new Button
        {
            Text = "閉じる",
            Location = new Point(392, 128),
            Size = new Size(72, 28),
        };
        _btnClose.Click += (_, _) => Close();

        Controls.AddRange([_lblFile, _progressBar, _lblStatus, _btnOpenFolder, _btnClose]);

        Shown += MainForm_Shown;
        FormClosing += MainForm_FormClosing;
    }

    private async void MainForm_Shown(object? sender, EventArgs e)
    {
        await RunCompressionAsync();
    }

    private void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        if (_isRunning)
        {
            e.Cancel = true;
            MessageBox.Show(this, "圧縮処理が完了するまでウィンドウを閉じないでください。",
                "CompressMemoryDumpToTemp", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async Task RunCompressionAsync()
    {
        try
        {
            if (!File.Exists(SourcePath))
            {
                SetFailure($"圧縮対象のファイルが見つかりません:\n{SourcePath}");
                return;
            }

            var publicDocsDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonDocuments), "MemoryDumpToTemp");
            Directory.CreateDirectory(publicDocsDir);
            var destPath = Path.Combine(publicDocsDir, $"MEMORY_{DateTime.Now:yyyyMMdd_HHmmss}.7z");

            var parameters = CompressionParameters.Default with { Level = CompressionLevel.Fast };
            using var compressor = new SevenZipCompressor(
                ArchiveFormat.SevenZip,
                parameters,
                NullLogger<SevenZipCompressor>.Instance);

            await using var sourceStream = new FileStream(
                SourcePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            await using var destStream = File.Create(destPath);

            var entries = new (string Path, Stream Content)[]
            {
                (System.IO.Path.GetFileName(SourcePath), sourceStream),
            };

            var progress = new Progress<CompressionProgress>(OnProgress);

            var result = await compressor.CompressAsync(entries, destStream, progress: progress);

            if (result.IsFailed)
            {
                destStream.Close();
                TryDelete(destPath);
                SetFailure("圧縮に失敗しました:\n" + string.Join("\n", result.Errors.Select(err => err.Message)));
                return;
            }

            _destPath = destPath;
            SetSuccess(destPath);
        }
        catch (UnauthorizedAccessException)
        {
            SetFailure($"アクセスが拒否されました。管理者権限で実行してください:\n{SourcePath}");
        }
        catch (Exception ex)
        {
            SetFailure($"エラーが発生しました:\n{ex.Message}");
        }
    }

    private void OnProgress(CompressionProgress p)
    {
        if (_progressBar.Style != ProgressBarStyle.Continuous)
        {
            _progressBar.Style = ProgressBarStyle.Continuous;
        }

        var percent = p.TotalBytes > 0
            ? (int)Math.Clamp(p.BytesProcessed * 100UL / p.TotalBytes, 0, 100)
            : 0;

        _progressBar.Value = percent;
        _lblStatus.Text = $"圧縮中... {percent}% ({FormatBytes(p.BytesProcessed)} / {FormatBytes(p.TotalBytes)})";
    }

    private void SetSuccess(string destPath)
    {
        _isRunning = false;
        _progressBar.Style = ProgressBarStyle.Continuous;
        _progressBar.Value = 100;
        _lblStatus.Text = $"圧縮が完了しました:\n{destPath}";
        _btnOpenFolder.Enabled = true;
    }

    private void SetFailure(string message)
    {
        _isRunning = false;
        _progressBar.Style = ProgressBarStyle.Continuous;
        _progressBar.Value = 0;
        _lblStatus.Text = message;
        _btnOpenFolder.Enabled = false;
    }

    private void BtnOpenFolder_Click(object? sender, EventArgs e)
    {
        if (_destPath is null || !File.Exists(_destPath))
        {
            MessageBox.Show(this, "出力ファイルが見つかりません。", "CompressMemoryDumpToTemp",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"/select,\"{_destPath}\"",
            UseShellExecute = true,
        });
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // 削除に失敗しても致命的ではないため無視する
        }
    }

    private static string FormatBytes(ulong bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes;
        var unitIndex = 0;
        while (value >= 1024 && unitIndex < units.Length - 1)
        {
            value /= 1024;
            unitIndex++;
        }
        return $"{value:0.#} {units[unitIndex]}";
    }
}
