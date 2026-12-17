using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace FreefallWindows
{
    /// Shared styled UI builders matching macOS Components.swift (DropMark, Keycap, ModeSegments, CanopySwitch, Buttons).
    public static class UiKit
    {
        public static FrameworkElement DropMark(double size = 18)
        {
            var path = new System.Windows.Shapes.Path
            {
                Data = ThemeTokens.CreateDropGeometry(size),
                Fill = ThemeTokens.BuddyGradient(BuddyState.Idle),
                Stroke = Brushes.White,
                StrokeThickness = 1.1,
                Width = size,
                Height = size,
                VerticalAlignment = VerticalAlignment.Center
            };
            return path;
        }

        public static Border Keycap(string text)
        {
            return new Border
            {
                Background = ThemeTokens.BrushOf(ThemeTokens.Surface),
                BorderBrush = ThemeTokens.BrushOf(ThemeTokens.HairlineStrong),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(6, 2, 6, 2),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = text,
                    FontFamily = ThemeTokens.MonoFont,
                    FontSize = 11,
                    Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2)
                }
            };
        }

        public static Button PrimaryButton(string title, Action onClick)
        {
            var btn = new Button
            {
                Content = title,
                Cursor = Cursors.Hand,
                Foreground = Brushes.White,
                FontFamily = ThemeTokens.UiFont,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(14, 5, 14, 5),
                BorderThickness = new Thickness(0),
                Background = ThemeTokens.BuddyGradient(BuddyState.Idle)
            };
            StyleRoundedButton(btn, 7);
            btn.Click += (s, e) => { if (onClick != null) onClick(); };
            return btn;
        }

        public static Button SecondaryButton(string title, Action onClick)
        {
            var btn = new Button
            {
                Content = title,
                Cursor = Cursors.Hand,
                Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink),
                FontFamily = ThemeTokens.UiFont,
                FontSize = 12.5,
                FontWeight = FontWeights.Medium,
                Padding = new Thickness(12, 5, 12, 5),
                BorderThickness = new Thickness(1),
                BorderBrush = ThemeTokens.BrushOf(ThemeTokens.HairlineStrong),
                Background = ThemeTokens.BrushOf(ThemeTokens.Surface)
            };
            StyleRoundedButton(btn, 7);
            btn.Click += (s, e) => { if (onClick != null) onClick(); };
            return btn;
        }

        public static Button LinkButton(string title, Action onClick, Color? customColor = null)
        {
            var btn = new Button
            {
                Content = title,
                Cursor = Cursors.Hand,
                Foreground = ThemeTokens.BrushOf(customColor ?? ThemeTokens.Ink2),
                FontFamily = ThemeTokens.UiFont,
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(2, 1, 2, 1)
            };
            StyleRoundedButton(btn, 4);
            btn.Click += (s, e) => { if (onClick != null) onClick(); };
            return btn;
        }

        public static void StyleRoundedButton(Button btn, double radius)
        {
            var template = new ControlTemplate(typeof(Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            borderFactory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            borderFactory.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            borderFactory.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            borderFactory.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });

            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(presenter);

            template.VisualTree = borderFactory;
            btn.Template = template;
        }

        public static Border CanopyToggle(Func<bool> getter, Action<bool> setter)
        {
            var knob = new Ellipse
            {
                Width = 15,
                Height = 15,
                Fill = Brushes.White,
                HorizontalAlignment = getter() ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                Margin = new Thickness(2)
            };
            var pill = new Border
            {
                Width = 34,
                Height = 19,
                CornerRadius = new CornerRadius(9.5),
                Background = ThemeTokens.BrushOf(getter() ? ThemeTokens.Canopy : Color.FromArgb(40, 128, 128, 128)),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                Child = knob
            };
            pill.MouseLeftButtonDown += (s, e) =>
            {
                bool next = !getter();
                setter(next);
                pill.Background = ThemeTokens.BrushOf(next ? ThemeTokens.Canopy : Color.FromArgb(40, 128, 128, 128));
                knob.HorizontalAlignment = next ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                e.Handled = true;
            };
            return pill;
        }

        public static Border ModeSegmentedBar(FreefallAppState state, Action onChanged = null)
        {
            var grid = new Grid();
            var modes = new[] { InputMode.DryRun, InputMode.Background, InputMode.Drive, InputMode.Guide };
            for (int i = 0; i < modes.Length; i++)
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Action rebuild = null;
            rebuild = () =>
            {
                grid.Children.Clear();
                for (int i = 0; i < modes.Length; i++)
                {
                    var m = modes[i];
                    bool selected = state.Mode == m;
                    bool disabled = m == InputMode.Drive && !state.DriveConsent;

                    var cell = new Border
                    {
                        CornerRadius = new CornerRadius(7),
                        Height = 25,
                        Background = selected ? ThemeTokens.BrushOf(ThemeTokens.Surface) : Brushes.Transparent,
                        Cursor = disabled ? Cursors.Arrow : Cursors.Hand,
                        ToolTip = disabled ? "Turn on Allow Drive mode in Settings > Safety first" : m.Note(),
                        Child = new TextBlock
                        {
                            Text = m.Title(),
                            FontFamily = ThemeTokens.UiFont,
                            FontSize = 12,
                            FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal,
                            Foreground = ThemeTokens.BrushOf(disabled ? ThemeTokens.Ink3 : ThemeTokens.Ink),
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center
                        }
                    };
                    cell.MouseLeftButtonDown += (s, e) =>
                    {
                        if (!disabled)
                        {
                            state.Mode = m;
                            rebuild();
                            if (onChanged != null) onChanged();
                        }
                        e.Handled = true;
                    };
                    Grid.SetColumn(cell, i);
                    grid.Children.Add(cell);
                }
            };
            rebuild();

            return new Border
            {
                Background = ThemeTokens.BrushOf(ThemeTokens.SurfaceSunken),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(2),
                Child = grid
            };
        }

        public static Border Card(UIElement child, Thickness? padding = null)
        {
            return new Border
            {
                Background = ThemeTokens.BrushOf(ThemeTokens.SurfaceSunken),
                BorderBrush = ThemeTokens.BrushOf(ThemeTokens.Hairline),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = padding ?? new Thickness(12),
                Child = child
            };
        }

        public static UIElement StepGlyph(string status, bool ok = true)
        {
            Color col = status == "failed" || !ok ? ThemeTokens.Cutaway
                : status == "waiting" ? ThemeTokens.Hold
                : status == "todo" ? ThemeTokens.Ink3
                : ThemeTokens.Canopy;
            Color bg = status == "failed" || !ok ? Color.FromArgb(36, col.R, col.G, col.B) : ThemeTokens.CanopySoft;

            string txt = (status == "failed" || !ok) ? "✕" : status == "done" ? "✓" : "•";
            return new Border
            {
                Width = 17,
                Height = 17,
                CornerRadius = new CornerRadius(8.5),
                Background = ThemeTokens.BrushOf(bg),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = txt,
                    FontSize = 9.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = ThemeTokens.BrushOf(col),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
        }

        public static string FormatDuration(double sec)
        {
            if (sec < 10) return sec.ToString("0.0") + " s";
            if (sec < 60) return Math.Round(sec).ToString("0") + " s";
            if (sec < 3600) return Math.Round(sec / 60).ToString("0") + " min";
            return Math.Round(sec / 3600).ToString("0") + " h";
        }

        public static string FormatAgo(DateTime utc)
        {
            double s = (DateTime.UtcNow - utc).TotalSeconds;
            if (s < 3600) return Math.Max(1, (int)(s / 60)) + " m";
            if (s < 86400) return ((int)(s / 3600)) + " h";
            return utc.ToLocalTime().ToString("ddd");
        }

        public static void RenderWindowToPng(Window win, string outPath)
        {
            var elem = win.Content as FrameworkElement;
            if (elem == null) return;
            win.Content = null;

            double targetW = !double.IsNaN(win.Width) && win.Width > 0 ? win.Width : 364;
            double targetH = !double.IsNaN(win.Height) && win.Height > 0 ? win.Height : double.PositiveInfinity;

            var host = new Border
            {
                Width = !double.IsInfinity(targetW) ? targetW : double.NaN,
                Height = !double.IsInfinity(targetH) ? targetH : double.NaN,
                Background = (win.Background != null && win.Background != Brushes.Transparent) ? win.Background : ThemeTokens.BrushOf(ThemeTokens.Surface),
                Child = elem
            };

            host.Measure(new Size(targetW, targetH));
            double finalW = Math.Max(1, !double.IsInfinity(targetW) ? targetW : host.DesiredSize.Width);
            double finalH = Math.Max(1, !double.IsInfinity(targetH) ? targetH : host.DesiredSize.Height);
            host.Arrange(new Rect(0, 0, finalW, finalH));
            host.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Render, new Action(() => { }));

            var rtb = new RenderTargetBitmap((int)Math.Round(finalW), (int)Math.Round(finalH), 96, 96, PixelFormats.Pbgra32);
            rtb.Render(host);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(outPath)));
            using (var fs = File.Create(outPath)) enc.Save(fs);
        }
    }

    /// 360px Tray Popover / Floating Command Box — exact Windows replica of macOS PopoverView.swift.
    public sealed class PopoverWindow : Window
    {
        private readonly FreefallAppState _state;
        private readonly Action _openSettings;
        private readonly Action _openHistory;
        private readonly Action _quitApp;
        private readonly StackPanel _rootHost = new StackPanel();
        private TextBox _askBox;
        public bool KeepOpenForShot;

        public PopoverWindow(FreefallAppState state, Action openSettings, Action openHistory, Action quitApp)
        {
            _state = state;
            _openSettings = openSettings;
            _openHistory = openHistory;
            _quitApp = quitApp;

            Title = "Freefall";
            Width = 364;
            SizeToContent = SizeToContent.Height;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;

            var outer = new Border
            {
                Width = 360,
                Margin = new Thickness(2),
                CornerRadius = new CornerRadius(14),
                Background = ThemeTokens.BrushOf(ThemeTokens.Surface),
                BorderBrush = ThemeTokens.BrushOf(ThemeTokens.HairlineStrong),
                BorderThickness = new Thickness(1),
                Child = _rootHost
            };
            Content = outer;

            Deactivated += (s, e) =>
            {
                if (!KeepOpenForShot && IsVisible) Hide();
            };

            SourceInitialized += (s, e) =>
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (!_state.LetModelSeeFreefall)
                    Win32Native.SetWindowDisplayAffinity(hwnd, Win32Native.WDA_EXCLUDEFROMCAPTURE);
            };

            _state.PropertyChanged += (s, e) =>
            {
                if (IsVisible && e.PropertyName != "Draft") Rebuild();
            };

            Rebuild();
        }

        public void ShowNearTray()
        {
            Rebuild();
            Show();
            UpdateLayout();

            var wa = SystemParameters.WorkArea;
            Left = Math.Max(wa.Left + 12, wa.Right - ActualWidth - 16);
            Top = Math.Max(wa.Top + 12, wa.Bottom - ActualHeight - 12);
            Activate();
            if (_askBox != null) _askBox.Focus();
        }

        public void Rebuild()
        {
            string savedDraft = _askBox != null ? _askBox.Text : _state.Draft;
            _rootHost.Children.Clear();

            // 1. Header
            var header = new DockPanel { Margin = new Thickness(14, 12, 14, 10) };
            var brand = new StackPanel { Orientation = Orientation.Horizontal };
            brand.Children.Add(UiKit.DropMark(16));
            brand.Children.Add(new TextBlock
            {
                Text = "Freefall",
                FontFamily = ThemeTokens.UiFont,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink),
                Margin = new Thickness(7, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            DockPanel.SetDock(brand, Dock.Left);
            header.Children.Add(brand);

            var rightHeader = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Color stCol = _state.Status == ConnectionState.Connected ? (_state.IsActiveWork ? ThemeTokens.Canopy : ThemeTokens.Landed)
                : _state.Status == ConnectionState.Connecting ? ThemeTokens.Hold
                : _state.Status == ConnectionState.Unreachable ? ThemeTokens.Cutaway : ThemeTokens.Ink3;
            rightHeader.Children.Add(new Ellipse { Width = 6.5, Height = 6.5, Fill = ThemeTokens.BrushOf(stCol), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 5, 0) });
            rightHeader.Children.Add(new TextBlock
            {
                Text = _state.StatusWord,
                FontFamily = ThemeTokens.UiFont,
                FontSize = 11.5,
                Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            });
            var gearBtn = UiKit.LinkButton("⚙", () => { Hide(); if (_openSettings != null) _openSettings(); });
            gearBtn.FontSize = 14;
            gearBtn.ToolTip = "Settings";
            rightHeader.Children.Add(gearBtn);
            header.Children.Add(rightHeader);
            _rootHost.Children.Add(header);

            // 2. Brain problem banner or Streaming Indicator
            if (!string.IsNullOrEmpty(_state.BrainNote) && _state.Status != ConnectionState.Connected)
            {
                var errRow = new DockPanel { Margin = new Thickness(14, 0, 14, 10) };
                if (_state.Status == ConnectionState.Unreachable)
                {
                    var retry = UiKit.LinkButton("Retry", () => _state.Connect(), ThemeTokens.Canopy);
                    DockPanel.SetDock(retry, Dock.Right);
                    errRow.Children.Add(retry);
                }
                errRow.Children.Add(new TextBlock
                {
                    Text = "⚠ " + _state.BrainNote,
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 11.5,
                    Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2)
                });
                _rootHost.Children.Add(errRow);
            }
            else if (_state.Status == ConnectionState.Connected)
            {
                var sendRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 0, 14, 10) };
                sendRow.Children.Add(new Ellipse { Width = 6, Height = 6, Fill = ThemeTokens.BrushOf(ThemeTokens.Canopy), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
                sendRow.Children.Add(new TextBlock
                {
                    Text = _state.SendingText,
                    FontSize = 11.5,
                    Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2),
                    TextWrapping = TextWrapping.Wrap,
                    MaxWidth = 315
                });
                _rootHost.Children.Add(sendRow);
            }

            // 3. Model Offer banner when on Demo or missing key
            var prov = FreefallRules.GetProvider(_state.Provider);
            bool missingKey = prov.KeyAccount != null && !CredentialVault.Has(prov.KeyAccount);
            if (prov.Scripted || missingKey)
            {
                var offerStack = new StackPanel();
                offerStack.Children.Add(new TextBlock
                {
                    Text = prov.Scripted
                        ? "Demo model is selected: it plans dry runs offline and clicks nothing. Pick a real model to get work done."
                        : (prov.Name + " needs an API key (" + prov.KeyAccount + ") before it can answer."),
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 11.5,
                    Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink),
                    Margin = new Thickness(0, 0, 0, 8)
                });
                offerStack.Children.Add(UiKit.PrimaryButton("Configure model in Settings", () => { Hide(); if (_openSettings != null) _openSettings(); }));
                var offerCard = new Border
                {
                    Margin = new Thickness(14, 0, 14, 10),
                    Padding = new Thickness(10),
                    CornerRadius = new CornerRadius(10),
                    Background = ThemeTokens.BrushOf(ThemeTokens.SurfaceSunken),
                    BorderBrush = ThemeTokens.BrushOf(ThemeTokens.Hold),
                    BorderThickness = new Thickness(1),
                    Child = offerStack
                };
                _rootHost.Children.Add(offerCard);
            }

            // 4. Ask Input Field with Mic Button
            var askGrid = new DockPanel();
            var micBtn = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(14),
                Background = _state.Listening ? ThemeTokens.BrushOf(ThemeTokens.Canopy) : Brushes.Transparent,
                BorderBrush = ThemeTokens.BrushOf(ThemeTokens.Canopy),
                BorderThickness = new Thickness(_state.Listening ? 0 : 1.3),
                Cursor = Cursors.Hand,
                Margin = new Thickness(6, 0, 8, 0),
                ToolTip = "Talk: hold " + _state.TalkShortcutDisplay,
                Child = new TextBlock
                {
                    Text = "🎤",
                    FontSize = 12,
                    Foreground = _state.Listening ? Brushes.White : ThemeTokens.BrushOf(ThemeTokens.Canopy),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            micBtn.MouseLeftButtonDown += (s, e) =>
            {
                if (_state.Listening) _state.StopListening(); else _state.StartListening();
                e.Handled = true;
            };
            DockPanel.SetDock(micBtn, Dock.Left);
            askGrid.Children.Add(micBtn);

            _askBox = new TextBox
            {
                Text = savedDraft,
                FontFamily = ThemeTokens.UiFont,
                FontSize = 13,
                Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                VerticalContentAlignment = VerticalAlignment.Center,
                CaretBrush = ThemeTokens.BrushOf(ThemeTokens.Canopy)
            };
            var placeholder = new TextBlock
            {
                Text = "Ask Freefall to do something",
                FontSize = 13,
                Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink3),
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                Visibility = string.IsNullOrEmpty(savedDraft) ? Visibility.Visible : Visibility.Collapsed
            };
            _askBox.TextChanged += (s, e) =>
            {
                _state.Draft = _askBox.Text;
                placeholder.Visibility = string.IsNullOrEmpty(_askBox.Text) ? Visibility.Visible : Visibility.Collapsed;
            };
            _askBox.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter && !string.IsNullOrWhiteSpace(_askBox.Text))
                {
                    string q = _askBox.Text;
                    _askBox.Text = "";
                    _state.Ask(q);
                    e.Handled = true;
                }
                else if (e.Key == Key.Escape)
                {
                    Hide();
                    e.Handled = true;
                }
            };

            var boxOverlay = new Grid();
            boxOverlay.Children.Add(placeholder);
            boxOverlay.Children.Add(_askBox);
            askGrid.Children.Add(boxOverlay);

            _rootHost.Children.Add(new Border
            {
                Margin = new Thickness(14, 0, 14, 0),
                Height = 40,
                CornerRadius = new CornerRadius(8),
                Background = ThemeTokens.BrushOf(ThemeTokens.SurfaceSunken),
                BorderBrush = ThemeTokens.BrushOf(ThemeTokens.HairlineStrong),
                BorderThickness = new Thickness(1),
                Child = askGrid
            });

            // 5. Talk shortcut hint + instant command tip
            var hintBar = new DockPanel { Margin = new Thickness(14, 6, 14, 0) };
            var leftHint = new StackPanel { Orientation = Orientation.Horizontal };
            leftHint.Children.Add(new TextBlock { Text = "Hold ", FontSize = 11, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2), VerticalAlignment = VerticalAlignment.Center });
            leftHint.Children.Add(UiKit.Keycap(_state.TalkShortcutDisplay));
            leftHint.Children.Add(new TextBlock { Text = " to talk", FontSize = 11, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2), VerticalAlignment = VerticalAlignment.Center });
            DockPanel.SetDock(leftHint, Dock.Left);
            hintBar.Children.Add(leftHint);
            hintBar.Children.Add(new TextBlock
            {
                Text = "Instant: “scroll down”",
                FontSize = 11,
                Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink3),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Instant commands need no model: scroll down, next tab, zoom in, open Notepad, again"
            });
            _rootHost.Children.Add(hintBar);

            // 6. Live Toggle + Four Modes Segmented Control
            var modePanel = new StackPanel { Margin = new Thickness(14, 10, 14, 12) };
            var liveRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var liveToggle = UiKit.CanopyToggle(() => _state.Live, on => _state.SetLive(on));
            DockPanel.SetDock(liveToggle, Dock.Right);
            liveRow.Children.Add(liveToggle);

            var liveLeft = new StackPanel { Orientation = Orientation.Horizontal };
            liveLeft.Children.Add(new Ellipse
            {
                Width = 6, Height = 6,
                Fill = ThemeTokens.BrushOf(_state.Live ? ThemeTokens.Canopy : ThemeTokens.Ink3),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            });
            var liveTexts = new StackPanel();
            liveTexts.Children.Add(new TextBlock { Text = "Live", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink) });
            liveTexts.Children.Add(new TextBlock
            {
                Text = _state.Live ? (_state.LiveDetail ?? "Listening and watching") : "Talk while it watches and acts",
                FontSize = 11,
                Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2)
            });
            liveLeft.Children.Add(liveTexts);
            liveRow.Children.Add(liveLeft);
            modePanel.Children.Add(liveRow);

            var noteLabel = new TextBlock
            {
                Text = _state.EffectiveModeNote,
                FontSize = 11.5,
                Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 7, 0, 0)
            };
            modePanel.Children.Add(UiKit.ModeSegmentedBar(_state, () => noteLabel.Text = _state.EffectiveModeNote));
            modePanel.Children.Add(noteLabel);
            _rootHost.Children.Add(modePanel);

            // 7. Answer Card (Copy / Insert)
            if (!string.IsNullOrEmpty(_state.Answer))
            {
                _rootHost.Children.Add(Divider());
                var ansStack = new StackPanel();
                var ansHdr = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
                var dismissBtn = UiKit.LinkButton("Dismiss", () => _state.Answer = null);
                DockPanel.SetDock(dismissBtn, Dock.Right);
                ansHdr.Children.Add(dismissBtn);
                ansHdr.Children.Add(new TextBlock
                {
                    Text = _state.AnswerIsProblem ? "What happened" : "Answer",
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink3)
                });
                ansStack.Children.Add(ansHdr);

                ansStack.Children.Add(new TextBlock
                {
                    Text = _state.Answer,
                    FontSize = 12.5,
                    Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 8)
                });

                var ansBtns = new StackPanel { Orientation = Orientation.Horizontal };
                ansBtns.Children.Add(UiKit.SecondaryButton("Copy", () => Clipboard.SetText(_state.Answer)));
                if (!_state.AnswerIsProblem)
                {
                    var ins = UiKit.SecondaryButton("Insert", () =>
                    {
                        if (_state.Session != null) _state.Session.InsertAnswerAsync(_state.Answer);
                    });
                    ins.Margin = new Thickness(8, 0, 0, 0);
                    ansBtns.Children.Add(ins);
                }
                else
                {
                    var rep = UiKit.SecondaryButton("Copy a report", () => Clipboard.SetText(_state.BuildDiagnosticReport()));
                    rep.Margin = new Thickness(8, 0, 0, 0);
                    ansBtns.Children.Add(rep);
                }
                ansStack.Children.Add(ansBtns);

                var cardWrap = UiKit.Card(ansStack, new Thickness(10));
                cardWrap.Margin = new Thickness(14, 10, 14, 10);
                _rootHost.Children.Add(cardWrap);
            }

            // 8. Active Task ("Now")
            var active = _state.ActiveTask;
            if (active != null)
            {
                _rootHost.Children.Add(Divider());
                var nowWrap = new StackPanel { Margin = new Thickness(14, 10, 14, 10) };
                nowWrap.Children.Add(new TextBlock { Text = "Now", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink3), Margin = new Thickness(0, 0, 0, 6) });

                var cardInner = new StackPanel();
                var topRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
                var stopBtn = UiKit.SecondaryButton("■ Stop", () => _state.StopEverything());
                DockPanel.SetDock(stopBtn, Dock.Right);
                topRow.Children.Add(stopBtn);
                topRow.Children.Add(new TextBlock
                {
                    Text = active.Title,
                    FontSize = 13,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                });
                cardInner.Children.Add(topRow);

                foreach (var st in active.Steps.Skip(Math.Max(0, active.Steps.Count - 6)))
                {
                    var sRow = new DockPanel { Height = 24 };
                    if (st.TotalMs > 0)
                    {
                        var tm = new TextBlock
                        {
                            Text = (st.TotalMs / 1000.0).ToString("0.0") + " s",
                            FontFamily = ThemeTokens.MonoFont,
                            FontSize = 11,
                            Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink3),
                            VerticalAlignment = VerticalAlignment.Center
                        };
                        DockPanel.SetDock(tm, Dock.Right);
                        sRow.Children.Add(tm);
                    }
                    var g = UiKit.StepGlyph(st.Status, st.Ok);
                    DockPanel.SetDock(g, Dock.Left);
                    sRow.Children.Add(g);
                    sRow.Children.Add(new TextBlock
                    {
                        Text = st.Text,
                        FontSize = 12.5,
                        Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink),
                        Margin = new Thickness(8, 0, 8, 0),
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        VerticalAlignment = VerticalAlignment.Center
                    });
                    cardInner.Children.Add(sRow);
                }
                nowWrap.Children.Add(UiKit.Card(cardInner, new Thickness(10)));
                _rootHost.Children.Add(nowWrap);
            }

            // 9. Recent Tasks
            _rootHost.Children.Add(Divider());
            var recPanel = new StackPanel { Margin = new Thickness(14, 10, 14, 10) };
            var recHdr = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var seeAll = UiKit.LinkButton("See all", () => { Hide(); if (_openHistory != null) _openHistory(); });
            DockPanel.SetDock(seeAll, Dock.Right);
            recHdr.Children.Add(seeAll);
            recHdr.Children.Add(new TextBlock { Text = "Recent", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink3) });
            recPanel.Children.Add(recHdr);

            var recents = _state.RecentTasks;
            if (recents.Count == 0)
            {
                recPanel.Children.Add(new TextBlock
                {
                    Text = "Nothing yet. Ask for something above.",
                    FontSize = 12,
                    Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2),
                    Margin = new Thickness(0, 4, 0, 4)
                });
            }
            else
            {
                foreach (var t in recents)
                {
                    var r = new DockPanel { Height = 26 };
                    var ago = new TextBlock { Text = UiKit.FormatAgo(t.Started), FontSize = 11, Width = 36, TextAlignment = TextAlignment.Right, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink3), VerticalAlignment = VerticalAlignment.Center };
                    DockPanel.SetDock(ago, Dock.Right);
                    r.Children.Add(ago);

                    var dur = new TextBlock { Text = UiKit.FormatDuration(t.DurationSeconds), FontFamily = ThemeTokens.MonoFont, FontSize = 11, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink3), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0) };
                    DockPanel.SetDock(dur, Dock.Right);
                    r.Children.Add(dur);

                    var gl = UiKit.StepGlyph(t.Landed ? "done" : "failed", t.Landed);
                    DockPanel.SetDock(gl, Dock.Left);
                    r.Children.Add(gl);

                    r.Children.Add(new TextBlock
                    {
                        Text = t.Title,
                        FontSize = 12.5,
                        Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink),
                        Margin = new Thickness(8, 0, 0, 0),
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        VerticalAlignment = VerticalAlignment.Center
                    });
                    recPanel.Children.Add(r);
                }
            }
            _rootHost.Children.Add(recPanel);

            // 10. Footer
            _rootHost.Children.Add(Divider());
            var footer = new DockPanel { Margin = new Thickness(14, 9, 14, 9) };
            var quit = UiKit.LinkButton("Quit", () => { if (_quitApp != null) _quitApp(); });
            DockPanel.SetDock(quit, Dock.Right);
            footer.Children.Add(quit);

            var fLeft = new StackPanel { Orientation = Orientation.Horizontal };
            fLeft.Children.Add(UiKit.LinkButton("History", () => { Hide(); if (_openHistory != null) _openHistory(); }));
            var setLink = UiKit.LinkButton("Settings", () => { Hide(); if (_openSettings != null) _openSettings(); });
            setLink.Margin = new Thickness(14, 0, 0, 0);
            fLeft.Children.Add(setLink);
            footer.Children.Add(fLeft);
            _rootHost.Children.Add(footer);
        }

        private static Border Divider()
        {
            return new Border { Height = 1, Background = ThemeTokens.BrushOf(ThemeTokens.Hairline) };
        }
    }

    /// 720x700 First-Run Onboarding Wizard — exact Windows replica of macOS OnboardingView.swift
    /// (1a: Agent + First Look + Key Check, 1b: Disclosure & Private Mode, 2: Windows Readiness, 3: Voice & Local Speech, 4: Interactive Practice Stage).
    public sealed class OnboardingWindow : Window
    {
        private readonly FreefallAppState _state;
        private readonly Action _onFinish;
        private int _stepIndex = 0; // 0=Agent, 1=Share, 2=Permissions, 3=Voice, 4=Practice
        private readonly DockPanel _shell = new DockPanel();
        private string _firstLookResult;
        private string _keyVerdict;

        // Interactive practice stage animation
        private int _practicePhase = 0;
        private DispatcherTimer _practiceTimer;

        public OnboardingWindow(FreefallAppState state, Action onFinish, int startStep = 0)
        {
            _state = state;
            _onFinish = onFinish;
            _stepIndex = startStep;

            Title = "Welcome to Freefall";
            Width = 720;
            Height = 700;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.NoResize;
            Background = ThemeTokens.BrushOf(ThemeTokens.Surface);

            Content = _shell;
            RenderStep();
        }

        private void RenderStep()
        {
            _shell.Children.Clear();

            // Top step pills bar (1 Agent, 2 Readiness, 3 Voice)
            var topBar = new DockPanel { Margin = new Thickness(28, 18, 28, 12) };
            topBar.Children.Add(new TextBlock
            {
                Text = "Freefall",
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink),
                VerticalAlignment = VerticalAlignment.Center
            });

            var pills = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            int activeTab = _stepIndex <= 1 ? 0 : _stepIndex == 2 ? 1 : _stepIndex == 3 ? 2 : 3;
            string[] tabNames = { "1  Agent", "2  Permissions", "3  Voice" };
            for (int i = 0; i < 3; i++)
            {
                bool cur = activeTab == i;
                bool done = activeTab > i;
                pills.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(14),
                    Padding = new Thickness(12, 4, 12, 4),
                    Margin = new Thickness(2, 0, 2, 0),
                    Background = cur ? ThemeTokens.BrushOf(ThemeTokens.Ink) : Brushes.Transparent,
                    Child = new TextBlock
                    {
                        Text = done ? ("✓ " + tabNames[i].Substring(3)) : tabNames[i],
                        FontSize = 12,
                        FontWeight = cur ? FontWeights.SemiBold : FontWeights.Medium,
                        Foreground = cur ? ThemeTokens.BrushOf(ThemeTokens.Surface) : ThemeTokens.BrushOf(ThemeTokens.Ink2)
                    }
                });
            }
            var pillTrack = new Border
            {
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(3),
                Background = ThemeTokens.BrushOf(ThemeTokens.SurfaceSunken),
                BorderBrush = ThemeTokens.BrushOf(ThemeTokens.HairlineStrong),
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Right,
                Child = pills
            };
            topBar.Children.Add(pillTrack);
            DockPanel.SetDock(topBar, Dock.Top);
            _shell.Children.Add(topBar);

            // Footer
            var footerWrap = new StackPanel();
            footerWrap.Children.Add(new Border { Height = 1, Background = ThemeTokens.BrushOf(ThemeTokens.Hairline) });
            var footer = new DockPanel { Margin = new Thickness(40, 14, 40, 16) };
            if (_stepIndex > 0)
            {
                var back = UiKit.SecondaryButton("← Back", () => { _stepIndex--; RenderStep(); });
                DockPanel.SetDock(back, Dock.Left);
                footer.Children.Add(back);
            }

            var rightFoot = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            if (_stepIndex == 0 || _stepIndex == 3)
            {
                var skip = UiKit.LinkButton("Skip", () => { _stepIndex++; RenderStep(); });
                skip.Margin = new Thickness(0, 0, 16, 0);
                rightFoot.Children.Add(skip);
            }

            string primaryTitle = _stepIndex == 1 ? "I understand" : _stepIndex == 4 ? "Done" : "Continue";
            var nextBtn = UiKit.PrimaryButton(primaryTitle, () =>
            {
                if (_stepIndex == 1) _state.AcceptDisclosure();
                if (_stepIndex < 4) { _stepIndex++; RenderStep(); }
                else
                {
                    _state.Onboarded = true;
                    Close();
                    if (_onFinish != null) _onFinish();
                }
            });
            if (_stepIndex == 1 && _state.CaptureScope == CaptureMode.App && string.IsNullOrWhiteSpace(_state.PrivateApp))
                nextBtn.IsEnabled = false;
            rightFoot.Children.Add(nextBtn);
            footer.Children.Add(rightFoot);
            footerWrap.Children.Add(footer);
            DockPanel.SetDock(footerWrap, Dock.Bottom);
            _shell.Children.Add(footerWrap);

            // Hero Sky Art band for steps 1, 2, 4
            if (_stepIndex == 1 || _stepIndex == 2 || _stepIndex == 4)
            {
                var hero = BuildHeroBand();
                DockPanel.SetDock(hero, Dock.Top);
                _shell.Children.Add(hero);
            }

            // Main scrollable step content
            var body = new StackPanel { Margin = new Thickness(40, 16, 40, 16) };
            switch (_stepIndex)
            {
                case 0: BuildAgentStep(body); break;
                case 1: BuildShareStep(body); break;
                case 2: BuildPermissionsStep(body); break;
                case 3: BuildVoiceStep(body); break;
                case 4: BuildPracticeStep(body); break;
            }
            _shell.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = body });
        }

        private Border BuildHeroBand()
        {
            double h = _stepIndex == 4 ? 172 : 138;
            var grid = new Grid { Height = h, Background = ThemeTokens.AltitudeSkyBrush(), ClipToBounds = true };

            if (_stepIndex == 1)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                row.Children.Add(new Border
                {
                    Width = 175, Height = 92, CornerRadius = new CornerRadius(10), Background = Brushes.White, Padding = new Thickness(12),
                    Child = new TextBlock
                    {
                        Text = _state.CaptureScope == CaptureMode.App && !string.IsNullOrEmpty(_state.PrivateApp) ? ("Only " + _state.PrivateApp) : "Your Windows Screen",
                        FontWeight = FontWeights.Bold, FontSize = 13, Foreground = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                    }
                });
                row.Children.Add(new TextBlock { Text = "   • • • ▶   ", FontSize = 15, FontWeight = FontWeights.Bold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
                var recList = _state.CurrentRecipients;
                string dest = recList.Count == 0 ? "This PC only" : string.Join(", ", recList);
                row.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(16), Background = Brushes.White, Padding = new Thickness(16, 7, 16, 7), VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = dest, FontWeight = FontWeights.SemiBold, FontSize = 13, Foreground = Brushes.Black }
                });
                grid.Children.Add(row);
            }
            else if (_stepIndex == 2)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                foreach (var t in new[] { Tuple.Create("🖱", "Act (UIA & Input)"), Tuple.Create("🖥", "See (Desktop)"), Tuple.Create("🎤", "Hear (Mic)") })
                {
                    var card = new StackPanel { Margin = new Thickness(16, 0, 16, 0), HorizontalAlignment = HorizontalAlignment.Center };
                    card.Children.Add(new Border
                    {
                        Width = 66, Height = 66, CornerRadius = new CornerRadius(18), Background = Brushes.White,
                        Child = new TextBlock { Text = t.Item1, FontSize = 26, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                    });
                    card.Children.Add(new TextBlock { Text = t.Item2, FontSize = 12, FontWeight = FontWeights.Bold, Foreground = Brushes.Black, Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Center });
                    row.Children.Add(card);
                }
                grid.Children.Add(row);
            }
            else if (_stepIndex == 4)
            {
                // Interactive Practice Directory Stage with the Drop searching for "Jev"
                var canvas = new Canvas { Width = 720, Height = 172 };
                var cardStack = new StackPanel();
                cardStack.Children.Add(new TextBlock { Text = "Practice: Directory", FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = Brushes.Black, Margin = new Thickness(0, 0, 0, 10) });

                var searchBar = new StackPanel { Orientation = Orientation.Horizontal };
                string q = _practicePhase >= 3 ? "Jev" : "Search people";
                searchBar.Children.Add(new Border
                {
                    Width = 225, Height = 28, CornerRadius = new CornerRadius(6), Background = Brushes.White,
                    BorderBrush = _practicePhase == 2 || _practicePhase == 3 ? ThemeTokens.BrushOf(ThemeTokens.Canopy) : Brushes.LightGray,
                    BorderThickness = new Thickness(_practicePhase == 2 || _practicePhase == 3 ? 2 : 1),
                    Padding = new Thickness(8, 0, 8, 0),
                    Child = new TextBlock { Text = "🔍 " + q, FontSize = 12.5, Foreground = _practicePhase >= 3 ? Brushes.Black : Brushes.Gray, VerticalAlignment = VerticalAlignment.Center }
                });
                searchBar.Children.Add(new Border
                {
                    Width = 76, Height = 28, Margin = new Thickness(8, 0, 0, 0), CornerRadius = new CornerRadius(6),
                    Background = new SolidColorBrush(Color.FromRgb(238, 240, 243)),
                    BorderBrush = _practicePhase == 4 ? ThemeTokens.BrushOf(ThemeTokens.Canopy) : Brushes.LightGray,
                    BorderThickness = new Thickness(_practicePhase == 4 ? 2 : 1),
                    Child = new TextBlock { Text = "Search", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                });
                cardStack.Children.Add(searchBar);
                cardStack.Children.Add(new TextBlock
                {
                    Text = _practicePhase == 5 ? "✓ Results for Jev: Jev Lindqvist" : "No search yet",
                    FontFamily = ThemeTokens.MonoFont,
                    FontSize = 11.5,
                    Foreground = _practicePhase == 5 ? ThemeTokens.BrushOf(ThemeTokens.Landed) : Brushes.DimGray,
                    Margin = new Thickness(0, 10, 0, 0)
                });

                var stageCard = new Border
                {
                    Width = 370, Height = 124, CornerRadius = new CornerRadius(12), Background = Brushes.White, Padding = new Thickness(16, 12, 16, 12),
                    Child = cardStack
                };
                Canvas.SetLeft(stageCard, 155);
                Canvas.SetTop(stageCard, 24);
                canvas.Children.Add(stageCard);

                double dropX = _practicePhase <= 1 ? 580 : (_practicePhase <= 3 ? 290 : 445);
                double dropY = _practicePhase <= 1 ? 105 : 78;
                var dropEl = UiKit.DropMark(32);
                Canvas.SetLeft(dropEl, dropX);
                Canvas.SetTop(dropEl, dropY);
                canvas.Children.Add(dropEl);

                grid.Children.Add(canvas);
            }
            return new Border { Child = grid };
        }

        private void AddStepHeader(StackPanel p, string title, string subtitle)
        {
            p.Children.Add(new TextBlock { Text = title, FontSize = 26, FontWeight = FontWeights.Bold, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink) });
            p.Children.Add(new TextBlock { Text = subtitle, FontSize = 14.5, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2), Margin = new Thickness(0, 4, 0, 16), TextWrapping = TextWrapping.Wrap });
        }

        private void BuildAgentStep(StackPanel body)
        {
            AddStepHeader(body, "Pick your agent", "It plans every step. Use any model provider, Ollama on this PC, or the offline Demo model.");

            // First look button ("See it work first")
            var firstLookRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            firstLookRow.Children.Add(UiKit.SecondaryButton("See it work first: try “scroll down”", () =>
            {
                _firstLookResult = "Running offline instant dry-run...";
                RenderStep();
                var sw = Stopwatch.StartNew();
                _state.Connect(firstLookBlank: true);
                Task.Delay(900).ContinueWith(_ => _state.DispatchUi(() =>
                {
                    _firstLookResult = string.Format("Done in {0} ms: “scroll down” became a scroll with no model. Dry run, nothing moved.", sw.ElapsedMilliseconds);
                    RenderStep();
                }));
            }));
            if (!string.IsNullOrEmpty(_firstLookResult))
            {
                firstLookRow.Children.Add(new TextBlock
                {
                    Text = _firstLookResult, FontSize = 12, Foreground = ThemeTokens.BrushOf(ThemeTokens.Landed),
                    VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), MaxWidth = 370, TextWrapping = TextWrapping.Wrap
                });
            }
            body.Children.Add(firstLookRow);

            // Provider picker pills
            var provWrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
            foreach (var p in FreefallRules.Providers)
            {
                bool sel = string.Equals(_state.Provider, p.Name, StringComparison.OrdinalIgnoreCase);
                var btn = sel ? UiKit.PrimaryButton(p.Name, () => { }) : UiKit.SecondaryButton(p.Name, () => { _state.Provider = p.Name; _keyVerdict = null; RenderStep(); });
                btn.Margin = new Thickness(0, 0, 8, 8);
                provWrap.Children.Add(btn);
            }
            body.Children.Add(provWrap);

            // Selected provider config card
            var chosen = FreefallRules.GetProvider(_state.Provider);
            var cfgStack = new StackPanel();
            cfgStack.Children.Add(new TextBlock { Text = chosen.Name + " — " + chosen.KeyHint, FontSize = 12.5, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2), Margin = new Thickness(0, 0, 0, 10) });

            if (chosen.KeyAccount != null)
            {
                bool saved = CredentialVault.Has(chosen.KeyAccount);
                var keyRow = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
                var pwBox = new PasswordBox { Width = 320, Height = 28, VerticalContentAlignment = VerticalAlignment.Center };
                var saveBtn = UiKit.PrimaryButton(saved ? "Replace Key in DPAPI Vault" : "Save Key in DPAPI Vault", () =>
                {
                    if (!string.IsNullOrWhiteSpace(pwBox.Password))
                    {
                        CredentialVault.Save(pwBox.Password.Trim(), chosen.KeyAccount);
                        _keyVerdict = "✓ Saved securely in Windows DPAPI vault (" + chosen.KeyAccount + ").";
                        _state.ApplyBrainSettingsChanged();
                        RenderStep();
                    }
                });
                saveBtn.Margin = new Thickness(8, 0, 0, 0);
                keyRow.Children.Add(pwBox);
                keyRow.Children.Add(saveBtn);
                cfgStack.Children.Add(keyRow);

                string statusMsg = _keyVerdict ?? (saved ? ("✓ Key already saved for " + chosen.KeyAccount) : ("No key saved yet for " + chosen.KeyAccount));
                cfgStack.Children.Add(new TextBlock
                {
                    Text = statusMsg,
                    FontSize = 12,
                    Foreground = ThemeTokens.BrushOf(saved || _keyVerdict != null ? ThemeTokens.Landed : ThemeTokens.Hold),
                    Margin = new Thickness(0, 0, 0, 10)
                });
            }

            var modelRow = new StackPanel { Orientation = Orientation.Horizontal };
            modelRow.Children.Add(new TextBlock { Text = "Model: ", Width = 65, VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2) });
            var modelBox = new TextBox { Text = _state.Model, Width = 260, Height = 28, FontFamily = ThemeTokens.MonoFont, VerticalContentAlignment = VerticalAlignment.Center };
            modelBox.LostFocus += (s, e) => _state.Model = modelBox.Text;
            modelRow.Children.Add(modelBox);
            cfgStack.Children.Add(modelRow);

            var recs = _state.CurrentRecipients;
            cfgStack.Children.Add(new TextBlock
            {
                Text = recs.Count == 0 ? "Data stays on this PC." : ("Data goes to " + FreefallRules.JoinNames(recs) + "."),
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink),
                Margin = new Thickness(0, 12, 0, 0)
            });

            body.Children.Add(UiKit.Card(cfgStack, new Thickness(16)));

            if (_state.Provider != "Demo")
            {
                var demoBtn = UiKit.LinkButton("Just looking? Use the offline Demo model (no key needed)", () => { _state.Provider = "Demo"; RenderStep(); }, ThemeTokens.Canopy);
                demoBtn.Margin = new Thickness(0, 12, 0, 0);
                body.Children.Add(demoBtn);
            }
        }

        private void BuildShareStep(StackPanel body)
        {
            AddStepHeader(body, "What is sent, and to whom", "Nothing leaves your Windows PC until you agree.");

            var discCard = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = ThemeTokens.BrushOf(ThemeTokens.SurfaceSunken),
                BorderBrush = ThemeTokens.BrushOf(ThemeTokens.Canopy),
                BorderThickness = new Thickness(4, 1, 1, 1),
                Padding = new Thickness(16),
                Margin = new Thickness(0, 0, 0, 14),
                Child = new TextBlock
                {
                    Text = _state.DisclosureText,
                    FontSize = 15,
                    FontWeight = FontWeights.Medium,
                    Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink),
                    TextWrapping = TextWrapping.Wrap
                }
            };
            body.Children.Add(discCard);

            var scopeRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 12) };
            scopeRow.Children.Add(new TextBlock { Text = "Share: ", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2), Margin = new Thickness(0, 0, 10, 0) });
            var fullBtn = _state.CaptureScope == CaptureMode.Screen
                ? UiKit.PrimaryButton("Whole screen", () => { })
                : UiKit.SecondaryButton("Whole screen", () => { _state.CaptureScope = CaptureMode.Screen; RenderStep(); });
            var privBtn = _state.CaptureScope == CaptureMode.App
                ? UiKit.PrimaryButton("Private mode: one app", () => { })
                : UiKit.SecondaryButton("Private mode: one app", () => { _state.CaptureScope = CaptureMode.App; RenderStep(); });
            privBtn.Margin = new Thickness(8, 0, 0, 0);
            scopeRow.Children.Add(fullBtn);
            scopeRow.Children.Add(privBtn);
            body.Children.Add(scopeRow);

            if (_state.CaptureScope == CaptureMode.App)
            {
                var appRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
                appRow.Children.Add(new TextBlock { Text = "App to share: ", VerticalAlignment = VerticalAlignment.Center, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2), Margin = new Thickness(0, 0, 8, 0) });
                var combo = new ComboBox { Width = 240, Height = 28 };
                combo.Items.Add("");
                foreach (var a in Win32Native.ListShareableApps()) combo.Items.Add(a);
                if (!string.IsNullOrEmpty(_state.PrivateApp) && !combo.Items.Contains(_state.PrivateApp)) combo.Items.Add(_state.PrivateApp);
                combo.SelectedItem = _state.PrivateApp;
                combo.SelectionChanged += (s, e) => { _state.PrivateApp = Convert.ToString(combo.SelectedItem ?? ""); RenderStep(); };
                appRow.Children.Add(combo);
                body.Children.Add(appRow);
                body.Children.Add(new TextBlock { Text = "Only that app's windows are captured and read; everything else is blacked out.", FontSize = 12, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2) });
            }
            else
            {
                body.Children.Add(new TextBlock { Text = "Private mode sends only the windows of one app you pick. Turn it on here or any time in Settings > Privacy.", FontSize = 12.5, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2) });
            }
        }

        private void BuildPermissionsStep(StackPanel body)
        {
            int mics = WindowsAudioEngine.ListMicrophones().Count;
            AddStepHeader(body, "Windows Readiness", "Unlike macOS TCC prompts, Windows grants desktop capture and UI Automation right away.");

            var rows = new[]
            {
                Tuple.Create("Accessibility & UI Automation", "Press buttons, focus fields, insert text in Background mode, and detect Esc twice.", true, "Allowed on Windows"),
                Tuple.Create("Desktop Screen Capture", "Stream changed frames of your monitor or single app window to the planner.", true, "Allowed on Windows"),
                Tuple.Create("Microphone", "Hear you while you hold Ctrl+Space for push-to-talk (optional if you type).", mics > 0, mics > 0 ? (mics + " device(s) ready") : "No mic connected (typing works)")
            };

            foreach (var r in rows)
            {
                var dp = new DockPanel();
                var tag = new Border
                {
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(10, 3, 10, 3),
                    Background = ThemeTokens.BrushOf(r.Item3 ? ThemeTokens.CanopySoft : ThemeTokens.Surface),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock
                    {
                        Text = (r.Item3 ? "✓ " : "• ") + r.Item4,
                        FontSize = 11.5,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = ThemeTokens.BrushOf(r.Item3 ? ThemeTokens.Landed : ThemeTokens.Ink2)
                    }
                };
                DockPanel.SetDock(tag, Dock.Right);
                dp.Children.Add(tag);

                var st = new StackPanel();
                st.Children.Add(new TextBlock { Text = r.Item1, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink) });
                st.Children.Add(new TextBlock { Text = r.Item2, FontSize = 12, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2), Margin = new Thickness(0, 2, 12, 0), TextWrapping = TextWrapping.Wrap });
                dp.Children.Add(st);

                var card = UiKit.Card(dp, new Thickness(14, 10, 14, 10));
                card.Margin = new Thickness(0, 0, 0, 10);
                body.Children.Add(card);
            }
        }

        private void BuildVoiceStep(StackPanel body)
        {
            AddStepHeader(body, "Talk to it", "Hold Ctrl + Space from any app to speak, or type in the tray popover.");

            var hkRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            hkRow.Children.Add(new TextBlock { Text = "Hold  ", FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink), VerticalAlignment = VerticalAlignment.Center });
            hkRow.Children.Add(UiKit.Keycap("Ctrl"));
            hkRow.Children.Add(new TextBlock { Text = " + ", FontSize = 15, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2), VerticalAlignment = VerticalAlignment.Center });
            hkRow.Children.Add(UiKit.Keycap("Space"));
            hkRow.Children.Add(new TextBlock { Text = "  to talk in any app.", FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink), VerticalAlignment = VerticalAlignment.Center });
            body.Children.Add(hkRow);

            var sttStack = new StackPanel();
            sttStack.Children.Add(new TextBlock { Text = "Speech to text", FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink), Margin = new Thickness(0, 0, 0, 8) });

            var opts = new List<Tuple<string, string, string>>
            {
                Tuple.Create("", "Cloud (Default)", "No download. Uses OpenAI / DeepSeek / Gemini speech-to-text, with Windows on-device SAPI fallback."),
                Tuple.Create("parakeet:v3", "Parakeet v3 (670 MB · On-device)", "Recommended offline ONNX model, 25 European languages."),
                Tuple.Create("whisper:small", "Whisper Small (250 MB · On-device)", "Smallest offline model, 99 languages (including Persian)."),
                Tuple.Create("whisper:turbo", "Whisper Turbo (1.1 GB · On-device)", "High-accuracy offline 99-language model.")
            };

            foreach (var o in opts)
            {
                bool active = _state.SpeechModel == o.Item1;
                var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
                var actBtn = active
                    ? UiKit.PrimaryButton("In use", () => { })
                    : UiKit.SecondaryButton("Use", () => { _state.SpeechModel = o.Item1; RenderStep(); });
                DockPanel.SetDock(actBtn, Dock.Right);
                row.Children.Add(actBtn);

                var tx = new StackPanel();
                tx.Children.Add(new TextBlock { Text = o.Item2, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink) });
                tx.Children.Add(new TextBlock { Text = o.Item3, FontSize = 11.5, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 12, 0) });
                row.Children.Add(tx);
                sttStack.Children.Add(row);
            }
            body.Children.Add(UiKit.Card(sttStack, new Thickness(14)));

            var replyRow = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
            var toggle = UiKit.CanopyToggle(() => _state.VoiceOn, v => { _state.VoiceOn = v; RenderStep(); });
            DockPanel.SetDock(toggle, Dock.Right);
            replyRow.Children.Add(toggle);
            var rText = new StackPanel();
            rText.Children.Add(new TextBlock { Text = "Also speak replies out loud", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink) });
            rText.Children.Add(new TextBlock { Text = "Off by default. Answers always appear written on screen; Windows SAPI reads them aloud with no cloud key.", FontSize = 11.5, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2) });
            replyRow.Children.Add(rText);
            body.Children.Add(UiKit.Card(replyRow, new Thickness(14, 10, 14, 10)));

            if (_state.VoiceOn)
            {
                var testBtn = UiKit.SecondaryButton("🔊 Play a test reply", () => _state.Audio.SpeakText("Hi, I'm Freefall for Windows. Hold Control and Space and tell me what to do.", _state.VoiceName, _state.VoiceRate));
                testBtn.Margin = new Thickness(0, 10, 0, 0);
                testBtn.HorizontalAlignment = HorizontalAlignment.Left;
                body.Children.Add(testBtn);
            }
        }

        private void BuildPracticeStep(StackPanel body)
        {
            AddStepHeader(body, "Try it safely", "Optional. Watch Freefall search the practice app above; nothing on your PC is touched.");

            string[] captions =
            {
                "Watch it search a practice app.",
                "You said: search the directory for Jev.",
                "Clicking the search field...",
                "Typing Jev...",
                "Pressing Search...",
                "Done. Your pointer never moved."
            };

            var playRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            playRow.Children.Add(UiKit.PrimaryButton(_practicePhase == 0 ? "▶ Show me" : "▶ Run again", () =>
            {
                if (_practiceTimer != null) _practiceTimer.Stop();
                _practicePhase = 1;
                RenderStep();
                _practiceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(850) };
                _practiceTimer.Tick += (s, e) =>
                {
                    if (_practicePhase < 5) { _practicePhase++; RenderStep(); }
                    else _practiceTimer.Stop();
                };
                _practiceTimer.Start();
            }));
            playRow.Children.Add(new TextBlock
            {
                Text = captions[Math.Min(captions.Length - 1, _practicePhase)],
                FontSize = 13,
                FontWeight = FontWeights.Medium,
                Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(14, 0, 0, 0)
            });
            body.Children.Add(playRow);

            var safetyCard = new StackPanel();
            var escRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            escRow.Children.Add(UiKit.Keycap("Esc"));
            escRow.Children.Add(new TextBlock { Text = " ", Width = 4 });
            escRow.Children.Add(UiKit.Keycap("Esc"));
            escRow.Children.Add(new TextBlock { Text = "  Press Esc twice within 1 second to stop everything, any time.", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink), VerticalAlignment = VerticalAlignment.Center });
            safetyCard.Children.Add(escRow);
            safetyCard.Children.Add(new TextBlock
            {
                Text = "✋  It asks first before sends, deletes, purchases, payments and passwords.",
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink)
            });
            body.Children.Add(UiKit.Card(safetyCard, new Thickness(14, 10, 14, 10)));

            var switches = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            var loginRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            DockPanel.SetDock(UiKit.CanopyToggle(() => _state.IsLaunchAtLoginEnabled(), on => _state.SetLaunchAtLogin(on)), Dock.Right);
            loginRow.Children.Add(new TextBlock { Text = "Open Freefall when I sign in to Windows", FontSize = 12.5, FontWeight = FontWeights.Medium, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink), VerticalAlignment = VerticalAlignment.Center });
            switches.Children.Add(loginRow);

            var memRow = new DockPanel();
            DockPanel.SetDock(UiKit.CanopyToggle(() => _state.MemoryEnabled, on => _state.MemoryEnabled = on), Dock.Right);
            memRow.Children.Add(new TextBlock { Text = "Remember my recent tasks (kept locally in ~/.freefall)", FontSize = 12.5, FontWeight = FontWeights.Medium, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink), VerticalAlignment = VerticalAlignment.Center });
            switches.Children.Add(memRow);
            body.Children.Add(UiKit.Card(switches, new Thickness(14, 10, 14, 10)));
        }
    }

    /// 720x540 Settings Window with 7 sidebar panes (General, Voice, Models, Safety, Shortcuts, Privacy, About) —
    /// exact Windows replica of macOS SettingsView.swift.
    public sealed class SettingsWindow : Window
    {
        private readonly FreefallAppState _state;
        private string _activePane = "General";
        private readonly StackPanel _navList = new StackPanel { Margin = new Thickness(10, 14, 10, 14) };
        private readonly ScrollViewer _detailHost = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        private string _selectedKeyAccount = "OPENROUTER_API_KEY";
        private string _keySaveStatus;
        private string _diagStatus;

        private static readonly Tuple<string, string>[] Panes = new[]
        {
            Tuple.Create("General", "⚙"),
            Tuple.Create("Voice", "🎤"),
            Tuple.Create("Models", "🧠"),
            Tuple.Create("Safety", "🛡"),
            Tuple.Create("Shortcuts", "⌨"),
            Tuple.Create("Privacy", "🔒"),
            Tuple.Create("About", "ℹ")
        };

        public SettingsWindow(FreefallAppState state, string initialPane = "General")
        {
            _state = state;
            _activePane = initialPane;

            Title = "Freefall Settings";
            Width = 720;
            Height = 540;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = ThemeTokens.BrushOf(ThemeTokens.Surface);

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(175) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var sideBorder = new Border { Background = ThemeTokens.BrushOf(ThemeTokens.SurfaceSunken), Child = _navList };
            Grid.SetColumn(sideBorder, 0);
            grid.Children.Add(sideBorder);

            var sep = new Border { Background = ThemeTokens.BrushOf(ThemeTokens.Hairline) };
            Grid.SetColumn(sep, 1);
            grid.Children.Add(sep);

            Grid.SetColumn(_detailHost, 2);
            grid.Children.Add(_detailHost);

            Content = grid;
            RenderSidebar();
            RenderPane();
        }

        private void RenderSidebar()
        {
            _navList.Children.Clear();
            foreach (var p in Panes)
            {
                bool sel = _activePane == p.Item1;
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(new TextBlock { Text = p.Item2, Width = 22, FontSize = 13, Foreground = sel ? Brushes.White : ThemeTokens.BrushOf(ThemeTokens.Canopy), VerticalAlignment = VerticalAlignment.Center });
                row.Children.Add(new TextBlock { Text = p.Item1, FontSize = 13, FontWeight = sel ? FontWeights.SemiBold : FontWeights.Normal, Foreground = sel ? Brushes.White : ThemeTokens.BrushOf(ThemeTokens.Ink), VerticalAlignment = VerticalAlignment.Center });

                var item = new Border
                {
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(10, 7, 10, 7),
                    Margin = new Thickness(0, 1, 0, 1),
                    Background = sel ? ThemeTokens.BrushOf(ThemeTokens.Canopy) : Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    Child = row
                };
                string target = p.Item1;
                item.MouseLeftButtonDown += (s, e) => { _activePane = target; RenderSidebar(); RenderPane(); };
                _navList.Children.Add(item);
            }
        }

        private static UIElement SectionTitle(string text)
        {
            return new TextBlock
            {
                Text = text.ToUpperInvariant(),
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink3),
                Margin = new Thickness(2, 12, 0, 6)
            };
        }

        private static DockPanel LabeledRow(string label, string subtitle, UIElement control)
        {
            var dp = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
            if (control != null)
            {
                DockPanel.SetDock(control, Dock.Right);
                dp.Children.Add(control);
            }
            var st = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
            st.Children.Add(new TextBlock { Text = label, FontSize = 13, FontWeight = FontWeights.Medium, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink) });
            if (!string.IsNullOrEmpty(subtitle))
                st.Children.Add(new TextBlock { Text = subtitle, FontSize = 11.5, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
            dp.Children.Add(st);
            return dp;
        }

        private void RenderPane()
        {
            var p = new StackPanel { Margin = new Thickness(22, 16, 22, 22) };
            p.Children.Add(new TextBlock { Text = _activePane, FontSize = 18, FontWeight = FontWeights.Bold, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink), Margin = new Thickness(0, 0, 0, 6) });

            switch (_activePane)
            {
                case "General": BuildGeneral(p); break;
                case "Voice": BuildVoice(p); break;
                case "Models": BuildModels(p); break;
                case "Safety": BuildSafety(p); break;
                case "Shortcuts": BuildShortcuts(p); break;
                case "Privacy": BuildPrivacy(p); break;
                case "About": BuildAbout(p); break;
            }
            _detailHost.Content = p;
        }

        private void BuildGeneral(StackPanel p)
        {
            p.Children.Add(SectionTitle("Behaviour"));
            var beh = new StackPanel();
            var seg = UiKit.ModeSegmentedBar(_state);
            seg.Width = 300;
            beh.Children.Add(LabeledRow("Input mode", null, seg));
            beh.Children.Add(LabeledRow("Show the buddy", "Display the floating Companion Drop on screen.", UiKit.CanopyToggle(() => _state.ShowBuddy, v => _state.ShowBuddy = v)));
            beh.Children.Add(LabeledRow("Follow my cursor when idle", null, UiKit.CanopyToggle(() => _state.FollowCursor, v => _state.FollowCursor = v)));
            p.Children.Add(UiKit.Card(beh));

            p.Children.Add(SectionTitle("Drawing on screen"));
            var drw = new StackPanel();
            drw.Children.Add(LabeledRow("Let Freefall draw on my screen", "Boxes, arrows, numbered steps, notes and written answers. Esc clears them; click one to dismiss.", UiKit.CanopyToggle(() => _state.DrawingOn, v => _state.DrawingOn = v)));
            drw.Children.Add(LabeledRow("Let the model see its drawings", "Include drawings in full-screen frames so the model can verify them.", UiKit.CanopyToggle(() => _state.DrawingsVisible, v => _state.DrawingsVisible = v)));
            var spdCombo = new ComboBox { Width = 120, ItemsSource = new[] { "slow", "normal", "fast" }, SelectedItem = _state.CursorSpeed };
            spdCombo.SelectionChanged += (s, e) => _state.CursorSpeed = Convert.ToString(spdCombo.SelectedItem);
            drw.Children.Add(LabeledRow("Companion flight speed", null, spdCombo));
            p.Children.Add(UiKit.Card(drw));

            p.Children.Add(SectionTitle("Startup & Setup"));
            var st = new StackPanel();
            st.Children.Add(LabeledRow("Open Freefall at Windows sign-in", null, UiKit.CanopyToggle(() => _state.IsLaunchAtLoginEnabled(), v => _state.SetLaunchAtLogin(v))));
            st.Children.Add(LabeledRow("Onboarding", "Run first-run setup wizard again.", UiKit.SecondaryButton("Run onboarding again", () =>
            {
                Close();
                if (_state.RerunOnboardingWindow != null) _state.RerunOnboardingWindow();
            })));
            p.Children.Add(UiKit.Card(st));
        }

        private void BuildModels(StackPanel p)
        {
            p.Children.Add(SectionTitle("Brain"));
            var br = new StackPanel();
            var urlBox = new TextBox { Text = _state.BrainUrl, Width = 240, Height = 26, FontFamily = ThemeTokens.MonoFont, VerticalContentAlignment = VerticalAlignment.Center };
            urlBox.LostFocus += (s, e) => _state.BrainUrl = urlBox.Text;
            br.Children.Add(LabeledRow("Brain URL (" + _state.StatusWord + ")", _state.BrainNote, urlBox));
            br.Children.Add(LabeledRow("Start the brain automatically", "Starts the local Python brain when nothing answers on loopback.", UiKit.CanopyToggle(() => _state.AutoStartBrain, v => _state.AutoStartBrain = v)));

            var pmRow = new StackPanel { Orientation = Orientation.Horizontal };
            var provCombo = new ComboBox { Width = 125, ItemsSource = FreefallRules.Providers.Select(x => x.Name).ToList(), SelectedItem = _state.Provider };
            var modBox = new TextBox { Text = _state.Model, Width = 165, Height = 26, Margin = new Thickness(6, 0, 0, 0), FontFamily = ThemeTokens.MonoFont, VerticalContentAlignment = VerticalAlignment.Center };
            provCombo.SelectionChanged += (s, e) =>
            {
                _state.Provider = Convert.ToString(provCombo.SelectedItem);
                modBox.Text = _state.Model;
                _state.ApplyBrainSettingsChanged();
                RenderPane();
            };
            modBox.LostFocus += (s, e) => { _state.Model = modBox.Text; _state.ApplyBrainSettingsChanged(); };
            pmRow.Children.Add(provCombo);
            pmRow.Children.Add(modBox);
            br.Children.Add(LabeledRow("Provider & model", null, pmRow));
            p.Children.Add(UiKit.Card(br));

            p.Children.Add(SectionTitle("API Keys (Windows DPAPI Encrypted Vault)"));
            var ks = new StackPanel();
            var accounts = FreefallRules.Providers.Where(x => x.KeyAccount != null).Select(x => x.KeyAccount).Distinct().ToList();
            var keyPicker = new ComboBox { Width = 210, FontFamily = ThemeTokens.MonoFont, ItemsSource = accounts, SelectedItem = _selectedKeyAccount };
            keyPicker.SelectionChanged += (s, e) => { _selectedKeyAccount = Convert.ToString(keyPicker.SelectedItem); _keySaveStatus = null; RenderPane(); };
            ks.Children.Add(LabeledRow("Key account", CredentialVault.Has(_selectedKeyAccount) ? "✓ Saved in Windows DPAPI vault" : "Not saved yet", keyPicker));

            var saveRow = new DockPanel { Margin = new Thickness(0, 8, 0, 6) };
            var pw = new PasswordBox { Height = 28, VerticalContentAlignment = VerticalAlignment.Center };
            var saveBtn = UiKit.PrimaryButton("Save Key", () =>
            {
                if (!string.IsNullOrWhiteSpace(pw.Password))
                {
                    CredentialVault.Save(pw.Password.Trim(), _selectedKeyAccount);
                    _keySaveStatus = "✓ Saved " + _selectedKeyAccount + " and updated local brain.";
                    _state.ApplyBrainSettingsChanged();
                    RenderPane();
                }
            });
            saveBtn.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(saveBtn, Dock.Right);
            saveRow.Children.Add(saveBtn);
            saveRow.Children.Add(pw);
            ks.Children.Add(saveRow);

            if (!string.IsNullOrEmpty(_keySaveStatus))
                ks.Children.Add(new TextBlock { Text = _keySaveStatus, FontSize = 11.5, Foreground = ThemeTokens.BrushOf(ThemeTokens.Landed), Margin = new Thickness(0, 2, 0, 4) });

            ks.Children.Add(new TextBlock
            {
                Text = "Keys are encrypted with Windows DPAPI (CurrentUser scope) and handed only to the local brain process Freefall starts as environment variables — never written in plain text or logs.",
                FontSize = 11.5,
                Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2),
                TextWrapping = TextWrapping.Wrap
            });
            p.Children.Add(UiKit.Card(ks));
        }

        private void BuildSafety(StackPanel p)
        {
            p.Children.Add(SectionTitle("Safety Gates & Takeover"));
            var sf = new StackPanel();
            sf.Children.Add(LabeledRow("Ask before sending, deleting, paying or entering a password", "Off: Freefall still asks before quitting an app or closing a window/tab.", UiKit.CanopyToggle(() => _state.ConfirmRisky, v => _state.ConfirmRisky = v)));

            var cdCombo = new ComboBox { Width = 80, ItemsSource = Enumerable.Range(1, 10).ToList(), SelectedItem = _state.Countdown };
            cdCombo.SelectionChanged += (s, e) => _state.Countdown = Convert.ToInt32(cdCombo.SelectedItem);
            sf.Children.Add(LabeledRow("Confirmation countdown (seconds)", "If you don't click Now in time, Freefall cancels the risky action.", cdCombo));

            sf.Children.Add(LabeledRow("Allow Drive mode", "Drive moves your real mouse and types on your keyboard. Move or press Esc twice to stop.", UiKit.CanopyToggle(() => _state.DriveConsent, v => _state.DriveConsent = v)));
            sf.Children.Add(LabeledRow("Global kill switch", "Always active in every mode and releases any held keys.", UiKit.Keycap("Esc  Esc")));

            var tolCombo = new ComboBox { Width = 130, ItemsSource = new[] { "standard", "assistive" }, SelectedItem = _state.PointerTolerance };
            tolCombo.SelectionChanged += (s, e) => _state.PointerTolerance = Convert.ToString(tolCombo.SelectedItem);
            sf.Children.Add(LabeledRow("Pointer tolerance", "Assistive ignores small pointer drift in Drive and Dry-run modes.", tolCombo));
            p.Children.Add(UiKit.Card(sf));
        }

        private void BuildVoice(StackPanel p)
        {
            p.Children.Add(SectionTitle("Microphone"));
            var vc = new StackPanel();
            var mics = WindowsAudioEngine.ListMicrophones();
            var micCombo = new ComboBox { Width = 220 };
            micCombo.Items.Add(new ComboBoxItem { Content = "System default", Tag = "" });
            foreach (var m in mics) micCombo.Items.Add(new ComboBoxItem { Content = m.Item2, Tag = m.Item1 });
            micCombo.SelectedIndex = 0;
            for (int i = 0; i < micCombo.Items.Count; i++)
            {
                var cbi = (ComboBoxItem)micCombo.Items[i];
                if (Convert.ToString(cbi.Tag) == _state.MicrophoneUid) micCombo.SelectedIndex = i;
            }
            micCombo.SelectionChanged += (s, e) =>
            {
                var cbi = micCombo.SelectedItem as ComboBoxItem;
                if (cbi != null) _state.MicrophoneUid = Convert.ToString(cbi.Tag);
            };
            vc.Children.Add(LabeledRow("Input device", "24 kHz 16-bit mono PCM, open only while holding Talk or in Live mode.", micCombo));
            p.Children.Add(UiKit.Card(vc));

            p.Children.Add(SectionTitle("Speech to Text"));
            var stt = new StackPanel();
            stt.Children.Add(LabeledRow("Voice stays on this PC (whisper-local)", "Sends audio only to 127.0.0.1:8178/v1; refuses redirects, proxies and Live mode.", UiKit.CanopyToggle(() => _state.VoiceLocal, v => _state.VoiceLocal = v)));

            var langCombo = new ComboBox { Width = 180 };
            foreach (var l in FreefallRules.VoiceLanguages)
                langCombo.Items.Add(new ComboBoxItem { Content = l.Item2, Tag = l.Item1 });
            langCombo.SelectedIndex = 0;
            for (int i = 0; i < langCombo.Items.Count; i++)
                if (Convert.ToString(((ComboBoxItem)langCombo.Items[i]).Tag) == _state.VoiceLanguage) langCombo.SelectedIndex = i;
            langCombo.SelectionChanged += (s, e) =>
            {
                var item = langCombo.SelectedItem as ComboBoxItem;
                if (item != null) _state.VoiceLanguage = Convert.ToString(item.Tag);
            };
            stt.Children.Add(LabeledRow("Spoken language", "ISO 639-1 hint for STT and planner (includes English, Persian, etc.).", langCombo));

            var smCombo = new ComboBox { Width = 180 };
            smCombo.Items.Add(new ComboBoxItem { Content = "Cloud (Default)", Tag = "" });
            foreach (var sm in FreefallRules.LocalSpeechModels)
                smCombo.Items.Add(new ComboBoxItem { Content = sm.Item2 + " (" + sm.Item3 + ")", Tag = sm.Item1 });
            smCombo.SelectedIndex = 0;
            for (int i = 0; i < smCombo.Items.Count; i++)
                if (Convert.ToString(((ComboBoxItem)smCombo.Items[i]).Tag) == _state.SpeechModel) smCombo.SelectedIndex = i;
            smCombo.SelectionChanged += (s, e) =>
            {
                var item = smCombo.SelectedItem as ComboBoxItem;
                if (item != null) _state.SpeechModel = Convert.ToString(item.Tag);
            };
            stt.Children.Add(LabeledRow("On-device ONNX model", "Install weights with `freefall speech-model install <id>`.", smCombo));
            p.Children.Add(UiKit.Card(stt));

            p.Children.Add(SectionTitle("Spoken Replies"));
            var spk = new StackPanel();
            spk.Children.Add(LabeledRow("Speak replies out loud", "Uses Windows SAPI offline voice synthesizer.", UiKit.CanopyToggle(() => _state.VoiceOn, v => _state.VoiceOn = v)));
            var voices = WindowsAudioEngine.ListSystemVoices();
            var vCombo = new ComboBox { Width = 200 };
            vCombo.Items.Add("");
            foreach (var vn in voices) vCombo.Items.Add(vn);
            vCombo.SelectedItem = _state.VoiceName;
            vCombo.SelectionChanged += (s, e) => _state.VoiceName = Convert.ToString(vCombo.SelectedItem ?? "");
            spk.Children.Add(LabeledRow("Windows voice", null, vCombo));
            spk.Children.Add(LabeledRow("Test speech", null, UiKit.SecondaryButton("Play a test reply", () =>
                _state.Audio.SpeakText("Hi, I'm Freefall. Hold Control and Space and tell me what to do.", _state.VoiceName, _state.VoiceRate))));
            p.Children.Add(UiKit.Card(spk));
        }

        private void BuildShortcuts(StackPanel p)
        {
            p.Children.Add(SectionTitle("Global Shortcuts"));
            var sc = new StackPanel();
            sc.Children.Add(LabeledRow("Push to talk (hold)", "Hold from any Windows app to speak, release to run.", UiKit.Keycap(_state.TalkShortcutDisplay)));
            sc.Children.Add(LabeledRow("Open the command box", "Opens the floating Freefall popover anywhere.", UiKit.Keycap(_state.OpenShortcutDisplay)));
            sc.Children.Add(LabeledRow("Stop everything", "Press Escape twice within 1 second; always on.", UiKit.Keycap("Esc  Esc")));
            sc.Children.Add(LabeledRow("Clear drawings & silence voice", "Single Escape press.", UiKit.Keycap("Esc")));
            p.Children.Add(UiKit.Card(sc));
        }

        private void BuildPrivacy(StackPanel p)
        {
            p.Children.Add(SectionTitle("What Leaves Your PC"));
            var pr = new StackPanel();
            var shareCombo = new ComboBox { Width = 190 };
            shareCombo.Items.Add(new ComboBoxItem { Content = "Whole screen", Tag = "screen" });
            shareCombo.Items.Add(new ComboBoxItem { Content = "Private mode: one app", Tag = "app" });
            shareCombo.SelectedIndex = _state.CaptureScope == CaptureMode.App ? 1 : 0;
            shareCombo.SelectionChanged += (s, e) =>
            {
                _state.CaptureScope = shareCombo.SelectedIndex == 1 ? CaptureMode.App : CaptureMode.Screen;
                RenderPane();
            };
            pr.Children.Add(LabeledRow("Capture scope", _state.SendingText, shareCombo));

            if (_state.CaptureScope == CaptureMode.App)
            {
                var appCombo = new ComboBox { Width = 190 };
                appCombo.Items.Add("");
                foreach (var a in Win32Native.ListShareableApps()) appCombo.Items.Add(a);
                if (!string.IsNullOrEmpty(_state.PrivateApp) && !appCombo.Items.Contains(_state.PrivateApp)) appCombo.Items.Add(_state.PrivateApp);
                appCombo.SelectedItem = _state.PrivateApp;
                appCombo.SelectionChanged += (s, e) => _state.PrivateApp = Convert.ToString(appCombo.SelectedItem ?? "");
                pr.Children.Add(LabeledRow("App to share", "WindowsTerminal and ApplicationFrameHost are refused for tab isolation.", appCombo));
            }
            pr.Children.Add(LabeledRow("Let the model see Freefall", "Off: uses WDA_EXCLUDEFROMCAPTURE to hide Freefall windows from screenshots.", UiKit.CanopyToggle(() => _state.LetModelSeeFreefall, v => _state.LetModelSeeFreefall = v)));
            p.Children.Add(UiKit.Card(pr));

            p.Children.Add(SectionTitle("Local Memory (~/.freefall/memory.json)"));
            var mem = new StackPanel();
            mem.Children.Add(LabeledRow("Remember recent tasks and preferences", null, UiKit.CanopyToggle(() => _state.MemoryEnabled, v => _state.MemoryEnabled = v)));
            mem.Children.Add(new TextBlock
            {
                Text = _state.MemoryEntries.Count == 0 ? "Nothing remembered yet." : (_state.MemoryEntries.Count + " item(s) remembered locally."),
                FontSize = 12,
                Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2),
                Margin = new Thickness(0, 4, 0, 6)
            });
            mem.Children.Add(UiKit.SecondaryButton("Clear memory", () => { _state.ClearMemory(); RenderPane(); }));
            p.Children.Add(UiKit.Card(mem));
        }

        private void BuildAbout(StackPanel p)
        {
            var ab = new StackPanel();
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            row.Children.Add(UiKit.DropMark(38));
            var tx = new StackPanel { Margin = new Thickness(12, 0, 0, 0) };
            tx.Children.Add(new TextBlock { Text = "Freefall for Windows", FontSize = 16, FontWeight = FontWeights.Bold, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink) });
            tx.Children.Add(new TextBlock { Text = "Version " + FreefallRules.Version + " · MIT Open Source · Model-agnostic voice & screen agent", FontSize = 12, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2) });
            row.Children.Add(tx);
            ab.Children.Add(row);

            ab.Children.Add(UiKit.SecondaryButton("Copy diagnostic report", () =>
            {
                Clipboard.SetText(_state.BuildDiagnosticReport());
                _diagStatus = "✓ Copied diagnostic report (no API keys or personal text included).";
                RenderPane();
            }));
            if (!string.IsNullOrEmpty(_diagStatus))
                ab.Children.Add(new TextBlock { Text = _diagStatus, FontSize = 11.5, Foreground = ThemeTokens.BrushOf(ThemeTokens.Landed), Margin = new Thickness(0, 6, 0, 0) });

            p.Children.Add(UiKit.Card(ab));
        }
    }

    /// 780x520 Task History & Six Clocks Waterfall Window — exact Windows replica of macOS HistoryView.swift.
    public sealed class HistoryWindow : Window
    {
        private readonly FreefallAppState _state;
        private string _query = "";
        private string _selectedTaskId;
        private readonly StackPanel _listHost = new StackPanel();
        private readonly ScrollViewer _detailHost = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

        public HistoryWindow(FreefallAppState state)
        {
            _state = state;
            Title = "Freefall History";
            Width = 780;
            Height = 520;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = ThemeTokens.BrushOf(ThemeTokens.Surface);

            if (_state.Tasks.Count > 0) _selectedTaskId = _state.Tasks[0].Id;

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var leftDock = new DockPanel { Background = ThemeTokens.BrushOf(ThemeTokens.SurfaceSunken) };
            var searchBox = new TextBox
            {
                Margin = new Thickness(10),
                Height = 28,
                VerticalContentAlignment = VerticalAlignment.Center,
                FontFamily = ThemeTokens.UiFont
            };
            searchBox.TextChanged += (s, e) => { _query = searchBox.Text ?? ""; RenderList(); RenderDetail(); };
            DockPanel.SetDock(searchBox, Dock.Top);
            leftDock.Children.Add(searchBox);
            leftDock.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _listHost });
            Grid.SetColumn(leftDock, 0);
            grid.Children.Add(leftDock);

            var sep = new Border { Background = ThemeTokens.BrushOf(ThemeTokens.Hairline) };
            Grid.SetColumn(sep, 1);
            grid.Children.Add(sep);

            Grid.SetColumn(_detailHost, 2);
            grid.Children.Add(_detailHost);

            Content = grid;
            RenderList();
            RenderDetail();
        }

        private List<TaskRecord> FilteredTasks()
        {
            string q = (_query ?? "").Trim();
            if (string.IsNullOrEmpty(q)) return _state.Tasks.ToList();
            return _state.Tasks.Where(t => (t.Title ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        }

        private void RenderList()
        {
            _listHost.Children.Clear();
            var list = FilteredTasks();
            foreach (var t in list)
            {
                bool sel = t.Id == _selectedTaskId;
                var dp = new DockPanel();
                var dur = new TextBlock
                {
                    Text = UiKit.FormatDuration(t.DurationSeconds),
                    FontFamily = ThemeTokens.MonoFont,
                    FontSize = 11,
                    Foreground = sel ? Brushes.White : ThemeTokens.BrushOf(ThemeTokens.Ink3),
                    VerticalAlignment = VerticalAlignment.Center
                };
                DockPanel.SetDock(dur, Dock.Right);
                dp.Children.Add(dur);

                var gl = UiKit.StepGlyph(t.State == "active" ? "active" : (t.Landed ? "done" : "failed"), t.Landed || t.State == "active");
                DockPanel.SetDock(gl, Dock.Left);
                dp.Children.Add(gl);

                var tx = new StackPanel { Margin = new Thickness(8, 0, 6, 0) };
                tx.Children.Add(new TextBlock
                {
                    Text = string.IsNullOrEmpty(t.Title) ? "(Untitled)" : t.Title,
                    FontSize = 12.5,
                    FontWeight = sel ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = sel ? Brushes.White : ThemeTokens.BrushOf(ThemeTokens.Ink),
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                tx.Children.Add(new TextBlock
                {
                    Text = t.Started.ToLocalTime().ToString("t"),
                    FontSize = 10.5,
                    Foreground = sel ? Brushes.WhiteSmoke : ThemeTokens.BrushOf(ThemeTokens.Ink3)
                });
                dp.Children.Add(tx);

                var card = new Border
                {
                    Margin = new Thickness(8, 2, 8, 2),
                    Padding = new Thickness(8, 6, 8, 6),
                    CornerRadius = new CornerRadius(7),
                    Background = sel ? ThemeTokens.BrushOf(ThemeTokens.Canopy) : Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    Child = dp
                };
                string id = t.Id;
                card.MouseLeftButtonDown += (s, e) => { _selectedTaskId = id; RenderList(); RenderDetail(); };
                _listHost.Children.Add(card);
            }
        }

        private void RenderDetail()
        {
            var list = FilteredTasks();
            var task = list.FirstOrDefault(t => t.Id == _selectedTaskId) ?? list.FirstOrDefault();
            if (task == null)
            {
                _detailHost.Content = new TextBlock
                {
                    Text = string.IsNullOrWhiteSpace(_query) ? "No tasks yet" : "No tasks match your search",
                    FontSize = 13.5,
                    Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(40)
                };
                return;
            }

            var p = new StackPanel { Margin = new Thickness(22, 18, 22, 22) };
            p.Children.Add(new TextBlock { Text = task.Title, FontSize = 16, FontWeight = FontWeights.Bold, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink) });
            p.Children.Add(new TextBlock
            {
                Text = string.Format("{0} · {1} · {2} actions · {3:0.0} s",
                    task.Started.ToLocalTime().ToString("g"), task.Mode, task.Steps.Count, task.DurationSeconds),
                FontSize = 11.5,
                Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2),
                Margin = new Thickness(0, 4, 0, 14)
            });

            // Six Clocks Legend (See, Send, Think, Act, App, Check)
            string[] clockNames = { "See", "Send", "Think", "Act", "App", "Check" };
            Color[] clockCols =
            {
                ThemeTokens.Ink3,
                Color.FromArgb(130, ThemeTokens.Ink3.R, ThemeTokens.Ink3.G, ThemeTokens.Ink3.B),
                ThemeTokens.Canopy,
                ThemeTokens.CanopyHi,
                ThemeTokens.Sky,
                Color.FromArgb(130, ThemeTokens.Sky.R, ThemeTokens.Sky.G, ThemeTokens.Sky.B)
            };

            var legend = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            for (int i = 0; i < 6; i++)
            {
                legend.Children.Add(new Rectangle { Width = 8, Height = 8, RadiusX = 2, RadiusY = 2, Fill = ThemeTokens.BrushOf(clockCols[i]), VerticalAlignment = VerticalAlignment.Center });
                legend.Children.Add(new TextBlock { Text = " " + clockNames[i] + "   ", FontSize = 11, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2) });
            }
            p.Children.Add(legend);

            double maxScale = Math.Max(1.0, task.Steps.Select(s => s.TotalMs).DefaultIfEmpty(1.0).Max());
            for (int idx = 0; idx < task.Steps.Count; idx++)
            {
                var s = task.Steps[idx];
                var row = new Grid { Margin = new Thickness(0, 6, 0, 6) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(175) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(60) });

                var num = new TextBlock { Text = (idx + 1).ToString(), FontFamily = ThemeTokens.MonoFont, FontSize = 11, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink3), VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(num, 0); row.Children.Add(num);

                var desc = new StackPanel();
                desc.Children.Add(new TextBlock { Text = s.Line, FontFamily = ThemeTokens.MonoFont, FontSize = 11, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink), TextTrimming = TextTrimming.CharacterEllipsis });
                desc.Children.Add(new TextBlock { Text = s.Text, FontSize = 10.5, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink3), TextTrimming = TextTrimming.CharacterEllipsis });
                Grid.SetColumn(desc, 1); row.Children.Add(desc);

                var okMark = new TextBlock { Text = s.Ok ? "✓" : "✕", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = ThemeTokens.BrushOf(s.Ok ? ThemeTokens.Canopy : ThemeTokens.Cutaway), VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(okMark, 2); row.Children.Add(okMark);

                var barHost = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Height = 10 };
                double[] vals = { s.See ?? 0, s.Send ?? 0, s.Think ?? 0, s.Act ?? 0, s.App ?? 0, s.Check ?? 0 };
                for (int c = 0; c < 6; c++)
                {
                    if (vals[c] > 0)
                    {
                        double w = Math.Max(2.0, vals[c] / maxScale * 210.0);
                        barHost.Children.Add(new Rectangle { Width = w, Height = 9, RadiusX = 2, RadiusY = 2, Fill = ThemeTokens.BrushOf(clockCols[c]), Margin = new Thickness(0, 0, 1, 0) });
                    }
                }
                barHost.ToolTip = string.Join("  ", clockNames.Select((n, i) => n + " " + Math.Round(vals[i]) + " ms"));
                Grid.SetColumn(barHost, 3); row.Children.Add(barHost);

                var tot = new TextBlock
                {
                    Text = (s.TotalMs / 1000.0).ToString("0.00") + " s",
                    FontFamily = ThemeTokens.MonoFont,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink),
                    TextAlignment = TextAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(tot, 4); row.Children.Add(tot);

                p.Children.Add(row);
                p.Children.Add(new Border { Height = 1, Background = ThemeTokens.BrushOf(ThemeTokens.Hairline) });
            }

            var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
            actions.Children.Add(UiKit.SecondaryButton("Replay in Dry-run", () =>
            {
                _state.Mode = InputMode.DryRun;
                _state.Ask(task.Title, replay: true);
            }));
            var copyBtn = UiKit.SecondaryButton("Copy log", () =>
            {
                string log = string.Join(Environment.NewLine, task.Steps.Select(s => s.Line + "\t" + (s.TotalMs / 1000.0).ToString("0.00") + " s"));
                Clipboard.SetText(log);
            });
            copyBtn.Margin = new Thickness(10, 0, 0, 0);
            actions.Children.Add(copyBtn);
            p.Children.Add(actions);

            _detailHost.Content = p;
        }
    }

    /// Standalone Disclosure Window shown before first connection whenever a new provider recipient is added.
    public sealed class DisclosureWindow : Window
    {
        public DisclosureWindow(FreefallAppState state)
        {
            Title = "What Freefall sends";
            Width = 480;
            Height = 265;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.NoResize;
            Background = ThemeTokens.BrushOf(ThemeTokens.Surface);

            var p = new StackPanel { Margin = new Thickness(26) };
            var hdr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            hdr.Children.Add(UiKit.DropMark(26));
            hdr.Children.Add(new TextBlock { Text = "Before Freefall starts", FontSize = 16, FontWeight = FontWeights.Bold, Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink), Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            p.Children.Add(hdr);

            p.Children.Add(new TextBlock
            {
                Text = state.DisclosureText,
                FontSize = 13,
                Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            });

            p.Children.Add(new TextBlock
            {
                Text = "Private mode sends only the windows of one app you pick (Settings > Privacy).",
                FontSize = 12,
                Foreground = ThemeTokens.BrushOf(ThemeTokens.Ink2),
                Margin = new Thickness(0, 0, 0, 18)
            });

            var btns = new StackPanel { Orientation = Orientation.Horizontal };
            btns.Children.Add(UiKit.PrimaryButton("I understand", () =>
            {
                state.AcceptDisclosure();
                Close();
            }));
            var cancel = UiKit.SecondaryButton("Not now", Close);
            cancel.Margin = new Thickness(10, 0, 0, 0);
            btns.Children.Add(cancel);
            p.Children.Add(btns);

            Content = p;
        }
    }

    /// Entry point supporting normal tray app launch, `--shot popover|onboarding|settings|history`, and `--self-test DIR`.
    public static class Program
    {
        private static System.Windows.Forms.NotifyIcon _tray;
        private static FreefallAppState _state;
        private static WindowsOverlayController _overlay;
        private static PopoverWindow _popover;
        private static SettingsWindow _settingsWin;
        private static HistoryWindow _historyWin;
        private static OnboardingWindow _onboardingWin;
        private static DisclosureWindow _disclosureWin;

        [STAThread]
        public static int Main(string[] args)
        {
            Win32Native.EnsureDpiAware();

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };

            // CLI `--self-test DIR`: isolated end-to-end onboarding + real brain Demo dry-run verification!
            int selfTestIdx = Array.IndexOf(args, "--self-test");
            if (selfTestIdx >= 0 && selfTestIdx + 1 < args.Length)
            {
                return RunSelfTest(app, args[selfTestIdx + 1]);
            }

            // CLI `--shot popover|onboarding|settings|history <out.png> [--theme light|dark]`
            int shotIdx = Array.IndexOf(args, "--shot");
            if (shotIdx >= 0 && shotIdx + 2 < args.Length)
            {
                int themeIdx = Array.IndexOf(args, "--theme");
                if (themeIdx >= 0 && themeIdx + 1 < args.Length)
                    ThemeTokens.IsDarkTheme = args[themeIdx + 1].Equals("dark", StringComparison.OrdinalIgnoreCase);
                return RunShotRender(args[shotIdx + 1], args[shotIdx + 2]);
            }

            _state = new FreefallAppState(app.Dispatcher);
            _overlay = new WindowsOverlayController(_state);
            _popover = new PopoverWindow(_state, ShowSettings, ShowHistory, QuitApp);

            _state.ShowDisclosureWindow = ShowDisclosure;
            _state.RerunOnboardingWindow = () => ShowOnboarding(forceStart: true);
            _state.Hooks.OnOpenCommandBox += () => _state.DispatchUi(TogglePopover);
            _state.Hooks.Start();

            SetupSystemTray();
            _overlay.Show();
            _state.WriteReadiness();

            if (!_state.Onboarded)
            {
                ShowOnboarding(forceStart: false);
            }
            else
            {
                _state.Connect();
                _popover.ShowNearTray();
            }

            app.Run();
            return 0;
        }

        private static void SetupSystemTray()
        {
            _tray = new System.Windows.Forms.NotifyIcon
            {
                Icon = ThemeTokens.BuildTrayIcon(false),
                Text = "Freefall: hold Ctrl+Space to talk",
                Visible = true
            };

            var menu = new System.Windows.Forms.ContextMenuStrip();
            menu.Items.Add("Open Freefall (Ctrl+Shift+Space)", null, (s, e) => _state.DispatchUi(TogglePopover));
            menu.Items.Add("History…", null, (s, e) => _state.DispatchUi(ShowHistory));
            menu.Items.Add("Settings…", null, (s, e) => _state.DispatchUi(ShowSettings));
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            menu.Items.Add("Stop Everything (Esc Esc)", null, (s, e) => _state.DispatchUi(_state.StopEverything));
            menu.Items.Add("Quit Freefall", null, (s, e) => _state.DispatchUi(QuitApp));
            _tray.ContextMenuStrip = menu;

            _tray.MouseClick += (s, e) =>
            {
                if (e.Button == System.Windows.Forms.MouseButtons.Left)
                    _state.DispatchUi(TogglePopover);
            };

            _state.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == "Status" || e.PropertyName == "Label" || e.PropertyName == "Listening" || e.PropertyName == "TrayTitleText")
                {
                    if (_tray != null)
                    {
                        _tray.Icon = ThemeTokens.BuildTrayIcon(_state.IsActiveWork);
                        string tip = _state.Status == ConnectionState.Connected
                            ? ("Freefall · " + _state.TrayTitleText)
                            : "Freefall: hold Ctrl+Space to talk";
                        if (tip.Length > 63) tip = tip.Substring(0, 62);
                        _tray.Text = tip;
                    }
                }
            };
        }

        private static void TogglePopover()
        {
            if (_popover.IsVisible) _popover.Hide();
            else _popover.ShowNearTray();
        }

        private static void ShowSettings()
        {
            if (_settingsWin == null || !_settingsWin.IsLoaded)
            {
                _settingsWin = new SettingsWindow(_state);
                _settingsWin.Closed += (s, e) => _settingsWin = null;
                _settingsWin.Show();
            }
            else _settingsWin.Activate();
        }

        private static void ShowHistory()
        {
            if (_historyWin == null || !_historyWin.IsLoaded)
            {
                _historyWin = new HistoryWindow(_state);
                _historyWin.Closed += (s, e) => _historyWin = null;
                _historyWin.Show();
            }
            else _historyWin.Activate();
        }

        private static void ShowOnboarding(bool forceStart)
        {
            if (_onboardingWin != null && _onboardingWin.IsLoaded) { _onboardingWin.Activate(); return; }
            _onboardingWin = new OnboardingWindow(_state, () =>
            {
                _state.Connect();
                _popover.ShowNearTray();
            });
            _onboardingWin.Closed += (s, e) => _onboardingWin = null;
            _onboardingWin.Show();
        }

        private static void ShowDisclosure()
        {
            if (_onboardingWin != null && _onboardingWin.IsVisible) return;
            if (_disclosureWin != null && _disclosureWin.IsLoaded) { _disclosureWin.Activate(); return; }
            _disclosureWin = new DisclosureWindow(_state);
            _disclosureWin.Closed += (s, e) => _disclosureWin = null;
            _disclosureWin.Show();
        }

        private static void QuitApp()
        {
            if (_tray != null) { _tray.Visible = false; _tray.Dispose(); _tray = null; }
            if (_overlay != null) { _overlay.Dispose(); _overlay = null; }
            if (_state != null) { _state.Dispose(); _state = null; }
            Application.Current.Shutdown();
        }

        private static int RunShotRender(string viewName, string outPath)
        {
            string tmpDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "freefall-shot-" + Guid.NewGuid().ToString("N"));
            var st = new FreefallAppState(Dispatcher.CurrentDispatcher, tmpDir);
            st.Provider = "OpenRouter";
            st.Model = "anthropic/claude-haiku-5.5";
            st.Status = ConnectionState.Connected;
            st.Label = BuddyState.Working;
            var sampleTask = new TaskRecord
            {
                Id = "t_1",
                Run = "s_1/1",
                Title = "Search for Jev in Directory",
                State = "active",
                Mode = "background",
                Started = DateTime.UtcNow.AddSeconds(-4.2)
            };
            sampleTask.Steps.Add(new StepRecord { Id = "0001", Line = "type #1 \"Jev\"", Text = "Typed \"Jev\"", Status = "done", Ok = true, See = 14, Send = 2, Think = 320, Act = 18, App = 22, Check = 12 });
            sampleTask.Steps.Add(new StepRecord { Id = "0002", Line = "press #2", Text = "Pressed Search", Status = "done", Ok = true, See = 11, Send = 1, Think = 240, Act = 15, App = 35, Check = 10 });
            st.Tasks.Add(sampleTask);
            st.Tasks.Add(new TaskRecord
            {
                Id = "t_0", Run = "s_0/1", Title = "Scroll down a bit", State = "done", Mode = "background",
                Started = DateTime.UtcNow.AddMinutes(-8), Ended = DateTime.UtcNow.AddMinutes(-8).AddSeconds(0.4)
            });

            Window win;
            switch (viewName.ToLowerInvariant())
            {
                case "onboarding":
                    win = new OnboardingWindow(st, null, 0);
                    break;
                case "settings":
                    win = new SettingsWindow(st, "Models");
                    break;
                case "history":
                    sampleTask.State = "done";
                    sampleTask.Ended = DateTime.UtcNow;
                    win = new HistoryWindow(st);
                    break;
                default:
                    var pop = new PopoverWindow(st, null, null, null) { KeepOpenForShot = true };
                    pop.Rebuild();
                    win = pop;
                    break;
            }
            UiKit.RenderWindowToPng(win, outPath);
            win.Close();
            st.Dispose();
            try { Directory.Delete(tmpDir, true); } catch { }
            return 0;
        }

        private static int RunSelfTest(Application app, string outDir)
        {
            Directory.CreateDirectory(outDir);
            var st = new FreefallAppState(app.Dispatcher, outDir);
            st.Provider = "Demo";
            st.Model = "demo";
            st.Mode = InputMode.DryRun;
            st.Onboarded = true;
            st.AcceptDisclosure(); // connects to real Python brain with owner token!

            int exitCode = 1;
            var deadline = Stopwatch.StartNew();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
            bool asked = false;

            timer.Tick += (s, e) =>
            {
                if (st.Status == ConnectionState.Connected && !asked)
                {
                    asked = true;
                    st.Ask("scroll down");
                }
                var finished = st.Tasks.FirstOrDefault(t => t.State == "done");
                if (finished != null && finished.Steps.Count > 0)
                {
                    timer.Stop();
                    File.WriteAllText(System.IO.Path.Combine(outDir, "selftest-result.txt"),
                        "PASS: session=" + (st.Session != null ? st.Session.SessionId : "") +
                        " task=" + finished.Title + " steps=" + finished.Steps.Count);
                    exitCode = 0;
                    st.Dispose();
                    app.Shutdown();
                }
                else if (st.Status == ConnectionState.Unreachable || deadline.Elapsed.TotalSeconds > 25)
                {
                    timer.Stop();
                    File.WriteAllText(System.IO.Path.Combine(outDir, "selftest-result.txt"),
                        "FAIL: status=" + st.Status + " note=" + st.BrainNote);
                    exitCode = 1;
                    st.Dispose();
                    app.Shutdown();
                }
            };
            timer.Start();
            app.Run();
            return exitCode;
        }
    }
}
