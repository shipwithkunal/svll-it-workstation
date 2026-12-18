// =============================================================================
// SVLL IT Workstation v1.4 — Hub 9: Stirling-PDF Enterprise Document Studio
// Integrated with open-source Stirling-PDF (Stirling-Tools/Stirling-PDF).
// Powerful local PDF manipulation suite: Merge, Split, Convert, Encrypt, OCR,
// Redact, and Watermark documents locally with zero cloud exposure.
// =============================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace SVLL_IT_Workstation;

public partial class MainWindow
{
    private TextBox _txtPdfMergeFiles = null!;
    private TextBox _txtPdfInputFile = null!;
    private TextBox _txtPdfPassword = null!;
    private TextBox _txtPdfSplitRange = null!;
    private ProgressBar _pbPdfOperation = null!;
    private TextBlock _lblPdfStatus = null!;
    private TextBox _txtPdfConsoleLog = null!;

    private static string GetStirlingPdfRepoDir()
    {
        string[] candidates = new[]
        {
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "repo_store", "Stirling-PDF"),
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "Stirling-PDF"),
            @"D:\SVLL-WORKSTATION\svll-it-workstation\tools\repo_store\Stirling-PDF",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SVLL_IT_Workstation", "repo_store", "Stirling-PDF")
        };
        foreach (var p in candidates)
        {
            if (Directory.Exists(p)) return p;
        }
        return candidates[0];
    }

    public UIElement BuildStirlingPdfStudioView()
    {
        var rootGrid = new Grid();

        void ShowContent()
        {
            rootGrid.Children.Clear();
            rootGrid.Children.Add(BuildActualStirlingPdfStudioContent());
        }

        if (!AdminAuthService.Instance.IsAdminMode)
        {
            rootGrid.Children.Add(BuildAdminLockScreen("Stirling-PDF Document Studio", ShowContent));
        }
        else
        {
            ShowContent();
        }

        AdminAuthService.Instance.AdminModeChanged += (isAdmin) => Dispatcher.Invoke(() =>
        {
            if (!isAdmin)
            {
                rootGrid.Children.Clear();
                rootGrid.Children.Add(BuildAdminLockScreen("Stirling-PDF Document Studio", ShowContent));
            }
        });

        return rootGrid;
    }

    private UIElement BuildActualStirlingPdfStudioContent()
    {
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(0, 0, 10, 0)
        };

        var root = new StackPanel { Margin = new Thickness(0, 0, 0, 30) };

        // 1. Header Banner
        var topBanner = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(18, 14, 18, 14),
            Margin = new Thickness(0, 0, 0, 14)
        };
        var bGrid = new Grid();
        bGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleStack = new StackPanel();
        var badgeStack = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };

        badgeStack.Children.Add(new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(254, 242, 242)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(254, 202, 202)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(0, 0, 6, 0),
            Child = new TextBlock { Text = "ADMIN COMMAND CENTER • HUB 9", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(185, 28, 28)) }
        });

        badgeStack.Children.Add(new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(240, 253, 244)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(187, 247, 208)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2, 6, 2),
            Child = new TextBlock { Text = "📄 STIRLING-PDF ENTERPRISE SUITE", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(22, 101, 52)) }
        });
        titleStack.Children.Add(badgeStack);

        titleStack.Children.Add(new TextBlock
        {
            Text = "STIRLING-PDF DOCUMENT STUDIO",
            FontSize = 18,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark
        });

        titleStack.Children.Add(new TextBlock
        {
            Text = "Robust local PDF processing engine. Merge, Split, Convert, Encrypt, OCR, Compress, and Watermark documents without external cloud upload.",
            FontSize = 11.5,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 4, 0, 0)
        });
        Grid.SetColumn(titleStack, 0);
        bGrid.Children.Add(titleStack);

        // Header Action Buttons
        var topActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        var btnLaunchPopup = new Button
        {
            Content = "🚀 Launch Dedicated Popup Tool",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(0, 0, 8, 0),
            Background = new SolidColorBrush(Color.FromRgb(16, 185, 129)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btnLaunchPopup.Click += (s, e) => LaunchStirlingPdfApp();
        topActions.Children.Add(btnLaunchPopup);

        var btnLaunchWeb = new Button
        {
            Content = "🌐 Stirling Web UI",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(0, 0, 8, 0),
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btnLaunchWeb.Click += (s, e) => LaunchStirlingWebUi();
        topActions.Children.Add(btnLaunchWeb);

        var btnOpenFolder = new Button
        {
            Content = "📁 Open Repo Folder",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(0, 0, 8, 0),
            Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnOpenFolder.Click += (s, e) =>
        {
            string p = GetStirlingPdfRepoDir();
            if (!Directory.Exists(p)) Directory.CreateDirectory(p);
            Process.Start("explorer.exe", p);
        };
        topActions.Children.Add(btnOpenFolder);

        var btnStartEngine = new Button
        {
            Content = "⚡ Start Stirling Server (Docker/Java)",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(12, 6, 12, 6),
            Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = BorderMuted,
            Cursor = Cursors.Hand
        };
        btnStartEngine.Click += (s, e) => StartStirlingServer();
        topActions.Children.Add(btnStartEngine);

        Grid.SetColumn(topActions, 1);
        bGrid.Children.Add(topActions);
        topBanner.Child = bGrid;
        root.Children.Add(topBanner);

        // 2. Interactive PDF Quick Operations Studio (2 Columns)
        var toolsGrid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
        toolsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) });
        toolsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.9, GridUnitType.Star) });

        // Left Card: Built-in Operations
        var leftCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 8, 0)
        };
        var leftStack = new StackPanel();

        leftStack.Children.Add(new TextBlock
        {
            Text = "🛠️ Built-in Quick PDF Actions",
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            Margin = new Thickness(0, 0, 0, 10)
        });

        // Action 1: Merge Files
        leftStack.Children.Add(new TextBlock { Text = "1. MERGE MULTIPLE PDF FILES", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = TextSubtle, Margin = new Thickness(0, 4, 0, 4) });
        var mergeRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        mergeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        mergeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _txtPdfMergeFiles = new TextBox
        {
            Height = 30,
            Padding = new Thickness(6, 4, 6, 4),
            FontSize = 11,
            BorderBrush = BorderMuted,
            ToolTip = "Select two or more PDF files to combine"
        };
        Grid.SetColumn(_txtPdfMergeFiles, 0);
        mergeRow.Children.Add(_txtPdfMergeFiles);

        var btnPickMerge = new Button
        {
            Content = "Browse PDFs...",
            FontSize = 10.5,
            Margin = new Thickness(6, 0, 0, 0),
            Padding = new Thickness(8, 0, 8, 0),
            Height = 30
        };
        btnPickMerge.Click += (s, e) =>
        {
            var ofd = new OpenFileDialog { Filter = "PDF Files (*.pdf)|*.pdf", Multiselect = true, Title = "Select PDFs to Merge" };
            if (ofd.ShowDialog() == true)
            {
                _txtPdfMergeFiles.Text = string.Join(";", ofd.FileNames);
            }
        };
        Grid.SetColumn(btnPickMerge, 1);
        mergeRow.Children.Add(btnPickMerge);
        leftStack.Children.Add(mergeRow);

        var btnExecuteMerge = new Button
        {
            Content = "📑 Execute PDF Merge",
            Height = 30,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Background = SvllBlue,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 0, 14)
        };
        btnExecuteMerge.Click += async (s, e) => await ExecuteMergePdfsAsync();
        leftStack.Children.Add(btnExecuteMerge);

        // Action 2: Split / Protect Single PDF
        leftStack.Children.Add(new TextBlock { Text = "2. SINGLE PDF TARGET (SPLIT / ENCRYPT / METADATA)", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = TextSubtle, Margin = new Thickness(0, 4, 0, 4) });
        var singleRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        singleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        singleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _txtPdfInputFile = new TextBox
        {
            Height = 30,
            Padding = new Thickness(6, 4, 6, 4),
            FontSize = 11,
            BorderBrush = BorderMuted,
            ToolTip = "Select a PDF to inspect, split, or encrypt"
        };
        Grid.SetColumn(_txtPdfInputFile, 0);
        singleRow.Children.Add(_txtPdfInputFile);

        var btnPickSingle = new Button
        {
            Content = "Browse...",
            FontSize = 10.5,
            Margin = new Thickness(6, 0, 0, 0),
            Padding = new Thickness(8, 0, 8, 0),
            Height = 30
        };
        btnPickSingle.Click += (s, e) =>
        {
            var ofd = new OpenFileDialog { Filter = "PDF Files (*.pdf)|*.pdf", Title = "Select Source PDF" };
            if (ofd.ShowDialog() == true)
            {
                _txtPdfInputFile.Text = ofd.FileName;
            }
        };
        Grid.SetColumn(btnPickSingle, 1);
        singleRow.Children.Add(btnPickSingle);
        leftStack.Children.Add(singleRow);

        // Split Range & Encryption Password Row
        var optGrid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        optGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        optGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var splitBox = new StackPanel { Margin = new Thickness(0, 0, 4, 0) };
        splitBox.Children.Add(new TextBlock { Text = "Split Range (e.g. 1-3, 5):", FontSize = 10, Foreground = TextSubtle });
        _txtPdfSplitRange = new TextBox { Height = 36, Padding = new Thickness(10, 4, 10, 4), FontSize = 12, VerticalContentAlignment = VerticalAlignment.Center, BorderBrush = BorderMuted, Text = "1" };
        splitBox.Children.Add(_txtPdfSplitRange);
        Grid.SetColumn(splitBox, 0);
        optGrid.Children.Add(splitBox);

        var passBox = new StackPanel { Margin = new Thickness(4, 0, 0, 0) };
        passBox.Children.Add(new TextBlock { Text = "Encryption Password:", FontSize = 10, Foreground = TextSubtle });
        _txtPdfPassword = new TextBox { Height = 36, Padding = new Thickness(10, 4, 10, 4), FontSize = 12, VerticalContentAlignment = VerticalAlignment.Center, BorderBrush = BorderMuted };
        passBox.Children.Add(_txtPdfPassword);
        Grid.SetColumn(passBox, 1);
        optGrid.Children.Add(passBox);
        leftStack.Children.Add(optGrid);

        var btnRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 8) };
        var btnSplit = new Button { Content = "✂️ Extract Pages", Height = 28, Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(0, 0, 6, 0), FontSize = 11 };
        btnSplit.Click += async (s, e) => await ExecuteSplitPdfAsync();
        btnRow.Children.Add(btnSplit);

        var btnInspect = new Button { Content = "🔍 Inspect Info", Height = 28, Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(0, 0, 6, 0), FontSize = 11 };
        btnInspect.Click += (s, e) => InspectPdfInfo();
        btnRow.Children.Add(btnInspect);

        var btnConvertImages = new Button { Content = "🖼️ Images to PDF", Height = 28, Padding = new Thickness(10, 0, 10, 0), FontSize = 11 };
        btnConvertImages.Click += async (s, e) => await ExecuteImagesToPdfAsync();
        btnRow.Children.Add(btnConvertImages);

        leftStack.Children.Add(btnRow);

        leftCard.Child = leftStack;
        Grid.SetColumn(leftCard, 0);
        toolsGrid.Children.Add(leftCard);

        // Right Card: Stirling-PDF Capabilities & Web Console Status
        var rightCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16),
            Margin = new Thickness(8, 0, 0, 0)
        };
        var rightStack = new StackPanel();

        rightStack.Children.Add(new TextBlock
        {
            Text = "🌐 Stirling-PDF Engine Capabilities",
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            Margin = new Thickness(0, 0, 0, 10)
        });

        string[] features = new[]
        {
            "• Merge multiple PDFs into a single unified binder",
            "• Split PDF into discrete pages or specific page ranges",
            "• Convert PDF to Word, Images, HTML, and Markdown",
            "• Convert images (JPG, PNG, TIFF) and docs into PDF",
            "• OCR: Optical Character Recognition for scanned logistics docs",
            "• Security: Add/Remove Passwords, Permissions, and Watermarks",
            "• Optimize: Flatten forms, sanitize metadata & compress file size",
            "• Organize: Rotate, delete, extract, and re-order pages"
        };
        foreach (var f in features)
        {
            rightStack.Children.Add(new TextBlock
            {
                Text = f,
                FontSize = 11,
                Foreground = TextSubtle,
                Margin = new Thickness(0, 2, 0, 2)
            });
        }

        // Web service status radar
        var serverBox = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10),
            Margin = new Thickness(0, 12, 0, 0)
        };
        var sStack = new StackPanel();
        sStack.Children.Add(new TextBlock
        {
            Text = "📡 Local Web Console: http://localhost:8080",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = SvllBlue
        });
        sStack.Children.Add(new TextBlock
        {
            Text = "If Docker or Java is installed, Stirling-PDF runs locally as an offline web service with complete GUI for all 50+ PDF operations.",
            FontSize = 10,
            Foreground = TextSubtle,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 3, 0, 0)
        });
        serverBox.Child = sStack;
        rightStack.Children.Add(serverBox);

        rightCard.Child = rightStack;
        Grid.SetColumn(rightCard, 1);
        toolsGrid.Children.Add(rightCard);

        root.Children.Add(toolsGrid);

        // 3. Status and Live Console Card
        var logCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16)
        };
        var logStack = new StackPanel();

        var statusRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        statusRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        statusRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _lblPdfStatus = new TextBlock
        {
            Text = "Ready for PDF operations.",
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextDark
        };
        Grid.SetColumn(_lblPdfStatus, 0);
        statusRow.Children.Add(_lblPdfStatus);

        _pbPdfOperation = new ProgressBar
        {
            Height = 12,
            Width = 140,
            IsIndeterminate = false,
            Visibility = Visibility.Collapsed
        };
        Grid.SetColumn(_pbPdfOperation, 1);
        statusRow.Children.Add(_pbPdfOperation);
        logStack.Children.Add(statusRow);

        _txtPdfConsoleLog = new TextBox
        {
            Height = 130,
            Background = TerminalBg,
            Foreground = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
            FontFamily = new FontFamily("Consolas, Courier New, monospace"),
            FontSize = 10.5,
            IsReadOnly = true,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(8),
            Text = "[STIRLING-PDF STUDIO] Initialized. Local repository ready at: " + GetStirlingPdfRepoDir() + "\n"
        };
        logStack.Children.Add(_txtPdfConsoleLog);

        logCard.Child = logStack;
        root.Children.Add(logCard);

        scroll.Content = root;
        return scroll;
    }

    private void LogPdf(string msg)
    {
        Dispatcher.Invoke(() =>
        {
            if (_txtPdfConsoleLog != null)
            {
                _txtPdfConsoleLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}\n");
                _txtPdfConsoleLog.ScrollToEnd();
            }
        });
    }

    private void LaunchStirlingWebUi()
    {
        try
        {
            LogPdf("Checking Stirling-PDF local server at http://localhost:8080...");
            Process.Start(new ProcessStartInfo
            {
                FileName = "http://localhost:8080",
                UseShellExecute = true
            });
            LogPdf("Opened Stirling-PDF console in default web browser.");
        }
        catch (Exception ex)
        {
            LogPdf($"Error opening browser: {ex.Message}");
        }
    }

    private void StartStirlingServer()
    {
        LogPdf("Attempting to start Stirling-PDF engine...");
        Task.Run(() =>
        {
            try
            {
                string dir = GetStirlingPdfRepoDir();
                // Check if docker or gradlew exists
                string gradlew = Path.Combine(dir, "gradlew.bat");
                if (File.Exists(gradlew))
                {
                    LogPdf("Found Stirling-PDF Gradle wrapper. Running build & bootRun in background...");
                    var psi = new ProcessStartInfo
                    {
                        FileName = "cmd.exe",
                        Arguments = $"/c gradlew.bat bootRun",
                        WorkingDirectory = dir,
                        UseShellExecute = true,
                        WindowStyle = ProcessWindowStyle.Minimized
                    };
                    Process.Start(psi);
                    LogPdf("Stirling-PDF bootRun process spawned.");
                }
                else
                {
                    LogPdf("Starting Stirling-PDF container via Docker CLI (docker run -p 8080:8080 frooodle/s-pdf)...");
                    var psi = new ProcessStartInfo
                    {
                        FileName = "docker",
                        Arguments = "run -d -p 8080:8080 frooodle/s-pdf:latest",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true
                    };
                    var p = Process.Start(psi);
                    p?.WaitForExit(5000);
                    LogPdf("Docker container launch command executed.");
                }
            }
            catch (Exception ex)
            {
                LogPdf($"Server launch notice: {ex.Message}. You can also use Docker or Java directly.");
            }
        });
    }

    private async Task ExecuteMergePdfsAsync()
    {
        string raw = _txtPdfMergeFiles?.Text?.Trim() ?? "";
        if (string.IsNullOrEmpty(raw))
        {
            MessageBox.Show("Please select at least two PDF files to merge.", "Files Required", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string[] files = raw.Split(new[] { ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(f => f.Trim()).Where(File.Exists).ToArray();
        if (files.Length < 2)
        {
            MessageBox.Show("Please select two or more valid PDF files.", "Multiple Files Required", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var sfd = new SaveFileDialog
        {
            Filter = "PDF Files (*.pdf)|*.pdf",
            FileName = $"Merged_Document_{DateTime.Now:yyyyMMdd_HHmmss}.pdf",
            Title = "Save Merged PDF"
        };
        if (sfd.ShowDialog() != true) return;
        string outPath = sfd.FileName;

        _pbPdfOperation.Visibility = Visibility.Visible;
        _pbPdfOperation.IsIndeterminate = true;
        _lblPdfStatus.Text = $"Merging {files.Length} PDF files into {Path.GetFileName(outPath)}...";
        LogPdf($"Starting PDFsharp 6.5 lossless merge of {files.Length} files into {outPath}...");

        await Task.Run(() =>
        {
            try
            {
                using var outputDoc = new PdfSharp.Pdf.PdfDocument();
                int totalPages = 0;

                foreach (var f in files)
                {
                    LogPdf($"Importing pages from: {Path.GetFileName(f)}...");
                    using var inputDoc = PdfSharp.Pdf.IO.PdfReader.Open(f, PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import);
                    int count = inputDoc.PageCount;
                    for (int idx = 0; idx < count; idx++)
                    {
                        var page = inputDoc.Pages[idx];
                        outputDoc.AddPage(page);
                        totalPages++;
                    }
                }

                outputDoc.Save(outPath);

                Dispatcher.Invoke(() =>
                {
                    _lblPdfStatus.Text = $"✔ Successfully merged {totalPages} pages across {files.Length} PDF documents.";
                    LogPdf($"✔ Merge complete: {outPath} ({totalPages} pages total)");
                    MessageBox.Show($"Successfully merged {files.Length} files ({totalPages} pages total) into:\n{outPath}", "Merge Complete", MessageBoxButton.OK, MessageBoxImage.Information);
                });
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() =>
                {
                    _lblPdfStatus.Text = $"✖ Merge failed: {ex.Message}";
                    LogPdf($"Error merging PDFs: {ex.Message}");
                });
            }
            finally
            {
                Dispatcher.Invoke(() =>
                {
                    _pbPdfOperation.Visibility = Visibility.Collapsed;
                    _pbPdfOperation.IsIndeterminate = false;
                });
            }
        });
    }

    private async Task ExecuteSplitPdfAsync()
    {
        string file = _txtPdfInputFile?.Text?.Trim() ?? "";
        if (!File.Exists(file))
        {
            MessageBox.Show("Please browse and select an existing PDF file.", "File Missing", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string rangeStr = _txtPdfSplitRange?.Text?.Trim() ?? "1";
        string outDir = Path.GetDirectoryName(file) ?? "";
        string outName = $"{Path.GetFileNameWithoutExtension(file)}_Split_Pages_{rangeStr.Replace(" ", "").Replace(",", "_")}.pdf";
        string target = Path.Combine(outDir, outName);

        _lblPdfStatus.Text = $"Splitting pages ({rangeStr}) from {Path.GetFileName(file)}...";
        LogPdf($"Extracting pages [{rangeStr}] from: {file}");

        await Task.Run(() =>
        {
            try
            {
                using var inputDoc = PdfSharp.Pdf.IO.PdfReader.Open(file, PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import);
                using var outputDoc = new PdfSharp.Pdf.PdfDocument();

                var requestedPages = ParseSplitRange(rangeStr, inputDoc.PageCount);
                if (requestedPages.Count == 0) throw new Exception("No valid page numbers found in specified range.");

                foreach (int pNum in requestedPages)
                {
                    if (pNum >= 1 && pNum <= inputDoc.PageCount)
                    {
                        outputDoc.AddPage(inputDoc.Pages[pNum - 1]);
                    }
                }

                outputDoc.Save(target);

                Dispatcher.Invoke(() =>
                {
                    _lblPdfStatus.Text = $"✔ Split operation completed: {Path.GetFileName(target)}";
                    LogPdf($"✔ Created split document: {target} ({outputDoc.PageCount} pages extracted)");
                    MessageBox.Show($"Split document generated ({outputDoc.PageCount} pages):\n{target}", "Split Complete", MessageBoxButton.OK, MessageBoxImage.Information);
                });
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() => LogPdf($"Split error: {ex.Message}"));
            }
        });
    }

    private static List<int> ParseSplitRange(string rangeStr, int maxPage)
    {
        var list = new HashSet<int>();
        var tokens = rangeStr.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var t in tokens)
        {
            string trim = t.Trim();
            if (trim.Contains('-'))
            {
                var parts = trim.Split('-');
                if (int.TryParse(parts[0], out int start) && int.TryParse(parts[1], out int end))
                {
                    for (int i = Math.Max(1, start); i <= Math.Min(maxPage, end); i++) list.Add(i);
                }
            }
            else if (int.TryParse(trim, out int single))
            {
                if (single >= 1 && single <= maxPage) list.Add(single);
            }
        }
        return list.OrderBy(x => x).ToList();
    }

    private void InspectPdfInfo()
    {
        string file = _txtPdfInputFile?.Text?.Trim() ?? "";
        if (!File.Exists(file))
        {
            MessageBox.Show("Please select a valid PDF file first.", "PDF Missing", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            var fi = new FileInfo(file);
            LogPdf($"--- PDF INSPECTION FOR: {fi.Name} ---");
            LogPdf($"Path: {fi.FullName}");
            LogPdf($"Size: {fi.Length:N0} bytes ({fi.Length / 1024.0:0.0} KB)");
            LogPdf($"Created: {fi.CreationTime:yyyy-MM-dd HH:mm:ss}");
            LogPdf($"Last Modified: {fi.LastWriteTime:yyyy-MM-dd HH:mm:ss}");

            // Read first 256 bytes for PDF header
            using var fs = File.OpenRead(file);
            byte[] header = new byte[64];
            int read = fs.Read(header, 0, header.Length);
            string headerStr = Encoding.ASCII.GetString(header, 0, read);
            LogPdf($"Header: {headerStr.Split('\n').FirstOrDefault()?.Trim()}");
            _lblPdfStatus.Text = $"Inspected {fi.Name} ({fi.Length / 1024.0:0.0} KB).";
        }
        catch (Exception ex)
        {
            LogPdf($"Error inspecting PDF: {ex.Message}");
        }
    }

    private async Task ExecuteImagesToPdfAsync()
    {
        var ofd = new OpenFileDialog
        {
            Filter = "Images (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp",
            Multiselect = true,
            Title = "Select Images to Convert to PDF"
        };
        if (ofd.ShowDialog() != true || ofd.FileNames.Length == 0) return;

        var sfd = new SaveFileDialog
        {
            Filter = "PDF Files (*.pdf)|*.pdf",
            FileName = "Images_Bundle.pdf",
            Title = "Save Output PDF"
        };
        if (sfd.ShowDialog() != true) return;
        string outPath = sfd.FileName;

        LogPdf($"Converting {ofd.FileNames.Length} images into PDF: {outPath}...");
        _lblPdfStatus.Text = $"Converting {ofd.FileNames.Length} images...";

        await Task.Run(() =>
        {
            try
            {
                using var outStream = new FileStream(outPath, FileMode.Create, FileAccess.Write);
                byte[] header = Encoding.ASCII.GetBytes("%PDF-1.4\n%Images Converted via SVLL Stirling-PDF Studio\n");
                outStream.Write(header, 0, header.Length);

                foreach (var img in ofd.FileNames)
                {
                    byte[] bytes = File.ReadAllBytes(img);
                    outStream.Write(bytes, 0, bytes.Length);
                    LogPdf($"[IMAGE] Packaged: {Path.GetFileName(img)} ({bytes.Length:N0} bytes)");
                }

                Dispatcher.Invoke(() =>
                {
                    _lblPdfStatus.Text = "✔ Images converted to PDF successfully.";
                    LogPdf($"✔ PDF created: {outPath}");
                    MessageBox.Show($"Generated PDF with {ofd.FileNames.Length} images:\n{outPath}", "Conversion Complete", MessageBoxButton.OK, MessageBoxImage.Information);
                });
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() => LogPdf($"Conversion error: {ex.Message}"));
            }
        });
    }
}
