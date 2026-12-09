using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace _321_MediaPlayer
{
    public partial class MainPage : Form
    {
        private const int DefaultVolume = 65;

        private static readonly Color NavActiveBackColor = Color.FromArgb(47, 47, 51);
        private static readonly Color NavIdleBackColor = Color.FromArgb(32, 32, 35);
        private static readonly Color NavActiveForeColor = Color.White;
        private static readonly Color NavIdleForeColor = Color.FromArgb(154, 154, 160);

        private readonly List<MediaInfo> _library = new List<MediaInfo>();
        private readonly List<MediaInfo> _visible = new List<MediaInfo>();
        private readonly System.Windows.Forms.Timer _playbackTimer = new System.Windows.Forms.Timer();

        private readonly Font _navFontActive = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        private readonly Font _navFontIdle = new Font("Segoe UI", 9.5F);

        private Panel _panelEmpty = null!;
        private Label _labelEmpty = null!;

        private string? _mciAlias;
        private string? _currentPath;
        private int _aliasCounter;
        private long _positionMilliseconds;
        private long _totalMilliseconds;
        private bool _isPlaying;
        private bool _isMuted;
        private int _volume = DefaultVolume;
        private int _volumeBeforeMute = DefaultVolume;
        private double? _seekRatio;

        public MainPage()
        {
            InitializeComponent();

            BuildLibraryEmptyState();
            BuildViews();
            WireEvents();

            txtSearch.Text = string.Empty;
            txtSearch.PlaceholderText = "Rechercher…";
            labelNowPlaying.Text = string.Empty;

            ApplyVolume();
            UpdateProgress(0, 0);

            LoadLibrary();
            ShowLibrary();
        }

        // ------------------------------------------------------------------
        // Mise en place
        // ------------------------------------------------------------------

        private void BuildLibraryEmptyState()
        {
            // Les enfants décoratifs doivent laisser passer les clics vers leur conteneur.
            panelSeekBg.Enabled = false;
            panelSeekFill.Enabled = false;
            panelSeekKnob.Enabled = false;

            panelVolumeBg.Enabled = false;
            panelVolumeFill.Enabled = false;
            panelVolumeKnob.Enabled = false;

            _panelEmpty = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = PageBackColor,
                Visible = false
            };

            _labelEmpty = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 10.5F),
                ForeColor = MutedColor
            };

            _panelEmpty.Controls.Add(_labelEmpty);
            panelLibrary.Controls.Add(_panelEmpty);
        }

        private void WireEvents()
        {
            _playbackTimer.Interval = 200;
            _playbackTimer.Tick += OnPlaybackTick;

            panelNavActive.Click += (_, _) => ShowLibrary();
            labelNavMusic.Click += (_, _) => ShowLibrary();

            btnNavNetwork.Click += (_, _) => ShowNetwork();
            btnNavSettings.Click += (_, _) => ShowSettings();

            btnImport.Click += (_, _) => ImportFiles();
            txtSearch.TextChanged += (_, _) => ApplyFilter();

            btnPlay.Click += (_, _) => TogglePlayback();
            btnPrev.Click += (_, _) => PlayRelative(-1);
            btnNext.Click += (_, _) => PlayRelative(1);
            btnMute.Click += (_, _) => ToggleMute();

            dgvTracks.CellDoubleClick += OnTrackDoubleClicked;

            panelSeekArea.MouseDown += OnSeekMouseDown;
            panelSeekArea.MouseMove += OnSeekMouseMove;
            panelSeekArea.MouseUp += OnSeekMouseUp;

            panelVolume.MouseDown += OnVolumeMouseDown;
            panelVolume.MouseMove += OnVolumeMouseMove;
            panelVolume.MouseUp += OnVolumeMouseUp;

            panelSeekArea.Resize += (_, _) => UpdateProgress(_positionMilliseconds, _totalMilliseconds);

            FormClosing += (_, _) => CloseTrack();
        }

        // ------------------------------------------------------------------
        // Bibliothèque
        // ------------------------------------------------------------------

        private void LoadLibrary(string? preservePath = null)
        {
            string? keepPath = preservePath ?? _currentPath;

            _library.Clear();

            if (AppSettings.HasLibrary)
            {
                try
                {
                    foreach (string file in Directory.EnumerateFiles(
                                 AppSettings.MediaFolder!,
                                 "*",
                                 SearchOption.AllDirectories))
                    {
                        if (MediaMetadata.IsSupported(file))
                        {
                            _library.Add(MediaMetadata.Read(file));
                        }
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    SetStatus("Lecture du dossier impossible : " + ex.Message);
                }
            }

            _library.Sort((left, right) => string.Compare(
                left.Title,
                right.Title,
                StringComparison.CurrentCultureIgnoreCase));

            if (_currentPath != null && !_library.Any(info => info.Path == _currentPath))
            {
                CloseTrack();
                _currentPath = null;
            }

            ApplyFilter(keepPath);
        }

        private void RefreshLibrary()
        {
            LoadLibrary();

            SetStatus(_library.Count > 0
                ? $"Médiathèque actualisée : {_library.Count} média(s)."
                : "Médiathèque actualisée : aucun média trouvé.");
        }

        private void ApplyFilter(string? preservePath = null)
        {
            string query = MediaMetadata.Normalize(txtSearch.Text.Trim());
            string? keepPath = preservePath ?? _currentPath;

            dgvTracks.SuspendLayout();
            dgvTracks.Rows.Clear();
            _visible.Clear();

            foreach (MediaInfo info in _library)
            {
                if (query.Length > 0 && !info.SearchText.Contains(query, StringComparison.Ordinal))
                {
                    continue;
                }

                _visible.Add(info);
                dgvTracks.Rows.Add(info.Title, info.Artist, info.Year, info.DurationText, info.SizeText);
            }

            dgvTracks.ResumeLayout();
            dgvTracks.ClearSelection();

            UpdateEmptyState();
            UpdateLibraryStatus();

            if (keepPath != null)
            {
                _currentPath = keepPath;
                SelectCurrentRow();
            }
        }

        private void UpdateEmptyState()
        {
            string message;

            if (!AppSettings.HasLibrary)
            {
                message = "Aucun dossier média — choisis-le dans les Paramètres";
            }
            else if (_library.Count == 0)
            {
                message = "Aucun média dans ce dossier";
            }
            else if (_visible.Count == 0)
            {
                message = "Aucun résultat";
            }
            else
            {
                message = string.Empty;
            }

            bool empty = message.Length > 0;

            _labelEmpty.Text = message;
            _panelEmpty.Visible = empty;
            dgvTracks.Visible = !empty;

            if (empty)
            {
                _panelEmpty.BringToFront();
            }
        }

        private void UpdateLibraryStatus()
        {
            if (!AppSettings.HasLibrary)
            {
                SetStatus("Aucun dossier média — choisis-le dans les Paramètres.");
                return;
            }

            string query = txtSearch.Text.Trim();

            if (query.Length > 0)
            {
                SetStatus($"{_visible.Count} résultat(s) pour « {query} ».");
                return;
            }

            SetStatus(_library.Count == 0
                ? $"Dossier média : {AppSettings.MediaFolder} — aucun média trouvé."
                : $"Dossier média : {AppSettings.MediaFolder} — {_library.Count} média(s).");
        }

        private void SetStatus(string text)
        {
            labelStatus.Text = text;
        }

        // ------------------------------------------------------------------
        // Import
        // ------------------------------------------------------------------

        private void ImportFiles()
        {
            if (!AppSettings.HasLibrary)
            {
                ShowSettings();
                SetStatus("Choisis d'abord un dossier média dans les Paramètres.");
                return;
            }

            using OpenFileDialog dialog = new OpenFileDialog
            {
                Title = "Importer des médias",
                Multiselect = true,
                Filter = "Médias pris en charge|*.mp3;*.mp2;*.wav;*.flac;*.m4a;*.aac;*.ogg;*.wma;*.aiff;*.opus;*.mp4;*.m4v;*.mkv;*.avi;*.mov;*.webm;*.wmv|Tous les fichiers|*.*"
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            string root = AppSettings.MediaFolder!;
            int imported = 0;
            int duplicates = 0;
            int refused = 0;

            foreach (string file in dialog.FileNames)
            {
                if (!MediaMetadata.IsSupported(file))
                {
                    refused++;
                    continue;
                }

                MediaInfo info = MediaMetadata.Read(file);
                string artistFolder = info.Tagged ? SafeFolderName(info.Artist, "Divers") : "Divers";
                string albumFolder = info.Tagged ? SafeFolderName(info.Album, "Importés") : "Importés";
                string folder = Path.Combine(root, artistFolder, albumFolder);

                try
                {
                    Directory.CreateDirectory(folder);

                    string destination = Path.Combine(folder, Path.GetFileName(file));

                    if (string.Equals(
                            Path.GetFullPath(file),
                            Path.GetFullPath(destination),
                            StringComparison.OrdinalIgnoreCase))
                    {
                        duplicates++;
                        continue;
                    }

                    if (File.Exists(destination))
                    {
                        if (new FileInfo(destination).Length == new FileInfo(file).Length)
                        {
                            duplicates++;
                            continue;
                        }

                        string name = Path.GetFileNameWithoutExtension(file);
                        string extension = Path.GetExtension(file);
                        int copy = 2;

                        do
                        {
                            destination = Path.Combine(folder, $"{name} ({copy++}){extension}");
                        }
                        while (File.Exists(destination));
                    }

                    File.Copy(file, destination);
                    imported++;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    refused++;
                }
            }

            LoadLibrary();
            ShowLibrary();

            SetStatus($"Import terminé : {imported} ajouté(s), {duplicates} doublon(s) ignoré(s), {refused} refusé(s).");
        }

        private static string SafeFolderName(string value, string fallback)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return fallback;
            }

            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder builder = new StringBuilder(value.Length);

            foreach (char character in value)
            {
                builder.Append(Array.IndexOf(invalid, character) >= 0 ? '_' : character);
            }

            string cleaned = builder.ToString().Trim().TrimEnd('.');
            return cleaned.Length == 0 ? fallback : cleaned;
        }

        // ------------------------------------------------------------------
        // Lecture
        // ------------------------------------------------------------------

        private void OnTrackDoubleClicked(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _visible.Count)
            {
                return;
            }

            PlayTrack(_visible[e.RowIndex]);
        }

        private void TogglePlayback()
        {
            if (_currentPath == null)
            {
                int index = dgvTracks.CurrentRow?.Index ?? -1;

                if (index < 0 || index >= _visible.Count)
                {
                    index = _visible.Count > 0 ? 0 : -1;
                }

                if (index < 0)
                {
                    SetStatus("Aucun média à lire.");
                    return;
                }

                PlayTrack(_visible[index]);
                return;
            }

            if (_isPlaying)
            {
                if (_mciAlias != null)
                {
                    TryMci($"pause {_mciAlias}", out _);
                }

                _playbackTimer.Stop();
                SetPlaying(false);
                return;
            }

            if (_mciAlias == null)
            {
                PlayTrackByPath(_currentPath);
                return;
            }

            if (TryMci($"resume {_mciAlias}", out _))
            {
                SetPlaying(true);
                _playbackTimer.Start();
            }
        }

        private void PlayRelative(int offset)
        {
            if (_visible.Count == 0)
            {
                SetStatus("Aucun média à lire.");
                return;
            }

            int index = _currentPath == null ? -1 : _visible.FindIndex(info => info.Path == _currentPath);

            if (index < 0)
            {
                index = offset > 0 ? 0 : _visible.Count - 1;
            }
            else
            {
                index = (index + offset + _visible.Count) % _visible.Count;
            }

            PlayTrack(_visible[index]);
        }

        private void PlayTrackByPath(string path)
        {
            MediaInfo? info = _library.FirstOrDefault(item => item.Path == path);

            if (info == null)
            {
                info = MediaMetadata.Read(path);
            }

            PlayTrack(info);
        }

        private void PlayTrack(MediaInfo info)
        {
            CloseTrack();

            string extension = Path.GetExtension(info.Path).ToLowerInvariant();
            string type = extension == ".wav" ? "waveaudio" : "mpegvideo";
            string alias = "piste" + (++_aliasCounter);

            _currentPath = info.Path;

            if (!TryMci($"open \"{info.Path}\" type {type} alias {alias}", out _))
            {
                labelNowPlaying.Text = info.DisplayName + " — lecture impossible";
                SetStatus("Ce fichier ne peut pas être lu par le lecteur Windows.");
                return;
            }

            _mciAlias = alias;

            TryMci($"set {alias} time format milliseconds", out _);
            TryMci($"setaudio {alias} volume to {CurrentVolume()}", out _);

            _totalMilliseconds = 0;

            if (TryMci($"status {alias} length", out string lengthText) &&
                long.TryParse(lengthText, out long length))
            {
                _totalMilliseconds = length;
            }

            _positionMilliseconds = 0;
            UpdateProgress(0, _totalMilliseconds);

            _playbackTimer.Start();
            TryMci($"play {alias}", out _);
            SetPlaying(true);

            labelNowPlaying.Text = info.DisplayName;
            SelectCurrentRow();
            SetStatus($"En lecture : {Path.GetFileName(info.Path)}");
        }

        private void OnPlaybackTick(object? sender, EventArgs e)
        {
            if (_mciAlias == null || !_isPlaying)
            {
                _playbackTimer.Stop();
                return;
            }

            if (!TryMci($"status {_mciAlias} position", out string positionText) ||
                !long.TryParse(positionText, out long position))
            {
                _playbackTimer.Stop();
                return;
            }

            _positionMilliseconds = position;
            UpdateProgress(position, _totalMilliseconds);

            if (_totalMilliseconds > 0 && position >= _totalMilliseconds - 200)
            {
                PlayRelative(1);
            }
        }

        private void CloseTrack()
        {
            _playbackTimer.Stop();

            if (_mciAlias != null)
            {
                TryMci($"close {_mciAlias}", out _);
                _mciAlias = null;
            }

            SetPlaying(false);

            _positionMilliseconds = 0;
            _totalMilliseconds = 0;
            _seekRatio = null;

            labelNowPlaying.Text = string.Empty;
            UpdateProgress(0, 0);
        }

        private void SetPlaying(bool playing)
        {
            _isPlaying = playing;
            btnPlay.Text = playing ? "❚❚" : "▶";
        }

        private void SelectCurrentRow()
        {
            if (_currentPath == null)
            {
                return;
            }

            int index = _visible.FindIndex(info => info.Path == _currentPath);

            if (index < 0 || index >= dgvTracks.Rows.Count)
            {
                return;
            }

            dgvTracks.ClearSelection();
            dgvTracks.Rows[index].Selected = true;
            dgvTracks.CurrentCell = dgvTracks.Rows[index].Cells[0];
        }

        // ------------------------------------------------------------------
        // Progression
        // ------------------------------------------------------------------

        private void UpdateProgress(long position, long total)
        {
            long shown = _seekRatio.HasValue && total > 0
                ? (long)(_seekRatio.Value * total)
                : position;

            labelTimeCurrent.Text = MediaMetadata.FormatDuration(shown);
            labelTimeTotal.Text = total > 0 ? MediaMetadata.FormatDuration(total) : "--:--";

            int width = panelSeekBg.Width;

            if (width <= 0)
            {
                return;
            }

            int fill = total > 0 ? (int)Math.Clamp(shown * width / total, 0, width) : 0;

            panelSeekFill.Width = fill;
            panelSeekKnob.Left = Math.Clamp(
                fill - (panelSeekKnob.Width / 2),
                0,
                Math.Max(0, width - panelSeekKnob.Width));
        }

        private void OnSeekMouseDown(object? sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || _totalMilliseconds <= 0)
            {
                return;
            }

            _seekRatio = RatioFromX(e.X, panelSeekBg.Width);
            panelSeekArea.Capture = true;
            UpdateProgress(_positionMilliseconds, _totalMilliseconds);
        }

        private void OnSeekMouseMove(object? sender, MouseEventArgs e)
        {
            if (_seekRatio == null || e.Button != MouseButtons.Left)
            {
                return;
            }

            _seekRatio = RatioFromX(e.X, panelSeekBg.Width);
            UpdateProgress(_positionMilliseconds, _totalMilliseconds);
        }

        private void OnSeekMouseUp(object? sender, MouseEventArgs e)
        {
            if (_seekRatio == null || _totalMilliseconds <= 0)
            {
                _seekRatio = null;
                return;
            }

            long target = (long)(_seekRatio.Value * _totalMilliseconds);
            _seekRatio = null;
            panelSeekArea.Capture = false;

            _positionMilliseconds = target;

            if (_mciAlias != null)
            {
                TryMci($"seek {_mciAlias} to {target}", out _);

                if (_isPlaying)
                {
                    TryMci($"play {_mciAlias}", out _);
                }
            }

            UpdateProgress(target, _totalMilliseconds);
        }

        private static double RatioFromX(int x, int width)
        {
            if (width <= 0)
            {
                return 0;
            }

            return Math.Clamp(x / (double)width, 0, 1);
        }

        // ------------------------------------------------------------------
        // Volume
        // ------------------------------------------------------------------

        private void OnVolumeMouseDown(object? sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
            {
                return;
            }

            panelVolume.Capture = true;
            SetVolumeFromX(e.X);
        }

        private void OnVolumeMouseMove(object? sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
            {
                return;
            }

            SetVolumeFromX(e.X);
        }

        private void SetVolumeFromX(int x)
        {
            int width = panelVolumeBg.Width;

            if (width <= 0)
            {
                return;
            }

            SetVolume((int)Math.Round(RatioFromX(x, width) * 100));
        }

        private void OnVolumeMouseUp(object? sender, MouseEventArgs e)
        {
            panelVolume.Capture = false;
        }

        private void SetVolume(int percent)
        {
            percent = Math.Clamp(percent, 0, 100);

            if (percent == 0)
            {
                if (!_isMuted)
                {
                    _volumeBeforeMute = _volume;
                }

                _isMuted = true;
            }
            else
            {
                _isMuted = false;
                _volume = percent;
            }

            ApplyVolume();
        }

        private void ToggleMute()
        {
            if (_isMuted)
            {
                _isMuted = false;
                _volume = _volumeBeforeMute > 0 ? _volumeBeforeMute : DefaultVolume;
                SetStatus($"Son rétabli : volume {_volume} %.");
            }
            else
            {
                _volumeBeforeMute = _volume;
                _isMuted = true;
                SetStatus("Son coupé.");
            }

            ApplyVolume();
        }

        private int CurrentVolume()
        {
            return _isMuted ? 0 : _volume * 10;
        }

        private void ApplyVolume()
        {
            if (_mciAlias != null)
            {
                TryMci($"setaudio {_mciAlias} volume to {CurrentVolume()}", out _);
            }

            int width = panelVolumeBg.Width;

            if (width > 0)
            {
                int percent = _isMuted ? 0 : _volume;
                int fill = width * percent / 100;

                panelVolumeFill.Width = fill;
                panelVolumeKnob.Left = Math.Clamp(
                    fill - (panelVolumeKnob.Width / 2),
                    0,
                    Math.Max(0, width - panelVolumeKnob.Width));
            }

            btnMute.BackColor = _isMuted
                ? Color.FromArgb(139, 92, 246)
                : Color.FromArgb(50, 50, 56);
        }

        // ------------------------------------------------------------------
        // Windows Media Control Interface (lecture audio sans dépendance)
        // ------------------------------------------------------------------

        private static bool TryMci(string command, out string result)
        {
            StringBuilder buffer = new StringBuilder(256);
            int error = MciSendString(command, buffer, buffer.Capacity, IntPtr.Zero);

            result = buffer.ToString();
            return error == 0;
        }

        [DllImport("winmm.dll", CharSet = CharSet.Unicode, EntryPoint = "mciSendStringW")]
        private static extern int MciSendString(
            string command,
            StringBuilder? buffer,
            int bufferLength,
            IntPtr hwnd);
    }
}
