using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Windows.Forms;

namespace Visor.Studio;

public sealed partial class MainForm : Form
{
    private readonly EmbeddedServiceHost _serviceHost = new();
    private const string ConfigPath = @"C:\ProgramData\VisorByRuansilva1973\config.json";
    private const string LiveFramePath = @"C:\ProgramData\VisorByRuansilva1973\live_frame.jpg";
    private const string FallbackLogoPath = @"F:\backup\wallpapers\Logo Jungle Leopard.jpg";
    private const string FallbackBannerPath = @"F:\backup\wallpapers\Jungle Leopard Normal.png";

    private sealed class StudioConfig
    {
        public string comPort { get; set; } = "COM3";
        public int baudRate { get; set; } = 2000000;
        public string protocol { get; set; } = "MagicHongtai";
        public string modelLabel { get; set; } = "Jungle Leopard Astroshel V2G";
        public string mode { get; set; } = "Status do PC";
        public string theme { get; set; } = "dark";
        public string mediaPath { get; set; } = "";
        public List<string> playlist { get; set; } = new();
        public string liveFramePath { get; set; } = LiveFramePath;
        public int secondsPerMedia { get; set; } = 5;
        public int rotation { get; set; } = 0;
        public string fillMode { get; set; } = "Ajustar";
        public string telemetryPosition { get; set; } = "Baixo";
        public int fps { get; set; } = 20;
        public bool autoFramesKb { get; set; } = true;
        public int maxFramesKbGuard { get; set; } = 60;
        public bool screenOff { get; set; } = false;
        public bool startWithWindows { get; set; } = false;
        public int tempAlertC { get; set; } = 85;
        public int colorGradLow  { get; set; } = 0x50C878;
        public int colorGradMid  { get; set; } = 0xDCC43C;
        public int colorGradHigh { get; set; } = 0xDC3C3C;
        public int colorFont     { get; set; } = 0xFFFFFF;
        public int colorSection  { get; set; } = 0x96C8FF;
        public bool showFps { get; set; } = true;
        public bool soundAlert { get; set; } = true;
        public bool tempCpu { get; set; } = true;
        public bool tempGpu { get; set; } = true;
        public bool tempCase { get; set; } = false;
        public bool loadRam { get; set; } = true;
        public bool loadCpu { get; set; } = true;
        public bool loadGpu { get; set; } = true;
    }

    private sealed class AnimatedMedia
    {
        public List<Bitmap> Frames { get; } = new();
        public List<int> DelaysMs { get; } = new();
        public int Index { get; set; }
        public int ElapsedMs { get; set; }

        public Bitmap? CurrentFrame => Frames.Count > 0 ? Frames[Index % Frames.Count] : null;

        public void Step(int deltaMs)
        {
            if (Frames.Count <= 1) return;
            ElapsedMs += deltaMs;
            int delay = DelaysMs.Count > 0 ? Math.Max(33, DelaysMs[Index % DelaysMs.Count]) : 66;
            while (ElapsedMs >= delay)
            {
                ElapsedMs -= delay;
                Index = (Index + 1) % Frames.Count;
                delay = DelaysMs.Count > 0 ? Math.Max(33, DelaysMs[Index % DelaysMs.Count]) : 66;
            }
        }

        public void DisposeAll()
        {
            foreach (var b in Frames) b.Dispose();
            Frames.Clear();
            DelaysMs.Clear();
        }
    }

    private readonly Panel _rootScroll;
    private readonly Panel _headerPanel;
    private readonly PictureBox _bannerBox;
    private readonly Panel _titleStrip;
    private readonly Label _titleLabel;
    private readonly Panel _contentCanvas;
    private readonly Panel _footerPanel;
    private readonly Label _creditLabel;

    private readonly CheckBox _chkStartWindows;
    private readonly Button _btnPause;
    private readonly Button _btnApply;
    private readonly Button _btnHideWindow;
    private readonly Button _btnExitApp;
    private readonly Button _btnDonate;
    private readonly Button _btnTheme;
    private bool _darkTheme = true;
    private const string BannerDarkPath  = @"F:\backup\wallpapers\Jungle Leopard Escuro.png";
    private const string BannerLightPath = @"F:\backup\wallpapers\Jungle Leopard Claro.png";
    private const string DonateUrl = "https://github.com/ruansilva1973"; // TODO: trocar pelo link real de redes sociais

    private readonly GroupBox _gbCom;
    private readonly GroupBox _gbModes;
    private readonly GroupBox _gbMedia;
    private readonly GroupBox _gbPlaylist;
    private readonly GroupBox _gbPreview;
    private readonly GroupBox _gbTelemetry;
    private readonly GroupBox _gbDisplay;

    private readonly Label _lblComInfo;
    private readonly TextBox _txtModelName;

    private readonly RadioButton[] _modeRadios;
    private readonly TextBox _txtMediaPath;
    private readonly Button _btnBrowseMedia;

    private readonly ListBox _lstPlaylist;
    private readonly Button _btnAddMedia;
    private readonly Button _btnMoveUp;
    private readonly Button _btnMoveDown;
    private readonly Button _btnRemoveMedia;
    private readonly Button _btnClearPlaylist;
    private readonly Button _btnShufflePlaylist;

    private readonly PictureBox _previewBox;
    private readonly Label _lblPreviewMeta;
    private readonly System.Windows.Forms.Timer _animTimer;
    private readonly System.Windows.Forms.Timer _exportTimer;

    private readonly CheckBox _chkTempCpu;
    private readonly CheckBox _chkTempGpu;
    private readonly CheckBox _chkTempCase;
    private readonly CheckBox _chkLoadRam;
    private readonly CheckBox _chkLoadCpu;
    private readonly CheckBox _chkLoadGpu;
    private readonly Label _lblUsoSection;
    private readonly Label _lblTempSection;

    private readonly NumericUpDown _numSecondsPerMedia;
    private readonly ComboBox _cmbRotation;
    private readonly ComboBox _cmbFillMode;
    private readonly ComboBox _cmbTelemetryPos;
    private readonly NumericUpDown _numFps;
    private readonly CheckBox _chkAutoFramesKb;
    private readonly CheckBox _chkScreenOff;

    private AnimatedMedia? _singleMedia;
    private AnimatedMedia? _playlistMedia;
    private int _playlistIndex;
    private int _playlistElapsedMs;
    private int _dialogRunning;
    private bool _syncingRotation;
    private bool _isPaused;
    private int _cfgTempAlertC = 85;
    private Color _cfgColorGradLow  = Color.FromArgb(0x50, 0xC8, 0x78);
    private Color _cfgColorGradMid  = Color.FromArgb(0xDC, 0xC4, 0x3C);
    private Color _cfgColorGradHigh = Color.FromArgb(0xDC, 0x3C, 0x3C);
    private Color _cfgColorFont     = Color.White;
    private Color _cfgColorSection  = Color.FromArgb(0x96, 0xC8, 0xFF);
    private bool _cfgShowFps = true;
    private bool _cfgSoundAlert = true;
    private DateTime _lastBeep = DateTime.MinValue;
    private readonly Queue<float> _histCpu = new();
    private readonly Queue<float> _histGpu = new();
    private readonly Queue<float> _histRam = new();
    private readonly Queue<float> _histTemp = new();
    private const int HISTORY_MAX = 60;
    private Button? _btnColorSection, _btnColorFont;
    private NumericUpDown? _numTempAlert;
    private Label? _lblTempAlert;
    
    private CheckBox? _chkSoundAlert;
    private HardwareMonitor? _hw;
    private bool _exitRequested;

    public MainForm()
    {
        _serviceHost.Start();
        Text = "Visor by ruansilva1973";
        MinimumSize = new Size(1000, 700);
        Size = new Size(1280, 960);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(242, 244, 248);
        Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
        DoubleBuffered = true;

        ApplyEmbeddedIcon();

        _rootScroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = BackColor };

        _headerPanel = new Panel { Dock = DockStyle.Top, Height = 196, BackColor = Color.FromArgb(18, 20, 24) };
        _bannerBox = new PictureBox
        {
            Dock = DockStyle.Fill,
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.FromArgb(18, 20, 24),
            Padding = new Padding(12, 8, 12, 6),
            Image = LoadEmbeddedOrFileImage("banner.png", FallbackBannerPath)
        };
        _titleStrip = new Panel { Dock = DockStyle.Bottom, Height = 54, BackColor = Color.FromArgb(22, 26, 33), Padding = new Padding(12, 6, 12, 6) };
        _titleLabel = new Label {
            Dock = DockStyle.Fill,
            Text = "Visor by ruansilva1973",
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = Color.FromArgb(245, 248, 252),
            BackColor = Color.Transparent,
            Font = ResolveImpactTitleFont()
         };
        _titleLabel.BackColor = Color.Transparent;
        _titleStrip.Controls.Add(_titleLabel);
        _headerPanel.Controls.Add(_bannerBox);
        _headerPanel.Controls.Add(_titleStrip);

        _contentCanvas = new Panel { Location = new Point(0, _headerPanel.Height), Size = new Size(ClientSize.Width, 780), BackColor = BackColor };
        _footerPanel = new Panel { Dock = DockStyle.Bottom, Height = 72, BackColor = Color.FromArgb(232, 236, 242), Padding = new Padding(14, 10, 14, 10) };

        _chkStartWindows = new CheckBox { Text = "Iniciar com Windows", AutoSize = true };
        _btnPause = MakeFooterButton("Pausar", 104, (_, _) => TogglePause());
        _btnApply = MakeFooterButton("Aplicar", 104, (_, _) => { SaveConfigAndExportFrame(true); ShowApplyConfirmationModal(); });
        _btnHideWindow = MakeFooterButton("Fechar janela", 128, (_, _) => Hide());
        _btnExitApp = MakeFooterButton("Fechar o programa", 160, (_, _) => ExitApplication());
        _btnDonate = MakeFooterButton("Doação", 96, (_, _) => OpenDonateUrl());
        _btnTheme  = MakeFooterButton("Tema", 96, (_, _) => ToggleTheme());        _creditLabel = new Label { AutoSize = true, Text = "Crédito: Tiago-PDS (Hongtai Screen no GitHub)", ForeColor = Color.FromArgb(80, 88, 100), Font = new Font("Segoe UI", 8.5F, FontStyle.Regular) };
        _footerPanel.Controls.AddRange(new Control[] { _chkStartWindows, _btnTheme, _btnPause, _btnApply, _btnHideWindow, _btnExitApp, _btnDonate, _creditLabel });

        _gbCom = CreateBoldTitleGroupBox("gbCom", "Porta COM");
        _lblComInfo = new Label { Text = "Porta: COM3  |  2000000 bps  |  MagicHongtai", AutoSize = true };
        _txtModelName = new TextBox { Text = "Jungle Leopard Astroshel V2G" };
        _gbCom.Controls.AddRange(new Control[] { new Label { Text = "Modelo (cadastro):", AutoSize = true }, _lblComInfo, _txtModelName });

        _gbModes = CreateBoldTitleGroupBox("gbModes", "Modos");
        string[] modes = { "Status do PC", "Data e Hora", "Status e Mídia", "Mídia", "Status e Playlist", "Playlist", "Só Temperatura" };
        _modeRadios = modes.Select((m, i) => new RadioButton { Text = m, AutoSize = true, Checked = i == 0 }).ToArray();
        foreach (var rb in _modeRadios) rb.CheckedChanged += (_, _) => RenderPreviewFrame();
        _gbModes.Controls.AddRange(_modeRadios);

        _gbMedia = CreateBoldTitleGroupBox("gbMedia", "Mídia");
        _txtMediaPath = new TextBox { ReadOnly = true };
        _btnBrowseMedia = new Button { Text = "Escolher...", Size = new Size(96, 28) };
        _btnBrowseMedia.Click += (_, _) => OpenFileSta(false);
        _gbMedia.Controls.AddRange(new Control[] { _txtMediaPath, _btnBrowseMedia });

        _gbPlaylist = CreateBoldTitleGroupBox("gbPlaylist", "Playlist de Mídias");
        _lstPlaylist = new ListBox { IntegralHeight = false };
        _lstPlaylist.SelectedIndexChanged += (_, _) =>
        {
            if (_lstPlaylist.SelectedItem is string s)
            {
                _playlistIndex = _lstPlaylist.SelectedIndex;
                _playlistElapsedMs = 0;
                LoadAnimatedMedia(s, ref _playlistMedia);
            }
            RenderPreviewFrame();
        };
        _btnAddMedia = MakeSmallButton("Add mídia", (_, _) => OpenFileSta(true));
        _btnMoveUp = MakeSmallButton("Subir", (_, _) => MoveSelected(-1));
        _btnMoveDown = MakeSmallButton("Descer", (_, _) => MoveSelected(1));
        _btnRemoveMedia = MakeSmallButton("Remover", (_, _) => RemoveSelected());
        _btnClearPlaylist = MakeSmallButton("Limpar", (_, _) => { _lstPlaylist.Items.Clear(); _playlistMedia?.DisposeAll(); _playlistMedia = null; RenderPreviewFrame(); });
        _btnShufflePlaylist = MakeSmallButton("Aleatório", (_, _) => ShufflePlaylist());
        _gbPlaylist.Controls.AddRange(new Control[]
        {
            _lstPlaylist, _btnAddMedia, _btnMoveUp, _btnMoveDown, _btnRemoveMedia, _btnClearPlaylist, _btnShufflePlaylist
        });

        _gbPreview = CreateBoldTitleGroupBox("gbPreview", "Miniatura");
        _previewBox = new PictureBox { BackColor = Color.FromArgb(14, 16, 20), SizeMode = PictureBoxSizeMode.Zoom };
        _lblPreviewMeta = new Label { Text = "Proporção 4:3 (320x240) • Preview fluido sem teto manual de KB", AutoSize = true, ForeColor = Color.FromArgb(80, 88, 100), Font = new Font("Segoe UI", 8.5F) };
        _gbPreview.Controls.AddRange(new Control[] { _previewBox, _lblPreviewMeta });

        _gbTelemetry = CreateBoldTitleGroupBox("gbTelemetry", "Telemetria");
        _lblUsoSection = new Label { Text = "USO", AutoSize = true, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), ForeColor = ForeColor };
        _lblTempSection = new Label { Text = "TEMPERATURA", AutoSize = true, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), ForeColor = ForeColor };
        _chkTempCpu = new CheckBox { Text = "CPU", AutoSize = true, Checked = true };
        _chkTempGpu = new CheckBox { Text = "GPU", AutoSize = true, Checked = true };
        _chkTempCase = new CheckBox { Text = "GPU Hot Spot", AutoSize = true };
        _chkLoadRam = new CheckBox { Text = "RAM", AutoSize = true, Checked = true };
        _chkLoadCpu = new CheckBox { Text = "CPU", AutoSize = true, Checked = true };
        _chkLoadGpu = new CheckBox { Text = "GPU", AutoSize = true, Checked = true };
        foreach (var cb in new[] { _chkTempCpu, _chkTempGpu, _chkTempCase, _chkLoadRam, _chkLoadCpu, _chkLoadGpu })
            cb.CheckedChanged += (_, _) => RenderPreviewFrame();
        _gbTelemetry.Controls.AddRange(new Control[] {
            _lblUsoSection, _lblTempSection,
            _chkLoadCpu, _chkLoadGpu, _chkLoadRam,
            _chkTempCpu, _chkTempGpu, _chkTempCase
        });

        _gbDisplay = CreateBoldTitleGroupBox("gbDisplay", "Configurações da Tela");
        _numSecondsPerMedia = new NumericUpDown { Minimum = 1, Maximum = 3600, Value = 5, Width = 86 };

        object[] rotItems = { "0", "90", "180", "270" };
        _cmbRotation = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 86 };
        _cmbRotation.Items.AddRange(rotItems);
        _cmbRotation.SelectedIndex = 0;

        _cmbFillMode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140 };
        _cmbFillMode.Items.AddRange(new object[] { "Ajustar", "Preencher", "Esticar" });
        _cmbFillMode.SelectedIndex = 0;
        _cmbFillMode.SelectedIndexChanged += (_, _) => RenderPreviewFrame();

        _cmbTelemetryPos = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 104 };
        _cmbTelemetryPos.Items.AddRange(new object[] { "Baixo", "Cima" });
        _cmbTelemetryPos.SelectedIndex = 0;
        _cmbTelemetryPos.SelectedIndexChanged += (_, _) => RenderPreviewFrame();

        _numFps = new NumericUpDown { Minimum = 1, Maximum = 30, Value = 20, Width = 86 };
        _chkAutoFramesKb = new CheckBox { Text = "Frames KB automático (guarda até 60 KB)", AutoSize = true, Checked = true };
        _chkScreenOff = new CheckBox { Text = "Desligar tela", AutoSize = true };
        _chkScreenOff.CheckedChanged += (_, _) => RenderPreviewFrame();

        _cmbRotation.SelectedIndexChanged += (_, _) => SyncRotation(fromRotation: true);
        _numFps.ValueChanged += (_, _) =>
        {
            int fps = Math.Clamp((int)_numFps.Value, 1, 30);
            if (_animTimer is not null) if (_animTimer is not null) _animTimer.Interval = Math.Max(33, 1000 / fps);
            if (_exportTimer is not null) if (_exportTimer is not null) _exportTimer.Interval = Math.Max(60, 1000 / fps);
        };

        _gbDisplay.Controls.AddRange(new Control[]
        {
            new Label { Text = "Segundos/mídia:", AutoSize = true }, _numSecondsPerMedia,
            new Label { Text = "Rotação:", AutoSize = true }, _cmbRotation,
            new Label { Text = "Preenchimento:", AutoSize = true }, _cmbFillMode,
            new Label { Text = "FPS (máx. 30):", AutoSize = true }, _numFps,
            new Label { Text = "Linha telemetria:", AutoSize = true }, _cmbTelemetryPos,
            _chkAutoFramesKb, _chkScreenOff
        });
        // Controles de personalizacao
        _btnColorFont = new Button { Text = "Texto",    Width = 80, Height = 24, BackColor = _cfgColorFont,     ForeColor = Color.Black, FlatStyle = FlatStyle.Flat };
        _btnColorSection = new Button { Text = "Título", Width = 80, Height = 24, BackColor = _cfgColorSection,  ForeColor = Color.Black, FlatStyle = FlatStyle.Flat };
        _lblTempAlert = new Label { Text = "Alerta de Temperatura:", AutoSize = true };
        _numTempAlert = new NumericUpDown { Minimum = 40, Maximum = 110, Value = _cfgTempAlertC, Width = 56 };
        _chkSoundAlert = new CheckBox { Text = "Alerta sonoro de temperatura", AutoSize = true, Checked = _cfgSoundAlert };

        
        
        
        _btnColorFont.Click += (_, _) => PickColor(ref _cfgColorFont, _btnColorFont!);
        _btnColorSection.Click += (_, _) => PickColor(ref _cfgColorSection, _btnColorSection!);
        _numTempAlert.ValueChanged += (_, _) => { _cfgTempAlertC = (int)_numTempAlert!.Value; RenderPreviewFrame(); };
        
        _chkSoundAlert.CheckedChanged += (_, _) => { _cfgSoundAlert = _chkSoundAlert!.Checked; };

        _gbDisplay.Controls.AddRange(new Control[] {
            _btnColorSection, _btnColorFont,
            _lblTempAlert, _numTempAlert,  _chkSoundAlert
        });

        _contentCanvas.Controls.AddRange(new Control[]
        {
            _gbCom, _gbModes, _gbMedia, _gbPlaylist,
            _gbPreview, _gbTelemetry, _gbDisplay
        });

        _rootScroll.Controls.Add(_contentCanvas);
        _rootScroll.Controls.Add(_headerPanel);
        Controls.Add(_rootScroll);
        Controls.Add(_footerPanel);

        _animTimer = new System.Windows.Forms.Timer { Interval = 50 };
        _animTimer.Tick += (_, _) =>
        {
            if (_isPaused) return;
            int dt = _animTimer.Interval;
            _singleMedia?.Step(dt);
            _playlistMedia?.Step(dt);
            StepPlaylistIfNeeded(dt);
            RenderPreviewFrame();
        };
        _animTimer.Start();

        _hw = new HardwareMonitor();

        // Timer dedicado para o alerta sonoro, sincronizado com o piscar (250ms)
        var _beepTimer = new System.Windows.Forms.Timer { Interval = 250 };
        _beepTimer.Tick += (_, _) => BeepIfAlert();
        _beepTimer.Start();
        var hwTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        hwTimer.Tick += (_, _) => { _hw?.Update(); RenderPreviewFrame(); };
        hwTimer.Start();

        _exportTimer = new System.Windows.Forms.Timer { Interval = 100 };
        _exportTimer.Tick += (_, _) => { if (!_isPaused) ExportLiveFrame(onlyIfExists: false); };
        _exportTimer.Start();

        LoadSavedConfig();

        Shown += (_, _) => { LayoutAll(); ResetModelScroll(); RenderPreviewFrame(); SaveConfigAndExportFrame(true); };
        Resize += (_, _) => { LayoutAll(); ResetModelScroll(); };
        FormClosing += (_, e) =>
        {
            try { System.Threading.Tasks.Task.Run(() => _serviceHost.DisposeAsync().AsTask()).GetAwaiter().GetResult(); } catch { }
            if (!_exitRequested && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); return; }
            _animTimer.Stop();
            _hw?.Dispose();
            _exportTimer.Stop();
            _singleMedia?.DisposeAll();
            _playlistMedia?.DisposeAll();
        };
    }

    private void ResetModelScroll()
    {
        _txtModelName.SelectionStart = 0;
        _txtModelName.SelectionLength = 0;
        _txtModelName.ScrollToCaret();
    }

    private void LoadSavedConfig()
    {
        try
        {
            if (!File.Exists(ConfigPath)) return;
            var cfg = JsonSerializer.Deserialize<StudioConfig>(File.ReadAllText(ConfigPath));
            if (cfg == null) return;

            if (!string.IsNullOrWhiteSpace(cfg.modelLabel)) _txtModelName.Text = cfg.modelLabel;
            foreach (var rb in _modeRadios) rb.Checked = string.Equals(rb.Text, cfg.mode, StringComparison.OrdinalIgnoreCase);
            if (!_modeRadios.Any(r => r.Checked)) _modeRadios[0].Checked = true;

            _numSecondsPerMedia.Value = Math.Clamp(cfg.secondsPerMedia, (int)_numSecondsPerMedia.Minimum, (int)_numSecondsPerMedia.Maximum);
            _numFps.Value = Math.Clamp(cfg.fps, (int)_numFps.Minimum, (int)_numFps.Maximum);
            _chkAutoFramesKb.Checked = cfg.autoFramesKb;
            _chkScreenOff.Checked = cfg.screenOff;
            _chkStartWindows.Checked = cfg.startWithWindows;

            _chkTempCpu.Checked = cfg.tempCpu;
            _chkTempGpu.Checked = cfg.tempGpu;
            _chkTempCase.Checked = cfg.tempCase;
            _chkLoadRam.Checked = cfg.loadRam;
            _chkLoadCpu.Checked = cfg.loadCpu;
            _chkLoadGpu.Checked = cfg.loadGpu;

            int fillIdx = _cmbFillMode.Items.IndexOf(cfg.fillMode);
            _cmbFillMode.SelectedIndex = fillIdx >= 0 ? fillIdx : 0;

            int posIdx = _cmbTelemetryPos.Items.IndexOf(cfg.telemetryPosition);
            _cmbTelemetryPos.SelectedIndex = posIdx >= 0 ? posIdx : 0;

            string rotStr = cfg.rotation.ToString();
            int rotIdx = _cmbRotation.Items.IndexOf(rotStr);
            _syncingRotation = true;
            _cmbRotation.SelectedIndex = rotIdx >= 0 ? rotIdx : 0;
            _syncingRotation = false;

            if (!string.IsNullOrWhiteSpace(cfg.mediaPath) && File.Exists(cfg.mediaPath))
            {
                _txtMediaPath.Text = cfg.mediaPath;
                LoadAnimatedMedia(cfg.mediaPath, ref _singleMedia);
            }

            if (!string.IsNullOrWhiteSpace(cfg.theme))

                _darkTheme = string.Equals(cfg.theme, "light", StringComparison.OrdinalIgnoreCase) == false;

            ApplyTheme();
            _cfgTempAlertC  = cfg.tempAlertC;
            _cfgColorGradLow  = Color.FromArgb((cfg.colorGradLow >> 16) & 0xFF, (cfg.colorGradLow >> 8) & 0xFF, cfg.colorGradLow & 0xFF);
            _cfgColorGradMid  = Color.FromArgb((cfg.colorGradMid >> 16) & 0xFF, (cfg.colorGradMid >> 8) & 0xFF, cfg.colorGradMid & 0xFF);
            _cfgColorGradHigh = Color.FromArgb((cfg.colorGradHigh >> 16) & 0xFF, (cfg.colorGradHigh >> 8) & 0xFF, cfg.colorGradHigh & 0xFF);
            _cfgColorFont     = Color.FromArgb((cfg.colorFont >> 16) & 0xFF, (cfg.colorFont >> 8) & 0xFF, cfg.colorFont & 0xFF);
            _cfgColorSection  = Color.FromArgb((cfg.colorSection >> 16) & 0xFF, (cfg.colorSection >> 8) & 0xFF, cfg.colorSection & 0xFF);
            _cfgShowFps       = cfg.showFps;
            _cfgSoundAlert    = cfg.soundAlert;

            if (cfg.playlist != null)
            {
                _lstPlaylist.Items.Clear();
                foreach (var item in cfg.playlist.Where(File.Exists))
                    _lstPlaylist.Items.Add(item);
                if (_lstPlaylist.Items.Count > 0)
                {
                    _lstPlaylist.SelectedIndex = 0;
                    if (_lstPlaylist.SelectedItem is string first)
                        LoadAnimatedMedia(first, ref _playlistMedia);
                }
            }
        }
        catch { }
    }

    private static Font ResolveImpactTitleFont()
    {
        foreach (var name in new[] { "Impact", "Segoe UI Black", "Arial Black" })
        {
            using var test = new FontFamily(name);
            if (test.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                return new Font(name, 20F, FontStyle.Bold);
        }
        return new Font("Segoe UI", 19F, FontStyle.Bold);
    }

    private void SyncRotation(bool fromRotation)
    {
        if (_syncingRotation) return;
        _syncingRotation = true;
        try
        {
            // Rotacao unica (controle duplicado _cmbOrientation removido)
        }
        finally { _syncingRotation = false; }
        RenderPreviewFrame();
    }

    private GroupBox CreateBoldTitleGroupBox(string name, string title)
    {
        var gb = new GroupBox
        {
            Name = name,
            Text = title,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Regular),
            ForeColor = Color.FromArgb(30, 35, 42),
            BackColor = Color.White
        };
        gb.Paint += (_, e) =>
        {
            using var titleFont = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            var textSize = TextRenderer.MeasureText(e.Graphics, gb.Text, titleFont);
            var rect = new Rectangle(10, 0, textSize.Width + 6, textSize.Height);
            using var bg = new SolidBrush(gb.Parent?.BackColor ?? Color.White);
            e.Graphics.FillRectangle(bg, rect);
            TextRenderer.DrawText(e.Graphics, gb.Text, titleFont, new Point(13, 0), gb.ForeColor);
        };
        return gb;
    }

    private Button MakeFooterButton(string text, int width, EventHandler onClick)
    {
        var btn = new Button { Text = text, Size = new Size(width, 34), UseVisualStyleBackColor = true };
        btn.Click += onClick;
        return btn;
    }

    private Button MakeSmallButton(string text, EventHandler onClick)
    {
        var btn = new Button { Text = text, Size = new Size(106, 30), UseVisualStyleBackColor = true };
        btn.Click += onClick;
        return btn;
    }

    private void LayoutAll()
    {
        int w = Math.Max(960, _rootScroll.ClientSize.Width);
        _headerPanel.Width = w;

        const int margin = 16;
        const int gap = 16;
        int colW = (w - (margin * 2) - gap) / 2;
        int leftX = margin;
        int rightX = margin + colW + gap;
        int innerW = colW - 28;

        _gbCom.Location = new Point(leftX, margin);
        _gbCom.Size = new Size(colW, 108);
        _lblComInfo.Location = new Point(14, 24);
        var lblModel = _gbCom.Controls.OfType<Label>().First(l => l.Text.StartsWith("Modelo"));
        lblModel.Location = new Point(14, 56);
        _txtModelName.SetBounds(152, 52, Math.Max(140, innerW - 140), 26);

        _gbModes.Location = new Point(leftX, _gbCom.Bottom + 12);
        _gbModes.Size = new Size(colW, 198);
        for (int i = 0; i < _modeRadios.Length; i++)
            _modeRadios[i].Location = new Point(16 + (i % 2) * (innerW / 2), 28 + (i / 2) * 48);

        _gbMedia.Location = new Point(leftX, _gbModes.Bottom + 12);
        _gbMedia.Size = new Size(colW, 84);
        _btnBrowseMedia.Location = new Point(colW - 110, 34);
        _txtMediaPath.SetBounds(14, 36, Math.Max(120, colW - 134), 26);

        _gbPlaylist.Location = new Point(leftX, _gbMedia.Bottom + 12);
        _gbPlaylist.Size = new Size(colW, 270);
        int btnColW = 112;
        _lstPlaylist.SetBounds(14, 28, Math.Max(140, colW - btnColW - 36), 224);
        var pButtons = new[] { _btnAddMedia, _btnMoveUp, _btnMoveDown, _btnRemoveMedia, _btnClearPlaylist, _btnShufflePlaylist };
        for (int i = 0; i < pButtons.Length; i++)
            pButtons[i].SetBounds(colW - btnColW - 14, 28 + i * 38, btnColW, 32);

        int previewBoxH = Math.Min(270, Math.Max(175, (colW - 28) * 3 / 4));
        _gbPreview.Location = new Point(rightX, margin);
        _gbPreview.Size = new Size(colW, previewBoxH + 58);
        _previewBox.SetBounds(14, 24, innerW, previewBoxH);
        _lblPreviewMeta.Location = new Point(14, _previewBox.Bottom + 8);

        _gbTelemetry.Location = new Point(rightX, _gbPreview.Bottom + 12);
        _gbTelemetry.Size = new Size(colW, 108);

        // USO (coluna esquerda)
        _lblUsoSection.Location = new Point(14, 22);
        _chkLoadCpu.Location = new Point(14, 42);
        _chkLoadGpu.Location = new Point(14, 64);
        _chkLoadRam.Location = new Point(14, 86);

        // TEMPERATURA (coluna direita)
        _lblTempSection.Location = new Point(200, 22);
        _chkTempCpu.Location = new Point(200, 42);
        _chkTempGpu.Location = new Point(200, 64);
        _chkTempCase.Location = new Point(200, 86);

        int displayTop = _gbTelemetry.Bottom + 12;
        _gbDisplay.Location = new Point(rightX, displayTop);
        _gbDisplay.Size = new Size(colW, 320);

        // Linha 1: Midia/Reproducao
        var dLabels = _gbDisplay.Controls.OfType<Label>().ToArray();
        if (dLabels.Length >= 5)
        {
            dLabels[0].Location = new Point(14, 22);   // Segundos/midia
            dLabels[1].Location = new Point(168, 22);  // Preenchimento
            dLabels[2].Location = new Point(330, 22);  // FPS
            dLabels[3].Location = new Point(14, 60);   // Rotacao
            dLabels[4].Location = new Point(168, 60);  // Linha telemetria
        }
        // ============================================================
// Layout automatico do _gbDisplay usando FlowLayoutPanel
// (calcula espacamento baseado no tamanho real dos controles)
// ============================================================
if (_gbDisplay.Controls.OfType<FlowLayoutPanel>().Count() == 0)
        {
            // 3 colunas com subtitulos
            // Coluna 1: MIDIA
            // Coluna 2: EXIBICAO
            // Coluna 3: COR / ALERTAS

            // ============================================================
// LAYOUT MESTRE: FlowLayoutPanel horizontal que empurra as 3 colunas
// (MIDIA, EXIBICAO, COR/ALERTAS) - sem sobreposicao, sem corte
// ============================================================
var flpMestre = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Dock = DockStyle.Fill,
            AutoSize = false,
            Padding = new Padding(8, 24, 8, 8),
            BackColor = Color.Transparent
        };

        FlowLayoutPanel MakeRow(string labelText, Control ctrl)
        {
            var row = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 2, 0, 2),
                BackColor = Color.Transparent
            };
            if (!string.IsNullOrEmpty(labelText))
                row.Controls.Add(new Label { Text = labelText, AutoSize = true, Margin = new Padding(0, 6, 8, 0) });
            row.Controls.Add(ctrl);
            return row;
        }

        Label MakeSection(string text)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = ForeColor,
                Margin = new Padding(0, 4, 0, 4)
            };
        }

        // ===== Coluna 1: MIDIA =====
        var flpCol1 = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 0, 16, 0), BackColor = Color.Transparent };
        flpCol1.Controls.Add(MakeSection("MÍDIA"));
        flpCol1.Controls.Add(MakeRow("Segundos/mídia:", _numSecondsPerMedia));
        flpCol1.Controls.Add(MakeRow("Preenchimento:", _cmbFillMode));
        flpCol1.Controls.Add(MakeRow("FPS (máx. 30):", _numFps));

        // ===== Coluna 2: EXIBICAO =====
        var flpCol2 = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 0, 16, 0), BackColor = Color.Transparent };
        flpCol2.Controls.Add(MakeSection("EXIBIÇÃO"));
        flpCol2.Controls.Add(MakeRow("Rotação:", _cmbRotation));
        flpCol2.Controls.Add(MakeRow("Linha telemetria:", _cmbTelemetryPos));
        flpCol2.Controls.Add(MakeRow("", _chkAutoFramesKb));
        flpCol2.Controls.Add(MakeRow("", _chkScreenOff));

        // ===== Coluna 3: COR + ALERTAS =====
        var flpCol3 = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 0, 0, 0), BackColor = Color.Transparent };
        flpCol3.Controls.Add(MakeSection("COR"));
        var flpCores = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Color.Transparent };
        flpCores.Controls.Add(_btnColorSection);
        flpCores.Controls.Add(_btnColorFont);
        flpCol3.Controls.Add(flpCores);
        flpCol3.Controls.Add(MakeSection("ALERTAS"));
        flpCol3.Controls.Add(MakeRow("Alerta de Temperatura:", _numTempAlert));
        flpCol3.Controls.Add(MakeRow("", _chkSoundAlert));

        // Remover controles antigos do _gbDisplay
        _gbDisplay.Controls.Remove(_numSecondsPerMedia);
        _gbDisplay.Controls.Remove(_cmbFillMode);
        _gbDisplay.Controls.Remove(_numFps);
        _gbDisplay.Controls.Remove(_cmbRotation);
        _gbDisplay.Controls.Remove(_cmbTelemetryPos);
        _gbDisplay.Controls.Remove(_chkAutoFramesKb);
        _gbDisplay.Controls.Remove(_chkScreenOff);
        _gbDisplay.Controls.Remove(_btnColorSection);
        _gbDisplay.Controls.Remove(_btnColorFont);
        _gbDisplay.Controls.Remove(_chkSoundAlert);
        _gbDisplay.Controls.Remove(_lblTempAlert);
        _gbDisplay.Controls.Remove(_numTempAlert);
        var oldLabels = _gbDisplay.Controls.OfType<Label>().ToList();
        foreach (var ol in oldLabels) _gbDisplay.Controls.Remove(ol);

        // Adicionar o container mestre
        flpMestre.Controls.Add(flpCol1);
        flpMestre.Controls.Add(flpCol2);
        flpMestre.Controls.Add(flpCol3);

        _gbDisplay.Controls.Add(flpMestre);
        }_contentCanvas.Location = new Point(0, _headerPanel.Height);
        _contentCanvas.Size = new Size(w, Math.Max(_gbPlaylist.Bottom, _gbDisplay.Bottom) + 24);
        foreach (var flp in _gbDisplay.Controls.OfType<FlowLayoutPanel>())
        {
            flp.PerformLayout();
        }
        _gbDisplay.PerformLayout();

        int curX = 14;
        _chkStartWindows.Location = new Point(curX, 24);
        curX = _chkStartWindows.Right + 12;

        // Tema ao lado esquerdo (junto ao Iniciar com Windows)
        _btnTheme.Location = new Point(curX, 18);
        curX = _btnTheme.Right + 16;

        // Botoes principais no centro/esquerda
        foreach (var btn in new[] { _btnPause, _btnApply, _btnHideWindow, _btnExitApp })
        {
            btn.Location = new Point(curX, 18);
            curX = btn.Right + 10;
        }

        // Credito no canto direito
        int creditX = _footerPanel.ClientSize.Width - _creditLabel.PreferredWidth - 14;
        _creditLabel.Location = new Point(creditX, Math.Max(12, (_footerPanel.ClientSize.Height - _creditLabel.PreferredHeight) / 2));

        // Doacao imediatamente a esquerda do credito
        int donateX = creditX - _btnDonate.Width - 12;
        if (donateX < curX + 12) donateX = curX + 12;
        _btnDonate.Location = new Point(donateX, 18);
    }

    private void OpenFileSta(bool multiselect)
    {
        if (Interlocked.Exchange(ref _dialogRunning, 1) == 1) return;
        var thread = new Thread(() =>
        {
            string[] selected = Array.Empty<string>();
            try
            {
                using var ofd = new OpenFileDialog
                {
                    Title = multiselect ? "Adicionar mídias à playlist" : "Escolher mídia",
                    Multiselect = multiselect,
                    RestoreDirectory = true,
                    Filter = "Mídia|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.mp4;*.mkv;*.webm;*.avi|Todos os arquivos|*.*"
                };
                if (ofd.ShowDialog() == DialogResult.OK)
                    selected = ofd.FileNames;
            }
            catch { }
            finally { Interlocked.Exchange(ref _dialogRunning, 0); }

            if (selected.Length > 0 && !IsDisposed)
            {
                BeginInvoke(new Action(() =>
                {
                    if (multiselect)
                    {
                        foreach (var f in selected) _lstPlaylist.Items.Add(f);
                        if (_lstPlaylist.SelectedIndex < 0 && _lstPlaylist.Items.Count > 0)
                            _lstPlaylist.SelectedIndex = 0;
                        if (_lstPlaylist.SelectedItem is string s)
                            LoadAnimatedMedia(s, ref _playlistMedia);
                    }
                    else
                    {
                        _txtMediaPath.Text = selected[0];
                        LoadAnimatedMedia(selected[0], ref _singleMedia);
                    }
                    RenderPreviewFrame();
                }));
            }
        });
        thread.IsBackground = true;
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    private static void LoadAnimatedMedia(string path, ref AnimatedMedia? target)
    {
        try
        {
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext is not (".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif")) return;

            var bytes = File.ReadAllBytes(path);
            using var ms = new MemoryStream(bytes);
            using var img = Image.FromStream(ms);

            var next = new AnimatedMedia();
            if (ImageAnimator.CanAnimate(img) && img.FrameDimensionsList.Length > 0)
            {
                var dim = new FrameDimension(img.FrameDimensionsList[0]);
                int count = img.GetFrameCount(dim);
                byte[]? delays = img.GetPropertyItem(0x5100)?.Value;
                for (int i = 0; i < count; i++)
                {
                    img.SelectActiveFrame(dim, i);
                    next.Frames.Add(new Bitmap(img));
                    int cs = delays != null && i * 4 + 3 < delays.Length
                        ? BitConverter.ToInt32(delays, i * 4)
                        : 8;
                    next.DelaysMs.Add(Math.Max(35, cs * 10));
                }
            }
            else
            {
                next.Frames.Add(new Bitmap(img));
                next.DelaysMs.Add(1000);
            }

            target?.DisposeAll();
            target = next;
        }
        catch { }
    }

    private void StepPlaylistIfNeeded(int deltaMs)
    {
        var mode = _modeRadios.FirstOrDefault(r => r.Checked)?.Text ?? "Status do PC";
        if (mode != "Playlist" && mode != "Status e Playlist") return;

        if (_lstPlaylist.Items.Count == 0) return;
        _playlistElapsedMs += deltaMs;
        int limitMs = (int)_numSecondsPerMedia.Value * 1000;
        if (_playlistElapsedMs < limitMs) return;
        _playlistElapsedMs = 0;

        _playlistIndex = (_playlistIndex + 1) % _lstPlaylist.Items.Count;
        _lstPlaylist.SelectedIndex = _playlistIndex;
        if (_lstPlaylist.SelectedItem is string s)
            LoadAnimatedMedia(s, ref _playlistMedia);
    }

    

    private void DrawWithFillMode(Graphics g, Bitmap? src, Rectangle dest)
    {
        if (src == null || src.Width <= 0 || src.Height <= 0) return;
        string mode = _cmbFillMode.Text;
        if (mode == "Esticar")
        {
            g.DrawImage(src, dest);
            return;
        }

        float sx = (float)dest.Width / src.Width;
        float sy = (float)dest.Height / src.Height;
        float scale = mode == "Preencher" ? Math.Max(sx, sy) : Math.Min(sx, sy);
        int w = Math.Max(1, (int)Math.Round(src.Width * scale));
        int h = Math.Max(1, (int)Math.Round(src.Height * scale));
        int x = dest.X + (dest.Width - w) / 2;
        int y = dest.Y + (dest.Height - h) / 2;
        g.DrawImage(src, new Rectangle(x, y, w, h));
    }

    private void RenderPreviewFrame()
    {
        var bmp = new Bitmap(320, 240);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.FromArgb(14, 18, 24));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, 320, 240);

            var mode = _modeRadios.FirstOrDefault(r => r.Checked)?.Text ?? "Status do PC";

            if (mode == "Mídia")
            {
                DrawWithFillMode(g, _singleMedia?.CurrentFrame, rect);
            }
            else if (mode == "Playlist")
            {
                DrawWithFillMode(g, _playlistMedia?.CurrentFrame, rect);
            }
            else if (mode == "Data e Hora")
            {
                using var fBig = new Font("Segoe UI", 36F, FontStyle.Bold);
                using var fSub = new Font("Segoe UI", 12F, FontStyle.Bold);
                g.DrawString(DateTime.Now.ToString("HH:mm:ss"), fBig, new SolidBrush(_cfgColorSection), new PointF(46, 70));
                g.DrawString(DateTime.Now.ToString("dd/MM/yyyy"), fSub, new SolidBrush(_cfgColorFont), new PointF(110, 136));
            }
            else if (mode == "Status e Mídia")
            {
                DrawWithFillMode(g, _singleMedia?.CurrentFrame, rect);
                DrawTelemetryLine(g);
            }
            else if (mode == "Status e Playlist")
            {
                DrawWithFillMode(g, _playlistMedia?.CurrentFrame, rect);
                DrawTelemetryLine(g);
            }            else if (mode == "Só Temperatura")
            {
                DrawBigTemperatureLayout(g);
            }
            else
            {
                DrawStatusLayout(g);
            }

            int deg = int.TryParse(_cmbRotation.Text, out var r) ? r : 0;
            if (deg is 90 or 180 or 270)
            {
                var rotType = deg == 90 ? RotateFlipType.Rotate90FlipNone
                              : deg == 180 ? RotateFlipType.Rotate180FlipNone
                              : RotateFlipType.Rotate270FlipNone;
                bmp.RotateFlip(rotType);
            }

            if (_chkScreenOff.Checked)
                g.Clear(Color.Black);
        }

        var old = _previewBox.Image;
        _previewBox.Image = bmp;
        old?.Dispose();
    }

    
    private void DrawStatusLayout(Graphics g)
    {
        int padLeft = 40, padRight = 40;
        int barW = 320 - padLeft - padRight;
        int barH = 14;
        int labelH = 12;
        int rowGap = 30;
        int sectionGap = 6;
        int startY = 8;

        using var fSection = new Font("Segoe UI", 9F, FontStyle.Bold);
        using var fLabel = new Font("Segoe UI", 8F, FontStyle.Bold);
        using var fValue = new Font("Segoe UI", 8F, FontStyle.Regular);

        int y = startY;
        int alertC = _cfgTempAlertC;
        bool blink = Environment.TickCount % 1000 < 500;

        void DrawSection(string title)
        {
            var size = g.MeasureString(title, fSection);
            float x = (320 - size.Width) / 2;
            g.DrawString(title, fSection, new SolidBrush(_cfgColorSection), x, y);
            y += (int)size.Height + 2;
        }

        void DrawBar(string label, float value, float max, string suffix, bool isTemp, Queue<float> hist)
        {
            float pct = max > 0 ? Math.Clamp(value / max, 0, 1) : 0;
            bool alert = isTemp && value > alertC;

            g.DrawString(label, fLabel, new SolidBrush(_cfgColorFont), padLeft, y);

            int barY = y + labelH;
            using var bgBrush = new SolidBrush(Color.FromArgb(40, 50, 60));
            g.FillRectangle(bgBrush, padLeft, barY, barW, barH);

            float gradPct = isTemp ? Math.Clamp((value - 40f) / 55f, 0f, 1f) : pct;
            Color c1, c2;
            if (gradPct < 0.5f)
            {
                float t = gradPct * 2f;
                c1 = _cfgColorGradLow;
                c2 = Color.FromArgb(
                    (int)(_cfgColorGradLow.R + (_cfgColorGradMid.R - _cfgColorGradLow.R) * t),
                    (int)(_cfgColorGradLow.G + (_cfgColorGradMid.G - _cfgColorGradLow.G) * t),
                    (int)(_cfgColorGradLow.B + (_cfgColorGradMid.B - _cfgColorGradLow.B) * t));
            }
            else
            {
                float t = (gradPct - 0.5f) * 2f;
                c1 = _cfgColorGradMid;
                c2 = Color.FromArgb(
                    (int)(_cfgColorGradMid.R + (_cfgColorGradHigh.R - _cfgColorGradMid.R) * t),
                    (int)(_cfgColorGradMid.G + (_cfgColorGradHigh.G - _cfgColorGradMid.G) * t),
                    (int)(_cfgColorGradMid.B + (_cfgColorGradHigh.B - _cfgColorGradMid.B) * t));
            }

            int fillW = (int)(barW * pct);
            if (fillW > 0)
            {
                using var gradBrush = new System.Drawing.Drawing2D.LinearGradientBrush(
                    new Rectangle(padLeft, barY, fillW, barH),
                    c1, c2, System.Drawing.Drawing2D.LinearGradientMode.Horizontal);
                g.FillRectangle(gradBrush, padLeft, barY, fillW, barH);
            }

            DrawSparkline(g, hist, new Rectangle(padLeft, barY - 2, barW, barH + 4), Color.FromArgb(200, 255, 255, 255));

            string val = suffix == "%" ? $"{value:F0}%" : $"{value:F0}{suffix}";
            Color valCol = alert ? (blink ? Color.Red : Color.White) : _cfgColorFont;
            g.DrawString(val, fValue, new SolidBrush(valCol), padLeft + barW + 6, barY + (barH - 10) / 2);

            PushHistory(hist, value);
            y += rowGap;
        }

        if (_hw != null)
        {
            bool anyUsage = _chkLoadCpu.Checked || _chkLoadGpu.Checked || _chkLoadRam.Checked;
            bool anyTemp  = _chkTempCpu.Checked || _chkTempGpu.Checked || _chkTempCase.Checked;

            if (anyUsage)
            {
                DrawSection("USO");
                if (_chkLoadCpu.Checked) DrawBar("CPU", _hw.CpuUsage, 100, "%", false, _histCpu);
                if (_chkLoadGpu.Checked) DrawBar("GPU", _hw.GpuUsage, 100, "%", false, _histGpu);
                if (_chkLoadRam.Checked) DrawBar("RAM", _hw.RamPercent, 100, "%", false, _histRam);
            }

            if (anyUsage && anyTemp) y += sectionGap;

            if (anyTemp)
            {
                DrawSection("TEMPERATURA");
                if (_chkTempCpu.Checked) DrawBar("CPU", _hw.CpuTemp, 100, "°C", true, _histTemp);
                if (_chkTempGpu.Checked) DrawBar("GPU", _hw.GpuTemp, 100, "°C", true, _histTemp);
                if (_chkTempCase.Checked) DrawBar("GPU Hot Spot", _hw.GpuHotSpot, 110, "°C", true, _histTemp);
            }

            DrawFpsFooter(g);
        }
        else
        {
            DrawSection("USO");
            DrawBar("CPU", 0, 100, "%", false, _histCpu);
            DrawBar("GPU", 0, 100, "%", false, _histGpu);
            DrawBar("RAM", 0, 100, "%", false, _histRam);
        }
    }

    

    

    

    

    
    private void DrawBigTemperatureLayout(Graphics g)
    {
        int alertC = _cfgTempAlertC;
        using var fBig = new Font("Segoe UI", 30F, FontStyle.Bold);
        using var fLbl = new Font("Segoe UI", 11F, FontStyle.Bold);

        string[] labels = { "CPU", "GPU", "HOT SPOT" };
        float[] values = { _hw?.CpuTemp ?? 0, _hw?.GpuTemp ?? 0, _hw?.GpuHotSpot ?? 0 };

        bool anyAlert = values[0] > alertC || values[1] > alertC || values[2] > alertC;

        // Fundo escuro
        using (var bg = new SolidBrush(Color.FromArgb(255, 20, 25, 35)))
            g.FillRectangle(bg, 0, 0, 320, 240);

        if (!anyAlert)
        {
            // Sem alerta: sempre cards
            DrawTemperatureCards(g, labels, values, alertC, fBig, fLbl);
            return;
        }

        // Em alerta: ciclo de 3s (texto -> icone -> cards), cada um piscando 2x (250ms on/off)
        int phase = (Environment.TickCount / 1000) % 3; // 0,1,2
        int phaseMs = Environment.TickCount % 1000;     // 0..999 dentro do estado
        bool visible = (phaseMs / 250) % 2 == 0;        // 250ms on, 250ms off, 250ms on, 250ms off

        if (!visible)
        {
            // "Apagado" - apenas o fundo escuro
            return;
        }

        if (phase == 0)
        {
            // Texto ALERTA / DE / TEMPERATURA
            string[] lines = { "ALERTA", "DE", "TEMPERATURA" };
            float y = 40;
            foreach (var line in lines)
            {
                float fontSize = 22f;
                Font f;
                SizeF sz;
                while (true)
                {
                    f = new Font("Segoe UI", fontSize, FontStyle.Bold);
                    sz = g.MeasureString(line, f);
                    if (sz.Width <= 300 || fontSize <= 8f) break;
                    f.Dispose();
                    fontSize -= 1f;
                }
                g.DrawString(line, f, Brushes.Red, (320 - sz.Width) / 2, y);
                y += sz.Height + 4;
                f.Dispose();
            }
        }
        else if (phase == 1)
        {
            // Icone ⚠ grande centralizado
            float fontSize = 120f;
            Font f;
            SizeF sz;
            while (true)
            {
                f = new Font("Segoe UI", fontSize, FontStyle.Bold);
                sz = g.MeasureString("\u26A0", f);
                if (sz.Width <= 280 || fontSize <= 20f) break;
                f.Dispose();
                fontSize -= 4f;
            }
            g.DrawString("\u26A0", f, Brushes.Red, (320 - sz.Width) / 2, (240 - sz.Height) / 2);
            f.Dispose();
        }
        else
        {
            // Cards
            DrawTemperatureCards(g, labels, values, alertC, fBig, fLbl);
        }
    }

    private void DrawTemperatureCards(Graphics g, string[] labels, float[] values, int alertC, Font fBig, Font fLbl)
    {
        int outerPad = 8;
        int gap = 6;
        int colW = (320 - outerPad * 2 - gap * 2) / 3;
        int boxTop = 36;
        int boxH = 168;

        for (int i = 0; i < 3; i++)
        {
            int x = outerPad + i * (colW + gap);
            bool alert = values[i] > alertC;
            Color col = alert ? Color.Red : _cfgColorFont;

            var boxRect = new Rectangle(x, boxTop, colW, boxH);
            using (var boxBg = new SolidBrush(Color.FromArgb(255, 32, 36, 48)))
                g.FillRectangle(boxBg, boxRect);
            using (var border = new Pen(_cfgColorSection, 2f))
                g.DrawRectangle(border, boxRect);

            var lblSize = g.MeasureString(labels[i], fLbl);
            g.DrawString(labels[i], fLbl, new SolidBrush(_cfgColorSection),
                x + (colW - lblSize.Width) / 2, boxTop + 10);

            string txt = values[i] > 0 ? $"{values[i]:F0}\u00B0" : "--\u00B0";
            var txtSize = g.MeasureString(txt, fBig);
            float tx = x + (colW - txtSize.Width) / 2;
            float ty = boxTop + (boxH - txtSize.Height) / 2 + 6;
            g.DrawString(txt, fBig, new SolidBrush(col), tx, ty);
        }
    }

    

    

    

    

    

    

    

    

    private void DrawFpsFooter(Graphics g)
    {
        if (!_cfgShowFps || _hw == null) return;
        if (string.IsNullOrEmpty(_hw.ForegroundProcess) || _hw.ForegroundFps <= 0) return;
        string txt = $"● {_hw.ForegroundProcess}  |  FPS {_hw.ForegroundFps:F0}";
        using var f = new Font("Segoe UI", 8F, FontStyle.Bold);
        var size = g.MeasureString(txt, f);
        using var bg = new SolidBrush(Color.FromArgb(180, 0, 0, 0));
        g.FillRectangle(bg, 4, 240 - size.Height - 4, size.Width + 6, size.Height + 4);
        g.DrawString(txt, f, new SolidBrush(_cfgColorSection), 7, 240 - size.Height - 2);
    }

    private void PushHistory(Queue<float> q, float v)
    {
        q.Enqueue(v);
        while (q.Count > HISTORY_MAX) q.Dequeue();
    }

    private void DrawSparkline(Graphics g, Queue<float> hist, Rectangle bounds, Color color, float max = 100f)
    {
        if (hist.Count < 2) return;
        var arr = hist.ToArray();
        using var pen = new Pen(color, 1f);
        float stepX = (float)bounds.Width / (arr.Length - 1);
        PointF? prev = null;
        for (int i = 0; i < arr.Length; i++)
        {
            float pct = Math.Clamp(arr[i] / max, 0f, 1f);
            var pt = new PointF(bounds.X + i * stepX, bounds.Y + bounds.Height * (1f - pct));
            if (prev != null) g.DrawLine(pen, prev.Value, pt);
            prev = pt;
        }
    }

    
    private void BeepIfAlert()
    {
        if (!_cfgSoundAlert || _hw == null) return;
        int alertC = _cfgTempAlertC;
        bool anyAlert = _hw.CpuTemp > alertC || _hw.GpuTemp > alertC || _hw.GpuHotSpot > alertC;
        if (!anyAlert) return;

        var mode = _modeRadios.FirstOrDefault(r => r.Checked)?.Text ?? "";
        if (mode != "Status do PC" && mode != "Só Temperatura") return;

        // Sincronizado com o piscar (500ms on/off): toca no estado "aceso"
        bool visible;
        if (mode == "Só Temperatura")
        {
            int phaseMs = Environment.TickCount % 1000;
            visible = (phaseMs / 250) % 2 == 0;
        }
        else
        {
            visible = Environment.TickCount % 1000 < 500;
        }

        if (!visible) return;

        // Protecao minima: nao toca mais de 1x a cada 400ms
        if ((DateTime.UtcNow - _lastBeep).TotalMilliseconds < 400) return;

        try { Console.Beep(1000, 200); } catch { }
        _lastBeep = DateTime.UtcNow;
    }

    

    

    private void DrawTelemetryLine(Graphics g)
{
    var items = new List<string>();
    if (_hw != null)
    {
        if (_chkTempCpu.Checked) items.Add($"CPU {_hw.CpuTemp:F0}°C");
        if (_chkTempGpu.Checked) items.Add($"GPU {_hw.GpuTemp:F0}°C");
        if (_chkTempCase.Checked) items.Add($"GPU Hot Spot {_hw.GpuHotSpot:F0}°C");
        if (_chkLoadCpu.Checked) items.Add($"CPU {_hw.CpuUsage:F0}%");
        if (_chkLoadGpu.Checked) items.Add($"GPU {_hw.GpuUsage:F0}%");
        if (_chkLoadRam.Checked) items.Add($"RAM {_hw.RamPercent:F0}%");
    }
    else
    {
        if (_chkTempCpu.Checked) items.Add("CPU --");
        if (_chkTempGpu.Checked) items.Add("GPU --");
        if (_chkTempCase.Checked) items.Add("GPU Hot Spot --");
        if (_chkLoadCpu.Checked) items.Add("CPU --%");
        if (_chkLoadGpu.Checked) items.Add("GPU --%");
        if (_chkLoadRam.Checked) items.Add("RAM --%");
    }

    string line = string.Join(" | ", items);
    using var font = new Font("Segoe UI", 7.5F, FontStyle.Bold);
    var size = g.MeasureString(line, font);
    float x = 4;
    float y = _cmbTelemetryPos.Text == "Cima" ? 4 : 240 - size.Height - 4;
    using var bg = new SolidBrush(Color.FromArgb(180, 0, 0, 0));
    g.FillRectangle(bg, x - 2, y - 1, size.Width + 4, size.Height + 2);
    using var fg = new SolidBrush(_cfgColorFont);
    g.DrawString(line, font, fg, x, y);
}

    

    private void SaveConfigAndExportFrame(bool forceFrame)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath)!);
        var mode = _modeRadios.FirstOrDefault(r => r.Checked)?.Text ?? "Status do PC";
        var cfg = new StudioConfig
        {
            comPort = "COM3",
            baudRate = 2000000,
            protocol = "MagicHongtai",
            modelLabel = _txtModelName.Text.Trim(),
            mode = mode,
            mediaPath = _txtMediaPath.Text,
            playlist = _lstPlaylist.Items.Cast<object>().Select(o => o.ToString() ?? "").ToList(),
            liveFramePath = LiveFramePath,
            secondsPerMedia = (int)_numSecondsPerMedia.Value,
            rotation = int.TryParse(_cmbRotation.Text, out var r) ? r : 0,
            fillMode = _cmbFillMode.Text,
            telemetryPosition = _cmbTelemetryPos.Text,
            fps = (int)_numFps.Value,
            autoFramesKb = _chkAutoFramesKb.Checked,
            maxFramesKbGuard = 60,
            screenOff = _chkScreenOff.Checked,
            startWithWindows = _chkStartWindows.Checked,
                tempAlertC = _cfgTempAlertC,
                colorGradLow  = (_cfgColorGradLow.R << 16) | (_cfgColorGradLow.G << 8) | _cfgColorGradLow.B,
                colorGradMid  = (_cfgColorGradMid.R << 16) | (_cfgColorGradMid.G << 8) | _cfgColorGradMid.B,
                colorGradHigh = (_cfgColorGradHigh.R << 16) | (_cfgColorGradHigh.G << 8) | _cfgColorGradHigh.B,
                colorFont     = (_cfgColorFont.R << 16) | (_cfgColorFont.G << 8) | _cfgColorFont.B,
                colorSection  = (_cfgColorSection.R << 16) | (_cfgColorSection.G << 8) | _cfgColorSection.B,
                showFps = _cfgShowFps,
                soundAlert = _cfgSoundAlert,
            tempCpu = _chkTempCpu.Checked,
            tempGpu = _chkTempGpu.Checked,
            tempCase = _chkTempCase.Checked,
            loadRam = _chkLoadRam.Checked,
            loadCpu = _chkLoadCpu.Checked,
            loadGpu = _chkLoadGpu.Checked
        };

        var json = JsonSerializer.Serialize(cfg, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(ConfigPath, json);
        if (forceFrame) ExportLiveFrame(onlyIfExists: false);
    }

    private void ExportLiveFrame(bool onlyIfExists)
    {
        if (_previewBox.Image is not Bitmap bmp) return;
        if (onlyIfExists && !File.Exists(LiveFramePath)) return;
        var jpgEncoder = ImageCodecInfo.GetImageEncoders().FirstOrDefault(e => e.FormatID == ImageFormat.Jpeg.Guid);
        if (jpgEncoder == null) return;
        long quality = 88;
        byte[] bytes = Array.Empty<byte>();
        for (int i = 0; i < 6; i++)
        {
            using var ms = new MemoryStream();
            using var ep = new EncoderParameters(1);
            ep.Param[0] = new EncoderParameter(Encoder.Quality, quality);
            bmp.Save(ms, jpgEncoder, ep);
            bytes = ms.ToArray();
            if (!_chkAutoFramesKb.Checked || bytes.Length <= 60 * 1024) break;
            quality -= 12;
        }
        try { File.WriteAllBytes(LiveFramePath, bytes); } catch { }
    }

    private void MoveSelected(int delta)
    {
        int i = _lstPlaylist.SelectedIndex;
        int n = i + delta;
        if (i < 0 || n < 0 || n >= _lstPlaylist.Items.Count) return;
        var item = _lstPlaylist.Items[i];
        _lstPlaylist.Items.RemoveAt(i);
        _lstPlaylist.Items.Insert(n, item);
        _lstPlaylist.SelectedIndex = n;
    }

    private void RemoveSelected()
    {
        int i = _lstPlaylist.SelectedIndex;
        if (i >= 0) _lstPlaylist.Items.RemoveAt(i);
    }

    private void ShufflePlaylist()
    {
        var items = _lstPlaylist.Items.Cast<object>().ToList();
        var rng = Random.Shared;
        for (int i = items.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
        _lstPlaylist.Items.Clear();
        foreach (var item in items) _lstPlaylist.Items.Add(item);
    }

    private void PickColor(ref Color color, Button btn)
    {
        using var dlg = new ColorDialog();
        dlg.Color = color;
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            color = dlg.Color;
            btn.BackColor = color;
            btn.ForeColor = color.GetBrightness() < 0.5f ? Color.White : Color.Black;
            RenderPreviewFrame();
        }
    }

    private void TogglePause() { _isPaused = !_isPaused; _btnPause.Text = _isPaused ? "Retomar" : "Pausar"; RenderPreviewFrame(); }
    private void ExitApplication() { _exitRequested = true; Close(); Application.ExitThread(); }

    private void ApplyEmbeddedIcon()
    {
        // Tenta carregar o .ico copiado para a saida
        var icoPath = Path.Combine(AppContext.BaseDirectory, "Resources", "app.ico");
        if (File.Exists(icoPath))
        {
            try { Icon = new Icon(icoPath); return; }
            catch { }
        }
        // Fallback: caminho fixo
        var fallback = @"F:\backup\wallpapers\Logo-Jungle-Leopard.ico";
        if (File.Exists(fallback))
        {
            try { Icon = new Icon(fallback); return; }
            catch { }
        }
        // Fallback: logo.jpg embutido
        using var img = LoadEmbeddedOrFileImage("logo.jpg", FallbackLogoPath);
        if (img == null) return;
        using var bmp = new Bitmap(img, new Size(64, 64));
        IntPtr hIcon = bmp.GetHicon();
        try { using var tmp = Icon.FromHandle(hIcon); Icon = (Icon)tmp.Clone(); }
        finally { DestroyIcon(hIcon); }
    }

    private static Image? LoadEmbeddedOrFileImage(string resourceSuffix, string fallbackPath)
    {
        var asm = Assembly.GetExecutingAssembly();
        var resName = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith(resourceSuffix, StringComparison.OrdinalIgnoreCase));
        if (resName != null)
        {
            using var s = asm.GetManifestResourceStream(resName);
            if (s != null) { using var ms = new MemoryStream(); s.CopyTo(ms); ms.Position = 0; return Image.FromStream(ms); }
        }
        if (File.Exists(fallbackPath)) { var bytes = File.ReadAllBytes(fallbackPath); using var ms = new MemoryStream(bytes); return Image.FromStream(ms); }
        return null;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private void ShowApplyConfirmationModal()
    {
        using var dlg = new Form
        {
            Text = "Visor by ruansilva1973",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ClientSize = new Size(520, 300),
            BackColor = Color.FromArgb(18, 22, 30),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9.5F)
        };

        var header = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Color.FromArgb(10, 14, 20) };
        var lblHeader = new Label
        {
            Text = "Visor by ruansilva1973",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 13F, FontStyle.Bold),
            ForeColor = Color.White
        };
        header.Controls.Add(lblHeader);

        var body = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(18, 22, 30), Padding = new Padding(24) };

        var lblTitle = new Label
        {
            Text = "Configurações salvas e enviadas para a tela do WC.",
            AutoSize = false, Dock = DockStyle.Top, Height = 48,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            ForeColor = Color.FromArgb(120, 220, 160)
        };

        var lblDetail = new Label
        {
            Text = "config.json salvo em:" + Environment.NewLine + ConfigPath + Environment.NewLine +
                   "live_frame.jpg exportado em:" + Environment.NewLine + LiveFramePath,
            AutoSize = false, Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 8.5F),
            ForeColor = Color.FromArgb(200, 210, 220)
        };

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 64, BackColor = Color.FromArgb(232, 236, 242) };
        var btnOk = new Button
        {
            Text = "OK", DialogResult = DialogResult.OK,
            Width = 120, Height = 36,
            BackColor = Color.FromArgb(60, 130, 200),
            ForeColor = Color.White, FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold)
        };
        btnOk.FlatAppearance.BorderSize = 0;
        btnOk.Location = new Point((footer.Width - btnOk.Width) / 2, 14);
        footer.Controls.Add(btnOk);

        body.Controls.Add(lblDetail);
        body.Controls.Add(lblTitle);

        dlg.Controls.Add(body);
        dlg.Controls.Add(header);
        dlg.Controls.Add(footer);
        dlg.AcceptButton = btnOk;
        dlg.CancelButton = btnOk;
        dlg.ShowDialog(this);
    }

    private void OpenDonateUrl()
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = DonateUrl,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Nao foi possivel abrir o navegador: " + ex.Message, "Doacao",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ToggleTheme()
    {
        _darkTheme = !_darkTheme;
        ApplyTheme();
        SaveConfigAndExportFrame(true);
        RenderPreviewFrame();
    }

    private void ApplyTheme()
    {
        Color windowBg   = _darkTheme ? Color.FromArgb(18, 22, 30)   : Color.FromArgb(244, 247, 251);
        Color panelBg    = _darkTheme ? Color.FromArgb(24, 28, 36)   : Color.FromArgb(255, 255, 255);
        Color textFg     = _darkTheme ? Color.White                  : Color.FromArgb(24, 28, 36);
        Color headerBg   = _darkTheme ? Color.Black : Color.White;
        Color footerBg   = Color.FromArgb(232, 236, 242);
        Color footerFg   = Color.FromArgb(24, 28, 36);
        Color inputBg    = _darkTheme ? Color.FromArgb(32, 36, 46)   : Color.White;
        Color inputFg    = _darkTheme ? Color.White                  : Color.FromArgb(24, 28, 36);
        Color buttonBg   = _darkTheme ? Color.FromArgb(32, 36, 46)   : Color.White;
        Color buttonFg   = _darkTheme ? Color.White                  : Color.FromArgb(24, 28, 36);

        BackColor = windowBg;
        ForeColor = textFg;

        _headerPanel.BackColor = headerBg;
        _headerPanel.Padding = new Padding(0);
        _headerPanel.Margin = new Padding(0);
        _titleLabel.ForeColor = textFg;
        _titleLabel.BackColor = headerBg;
        _contentCanvas.BackColor = windowBg;
        _rootScroll.BackColor = windowBg;

        // Banner com fundo igual ao header
        var bannerPic = _headerPanel.Controls.OfType<PictureBox>().FirstOrDefault();
        if (bannerPic != null)
        {
            bannerPic.BackColor = headerBg;
            bannerPic.Dock = DockStyle.Fill;
            bannerPic.Margin = new Padding(0);
            bannerPic.Padding = new Padding(0);
            bannerPic.BackColor = headerBg; bannerPic.Dock = DockStyle.Fill;
            var bannerPath = _darkTheme ? BannerDarkPath : BannerLightPath;
            if (File.Exists(bannerPath))
            {
                try
                {
                    bannerPic.Image?.Dispose();
                    bannerPic.Image = Image.FromFile(bannerPath);
                    bannerPic.SizeMode = PictureBoxSizeMode.Zoom;
                }
                catch { }
            }
        }

        foreach (var ctl in AllControls(this))
        {
            if (ctl is GroupBox gb)
            {
                gb.BackColor = panelBg;
                gb.ForeColor = textFg;
            }
            else if (ctl is Panel p && p != _headerPanel && p != _footerPanel)
            {
                p.BackColor = panelBg;
                p.ForeColor = textFg;
            }
            else if (ctl is Label l && l != _titleLabel && l != _creditLabel)
            {
                l.ForeColor = textFg;
            }
            else if (ctl is CheckBox chk)
            {
                chk.ForeColor = textFg;
                chk.BackColor = Color.Transparent;
            }
            else if (ctl is RadioButton rb)
            {
                rb.ForeColor = textFg;
                rb.BackColor = Color.Transparent;
            }
            else if (ctl is ListBox lb)
            {
                lb.BackColor = inputBg;
                lb.ForeColor = inputFg;
            }
            else if (ctl is TextBox tb)
            {
                tb.BackColor = inputBg;
                tb.ForeColor = inputFg;
            }
            else if (ctl is ComboBox cb)
            {
                cb.BackColor = inputBg;
                cb.ForeColor = inputFg;
                cb.FlatStyle = FlatStyle.Flat;
                cb.DrawMode = DrawMode.OwnerDrawFixed;
                cb.ItemHeight = 20;
                // Remove handlers antigos e re-adiciona
                cb.DrawItem -= ComboBoxDrawItem;
                cb.DrawItem += ComboBoxDrawItem;
            }
            else if (ctl is NumericUpDown nud)
            {
                nud.BackColor = inputBg;
                nud.ForeColor = inputFg;
            }
            else if (ctl is PictureBox pb)
            {
                pb.BackColor = panelBg;
            }
            else if (ctl is Button b && b != _btnPause && b != _btnApply &&
                     b != _btnHideWindow && b != _btnExitApp && b != _btnDonate && b != _btnTheme)
            {
                b.BackColor = buttonBg;
                b.ForeColor = buttonFg;
                b.UseVisualStyleBackColor = false;
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderColor = _darkTheme ? Color.FromArgb(80, 88, 100) : Color.FromArgb(180, 190, 200);
                b.FlatAppearance.BorderSize = 1;
            }
        }

        // Rodape sempre claro com texto escuro legivel
        _footerPanel.BackColor = footerBg;
        _creditLabel.ForeColor = Color.FromArgb(80, 88, 100);
        _chkStartWindows.ForeColor = footerFg;

        foreach (var btn in new[] { _btnPause, _btnApply, _btnHideWindow, _btnExitApp, _btnDonate, _btnTheme })
        {
            if (btn == null) continue;
            btn.BackColor = Color.White;
            btn.ForeColor = footerFg;
            btn.UseVisualStyleBackColor = true;
        }

        if (_btnTheme != null)
            _btnTheme.Text = _darkTheme ? "Tema claro" : "Tema escuro";

        // Forca redraw dos combos
        foreach (var c in AllControls(this))
            if (c is ComboBox cb) cb.Invalidate();

         _headerPanel.Invalidate(true); _titleLabel.Invalidate(true); Invalidate(true);
    }

    private void ComboBoxDrawItem(object? sender, DrawItemEventArgs e)
    {
        if (sender is not ComboBox cb || e.Index < 0) return;
        Color bg = _darkTheme ? Color.FromArgb(32, 36, 46) : Color.White;
        Color fg = _darkTheme ? Color.White : Color.FromArgb(24, 28, 36);
        using var bgBrush = new SolidBrush(bg);
        e.Graphics.FillRectangle(bgBrush, e.Bounds);
        var text = cb.GetItemText(cb.Items[e.Index]);
        using var fgBrush = new SolidBrush(fg);
        e.Graphics.DrawString(text, cb.Font, fgBrush, e.Bounds, StringFormat.GenericDefault);
    }

    private static IEnumerable<Control> AllControls(Control root)
    {
        foreach (Control c in root.Controls)
        {
            yield return c;
            foreach (var sub in AllControls(c)) yield return sub;
        }
    }

    private NotifyIcon? _trayIcon;
    private bool _allowExit;

    private void InitializeTrayAndActivation()
    {
        if (_trayIcon != null) return;

        var menu = new ContextMenuStrip();
        var openItem = new ToolStripMenuItem("Abrir / Restaurar", null, (_, _) => RestoreFromTray());
        var exitItem = new ToolStripMenuItem("Sair", null, (_, _) =>
        {
            _allowExit = true;
            if (_trayIcon != null) _trayIcon.Visible = false;
            Close();
        });
        menu.Items.Add(openItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);

        _trayIcon = new NotifyIcon
        {
            Text = "Visor by ruansilva1973",
            Icon = Icon ?? SystemIcons.Application,
            ContextMenuStrip = menu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => RestoreFromTray();
    }

    private void RestoreFromTray()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        InitializeTrayAndActivation();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_allowExit && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            InitializeTrayAndActivation();
            Hide();
            return;
        }
        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }
        base.OnFormClosing(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Program.ShowWindowMessageId && Program.ShowWindowMessageId != 0)
        {
            RestoreFromTray();
            return;
        }
        base.WndProc(ref m);
    }}































































