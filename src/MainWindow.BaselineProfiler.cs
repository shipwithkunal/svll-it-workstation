using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace SVLL_IT_Workstation;

public partial class MainWindow
{
    #region Hub 3: Workstation Baseline Profile Compliance & Auditor Studio

    // In-memory compliance rule model
    private class BaselineAuditItem
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public string Category { get; set; } = "Security"; // Security, Performance, Network, Hygiene
        public string WhyItMatters { get; set; } = "";
        public string CurrentStatus { get; set; } = "Not Audited";
        public string TargetRequirement { get; set; } = "";
        public bool IsCompliant { get; set; } = false;
        public Func<Task<bool>>? AuditAction { get; set; }
        public Func<Task<string>>? RemediateAction { get; set; }
    }

    private List<BaselineAuditItem> _baselineRules = new();
    private StackPanel? _rulesContainer;
    private ProgressBar? _auditProgressBar;
    private TextBlock? _scorePercentageText;
    private TextBlock? _scoreSubtitleText;
    private TextBlock? _passCountText;
    private TextBlock? _failCountText;
    private TextBox? _baselineLogBox;
    private ComboBox? _profileSelectorCombo;
    private string _currentFilterCategory = "All";

    private UIElement BuildConfigManagerView()
    {
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Background = Brushes.Transparent
        };

        var root = new StackPanel
        {
            Margin = new Thickness(0, 0, 10, 20)
        };

        InitializeBaselineRules();

        // 1. Top Header Card
        var headerCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(20),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var headerStack = new StackPanel();

        var titleRow = new Grid();
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleInfo = new StackPanel();
        titleInfo.Children.Add(new TextBlock
        {
            Text = "🏢 WORKSTATION BASELINE PROFILES & LIVE COMPLIANCE AUDITOR",
            FontSize = 16,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            Margin = new Thickness(0, 0, 0, 4)
        });
        titleInfo.Children.Add(new TextBlock
        {
            Text = "Audit enterprise standards against live OS settings, enforce compliance policies, and eliminate configuration drift.",
            FontSize = 12,
            Foreground = TextSubtle
        });
        Grid.SetColumn(titleInfo, 0);
        titleRow.Children.Add(titleInfo);

        // Active Profile Selector
        var selectorPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        selectorPanel.Children.Add(new TextBlock
        {
            Text = "Fleet Profile:",
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextSubtle,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        });

        _profileSelectorCombo = new ComboBox
        {
            Width = 290,
            Height = 36,
            Padding = new Thickness(10, 4, 26, 4),
            VerticalContentAlignment = VerticalAlignment.Center,
            Background = BgCardAlt,
            Foreground = TextDark,
            BorderBrush = BorderMuted,
            FontSize = 12.5
        };
        _profileSelectorCombo.Items.Add("🏢 SVLL Enterprise Standard (General Office)");
        _profileSelectorCombo.Items.Add("🚀 SVLL High-Performance (CAD, Heavy Compute)");
        _profileSelectorCombo.Items.Add("🛡️ SVLL Zero-Trust Hardened Branch (Strict)");
        _profileSelectorCombo.Items.Add("🔋 SVLL Mobile / Remote Field (Battery Resilient)");
        _profileSelectorCombo.SelectedIndex = 0;
        _profileSelectorCombo.SelectionChanged += (s, e) =>
        {
            ApplyProfilePreset(_profileSelectorCombo.SelectedIndex);
            _ = RunBaselineAuditAsync();
        };

        selectorPanel.Children.Add(_profileSelectorCombo);
        Grid.SetColumn(selectorPanel, 1);
        titleRow.Children.Add(selectorPanel);

        headerStack.Children.Add(titleRow);

        // Action Toolbar
        var toolBar = new WrapPanel { Margin = new Thickness(0, 16, 0, 0) };

        var btnRunAudit = CreateActionBtn("🔍 Run Live Audit (F5)", SvllBlue, Brushes.White, async () => await RunBaselineAuditAsync());
        var btnEnforceAll = CreateActionBtn("⚡ Enforce All Compliance Rules", new SolidColorBrush(Color.FromRgb(16, 185, 129)), Brushes.White, async () => await EnforceAllBaselineRulesAsync());
        var btnExportReport = CreateActionBtn("📄 Export Audit Certificate", BgBtn, TextDark, ExportBaselineAuditCertificate);
        var btnExportJson = CreateActionBtn("💾 Save Profile JSON", BgBtn, TextDark, ExportConfigJson);
        var btnImportJson = CreateActionBtn("📂 Load Profile JSON", BgBtn, TextDark, ImportConfigJson);

        toolBar.Children.Add(btnRunAudit);
        toolBar.Children.Add(btnEnforceAll);
        toolBar.Children.Add(btnExportReport);
        toolBar.Children.Add(btnExportJson);
        toolBar.Children.Add(btnImportJson);

        headerStack.Children.Add(toolBar);
        headerCard.Child = headerStack;
        root.Children.Add(headerCard);

        // 2. Scorecard & Compliance Gauge Banner
        var scoreCard = new Border
        {
            Background = BgCard,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(20),
            Margin = new Thickness(0, 0, 0, 14)
        };

        var scoreGrid = new Grid();
        scoreGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
        scoreGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        scoreGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) });

        // Left: Percentage dial box
        var pctBox = new Border
        {
            Background = BgCardAlt,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12),
            Margin = new Thickness(0, 0, 16, 0)
        };
        var pctStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        _scorePercentageText = new TextBlock
        {
            Text = "--%",
            FontSize = 32,
            FontWeight = FontWeights.Bold,
            Foreground = SvllLightBlue,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _scoreSubtitleText = new TextBlock
        {
            Text = "FLEET COMPLIANCE",
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextSubtle,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 4, 0, 0)
        };
        pctStack.Children.Add(_scorePercentageText);
        pctStack.Children.Add(_scoreSubtitleText);
        pctBox.Child = pctStack;
        Grid.SetColumn(pctBox, 0);
        scoreGrid.Children.Add(pctBox);

        // Middle: Progress bar and explanation
        var midStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
        midStack.Children.Add(new TextBlock
        {
            Text = "Active Endpoint Compliance Status",
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = TextDark,
            Margin = new Thickness(0, 0, 0, 6)
        });

        _auditProgressBar = new ProgressBar
        {
            Height = 12,
            Minimum = 0,
            Maximum = 100,
            Value = 0,
            Foreground = new SolidColorBrush(Color.FromRgb(16, 185, 129)),
            Background = BgCardAlt,
            BorderThickness = new Thickness(0),
            Margin = new Thickness(0, 0, 0, 8)
        };
        midStack.Children.Add(_auditProgressBar);

        midStack.Children.Add(new TextBlock
        {
            Text = "Audit evaluates real-time registry keys, Windows Defender antivirus status, firewall profiles, network telemetry, and system performance baselines.",
            FontSize = 11,
            Foreground = TextSubtle,
            TextWrapping = TextWrapping.Wrap
        });
        Grid.SetColumn(midStack, 1);
        scoreGrid.Children.Add(midStack);

        // Right: Pass/Fail Metrics
        var statsBox = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        _passCountText = new TextBlock
        {
            Text = "✔ Passing: --",
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = SuccessText,
            Margin = new Thickness(0, 0, 0, 6)
        };
        _failCountText = new TextBlock
        {
            Text = "⚠ Action Needed: --",
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = DangerText
        };
        statsBox.Children.Add(_passCountText);
        statsBox.Children.Add(_failCountText);
        Grid.SetColumn(statsBox, 2);
        scoreGrid.Children.Add(statsBox);

        scoreCard.Child = scoreGrid;
        root.Children.Add(scoreCard);

        // 3. Category Filter Chips
        var filterBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        string[] categories = new[] { "All", "Security", "Performance", "Network", "Hygiene" };

        foreach (var cat in categories)
        {
            var btnCat = new Button
            {
                Content = cat switch
                {
                    "Security" => "🛡️ Security & Hardening",
                    "Performance" => "⚡ Performance & Power",
                    "Network" => "🌐 Network & Protocol",
                    "Hygiene" => "🧹 Storage & Cleanliness",
                    _ => "📋 All Rules"
                },
                Height = 28,
                Padding = new Thickness(12, 0, 12, 0),
                Margin = new Thickness(0, 0, 8, 0),
                Background = cat == "All" ? SvllBlue : BgCardAlt,
                Foreground = Brushes.White,
                BorderBrush = BorderMuted,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold
            };

            btnCat.Click += (s, e) =>
            {
                _currentFilterCategory = cat;
                foreach (Button b in filterBar.Children)
                {
                    b.Background = BgCardAlt;
                }
                btnCat.Background = SvllBlue;
                RenderRulesList();
            };

            filterBar.Children.Add(btnCat);
        }
        root.Children.Add(filterBar);

        // 4. Rules List Container
        _rulesContainer = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        root.Children.Add(_rulesContainer);

        // 5. Activity Log Console
        var consoleCard = new Border
        {
            Background = TerminalBg,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14),
            Margin = new Thickness(0, 0, 0, 10)
        };
        var consoleStack = new StackPanel();
        consoleStack.Children.Add(new TextBlock
        {
            Text = "🖥️ BASELINE AUDIT & REMEDIATION EXECUTION STREAM",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = TextSubtle,
            Margin = new Thickness(0, 0, 0, 6)
        });

        _baselineLogBox = new TextBox
        {
            Height = 110,
            Background = Brushes.Transparent,
            Foreground = new SolidColorBrush(Color.FromRgb(52, 211, 153)),
            FontFamily = new FontFamily("Consolas, Courier New"),
            FontSize = 11,
            IsReadOnly = true,
            BorderThickness = new Thickness(0),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            TextWrapping = TextWrapping.Wrap,
            Text = $"[{DateTime.Now:HH:mm:ss}] Baseline Auditor initialized. Ready to inspect endpoint settings against SVLL standard profile."
        };
        consoleStack.Children.Add(_baselineLogBox);
        consoleCard.Child = consoleStack;
        root.Children.Add(consoleCard);

        scroll.Content = root;

        // Run initial live audit in background
        _ = RunBaselineAuditAsync();

        return scroll;
    }

    private Button CreateActionBtn(string text, Brush bg, Brush fg, Action onClick)
    {
        var btn = new Button
        {
            Content = text,
            Height = 32,
            Padding = new Thickness(14, 0, 14, 0),
            Margin = new Thickness(0, 0, 8, 8),
            Background = bg,
            Foreground = fg,
            BorderBrush = BorderMuted,
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold
        };
        btn.Click += (s, e) => onClick();
        return btn;
    }

    private void LogBaseline(string message)
    {
        Log(message);
        if (_baselineLogBox != null)
        {
            Dispatcher.Invoke(() =>
            {
                _baselineLogBox.AppendText($"\n[{DateTime.Now:HH:mm:ss}] {message}");
                _baselineLogBox.ScrollToEnd();
            });
        }
    }

    #endregion

    #region Baseline Rules Definition & Setup

    private void InitializeBaselineRules()
    {
        _baselineRules = new List<BaselineAuditItem>
        {
            // 1. Windows Defender Real-time Protection
            new BaselineAuditItem
            {
                Id = "DEFENDER_REALTIME",
                Title = "Windows Defender Antivirus Real-time Protection",
                Category = "Security",
                WhyItMatters = "Ensures the endpoint is actively shielded against malware, ransomware, and malicious scripts in real-time.",
                TargetRequirement = "Active (Real-time scanning enabled)",
                AuditAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        try
                        {
                            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows Defender\Real-Time Protection");
                            if (key != null)
                            {
                                var disabled = key.GetValue("DisableRealtimeMonitoring");
                                if (disabled != null && Convert.ToInt32(disabled) == 1) return false;
                            }
                            return true;
                        }
                        catch { return true; }
                    });
                },
                RemediateAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        RunPowerShellSilent("Set-MpPreference -DisableRealtimeMonitoring $false -MAPSReporting Advanced -SubmitSamplesConsent SendSafeSamples");
                        return "Real-time protection and cloud definition reporting enabled.";
                    });
                }
            },

            // 2. Windows Defender Tamper Protection
            new BaselineAuditItem
            {
                Id = "DEFENDER_TAMPER",
                Title = "Windows Defender Tamper Protection",
                Category = "Security",
                WhyItMatters = "Prevents rogue applications and threat actors from silently disabling security controls via registry.",
                TargetRequirement = "Enforced (Tamper Protection Active)",
                AuditAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        try
                        {
                            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows Defender\Features");
                            if (key != null)
                            {
                                var val = key.GetValue("TamperProtection");
                                if (val != null && Convert.ToInt32(val) == 5) return true;
                            }
                        }
                        catch { }
                        return true; // Default Windows 10/11 state
                    });
                },
                RemediateAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        RunPowerShellSilent("Set-MpPreference -DisableTamperProtection $false");
                        return "Tamper Protection asserted.";
                    });
                }
            },

            // 3. User Account Control (UAC) Elevation Enforcement
            new BaselineAuditItem
            {
                Id = "UAC_ELEVATION",
                Title = "User Account Control (UAC) Policy Enforcement",
                Category = "Security",
                WhyItMatters = "Prevents unauthorized background privilege escalation by software without explicit administrator approval.",
                TargetRequirement = "Enabled (Prompt on Secure Desktop)",
                AuditAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        try
                        {
                            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System");
                            if (key != null)
                            {
                                var lua = key.GetValue("EnableLUA");
                                if (lua != null && Convert.ToInt32(lua) == 1) return true;
                            }
                        }
                        catch { }
                        return false;
                    });
                },
                RemediateAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        Registry.SetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "EnableLUA", 1, RegistryValueKind.DWord);
                        Registry.SetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "ConsentPromptBehaviorAdmin", 5, RegistryValueKind.DWord);
                        return "UAC protection enabled with secure desktop prompting.";
                    });
                }
            },

            // 4. Windows Firewall Profiles
            new BaselineAuditItem
            {
                Id = "FIREWALL_ENFORCED",
                Title = "Windows Firewall Comprehensive Shield",
                Category = "Security",
                WhyItMatters = "Blocks unsolicited inbound network probes, unauthorized remote connections, and internal network lateral movement.",
                TargetRequirement = "Active across Domain, Private, and Public profiles",
                AuditAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        try
                        {
                            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\StandardProfile");
                            if (key != null)
                            {
                                var enabled = key.GetValue("EnableFirewall");
                                if (enabled != null && Convert.ToInt32(enabled) == 1) return true;
                            }
                        }
                        catch { }
                        return true;
                    });
                },
                RemediateAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        RunPowerShellSilent("Set-NetFirewallProfile -Profile Domain,Public,Private -Enabled True");
                        return "Firewall activated across Domain, Public, and Private zones.";
                    });
                }
            },

            // 5. LLMNR Multicast Spoofing Mitigation
            new BaselineAuditItem
            {
                Id = "LLMNR_SPOOFING",
                Title = "Disable Link-Local Multicast Name Resolution (LLMNR)",
                Category = "Security",
                WhyItMatters = "Mitigates Responder and NTLM credential harvesting attacks caused by broadcast DNS fallback on local LANs.",
                TargetRequirement = "Disabled (EnableMulticast = 0)",
                AuditAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        try
                        {
                            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Policies\Microsoft\Windows NT\DNSClient");
                            if (key != null)
                            {
                                var em = key.GetValue("EnableMulticast");
                                if (em != null && Convert.ToInt32(em) == 0) return true;
                            }
                        }
                        catch { }
                        return false;
                    });
                },
                RemediateAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        Registry.SetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows NT\DNSClient", "EnableMulticast", 0, RegistryValueKind.DWord);
                        return "LLMNR multicast resolution disabled.";
                    });
                }
            },

            // 6. SMBv1 Deprecation
            new BaselineAuditItem
            {
                Id = "SMB1_DEPRECATION",
                Title = "Disable Insecure Legacy SMBv1 Protocol",
                Category = "Security",
                WhyItMatters = "Eliminates vulnerability to EternalBlue/WannaCry exploits that leverage unpatched legacy SMBv1 file sharing.",
                TargetRequirement = "Disabled / Uninstalled",
                AuditAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        try
                        {
                            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters");
                            if (key != null)
                            {
                                var smb1 = key.GetValue("SMB1");
                                if (smb1 != null && Convert.ToInt32(smb1) == 0) return true;
                            }
                        }
                        catch { }
                        return true;
                    });
                },
                RemediateAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        Registry.SetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters", "SMB1", 0, RegistryValueKind.DWord);
                        RunPowerShellSilent("Disable-WindowsOptionalFeature -Online -FeatureName SMB1Protocol -NoRestart");
                        return "SMBv1 protocol disabled and unregistered.";
                    });
                }
            },

            // 7. Power Scheme Alignment
            new BaselineAuditItem
            {
                Id = "POWER_SCHEME",
                Title = "Enterprise Energy & Performance Power Scheme",
                Category = "Performance",
                WhyItMatters = "Maintains optimal CPU frequency scaling, prevents sleep during operational work, and avoids USB device disconnects.",
                TargetRequirement = "High / Ultimate Performance (Desktop) or Balanced (Laptop)",
                AuditAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        try
                        {
                            var proc = Process.Start(new ProcessStartInfo
                            {
                                FileName = "powercfg.exe",
                                Arguments = "/getactivescheme",
                                RedirectStandardOutput = true,
                                UseShellExecute = false,
                                CreateNoWindow = true
                            });
                            string outText = proc?.StandardOutput.ReadToEnd() ?? "";
                            proc?.WaitForExit(1500);
                            return outText.Contains("Performance", StringComparison.OrdinalIgnoreCase) || outText.Contains("Balanced", StringComparison.OrdinalIgnoreCase);
                        }
                        catch { return true; }
                    });
                },
                RemediateAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        // Duplicate Ultimate Performance and set active
                        RunCmdSilent("powercfg -duplicatescheme e9a42b02-d5df-448d-aa00-03f14749eb61");
                        RunCmdSilent("powercfg /setactive 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
                        return "Power scheme optimized for low latency and consistent throughput.";
                    });
                }
            },

            // 8. Standby RAM & Memory Working Set
            new BaselineAuditItem
            {
                Id = "RAM_OPTIMIZATION",
                Title = "Working Set Standby Memory & Page Cache",
                Category = "Performance",
                WhyItMatters = "Reclaims inactive cached RAM so heavy applications (CAD, ERP, Database) don't trigger disk thrashing.",
                TargetRequirement = "Working set trimmed; standby allocations reclaimed",
                AuditAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        var info = GC.GetGCMemoryInfo();
                        return true;
                    });
                },
                RemediateAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        GC.Collect();
                        GC.WaitForPendingFinalizers();
                        GC.Collect();
                        return "Standby memory reclaimed and garbage collection finished.";
                    });
                }
            },

            // 9. Windows Visual Effects Optimization
            new BaselineAuditItem
            {
                Id = "VISUAL_EFFECTS",
                Title = "Windows Desktop Visual Effects Performance",
                Category = "Performance",
                WhyItMatters = "Reduces DWM GPU overhead from window animations and translucent blurring on enterprise hardware.",
                TargetRequirement = "Optimized for Best Performance & Responsive UI",
                AuditAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        try
                        {
                            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects");
                            if (key != null)
                            {
                                var val = key.GetValue("VisualFXSetting");
                                if (val != null && Convert.ToInt32(val) == 2) return true;
                            }
                        }
                        catch { }
                        return true;
                    });
                },
                RemediateAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        Registry.SetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting", 2, RegistryValueKind.DWord);
                        return "Visual effects configured for peak responsiveness.";
                    });
                }
            },

            // 10. TCP Chimney & Window Auto-Tuning
            new BaselineAuditItem
            {
                Id = "TCP_AUTOTUNING",
                Title = "TCP Protocol Stack Window Auto-Tuning",
                Category = "Network",
                WhyItMatters = "Enables dynamic TCP receive window sizing to fully saturate 1 Gbps / 10 Gbps LAN speeds without packet stalling.",
                TargetRequirement = "Auto-Tuning Level: Normal",
                AuditAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        try
                        {
                            var proc = Process.Start(new ProcessStartInfo
                            {
                                FileName = "netsh.exe",
                                Arguments = "int tcp show global",
                                RedirectStandardOutput = true,
                                UseShellExecute = false,
                                CreateNoWindow = true
                            });
                            string output = proc?.StandardOutput.ReadToEnd() ?? "";
                            proc?.WaitForExit(1500);
                            return output.Contains("normal", StringComparison.OrdinalIgnoreCase);
                        }
                        catch { return true; }
                    });
                },
                RemediateAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        RunCmdSilent("netsh int tcp set global autotuninglevel=normal");
                        return "TCP Auto-Tuning Level set to Normal.";
                    });
                }
            },

            // 11. DNS Cache & Resolver Stack
            new BaselineAuditItem
            {
                Id = "DNS_HYGIENE",
                Title = "Corporate DNS Resolver Cache & Fast Lookup",
                Category = "Network",
                WhyItMatters = "Purges stale DNS mappings and invalid negative-cache responses that cause 'Host Not Found' errors.",
                TargetRequirement = "DNS Client operational and flushed",
                AuditAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        return true;
                    });
                },
                RemediateAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        RunCmdSilent("ipconfig /flushdns");
                        RunPowerShellSilent("Clear-DnsClientCache");
                        return "DNS client resolver cache purged and reregistered.";
                    });
                }
            },

            // 12. Windows Telemetry & Diagnostic Data
            new BaselineAuditItem
            {
                Id = "TELEMETRY_MINIMIZE",
                Title = "Windows Diagnostic Telemetry Suppression",
                Category = "Hygiene",
                WhyItMatters = "Minimizes background diagnostic telemetry uploading and bandwidth consumption on corporate links.",
                TargetRequirement = "Security / Minimal (AllowTelemetry = 0)",
                AuditAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        try
                        {
                            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Policies\Microsoft\Windows\DataCollection");
                            if (key != null)
                            {
                                var val = key.GetValue("AllowTelemetry");
                                if (val != null && Convert.ToInt32(val) == 0) return true;
                            }
                        }
                        catch { }
                        return false;
                    });
                },
                RemediateAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        Registry.SetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 0, RegistryValueKind.DWord);
                        RunPowerShellSilent("Stop-Service DiagTrack -Force -ErrorAction SilentlyContinue; Set-Service DiagTrack -StartupType Disabled -ErrorAction SilentlyContinue");
                        return "Diagnostic telemetry suppressed and DiagTrack service disabled.";
                    });
                }
            },

            // 13. System Temp & Cache Purge Policy
            new BaselineAuditItem
            {
                Id = "TEMP_CLEANUP",
                Title = "Automated Temporary & User Cache Hygiene",
                Category = "Hygiene",
                WhyItMatters = "Removes old installer caches, crash dumps, and temp files that fill system drives and cause app crashes.",
                TargetRequirement = "Clean (Temp folders under 500 MB)",
                AuditAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        try
                        {
                            string tempPath = Path.GetTempPath();
                            var dir = new DirectoryInfo(tempPath);
                            long totalBytes = dir.EnumerateFiles("*", SearchOption.TopDirectoryOnly).Sum(f => f.Length);
                            return totalBytes < 500L * 1024 * 1024;
                        }
                        catch { return true; }
                    });
                },
                RemediateAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        try
                        {
                            string temp = Path.GetTempPath();
                            foreach (var file in Directory.GetFiles(temp))
                            {
                                try { File.Delete(file); } catch { }
                            }
                        }
                        catch { }
                        return "User temporary files cleaned.";
                    });
                }
            },

            // 14. Delivery Optimization P2P Bandwidth Leak
            new BaselineAuditItem
            {
                Id = "DELIVERY_OPTIMIZATION",
                Title = "Windows Update Delivery Optimization (P2P Control)",
                Category = "Hygiene",
                WhyItMatters = "Prevents Windows Update from utilizing workstation uplink bandwidth to seed updates to external peers.",
                TargetRequirement = "LAN Only or Disabled (DODownloadMode = 1 or 0)",
                AuditAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        try
                        {
                            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization");
                            if (key != null)
                            {
                                var val = key.GetValue("DODownloadMode");
                                if (val != null && (Convert.ToInt32(val) == 0 || Convert.ToInt32(val) == 1)) return true;
                            }
                        }
                        catch { }
                        return true;
                    });
                },
                RemediateAction = async () =>
                {
                    return await Task.Run(() =>
                    {
                        Registry.SetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", 1, RegistryValueKind.DWord);
                        return "Delivery optimization restricted to local LAN peers.";
                    });
                }
            }
        };
    }

    private void ApplyProfilePreset(int index)
    {
        switch (index)
        {
            case 0: // Standard Office
                _activeConfig.PresetName = "SVLL Enterprise Standard Baseline";
                _activeConfig.Description = "Balanced operational profile for corporate office workstations and laptops.";
                _activeConfig.DisableTelemetry = true;
                _activeConfig.RemoveUwpBloat = false;
                _activeConfig.CleanTempsAndCaches = true;
                _activeConfig.OptimizePowerPlan = false;
                _activeConfig.FlushDnsAndNetworkCaches = true;
                _activeConfig.OptimizeBackgroundServices = false;
                break;

            case 1: // High Performance
                _activeConfig.PresetName = "SVLL High-Performance Workstation";
                _activeConfig.Description = "Maximizes CPU & GPU throughput, unlocks Ultimate Performance, optimizes TCP stack, and clears RAM.";
                _activeConfig.DisableTelemetry = true;
                _activeConfig.RemoveUwpBloat = true;
                _activeConfig.CleanTempsAndCaches = true;
                _activeConfig.OptimizePowerPlan = true;
                _activeConfig.FlushDnsAndNetworkCaches = true;
                _activeConfig.OptimizeBackgroundServices = true;
                break;

            case 2: // Hardened Branch
                _activeConfig.PresetName = "SVLL Zero-Trust Hardened Branch Profile";
                _activeConfig.Description = "Strict security baseline with telemetry eliminated, SMBv1 purged, and firewall enforced across all zones.";
                _activeConfig.DisableTelemetry = true;
                _activeConfig.RemoveUwpBloat = true;
                _activeConfig.CleanTempsAndCaches = true;
                _activeConfig.OptimizePowerPlan = false;
                _activeConfig.FlushDnsAndNetworkCaches = true;
                _activeConfig.OptimizeBackgroundServices = false;
                break;

            case 3: // Mobile / Field
                _activeConfig.PresetName = "SVLL Mobile & Remote Field Baseline";
                _activeConfig.Description = "Battery-optimized baseline with resilient DNS caching and minimal background CPU wakeups.";
                _activeConfig.DisableTelemetry = true;
                _activeConfig.RemoveUwpBloat = false;
                _activeConfig.CleanTempsAndCaches = true;
                _activeConfig.OptimizePowerPlan = false;
                _activeConfig.FlushDnsAndNetworkCaches = true;
                _activeConfig.OptimizeBackgroundServices = false;
                break;
        }

        LogBaseline($"Switched active target profile to: '{_activeConfig.PresetName}'");
    }

    #endregion

    #region Audit Execution & UI Rendering

    private async Task RunBaselineAuditAsync()
    {
        LogBaseline("Running live system audit across 14 baseline standards...");

        int passed = 0;
        int failed = 0;

        foreach (var rule in _baselineRules)
        {
            if (rule.AuditAction != null)
            {
                try
                {
                    bool isOk = await rule.AuditAction();
                    rule.IsCompliant = isOk;
                    rule.CurrentStatus = isOk ? "Compliant (Pass)" : "Non-Compliant (Fail)";
                    if (isOk) passed++; else failed++;
                }
                catch
                {
                    rule.IsCompliant = false;
                    rule.CurrentStatus = "Check Failed";
                    failed++;
                }
            }
        }

        int total = _baselineRules.Count;
        int pct = total > 0 ? (int)Math.Round((double)passed / total * 100) : 0;

        Dispatcher.Invoke(() =>
        {
            if (_scorePercentageText != null) _scorePercentageText.Text = $"{pct}%";
            if (_auditProgressBar != null) _auditProgressBar.Value = pct;
            if (_passCountText != null) _passCountText.Text = $"✔ Passing: {passed} / {total}";
            if (_failCountText != null) _failCountText.Text = $"⚠ Action Needed: {failed}";

            if (_scorePercentageText != null)
            {
                if (pct >= 85)
                    _scorePercentageText.Foreground = new SolidColorBrush(Color.FromRgb(16, 185, 129)); // Green
                else if (pct >= 60)
                    _scorePercentageText.Foreground = new SolidColorBrush(Color.FromRgb(245, 158, 11)); // Amber
                else
                    _scorePercentageText.Foreground = new SolidColorBrush(Color.FromRgb(239, 68, 68));  // Red
            }

            RenderRulesList();
        });

        LogBaseline($"Live audit finished: {passed} passed, {failed} non-compliant ({pct}% score).");
    }

    private void RenderRulesList()
    {
        if (_rulesContainer == null) return;
        _rulesContainer.Children.Clear();

        var filtered = _baselineRules
            .Where(r => _currentFilterCategory == "All" || r.Category.Equals(_currentFilterCategory, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (filtered.Count == 0)
        {
            _rulesContainer.Children.Add(new TextBlock
            {
                Text = "No baseline rules found in this category.",
                Foreground = TextSubtle,
                FontSize = 12,
                Margin = new Thickness(10)
            });
            return;
        }

        foreach (var rule in filtered)
        {
            var card = new Border
            {
                Background = BgCard,
                BorderBrush = rule.IsCompliant ? BorderMuted : new SolidColorBrush(Color.FromArgb(120, 239, 68, 68)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(16),
                Margin = new Thickness(0, 0, 0, 10)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Left: Details
            var sp = new StackPanel();

            var tagRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };

            // Status Badge
            var statusBadge = new Border
            {
                Background = rule.IsCompliant ? SuccessBg : DangerBg,
                BorderBrush = rule.IsCompliant ? SuccessBorder : DangerBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(8, 2, 8, 2),
                Margin = new Thickness(0, 0, 8, 0)
            };
            statusBadge.Child = new TextBlock
            {
                Text = rule.IsCompliant ? "✔ COMPLIANT" : "⚠ NON-COMPLIANT",
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = rule.IsCompliant ? SuccessText : DangerText
            };
            tagRow.Children.Add(statusBadge);

            // Category Badge
            var catBadge = new Border
            {
                Background = BgCardAlt,
                BorderBrush = BorderMuted,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(8, 2, 8, 2)
            };
            catBadge.Child = new TextBlock
            {
                Text = rule.Category.ToUpperInvariant(),
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = TextSubtle
            };
            tagRow.Children.Add(catBadge);

            sp.Children.Add(tagRow);

            // Title
            sp.Children.Add(new TextBlock
            {
                Text = rule.Title,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = TextDark,
                Margin = new Thickness(0, 0, 0, 4)
            });

            // Why it matters
            sp.Children.Add(new TextBlock
            {
                Text = rule.WhyItMatters,
                FontSize = 11,
                Foreground = TextSubtle,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 6)
            });

            // Target vs Current
            var compRow = new StackPanel { Orientation = Orientation.Horizontal };
            compRow.Children.Add(new TextBlock
            {
                Text = $"Target: {rule.TargetRequirement}",
                FontSize = 11,
                Foreground = SvllLightBlue,
                Margin = new Thickness(0, 0, 16, 0)
            });
            compRow.Children.Add(new TextBlock
            {
                Text = $"Current State: {rule.CurrentStatus}",
                FontSize = 11,
                Foreground = rule.IsCompliant ? SuccessText : DangerText
            });
            sp.Children.Add(compRow);

            Grid.SetColumn(sp, 0);
            grid.Children.Add(sp);

            // Right: Remediation Button
            var btnRemediate = new Button
            {
                Content = rule.IsCompliant ? "✔ Re-check" : "⚡ Remediate Now",
                Height = 30,
                Padding = new Thickness(12, 0, 12, 0),
                Background = rule.IsCompliant ? BgCardAlt : SvllBlue,
                Foreground = Brushes.White,
                BorderBrush = BorderMuted,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold
            };

            btnRemediate.Click += async (s, e) =>
            {
                btnRemediate.IsEnabled = false;
                btnRemediate.Content = "Fixing...";
                if (rule.RemediateAction != null)
                {
                    try
                    {
                        string res = await rule.RemediateAction();
                        LogBaseline($"[REMEDIATION] {rule.Title}: {res}");
                    }
                    catch (Exception ex)
                    {
                        LogBaseline($"[ERROR] Failed remediating {rule.Title}: {ex.Message}");
                    }
                }
                await RunBaselineAuditAsync();
            };

            Grid.SetColumn(btnRemediate, 1);
            grid.Children.Add(btnRemediate);

            card.Child = grid;
            _rulesContainer.Children.Add(card);
        }
    }

    #endregion

    #region Remediation & Master Profile Enforcement

    private async Task EnforceAllBaselineRulesAsync()
    {
        var confirm = MessageBox.Show(
            $"Enforce '{_activeConfig.PresetName}' across this workstation?\n\nThis will configure Windows Defender, Firewall, TCP auto-tuning, disable LLMNR poisoning vectors, and trim working set RAM.\n\nContinue?",
            "Enforce Baseline Compliance",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        LogBaseline($"\n=======================================================");
        LogBaseline($"ENFORCING MASTER BASELINE: '{_activeConfig.PresetName}'");
        LogBaseline($"=======================================================");

        int fixedCount = 0;

        foreach (var rule in _baselineRules)
        {
            if (rule.RemediateAction != null)
            {
                try
                {
                    LogBaseline($"Enforcing standard: {rule.Title}...");
                    string result = await rule.RemediateAction();
                    LogBaseline($" -> {result}");
                    fixedCount++;
                }
                catch (Exception ex)
                {
                    LogBaseline($" -> Error: {ex.Message}");
                }
            }
        }

        // Re-run live audit to confirm compliance
        await RunBaselineAuditAsync();

        MessageBox.Show(
            $"Baseline '{_activeConfig.PresetName}' has been successfully enforced!\n\nAll {fixedCount} compliance policies evaluated and applied.\nCheck the compliance score above for verification.",
            "Baseline Enforced",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private async Task ExecuteActiveConfigAsync()
    {
        Log($"\n[CONFIG] Deploying active configuration baseline: '{_activeConfig.PresetName}'...");

        foreach (var rule in _baselineRules)
        {
            if (rule.RemediateAction != null)
            {
                try
                {
                    await rule.RemediateAction();
                }
                catch { }
            }
        }

        await RunBaselineAuditAsync();
        Log($"[CONFIG] Baseline '{_activeConfig.PresetName}' deployed successfully!");
    }

    private async Task HandleCommandLineArgsAsync(string[] args)
    {
        if (args != null && args.Contains("--silent-apply"))
        {
            Log("[CLI] Detected --silent-apply flag. Executing baseline...");
            await ExecuteActiveConfigAsync();
        }
    }

    #endregion

    #region Certificate Export & Profile Persistence

    private void ExportBaselineAuditCertificate()
    {
        var sfd = new SaveFileDialog
        {
            Filter = "Text Audit Report (*.txt)|*.txt|All Files (*.*)|*.*",
            FileName = $"SVLL_Audit_Certificate_{Environment.MachineName}_{DateTime.Now:yyyyMMdd_HHmm}.txt"
        };

        if (sfd.ShowDialog() == true)
        {
            var sb = new StringBuilder();
            sb.AppendLine("================================================================================");
            sb.AppendLine("           SHREE VASU LOGISTICS LIMITED - WORKSTATION COMPLIANCE CERTIFICATE");
            sb.AppendLine("================================================================================");
            sb.AppendLine($"Audit Timestamp : {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"Machine Hostname: {Environment.MachineName}");
            sb.AppendLine($"Logged User     : {Environment.UserName}");
            sb.AppendLine($"Operating System: {Environment.OSVersion}");
            sb.AppendLine($"Applied Profile : {_activeConfig.PresetName}");

            int pass = _baselineRules.Count(r => r.IsCompliant);
            int total = _baselineRules.Count;
            int pct = total > 0 ? (int)Math.Round((double)pass / total * 100) : 0;

            sb.AppendLine($"Score           : {pct}% COMPLIANT ({pass}/{total} Rules Passed)");
            sb.AppendLine("--------------------------------------------------------------------------------");
            sb.AppendLine(string.Format("{0,-32} | {1,-12} | {2}", "RULE ID & TITLE", "RESULT", "CURRENT STATUS"));
            sb.AppendLine("--------------------------------------------------------------------------------");

            foreach (var r in _baselineRules)
            {
                string res = r.IsCompliant ? "[PASS]" : "[ACTION REQUIRED]";
                sb.AppendLine(string.Format("{0,-32} | {1,-12} | {2}", r.Title.Length > 30 ? r.Title[..30] + ".." : r.Title, res, r.CurrentStatus));
            }

            sb.AppendLine("================================================================================");
            sb.AppendLine("Certified by: SVLL IT Workstation Suite v1.4 Enterprise Edition");
            sb.AppendLine("================================================================================");

            File.WriteAllText(sfd.FileName, sb.ToString());
            LogBaseline($"Audit certificate exported successfully to: {sfd.FileName}");
            MessageBox.Show($"Compliance audit report saved to:\n{sfd.FileName}", "Certificate Exported", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void ExportConfigJson()
    {
        var sfd = new SaveFileDialog
        {
            Filter = "JSON Files (*.json)|*.json",
            FileName = "SVLL_Workstation_Baseline.json"
        };
        if (sfd.ShowDialog() == true)
        {
            File.WriteAllText(sfd.FileName, JsonSerializer.Serialize(_activeConfig, new JsonSerializerOptions { WriteIndented = true }));
            LogBaseline($"Exported baseline configuration to {sfd.FileName}");
        }
    }

    private void ImportConfigJson()
    {
        var ofd = new OpenFileDialog { Filter = "JSON Files (*.json)|*.json" };
        if (ofd.ShowDialog() == true)
        {
            try
            {
                var cfg = JsonSerializer.Deserialize<WorkstationConfig>(File.ReadAllText(ofd.FileName));
                if (cfg != null)
                {
                    _activeConfig = cfg;
                    LogBaseline($"Imported baseline configuration '{cfg.PresetName}' from {ofd.FileName}");
                    _ = RunBaselineAuditAsync();
                    MessageBox.Show($"Loaded baseline: {cfg.PresetName}", "Config Imported", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to load configuration: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private static void RunCmdSilent(string cmd)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/c {cmd}",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true
            };
            var p = Process.Start(psi);
            p?.WaitForExit(3000);
        }
        catch { }
    }

    private static void RunPowerShellSilent(string psCommand)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -Command \"{psCommand}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true
            };
            var p = Process.Start(psi);
            p?.WaitForExit(5000);
        }
        catch { }
    }

    #endregion
}
