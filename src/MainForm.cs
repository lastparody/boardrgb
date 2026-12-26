using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace BoardRGB
{
    internal sealed class MainForm : Form
    {
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        private readonly Color _bgLight = Color.FromArgb(245, 246, 248);
        private readonly Color _cardLight = Color.White;
        private readonly Color _borderLight = Color.FromArgb(221, 225, 232);
        private readonly Color _btnBg = Color.FromArgb(248, 249, 251);
        private readonly Color _btnHover = Color.FromArgb(238, 241, 246);
        private readonly Color _btnBorder = Color.FromArgb(204, 211, 222);
        private readonly Color _textPrimary = Color.FromArgb(24, 28, 36);
        private readonly Color _textMuted = Color.FromArgb(95, 104, 122);
        private readonly Color _accent = Color.FromArgb(37, 99, 235);
        private readonly Color _accentHover = Color.FromArgb(29, 78, 216);
        private readonly Color _success = Color.FromArgb(21, 128, 61);
        private readonly Color _warning = Color.FromArgb(180, 83, 9);
        private readonly Color _danger = Color.FromArgb(185, 28, 28);

        private readonly string _explicitConfigPath;
        private string _configPath;
        private AppConfig _config;
        private Color _selectedColor = Color.White;
        private List<ControllerInfo> _detectedControllers = new List<ControllerInfo>();
        private bool _dynamicLightingOn;
        private bool _isEnglish;
        private bool _loadingZoneUi;
        private bool _updatingHex;
        private bool _colorBoxHovered;
        private IntPtr _appIconHandle = IntPtr.Zero;

        private Label _lblTitle;
        private Label _lblAdminBadge;
        private Button _btnElevate;
        private Label _lblSub;
        private Button _btnLang;

        private Label _lblMotherboard;
        private Label _lblHardwareStatus;
        private Button _btnDetails;

        private Label _lblRgbHeader;
        private Label _lblZoneBadge;
        private Label _lblHeaderTitle;
        private ComboBox _cmbHeader;
        private Panel _pnlColorPreview;
        private TextBox _txtHex;
        private Label _lblModeTitle;
        private ComboBox _cmbMode;
        private readonly List<Button> _swatchButtons = new List<Button>();
        private Label _lblBriTitle;
        private TrackBar _trkBrightness;
        private Label _lblBrightnessVal;
        private Label _lblSpeedTitle;
        private TrackBar _trkSpeed;
        private Label _lblSpeedVal;
        private Button _btnApply;

        private Label _lblStHeader;
        private Label _lblStartupStatus;
        private Button _btnSaveAndAutostart;
        private Label _lblSaveDesc;
        private Button _btnFullClean;
        private Label _lblCleanDesc;

        private Label _lblFooterStatus;
        private Label _lblVersionCredit;
        private ToolTip _tip;

        private static readonly Color[] PresetColors =
        {
            Color.FromArgb(255, 255, 255),
            Color.FromArgb(255, 224, 178),
            Color.FromArgb(0, 212, 255),
            Color.FromArgb(0, 102, 255),
            Color.FromArgb(157, 78, 221),
            Color.FromArgb(255, 46, 147),
            Color.FromArgb(255, 34, 0),
            Color.FromArgb(0, 230, 118)
        };

        private static readonly string[] PresetNamesTr = { "Saf Beyaz", "Sıcak Beyaz", "Buz Mavisi", "Mavi", "Mor", "Pembe", "Kırmızı", "Yeşil" };
        private static readonly string[] PresetNamesEn = { "Pure White", "Warm White", "Ice Blue", "Blue", "Purple", "Pink", "Red", "Green" };

        public MainForm(string explicitConfigPath)
        {
            _explicitConfigPath = explicitConfigPath;
            _configPath = SystemIntegration.ResolveActiveConfigPath(explicitConfigPath);
            _config = AppConfig.Load(_configPath);

            if (string.Equals(_config.Language, "en", StringComparison.OrdinalIgnoreCase))
            {
                _isEnglish = true;
            }
            else if (string.Equals(_config.Language, "tr", StringComparison.OrdinalIgnoreCase))
            {
                _isEnglish = false;
            }
            else
            {
                _isEnglish = !string.Equals(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, "tr", StringComparison.OrdinalIgnoreCase);
            }

            DoubleBuffered = true;
            InitializeIcon();
            InitializeUi();
            RefreshHardwareCard();
            ApplyLanguageTexts(true);
            RefreshStartupStatus();
        }

        private string T(string tr, string en)
        {
            return _isEnglish ? en : tr;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _tip != null)
            {
                _tip.Dispose();
                _tip = null;
            }
            base.Dispose(disposing);
            if (_appIconHandle != IntPtr.Zero)
            {
                try { DestroyIcon(_appIconHandle); } catch { }
                _appIconHandle = IntPtr.Zero;
            }
        }

        private void InitializeIcon()
        {
            try
            {
                using (var bmp = new Bitmap(32, 32))
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);

                    using (var bg = new SolidBrush(Color.White))
                    using (var bgBorder = new Pen(Color.FromArgb(215, 220, 230), 1.5f))
                    {
                        g.FillEllipse(bg, 1, 1, 29, 29);
                        g.DrawEllipse(bgBorder, 1, 1, 29, 29);
                    }

                    using (var ringBrush = new LinearGradientBrush(
                        new Rectangle(4, 4, 24, 24),
                        Color.FromArgb(37, 99, 235),
                        Color.FromArgb(147, 51, 234),
                        45f))
                    using (var ringPen = new Pen(ringBrush, 3.8f))
                    {
                        g.DrawEllipse(ringPen, 6, 6, 19, 19);
                    }

                    using (var core = new SolidBrush(Color.FromArgb(37, 99, 235)))
                    {
                        g.FillEllipse(core, 12.5f, 12.5f, 6f, 6f);
                    }

                    _appIconHandle = bmp.GetHicon();
                    Icon = Icon.FromHandle(_appIconHandle);
                }
            }
            catch
            {
            }
        }

        private void InitializeUi()
        {
            SuspendLayout();

            Text = "BoardRGB";
            ClientSize = new Size(516, 738);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = _bgLight;
            ForeColor = _textPrimary;
            Font = new Font("Segoe UI", 9.0f, FontStyle.Regular);
            _tip = new ToolTip { InitialDelay = 300, AutoPopDelay = 8000 };

            int pad = 16;
            int contentWidth = 516 - (pad * 2);
            int y = 14;

            _lblTitle = new Label
            {
                Text = "BoardRGB",
                Font = new Font("Segoe UI Semibold", 14.2f, FontStyle.Bold),
                ForeColor = _textPrimary,
                UseMnemonic = false,
                AutoSize = true,
                Location = new Point(pad, y)
            };
            Controls.Add(_lblTitle);

            bool isAdmin = SystemIntegration.IsAdministrator();
            Color badgeText = isAdmin ? Color.FromArgb(4, 120, 87) : _warning;
            Color badgeBg = isAdmin ? Color.FromArgb(236, 253, 245) : Color.FromArgb(255, 251, 235);
            Color badgeBorder = isAdmin ? Color.FromArgb(167, 243, 208) : Color.FromArgb(252, 211, 77);

            _lblAdminBadge = new Label
            {
                Font = new Font("Segoe UI Semibold", 8.0f),
                ForeColor = badgeText,
                BackColor = badgeBg,
                UseMnemonic = false,
                AutoSize = true,
                Padding = new Padding(5, 2, 5, 3),
                Location = new Point(pad + 124, y + 4)
            };
            _lblAdminBadge.Paint += (s, e) =>
            {
                using (var pen = new Pen(badgeBorder, 1))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, _lblAdminBadge.Width - 1, _lblAdminBadge.Height - 1);
                }
            };
            Controls.Add(_lblAdminBadge);

            if (!isAdmin)
            {
                _btnElevate = CreateButton("", 516 - pad - 144, y + 2, 144, 25, false);
                _btnElevate.Font = new Font("Segoe UI Semibold", 8.1f);
                _btnElevate.BackColor = Color.FromArgb(255, 251, 235);
                _btnElevate.ForeColor = _warning;
                _btnElevate.FlatAppearance.BorderColor = Color.FromArgb(245, 198, 84);
                _btnElevate.FlatAppearance.MouseOverBackColor = Color.FromArgb(254, 243, 199);
                _btnElevate.Click += OnElevateClick;
                Controls.Add(_btnElevate);
            }

            _lblSub = new Label
            {
                Font = new Font("Segoe UI", 8.4f),
                ForeColor = _textMuted,
                UseMnemonic = false,
                AutoSize = false,
                AutoEllipsis = true,
                Size = new Size(contentWidth - 62, 18),
                Location = new Point(pad + 1, y + 30)
            };
            Controls.Add(_lblSub);

            _btnLang = CreateButton("EN", 516 - pad - 48, y + 28, 48, 21, false);
            _btnLang.Font = new Font("Segoe UI Semibold", 7.8f);
            _btnLang.ForeColor = _textMuted;
            _btnLang.Click += OnToggleLanguageClick;
            Controls.Add(_btnLang);
            y += 56;

            // 1. Hardware Info Card
            Panel cardHw = CreateCard(pad, y, contentWidth, 66);
            _lblMotherboard = new Label
            {
                Font = new Font("Segoe UI Semibold", 9.6f),
                ForeColor = _textPrimary,
                UseMnemonic = false,
                AutoSize = false,
                AutoEllipsis = true,
                Size = new Size(contentWidth - 98, 22),
                Location = new Point(14, 11)
            };
            cardHw.Controls.Add(_lblMotherboard);

            _lblHardwareStatus = new Label
            {
                Font = new Font("Segoe UI", 8.3f),
                ForeColor = _textMuted,
                UseMnemonic = false,
                AutoSize = false,
                AutoEllipsis = true,
                Size = new Size(contentWidth - 98, 20),
                Location = new Point(14, 36)
            };
            cardHw.Controls.Add(_lblHardwareStatus);

            _btnDetails = CreateButton("", contentWidth - 78, 19, 64, 28, false);
            _btnDetails.Click += OnShowDetailsClick;
            cardHw.Controls.Add(_btnDetails);

            Controls.Add(cardHw);
            y += 76;

            // 2. Header Selection, Color, Effects, Brightness & Speed Card
            Panel cardRgb = CreateCard(pad, y, contentWidth, 314);

            _lblRgbHeader = new Label
            {
                Font = new Font("Segoe UI Semibold", 9.5f),
                ForeColor = _textPrimary,
                UseMnemonic = false,
                AutoSize = true,
                Location = new Point(14, 11)
            };
            cardRgb.Controls.Add(_lblRgbHeader);

            _lblZoneBadge = new Label
            {
                Text = "",
                Font = new Font("Segoe UI", 8.0f),
                ForeColor = _accent,
                UseMnemonic = false,
                AutoSize = true,
                Location = new Point(contentWidth - 165, 13),
                Visible = false
            };
            cardRgb.Controls.Add(_lblZoneBadge);

            _lblHeaderTitle = new Label
            {
                Font = new Font("Segoe UI", 8.6f),
                ForeColor = _textMuted,
                UseMnemonic = false,
                AutoSize = true,
                Location = new Point(14, 42)
            };
            cardRgb.Controls.Add(_lblHeaderTitle);

            _cmbHeader = new ComboBox
            {
                Location = new Point(66, 38),
                Size = new Size(contentWidth - 80, 27),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.White,
                ForeColor = _textPrimary,
                FlatStyle = FlatStyle.Standard
            };
            _cmbHeader.SelectedIndexChanged += (s, e) => LoadSelectedHeaderToUi();
            cardRgb.Controls.Add(_cmbHeader);

            _pnlColorPreview = new Panel
            {
                Location = new Point(14, 75),
                Size = new Size(38, 28),
                BackColor = _selectedColor,
                Cursor = Cursors.Hand
            };
            _pnlColorPreview.Paint += (s, e) =>
            {
                Color bCol = _colorBoxHovered ? _accent : Color.FromArgb(165, 174, 190);
                using (var pen = new Pen(bCol, _colorBoxHovered ? 2 : 1))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, _pnlColorPreview.Width - 1, _pnlColorPreview.Height - 1);
                }
            };
            _pnlColorPreview.MouseEnter += (s, e) => { _colorBoxHovered = true; _pnlColorPreview.Invalidate(); };
            _pnlColorPreview.MouseLeave += (s, e) => { _colorBoxHovered = false; _pnlColorPreview.Invalidate(); };
            _pnlColorPreview.Click += OnPickColorClick;
            cardRgb.Controls.Add(_pnlColorPreview);

            var lblHash = new Label
            {
                Text = "#",
                Font = new Font("Consolas", 10.5f, FontStyle.Bold),
                ForeColor = _textMuted,
                AutoSize = true,
                Location = new Point(60, 80)
            };
            cardRgb.Controls.Add(lblHash);

            _txtHex = new TextBox
            {
                Location = new Point(77, 77),
                Size = new Size(88, 26),
                BackColor = Color.White,
                ForeColor = _textPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 10.0f),
                MaxLength = 6,
                Text = ColorToHex(_selectedColor)
            };
            _txtHex.TextChanged += OnHexTextChanged;
            cardRgb.Controls.Add(_txtHex);

            _lblModeTitle = new Label
            {
                Font = new Font("Segoe UI", 8.6f),
                ForeColor = _textMuted,
                UseMnemonic = false,
                AutoSize = true,
                Location = new Point(182, 81)
            };
            cardRgb.Controls.Add(_lblModeTitle);

            _cmbMode = new ComboBox
            {
                Location = new Point(226, 77),
                Size = new Size(contentWidth - 240, 27),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.White,
                ForeColor = _textPrimary,
                FlatStyle = FlatStyle.Standard
            };
            _cmbMode.SelectedIndexChanged += (s, e) =>
            {
                UpdateEffectControlStates();
                CommitCurrentUiToConfig();
            };
            cardRgb.Controls.Add(_cmbMode);

            int sx = 14;
            int swatchW = 51;
            int swatchStep = 58;
            for (int i = 0; i < PresetColors.Length; i++)
            {
                Color swatchColor = PresetColors[i];
                var btnSwatch = new Button
                {
                    Location = new Point(sx, 113),
                    Size = new Size(swatchW, 23),
                    BackColor = swatchColor,
                    FlatStyle = FlatStyle.Flat,
                    Cursor = Cursors.Hand,
                    TabStop = false
                };
                btnSwatch.FlatAppearance.BorderColor = Color.FromArgb(196, 203, 214);
                btnSwatch.FlatAppearance.BorderSize = 1;
                btnSwatch.Click += (s, e) =>
                {
                    SetSelectedColor(swatchColor);
                    CommitCurrentUiToConfig();
                };
                _swatchButtons.Add(btnSwatch);
                cardRgb.Controls.Add(btnSwatch);
                sx += swatchStep;
            }

            _lblBriTitle = new Label
            {
                Font = new Font("Segoe UI", 8.6f),
                ForeColor = _textMuted,
                UseMnemonic = false,
                AutoSize = true,
                Location = new Point(14, 146)
            };
            cardRgb.Controls.Add(_lblBriTitle);

            _lblBrightnessVal = new Label
            {
                Text = "%65",
                Font = new Font("Segoe UI Semibold", 9.0f),
                ForeColor = _textPrimary,
                TextAlign = ContentAlignment.MiddleRight,
                AutoSize = false,
                Size = new Size(72, 18),
                Location = new Point(contentWidth - 86, 145)
            };
            cardRgb.Controls.Add(_lblBrightnessVal);

            _trkBrightness = new TrackBar
            {
                AutoSize = false,
                Location = new Point(10, 166),
                Size = new Size(contentWidth - 20, 30),
                Minimum = 0,
                Maximum = 100,
                TickFrequency = 10,
                Value = 65,
                BackColor = _cardLight
            };
            _trkBrightness.Scroll += (s, e) =>
            {
                UpdateBrightnessLabel(_trkBrightness.Value);
                CommitCurrentUiToConfig();
            };
            cardRgb.Controls.Add(_trkBrightness);

            _lblSpeedTitle = new Label
            {
                Font = new Font("Segoe UI", 8.6f),
                ForeColor = _textMuted,
                UseMnemonic = false,
                AutoSize = true,
                Location = new Point(14, 201)
            };
            cardRgb.Controls.Add(_lblSpeedTitle);

            _lblSpeedVal = new Label
            {
                Text = "—",
                Font = new Font("Segoe UI Semibold", 8.8f),
                ForeColor = _textPrimary,
                TextAlign = ContentAlignment.MiddleRight,
                AutoSize = false,
                Size = new Size(120, 18),
                Location = new Point(contentWidth - 134, 200)
            };
            cardRgb.Controls.Add(_lblSpeedVal);

            _trkSpeed = new TrackBar
            {
                AutoSize = false,
                Location = new Point(10, 220),
                Size = new Size(contentWidth - 20, 30),
                Minimum = 1,
                Maximum = 10,
                TickFrequency = 1,
                Value = 5,
                BackColor = _cardLight
            };
            _trkSpeed.Scroll += (s, e) =>
            {
                UpdateSpeedLabel(_trkSpeed.Value);
                CommitCurrentUiToConfig();
            };
            cardRgb.Controls.Add(_trkSpeed);

            _btnApply = CreateButton("", 14, 264, contentWidth - 28, 35, false);
            _btnApply.Font = new Font("Segoe UI Semibold", 9.3f);
            _btnApply.BackColor = Color.FromArgb(239, 246, 255);
            _btnApply.ForeColor = Color.FromArgb(29, 78, 216);
            _btnApply.FlatAppearance.BorderColor = Color.FromArgb(96, 165, 250);
            _btnApply.FlatAppearance.BorderSize = 1;
            _btnApply.FlatAppearance.MouseOverBackColor = Color.FromArgb(219, 234, 254);
            _btnApply.Click += OnApplyNowClick;
            cardRgb.Controls.Add(_btnApply);
            _btnApply.BringToFront();

            Controls.Add(cardRgb);
            y += 324;

            // 3. Permanent Save & Startup Card
            Panel cardStartup = CreateCard(pad, y, contentWidth, 214);

            _lblStHeader = new Label
            {
                Font = new Font("Segoe UI Semibold", 9.5f),
                ForeColor = _textPrimary,
                UseMnemonic = false,
                AutoSize = true,
                Location = new Point(14, 11)
            };
            cardStartup.Controls.Add(_lblStHeader);

            _lblStartupStatus = new Label
            {
                Font = new Font("Segoe UI", 8.3f),
                ForeColor = _textMuted,
                UseMnemonic = false,
                AutoSize = false,
                AutoEllipsis = true,
                Size = new Size(contentWidth - 28, 18),
                Location = new Point(14, 33)
            };
            cardStartup.Controls.Add(_lblStartupStatus);

            _btnSaveAndAutostart = CreateButton("", 14, 57, contentWidth - 28, 35, true);
            _btnSaveAndAutostart.Click += OnSaveAndAutostartClick;
            cardStartup.Controls.Add(_btnSaveAndAutostart);

            _lblSaveDesc = new Label
            {
                Font = new Font("Segoe UI", 8.0f),
                ForeColor = _textMuted,
                UseMnemonic = false,
                AutoSize = false,
                Size = new Size(contentWidth - 28, 30),
                Location = new Point(15, 96)
            };
            cardStartup.Controls.Add(_lblSaveDesc);

            var divider = new Panel
            {
                Location = new Point(14, 132),
                Size = new Size(contentWidth - 28, 1),
                BackColor = Color.FromArgb(232, 235, 240)
            };
            cardStartup.Controls.Add(divider);

            _btnFullClean = CreateButton("", 14, 142, contentWidth - 28, 30, false);
            _btnFullClean.BackColor = Color.FromArgb(254, 242, 242);
            _btnFullClean.ForeColor = _danger;
            _btnFullClean.FlatAppearance.BorderColor = Color.FromArgb(254, 202, 202);
            _btnFullClean.FlatAppearance.MouseOverBackColor = Color.FromArgb(254, 226, 226);
            _btnFullClean.Click += OnFullCleanClick;
            cardStartup.Controls.Add(_btnFullClean);

            _lblCleanDesc = new Label
            {
                Font = new Font("Segoe UI", 8.0f),
                ForeColor = _textMuted,
                UseMnemonic = false,
                AutoSize = false,
                Size = new Size(contentWidth - 28, 30),
                Location = new Point(15, 176)
            };
            cardStartup.Controls.Add(_lblCleanDesc);

            Controls.Add(cardStartup);
            y += 222;

            _lblFooterStatus = new Label
            {
                Font = new Font("Segoe UI", 8.2f),
                ForeColor = _textMuted,
                UseMnemonic = false,
                AutoSize = false,
                AutoEllipsis = true,
                Size = new Size(contentWidth, 18),
                Location = new Point(pad, y)
            };
            Controls.Add(_lblFooterStatus);

            _lblVersionCredit = new Label
            {
                Text = "v2.0 Özkan Tanrıkulu 2026",
                Font = new Font("Segoe UI", 7.8f),
                ForeColor = Color.FromArgb(135, 143, 158),
                TextAlign = ContentAlignment.MiddleCenter,
                AutoSize = false,
                Size = new Size(contentWidth, 16),
                Location = new Point(pad, y + 20)
            };
            Controls.Add(_lblVersionCredit);

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ResumeLayout(false);
            PerformLayout();

            _lblAdminBadge.Location = new Point(_lblTitle.Right + 8, _lblTitle.Top + 4);
        }

        private void ApplyLanguageTexts(bool resetStatus)
        {
            bool isAdmin = SystemIntegration.IsAdministrator();
            _lblAdminBadge.Text = isAdmin
                ? T("✓ Yönetici", "✓ Administrator")
                : T("⚠ Yönetici izni yok", "⚠ Not administrator");
            _tip.SetToolTip(_lblAdminBadge, isAdmin
                ? T("Uygulama yönetici yetkisiyle çalışıyor.", "Running with Administrator privileges.")
                : T("Ayarları kalıcı olarak kaydetmek ve temizlemek yönetici izni gerektirir.",
                    "Administrator permission is required to save startup settings or clean up."));

            if (_btnElevate != null)
            {
                _btnElevate.Text = T("Yönetici İzni ile Aç", "Run as Admin");
                _tip.SetToolTip(_btnElevate, T("Uygulamayı yönetici izni ile yeniden açar.", "Relaunches the app with Administrator privileges."));
            }

            _lblSub.Text = T(
                "Gigabyte, ASUS, ASRock, MSI, Lenovo USB RGB kontrol aracı.",
                "USB RGB control for Gigabyte, ASUS, ASRock, MSI, Lenovo.");

            _btnLang.Text = _isEnglish ? "TR" : "EN";
            _tip.SetToolTip(_btnLang, _isEnglish ? "Türkçe arayüze geç" : "Switch to English");

            _btnDetails.Text = T("Detay", "Details");
            _tip.SetToolTip(_btnDetails, T("Donanım, protokol, durum ve dosya konumlarını ayrıntılı gösterir.", "Shows hardware, protocol, status, and file paths."));

            _lblRgbHeader.Text = T("Renk, Efekt ve Parlaklık", "Color, Effect & Brightness");
            _lblHeaderTitle.Text = T("Giriş", "Header");
            _tip.SetToolTip(_cmbHeader, T(
                "Tüm girişleri birlikte veya anakarttaki ARGB/RGB girişlerini ayrı ayrı ayarlayabilirsiniz.",
                "Adjust all headers together or each ARGB/RGB header individually."));

            _tip.SetToolTip(_pnlColorPreview, T("Özel renk seçmek için tıklayın", "Click to pick a custom color"));
            _lblModeTitle.Text = T("Mod", "Mode");

            int prevHeaderIdx = Math.Max(0, _cmbHeader.SelectedIndex);
            PopulateHeaderCombo(prevHeaderIdx);

            string prevModeKey = GetSelectedModeKey();
            if (string.IsNullOrEmpty(prevModeKey)) prevModeKey = _config.Mode;
            PopulateModeCombo(prevModeKey);

            string[] names = _isEnglish ? PresetNamesEn : PresetNamesTr;
            for (int i = 0; i < _swatchButtons.Count && i < names.Length; i++)
            {
                _tip.SetToolTip(_swatchButtons[i], names[i] + " · #" + ColorToHex(PresetColors[i]));
            }

            _lblBriTitle.Text = T("Parlaklık", "Brightness");
            _lblSpeedTitle.Text = T("Efekt Hızı", "Effect Speed");
            _btnApply.Text = T("Uygula", "Apply");
            _tip.SetToolTip(_btnApply, T("Seçilen renk, efekt ve parlaklığı anakarta anında uygular.", "Applies the selected color, effect, and brightness immediately."));

            _lblStHeader.Text = T("Otomatik Başlatma", "Auto-Start");
            _btnSaveAndAutostart.Text = T("Ayarları Kaydet ve Otomatik Başlat", "Save Settings & Auto-Start");
            _lblSaveDesc.Text = T(
                "Açılış, Hızlı Başlatma ve uykudan uyanmada otomatik uygular; kaydettikten sonra programı silebilirsiniz. Yönetici izni gerekir.",
                "Applies automatically on boot, Fast Startup, and wake; you can delete this file after saving. Administrator access required.");

            _btnFullClean.Text = T("Kurulumu ve Ayarları Sil", "Remove Setup & Settings");
            _lblCleanDesc.Text = T(
                "Otomatik başlatmayı durdurur; programın sisteme eklediği görev ve ayar dosyalarını temizler.",
                "Stops auto-start and cleans up the scheduled task and saved settings added to the system.");

            LoadSelectedHeaderToUi();
            UpdateHardwareStatusText();
            RefreshStartupStatus();
            if (resetStatus)
            {
                if (_dynamicLightingOn)
                {
                    SetStatus(T(
                        "Not: Win11 Dinamik Aydınlatma açık — renkler sıfırlanırsa Ayarlar'dan kapatın.",
                        "Note: Win11 Dynamic Lighting is on — turn it off in Settings if colors reset."), _warning);
                }
                else
                {
                    SetStatus(T("Hazır.", "Ready."), _textMuted);
                }
            }
        }

        private void OnToggleLanguageClick(object sender, EventArgs e)
        {
            _isEnglish = !_isEnglish;
            _config.Language = _isEnglish ? "en" : "tr";
            ApplyLanguageTexts(true);
        }

        private void UpdateBrightnessLabel(int val)
        {
            _lblBrightnessVal.Text = _isEnglish ? (val + "%") : ("%" + val);
        }

        private void UpdateSpeedLabel(int val)
        {
            string word;
            if (val <= 3) word = T("Yavaş", "Slow");
            else if (val <= 7) word = T("Orta", "Medium");
            else word = T("Hızlı", "Fast");
            _lblSpeedVal.Text = string.Format("{0} · {1}/10", word, val);
        }

        private void UpdateEffectControlStates()
        {
            string mode = GetSelectedModeKey();
            bool usesSpeed = RgbHelpers.ModeUsesSpeed(mode);
            ControllerInfo primary = _detectedControllers.Count > 0 ? _detectedControllers[0] : null;
            bool hwSupportsSpeed = (primary == null) || primary.SupportsHardwareSpeed;

            _trkSpeed.Enabled = usesSpeed && hwSupportsSpeed;
            _lblSpeedTitle.ForeColor = _trkSpeed.Enabled ? _textMuted : Color.FromArgb(165, 172, 184);
            _lblSpeedVal.ForeColor = _trkSpeed.Enabled ? _textPrimary : Color.FromArgb(165, 172, 184);

            if (!usesSpeed)
            {
                _lblSpeedVal.Text = "—";
            }
            else if (!hwSupportsSpeed)
            {
                _lblSpeedVal.Text = T("Desteklenmiyor", "N/A");
            }
            else
            {
                UpdateSpeedLabel(_trkSpeed.Value);
            }
        }

        private Panel CreateCard(int x, int y, int width, int height)
        {
            var pnl = new Panel
            {
                Location = new Point(x, y),
                Size = new Size(width, height),
                BackColor = _cardLight
            };
            pnl.Paint += (s, e) =>
            {
                using (var pen = new Pen(_borderLight, 1))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, pnl.Width - 1, pnl.Height - 1);
                }
            };
            return pnl;
        }

        private Button CreateButton(string text, int x, int y, int width, int height, bool primary)
        {
            var btn = new Button
            {
                Text = text,
                UseMnemonic = false,
                Location = new Point(x, y),
                Size = new Size(width, height),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI Semibold", primary ? 9.4f : 8.5f),
                BackColor = primary ? _accent : _btnBg,
                ForeColor = primary ? Color.White : _textPrimary
            };
            btn.FlatAppearance.BorderColor = primary ? _accent : _btnBorder;
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.MouseOverBackColor = primary ? _accentHover : _btnHover;
            return btn;
        }

        private void RefreshHardwareCard()
        {
            string mb = RgbController.GetMotherboardName();
            _lblMotherboard.Text = mb;
            _tip.SetToolTip(_lblMotherboard, mb);
            _dynamicLightingOn = RgbController.IsWindowsDynamicLightingEnabled();

            try
            {
                _detectedControllers = RgbController.ProbeAll();
            }
            catch
            {
                _detectedControllers = new List<ControllerInfo>();
            }

            UpdateHardwareStatusText();
        }

        private void UpdateHardwareStatusText()
        {
            if (_detectedControllers.Count == 0)
            {
                _lblHardwareStatus.Text = T(
                    "● Uyumlu USB HID RGB kontrolcüsü bulunamadı",
                    "● No compatible USB HID RGB controller found");
                _lblHardwareStatus.ForeColor = _warning;
                _tip.SetToolTip(_lblHardwareStatus, _lblHardwareStatus.Text);
            }
            else
            {
                ControllerInfo c = _detectedControllers[0];
                string extra = _detectedControllers.Count > 1
                    ? string.Format(T(" · +{0} kontrolcü", " · +{0} more"), _detectedControllers.Count - 1)
                    : "";
                string hwText = string.Format(
                    "● {0} — {1} · {2}{3}",
                    T("Bağlı", "Connected"), c.VendorDisplayName, c.ProtocolName, extra);
                _lblHardwareStatus.Text = hwText;
                _lblHardwareStatus.ForeColor = _success;
                _tip.SetToolTip(_lblHardwareStatus, string.Format("{0} · 0x{1:X4}:0x{2:X4} · FW {3}", c.ProductName, c.Vid, c.Pid, c.FirmwareVersion));
            }
        }

        private void PopulateHeaderCombo(int selectIndex)
        {
            _loadingZoneUi = true;
            try
            {
                _cmbHeader.Items.Clear();
                HeaderGroup[] groups = _detectedControllers.Count > 0
                    ? _detectedControllers[0].GetHeaderGroups(_isEnglish)
                    : GigabyteBackend.BuildHeaderGroups(0x5702, _isEnglish);

                for (int i = 0; i < groups.Length; i++)
                {
                    _cmbHeader.Items.Add(groups[i]);
                }
                if (_cmbHeader.Items.Count > 0)
                {
                    _cmbHeader.SelectedIndex = AppConfig.Clamp(selectIndex, 0, _cmbHeader.Items.Count - 1);
                }
            }
            finally
            {
                _loadingZoneUi = false;
            }
        }

        private void PopulateModeCombo(string selectModeKey)
        {
            string target = RgbHelpers.NormalizeMode(selectModeKey);
            string[] supported = _detectedControllers.Count > 0
                ? _detectedControllers[0].GetSupportedModes()
                : RgbHelpers.GigabyteModes;

            _loadingZoneUi = true;
            try
            {
                _cmbMode.Items.Clear();
                int matchIdx = 0;
                for (int i = 0; i < supported.Length; i++)
                {
                    string key = supported[i];
                    _cmbMode.Items.Add(new ModeOption(key, RgbHelpers.ModeDisplayName(key, _isEnglish)));
                    if (string.Equals(key, target, StringComparison.OrdinalIgnoreCase))
                    {
                        matchIdx = i;
                    }
                }
                if (_cmbMode.Items.Count > 0)
                {
                    _cmbMode.SelectedIndex = matchIdx;
                }
            }
            finally
            {
                _loadingZoneUi = false;
            }
        }

        private string GetSelectedModeKey()
        {
            ModeOption opt = _cmbMode.SelectedItem as ModeOption;
            return opt != null ? opt.Key : "static";
        }

        private void SelectModeByKey(string modeKey)
        {
            string norm = RgbHelpers.NormalizeMode(modeKey);
            for (int i = 0; i < _cmbMode.Items.Count; i++)
            {
                ModeOption opt = _cmbMode.Items[i] as ModeOption;
                if (opt != null && string.Equals(opt.Key, norm, StringComparison.OrdinalIgnoreCase))
                {
                    _cmbMode.SelectedIndex = i;
                    return;
                }
            }
            if (_cmbMode.Items.Count > 0)
            {
                _cmbMode.SelectedIndex = 0;
            }
        }

        private void LoadSelectedHeaderToUi()
        {
            HeaderGroup grp = _cmbHeader.SelectedItem as HeaderGroup;
            _loadingZoneUi = true;
            try
            {
                ZoneSetting zs;
                if (grp == null || grp.Channels == null || grp.Channels.Length == 0)
                {
                    zs = new ZoneSetting(_config.ColorHex, _config.Brightness, _config.Mode, _config.Speed);
                }
                else
                {
                    zs = _config.GetZoneSetting(grp.Channels[0]);
                }

                byte r, g, b;
                if (AppConfig.TryParseHexColor(zs.ColorHex, out r, out g, out b))
                {
                    SetSelectedColor(Color.FromArgb(r, g, b));
                }
                else
                {
                    SetSelectedColor(Color.White);
                }

                int bri = AppConfig.Clamp(zs.Brightness, 0, 100);
                _trkBrightness.Value = bri;
                UpdateBrightnessLabel(bri);

                int spd = AppConfig.Clamp(zs.Speed, 1, 10);
                _trkSpeed.Value = spd;
                UpdateSpeedLabel(spd);

                SelectModeByKey(zs.Mode);
                UpdateEffectControlStates();
                UpdateZoneBadge();
            }
            finally
            {
                _loadingZoneUi = false;
            }
        }

        private void CommitCurrentUiToConfig()
        {
            if (_loadingZoneUi) return;

            string hex = ColorToHex(_selectedColor);
            int bri = _trkBrightness.Value;
            string mode = GetSelectedModeKey();
            int spd = _trkSpeed.Value;
            _config.Language = _isEnglish ? "en" : "tr";

            HeaderGroup grp = _cmbHeader.SelectedItem as HeaderGroup;
            if (grp == null || grp.Channels == null || grp.Channels.Length == 0)
            {
                _config.SetAllZones(hex, bri, mode, spd);
            }
            else
            {
                _config.SetChannels(grp.Channels, hex, bri, mode, spd);
            }

            UpdateZoneBadge();
        }

        private void UpdateZoneBadge()
        {
            if (_config.ZoneOverrides.Count > 0)
            {
                _lblZoneBadge.Text = T("Girişlere özel ayarlar tanımlı", "Per-header settings active");
                _lblZoneBadge.Visible = true;
                if (_lblZoneBadge.Parent != null)
                {
                    _lblZoneBadge.Location = new Point(_lblZoneBadge.Parent.ClientSize.Width - 14 - _lblZoneBadge.PreferredWidth, _lblRgbHeader.Top + 2);
                }
            }
            else
            {
                _lblZoneBadge.Visible = false;
            }
        }

        private void RefreshStartupStatus()
        {
            StartupInstallMode mode = SystemIntegration.GetInstalledStartupMode();
            switch (mode)
            {
                case StartupInstallMode.SystemBoot:
                    _lblStartupStatus.Text = T(
                        "● Aktif — Açılış, Hızlı Başlatma ve uykudan uyanmada otomatik çalışır",
                        "● Active — Runs on boot, Fast Startup, and wake from sleep");
                    _lblStartupStatus.ForeColor = _success;
                    _configPath = SystemIntegration.ResolveActiveConfigPath(_explicitConfigPath);
                    break;
                case StartupInstallMode.UserLogon:
                    _lblStartupStatus.Text = T(
                        "● Aktif — Masaüstü açıldığında çalışır",
                        "● Active — Runs on user logon");
                    _lblStartupStatus.ForeColor = _success;
                    _configPath = SystemIntegration.ResolveActiveConfigPath(_explicitConfigPath);
                    break;
                default:
                    _lblStartupStatus.Text = T("● Kapalı", "● Inactive");
                    _lblStartupStatus.ForeColor = _warning;
                    _configPath = SystemIntegration.ResolveActiveConfigPath(_explicitConfigPath);
                    break;
            }

            _btnFullClean.Enabled = SystemIntegration.HasAnyStoredData();
        }

        private void SetSelectedColor(Color c)
        {
            _selectedColor = c;
            _pnlColorPreview.BackColor = c;
            _pnlColorPreview.Invalidate();
            _updatingHex = true;
            _txtHex.Text = ColorToHex(c);
            _updatingHex = false;
        }

        private void OnHexTextChanged(object sender, EventArgs e)
        {
            if (_updatingHex) return;
            byte r, g, b;
            if (AppConfig.TryParseHexColor(_txtHex.Text, out r, out g, out b))
            {
                _selectedColor = Color.FromArgb(r, g, b);
                _pnlColorPreview.BackColor = _selectedColor;
                _pnlColorPreview.Invalidate();
                CommitCurrentUiToConfig();
            }
        }

        private void OnPickColorClick(object sender, EventArgs e)
        {
            using (var dlg = new ColorDialog { Color = _selectedColor, FullOpen = true })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    SetSelectedColor(dlg.Color);
                    CommitCurrentUiToConfig();
                }
            }
        }

        private void OnElevateClick(object sender, EventArgs e)
        {
            try
            {
                string args = string.IsNullOrEmpty(_explicitConfigPath)
                    ? ""
                    : "--config \"" + _explicitConfigPath + "\"";
                if (SystemIntegration.RelaunchElevated(args))
                {
                    Close();
                }
            }
            catch (Win32Exception wex)
            {
                if (wex.NativeErrorCode == 1223)
                {
                    SetStatus(T("Yönetici onayı iptal edildi.", "Administrator elevation cancelled."), _warning);
                }
                else
                {
                    SetStatus(T("Hata: ", "Error: ") + wex.Message, _danger);
                }
            }
            catch (Exception ex)
            {
                SetStatus(T("Hata: ", "Error: ") + ex.Message, _danger);
            }
        }

        private void OnShowDetailsClick(object sender, EventArgs e)
        {
            using (var dlg = new Form())
            using (var dlgTip = new ToolTip { InitialDelay = 250, AutoPopDelay = 8000 })
            {
                dlg.SuspendLayout();
                dlg.Text = T("Donanım ve Kurulum Bilgisi", "Hardware & Setup Details");
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.BackColor = _bgLight;
                dlg.ForeColor = _textPrimary;
                dlg.Font = new Font("Segoe UI", 8.9f);
                dlg.ClientSize = new Size(496, 444);
                if (Icon != null) dlg.Icon = Icon;

                int y = 14;
                int pad = 16;
                int cardW = 496 - (pad * 2);

                ControllerInfo ctrl = _detectedControllers.Count > 0 ? _detectedControllers[0] : null;
                HeaderGroup[] groups = ctrl != null
                    ? ctrl.GetHeaderGroups(_isEnglish)
                    : new[] { new HeaderGroup(T("Tümü", "All"), null) };

                var headerNames = new List<string>();
                for (int i = 1; i < groups.Length; i++)
                {
                    headerNames.Add(ShortHeaderName(groups[i].DisplayName));
                }
                string headerListText = headerNames.Count > 0 ? string.Join(", ", headerNames.ToArray()) : T("Tek kanal", "Single channel");
                string chCountText = ctrl != null
                    ? string.Format(T("{0} kanal — {1}", "{0} channels — {1}"), ctrl.ChannelCount, headerListText)
                    : "—";

                string ctrlSummary = ctrl != null
                    ? (_detectedControllers.Count > 1
                        ? string.Format("{0} · +{1}", ctrl.ProductName, _detectedControllers.Count - 1)
                        : ctrl.ProductName)
                    : T("Bulunamadı", "Not found");

                string vendorProto = ctrl != null
                    ? string.Format("{0} · {1}", ctrl.VendorDisplayName, ctrl.ProtocolName)
                    : "—";

                Panel secHw = CreateDetailSection(dlgTip, pad, y, cardW, T("Donanım", "Hardware"), new[]
                {
                    new KeyValuePair<string, string>(T("Anakart", "Motherboard"), RgbController.GetMotherboardName()),
                    new KeyValuePair<string, string>(T("Üretici / Protokol", "Vendor / Protocol"), vendorProto),
                    new KeyValuePair<string, string>(T("RGB Kontrolcüsü", "RGB Controller"), ctrlSummary),
                    new KeyValuePair<string, string>(T("USB Kimliği", "USB ID"), ctrl != null ? string.Format("VID 0x{0:X4}  /  PID 0x{1:X4}", ctrl.Vid, ctrl.Pid) : "—"),
                    new KeyValuePair<string, string>(T("Kontrolcü Yazılımı", "Firmware"), ctrl != null ? ctrl.FirmwareVersion : "—"),
                    new KeyValuePair<string, string>(T("Kontrolcü Kanalları", "Controller Channels"), chCountText)
                });
                dlg.Controls.Add(secHw);
                y += secHw.Height + 10;

                StartupInstallMode stMode = SystemIntegration.GetInstalledStartupMode();
                string zoneSummary = _config.ZoneOverrides.Count > 0
                    ? string.Format(T("Girişlere özel · {0} kanal", "Per-header · {0} channels"), _config.ZoneOverrides.Count)
                    : string.Format(T("Tümü · #{0}, %{1}, {2}, hız {3}", "All · #{0}, {1}%, {2}, speed {3}"), _config.ColorHex, _config.Brightness, RgbHelpers.ModeDisplayName(_config.Mode, _isEnglish), _config.Speed);

                Panel secState = CreateDetailSection(dlgTip, pad, y, cardW, T("Durum", "Status"), new[]
                {
                    new KeyValuePair<string, string>(T("Çalışma Yetkisi", "Privileges"), SystemIntegration.IsAdministrator() ? T("Yönetici", "Administrator") : T("Standart kullanıcı", "Standard user")),
                    new KeyValuePair<string, string>(T("Otomatik Başlatma", "Auto-Start"), FormatStartupMode(stMode)),
                    new KeyValuePair<string, string>(T("Win11 Dinamik Işık", "Win11 Dynamic Light"), _dynamicLightingOn ? T("Açık — çakışma olabilir", "Enabled — may override") : T("Kapalı", "Disabled")),
                    new KeyValuePair<string, string>(T("Renk Düzeni", "Color Layout"), zoneSummary)
                });
                dlg.Controls.Add(secState);
                y += secState.Height + 10;

                string installed = SystemIntegration.GetInstalledExePath();
                Panel secFiles = CreateDetailSection(dlgTip, pad, y, cardW, T("Dosya Konumları", "File Locations"), new[]
                {
                    new KeyValuePair<string, string>(T("Açık Uygulama", "Running File"), SystemIntegration.CurrentExePath),
                    new KeyValuePair<string, string>(T("Sisteme Kayıtlı", "Installed Copy"), string.IsNullOrEmpty(installed) ? T("Henüz kaydedilmedi", "Not installed yet") : installed),
                    new KeyValuePair<string, string>(T("Ayar Dosyası", "Config File"), File.Exists(_configPath) ? _configPath : _configPath + T(" — henüz oluşturulmadı", " — not created yet"))
                });
                dlg.Controls.Add(secFiles);
                y += secFiles.Height + 12;

                Button btnClose = CreateButton(T("Tamam", "OK"), 496 - pad - 88, y, 88, 30, true);
                btnClose.DialogResult = DialogResult.OK;
                dlg.AcceptButton = btnClose;
                dlg.CancelButton = btnClose;
                dlg.Controls.Add(btnClose);

                dlg.ClientSize = new Size(496, y + 44);
                dlg.AutoScaleDimensions = new SizeF(96F, 96F);
                dlg.AutoScaleMode = AutoScaleMode.Dpi;
                dlg.ResumeLayout(false);
                dlg.PerformLayout();
                dlg.ShowDialog(this);
            }
        }

        private Panel CreateDetailSection(ToolTip tip, int x, int y, int width, string title, KeyValuePair<string, string>[] rows)
        {
            int baseRowH = 21;
            int labelW = 142;
            int valueW = width - labelW - 26;
            Font valFont = new Font("Segoe UI", 8.3f);

            float dpiScale = 1.0f;
            using (Graphics g = CreateGraphics())
            {
                if (g.DpiY > 0) dpiScale = g.DpiY / 96.0f;
            }

            int[] rowHeights = new int[rows.Length];
            int totalRowsH = 0;
            int scaledMeasureW = Math.Max(80, (int)Math.Floor(valueW * dpiScale));

            for (int i = 0; i < rows.Length; i++)
            {
                string text = rows[i].Value ?? "";
                bool isPath = text.IndexOf(":\\", StringComparison.Ordinal) >= 0;
                int h = baseRowH;
                if (!isPath && text.Length > 0)
                {
                    Size measured = TextRenderer.MeasureText(
                        text,
                        valFont,
                        new Size(scaledMeasureW, int.MaxValue),
                        TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl);
                    int logicalH = (int)Math.Ceiling(measured.Height / dpiScale) + 4;
                    if (logicalH > h) h = logicalH;
                }
                rowHeights[i] = h;
                totalRowsH += h;
            }

            int height = 34 + totalRowsH + 8;
            Panel card = CreateCard(x, y, width, height);

            var lblTitle = new Label
            {
                Text = title,
                Font = new Font("Segoe UI Semibold", 9.0f),
                ForeColor = _accent,
                UseMnemonic = false,
                AutoSize = true,
                Location = new Point(12, 9)
            };
            card.Controls.Add(lblTitle);

            int ry = 32;
            for (int i = 0; i < rows.Length; i++)
            {
                int rh = rowHeights[i];
                string valText = rows[i].Value ?? "";
                bool isPath = valText.IndexOf(":\\", StringComparison.Ordinal) >= 0;

                var lblKey = new Label
                {
                    Text = rows[i].Key,
                    Font = new Font("Segoe UI", 8.3f),
                    ForeColor = _textMuted,
                    UseMnemonic = false,
                    AutoSize = false,
                    Size = new Size(labelW, baseRowH),
                    Location = new Point(12, ry)
                };
                card.Controls.Add(lblKey);

                var lblVal = new Label
                {
                    Text = valText,
                    Font = valFont,
                    ForeColor = _textPrimary,
                    UseMnemonic = false,
                    AutoSize = false,
                    AutoEllipsis = isPath,
                    Size = new Size(valueW, rh),
                    Location = new Point(14 + labelW, ry)
                };
                tip.SetToolTip(lblVal, valText);
                card.Controls.Add(lblVal);

                ry += rh;
            }

            return card;
        }

        private void OnApplyNowClick(object sender, EventArgs e)
        {
            try
            {
                CommitCurrentUiToConfig();
                RgbController.ApplyWithRetry(_config, null, false);

                HeaderGroup grp = _cmbHeader.SelectedItem as HeaderGroup;
                bool isAll = (grp == null || grp.Channels == null || grp.Channels.Length == 0);
                string hex = ColorToHex(_selectedColor);
                string mode = GetSelectedModeKey();
                string modeLabel = RgbHelpers.ModeDisplayName(mode, _isEnglish);

                if (mode == "off")
                {
                    string msg = isAll
                        ? T("Tüm girişler kapatıldı. Kalıcı olması için ayarları kaydedin.",
                            "All headers turned off. Save settings to persist.")
                        : string.Format(
                            T("{0} kapatıldı. Kalıcı olması için ayarları kaydedin.",
                              "{0} turned off. Save settings to persist."),
                            ShortHeaderName(grp.DisplayName));
                    SetStatus(msg, _success);
                }
                else
                {
                    string detail = RgbHelpers.ModeUsesColor(mode)
                        ? string.Format(_isEnglish ? "#{0}, {1}%, {2}" : "#{0}, %{1}, {2}", hex, _trkBrightness.Value, modeLabel)
                        : string.Format(_isEnglish ? "{0}%, {1}" : "%{0}, {1}", _trkBrightness.Value, modeLabel);

                    string msg = isAll
                        ? string.Format(
                            T("Tüm girişlere uygulandı: {0}. Kalıcı olması için kaydedin.",
                              "Applied to all headers: {0}. Save settings to persist."),
                            detail)
                        : string.Format(
                            T("{0} girişine uygulandı: {1}. Kalıcı olması için kaydedin.",
                              "Applied to {0}: {1}. Save settings to persist."),
                            ShortHeaderName(grp.DisplayName), detail);
                    SetStatus(msg, _success);
                }
            }
            catch (Exception ex)
            {
                SetStatus(T("Hata: ", "Error: ") + ex.Message, _danger);
                MessageBox.Show(this, ex.Message, "BoardRGB", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnSaveAndAutostartClick(object sender, EventArgs e)
        {
            string stagedCfg = null;
            try
            {
                CommitCurrentUiToConfig();

                if (SystemIntegration.IsAdministrator())
                {
                    SystemIntegration.InstallSystemBootTask(_config);
                    try { RgbController.ApplyWithRetry(_config, null, true); } catch { }
                }
                else
                {
                    stagedCfg = Path.Combine(Path.GetTempPath(), "brgb_stage_" + Guid.NewGuid().ToString("N") + ".ini");
                    _config.Save(stagedCfg);
                    string report;
                    if (!RunElevatedAction("--install-boot --config \"" + stagedCfg + "\"", out report))
                    {
                        return;
                    }
                }

                RefreshStartupStatus();
                SetStatus(T("Ayarlar kaydedildi ve otomatik başlatma etkinleştirildi.", "Settings saved and auto-start enabled."), _success);
            }
            catch (Exception ex)
            {
                SetStatus(T("Kaydetme başarısız: ", "Save failed: ") + ex.Message, _danger);
            }
            finally
            {
                if (!string.IsNullOrEmpty(stagedCfg))
                {
                    try { if (File.Exists(stagedCfg)) File.Delete(stagedCfg); } catch { }
                }
            }
        }

        private void OnFullCleanClick(object sender, EventArgs e)
        {
            if (!SystemIntegration.HasAnyStoredData())
            {
                RefreshStartupStatus();
                SetStatus(T("Temizlenecek kayıtlı kurulum veya ayar bulunmuyor.", "No saved setup or settings found."), _textMuted);
                return;
            }

            if (MessageBox.Show(
                this,
                T("BoardRGB tarafından sisteme eklenen tüm öğeler temizlenecek:\n\n" +
                  "• Otomatik başlatma görevi\n" +
                  "• Başlat Menüsü kısayolu\n" +
                  "• Sisteme kaydedilen dosya ve ayarlar\n\n" +
                  "Devam etmek istiyor musunuz?",
                  "All items added to the system by BoardRGB will be removed:\n\n" +
                  "• Auto-start scheduled task\n" +
                  "• Start Menu shortcut\n" +
                  "• Installed copy and saved settings\n\n" +
                  "Do you want to continue?"),
                T("Kurulumu ve Ayarları Sil", "Remove Setup & Settings"),
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                return;
            }

            try
            {
                string report;
                if (SystemIntegration.NeedsElevationForFullClean() && !SystemIntegration.IsAdministrator())
                {
                    if (!RunElevatedAction("--uninstall-full", out report)) return;
                }
                else
                {
                    List<string> lines = SystemIntegration.FullUninstall();
                    report = lines.Count > 0 ? string.Join(Environment.NewLine, lines.ToArray()) : T("Tüm veriler temizlendi.", "All data cleaned up.");
                }

                RefreshStartupStatus();
                SetStatus(T("Kurulum ve kayıtlı tüm ayarlar temizlendi.", "Setup and saved settings cleaned up."), _success);
                if (!string.IsNullOrEmpty(report))
                {
                    MessageBox.Show(this, report, T("Temizlik Tamamlandı", "Cleanup Complete"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                SetStatus(T("Hata: ", "Error: ") + ex.Message, _danger);
            }
        }

        private bool RunElevatedAction(string arguments, out string report)
        {
            report = "";
            string outFile = Path.Combine(Path.GetTempPath(), "brgb_gui_out_" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                int code = SystemIntegration.RunElevatedSelf(arguments + " --out \"" + outFile + "\"");
                if (File.Exists(outFile))
                {
                    report = File.ReadAllText(outFile, Encoding.UTF8).Trim();
                }

                if (code != 0)
                {
                    SetStatus(string.IsNullOrEmpty(report)
                        ? T("İşlem tamamlanamadı, kod ", "Action failed, code ") + code + "."
                        : report, _warning);
                    return false;
                }
                return true;
            }
            catch (Win32Exception wex)
            {
                if (wex.NativeErrorCode == 1223)
                {
                    SetStatus(T("Yönetici onayı iptal edildi.", "Administrator elevation cancelled."), _warning);
                }
                else
                {
                    SetStatus(T("Hata: ", "Error: ") + wex.Message, _danger);
                }
                return false;
            }
            catch (Exception ex)
            {
                SetStatus(T("Hata: ", "Error: ") + ex.Message, _danger);
                return false;
            }
            finally
            {
                try { if (File.Exists(outFile)) File.Delete(outFile); } catch { }
            }
        }

        private void SetStatus(string text, Color color)
        {
            _lblFooterStatus.Text = text;
            _lblFooterStatus.ForeColor = color;
            _tip.SetToolTip(_lblFooterStatus, text);
        }

        private static string ShortHeaderName(string displayName)
        {
            if (string.IsNullOrEmpty(displayName)) return "";
            int dash = displayName.IndexOf(" — ", StringComparison.Ordinal);
            return dash > 0 ? displayName.Substring(0, dash).Trim() : displayName;
        }

        private static string ColorToHex(Color c)
        {
            return string.Format("{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
        }

        private string FormatStartupMode(StartupInstallMode mode)
        {
            switch (mode)
            {
                case StartupInstallMode.SystemBoot: return T("Aktif — Bilgisayar açılışında", "Active — On system boot");
                case StartupInstallMode.UserLogon: return T("Aktif — Masaüstü açıldığında", "Active — On user logon");
                default: return T("Kapalı", "Inactive");
            }
        }
    }
}
