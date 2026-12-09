using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace _321_MediaPlayer
{
    /// <summary>
    /// Pages « Réseau » et « Paramètres » de la fenêtre principale.
    /// </summary>
    public partial class MainPage
    {
        private static readonly Color PageBackColor = Color.FromArgb(28, 28, 31);
        private static readonly Color CardBackColor = Color.FromArgb(42, 42, 46);
        private static readonly Color BorderColor = Color.FromArgb(51, 51, 56);
        private static readonly Color TextColor = Color.FromArgb(232, 232, 236);
        private static readonly Color StrongColor = Color.FromArgb(216, 216, 222);
        private static readonly Color MutedColor = Color.FromArgb(138, 138, 144);
        private static readonly Color SoftColor = Color.FromArgb(154, 154, 160);
        private static readonly Color AccentColor = Color.FromArgb(139, 92, 246);
        private static readonly Color DisabledColor = Color.FromArgb(58, 58, 65);

        private Panel _viewNetwork = null!;
        private Panel _viewSettings = null!;
        private Button _btnRefresh = null!;

        private TextBox _txtPeerName = null!;
        private Label _labelPeerStatus = null!;
        private Label _labelNoPeers = null!;
        private DataGridView _dgvPeers = null!;

        private Label _labelSettingsPath = null!;
        private Label _labelSettingsNote = null!;
        private Button _btnSettingsSave = null!;
        private string? _pendingFolder;

        // ------------------------------------------------------------------
        // Construction
        // ------------------------------------------------------------------

        private void BuildViews()
        {
            BuildActionBarExtras();
            BuildNetworkView();
            BuildSettingsView();
            BuildRemoteView();

            panelMain.Controls.Add(_viewNetwork);
            panelMain.Controls.Add(_viewSettings);
            panelMain.Controls.Add(_viewRemote);
        }

        private void BuildActionBarExtras()
        {
            panelSearch.Location = new Point(456, 12);

            _btnRefresh = CreateButton("Rafraîchir", new Point(728, 12), new Size(108, 32), CardBackColor, StrongColor);
            _btnRefresh.Click += (_, _) => RefreshLibrary();

            panelActionBar.Controls.Add(_btnRefresh);
        }

        private void BuildNetworkView()
        {
            _viewNetwork = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = PageBackColor,
                Visible = false
            };

            _viewNetwork.Controls.Add(CreateHeading("Réseau", new Point(24, 22)));
            _viewNetwork.Controls.Add(CreateCaption("MON IDENTITÉ SUR LE RÉSEAU", new Point(26, 74)));

            _viewNetwork.Controls.Add(CreateFieldLabel("Nom du pair", new Point(26, 98)));

            _txtPeerName = new TextBox
            {
                Location = new Point(26, 120),
                Size = new Size(220, 26),
                BackColor = CardBackColor,
                ForeColor = TextColor,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.5F),
                Text = AppSettings.PeerName
            };
            _viewNetwork.Controls.Add(_txtPeerName);

            Button save = CreateButton("Enregistrer", new Point(26, 162), new Size(140, 32), AccentColor, Color.White);
            save.Click += (_, _) => SavePeerIdentity();
            _viewNetwork.Controls.Add(save);

            _labelPeerStatus = new Label
            {
                AutoSize = true,
                Location = new Point(180, 170),
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = MutedColor
            };
            _viewNetwork.Controls.Add(_labelPeerStatus);

            _viewNetwork.Controls.Add(new Panel
            {
                Location = new Point(24, 212),
                Size = new Size(920, 1),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = BorderColor
            });

            _viewNetwork.Controls.Add(CreateHeadingSmall("Médiathèques du réseau", new Point(26, 228)));

            Button search = CreateButton("Rechercher", new Point(788, 224), new Size(156, 30), CardBackColor, StrongColor);
            search.Click += (_, _) => SearchPeers();
            _viewNetwork.Controls.Add(search);

            _dgvPeers = CreateGrid();
            _dgvPeers.Location = new Point(26, 268);
            _dgvPeers.Size = new Size(918, 340);
            _dgvPeers.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            _dgvPeers.Columns.Add(CreateColumn("NOM", 320));
            _dgvPeers.Columns.Add(CreateColumn("MÉDIAS", 120));
            _dgvPeers.Columns.Add(CreateColumn("STATUT", 180));
            _dgvPeers.Visible = false;
            _viewNetwork.Controls.Add(_dgvPeers);

            _labelNoPeers = new Label
            {
                Location = new Point(26, 268),
                Size = new Size(918, 340),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 10.5F),
                ForeColor = MutedColor,
                Text = "Aucun pair détecté"
            };
            _viewNetwork.Controls.Add(_labelNoPeers);

            BuildShareMockup(_viewNetwork);

            _dgvPeers.CellDoubleClick += OnPeerDoubleClicked;

            ShowDemoPeers();
        }

        private void BuildSettingsView()
        {
            _viewSettings = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = PageBackColor,
                Visible = false
            };

            _viewSettings.Controls.Add(CreateHeading("Paramètres", new Point(24, 22)));
            _viewSettings.Controls.Add(CreateCaption("DOSSIER MÉDIA", new Point(26, 74)));

            _labelSettingsPath = new Label
            {
                AutoSize = false,
                AutoEllipsis = true,
                Location = new Point(26, 96),
                Size = new Size(900, 22),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = StrongColor,
                Text = AppSettings.MediaFolder ?? "Aucun dossier sélectionné"
            };
            _viewSettings.Controls.Add(_labelSettingsPath);

            Button browse = CreateButton("Parcourir…", new Point(26, 130), new Size(130, 32), CardBackColor, StrongColor);
            browse.Click += (_, _) => BrowseMediaFolder();
            _viewSettings.Controls.Add(browse);

            _btnSettingsSave = CreateButton("Enregistrer", new Point(168, 130), new Size(130, 32), DisabledColor, Color.FromArgb(120, 120, 128));
            _btnSettingsSave.Enabled = false;
            _btnSettingsSave.Click += (_, _) => SaveMediaFolder();
            _viewSettings.Controls.Add(_btnSettingsSave);

            _labelSettingsNote = new Label
            {
                AutoSize = false,
                Location = new Point(26, 176),
                Size = new Size(900, 40),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = MutedColor,
                Text = "Le dossier choisi est appliqué dès l'enregistrement : la bibliothèque est relue sans redémarrer."
            };
            _viewSettings.Controls.Add(_labelSettingsNote);
        }

        // ------------------------------------------------------------------
        // Navigation
        // ------------------------------------------------------------------

        private void ShowLibrary()
        {
            _viewNetwork.Visible = false;
            _viewSettings.Visible = false;
            _viewRemote.Visible = false;

            panelActionBar.Visible = true;
            panelLibrary.Visible = true;
            panelLibrary.BringToFront();

            SetActiveNav(null);
        }

        private void ShowNetwork()
        {
            panelActionBar.Visible = false;
            panelLibrary.Visible = false;
            _viewSettings.Visible = false;
            _viewRemote.Visible = false;

            _viewNetwork.Visible = true;
            _viewNetwork.BringToFront();

            SetActiveNav(btnNavNetwork);
        }

        private void ShowSettings()
        {
            panelActionBar.Visible = false;
            panelLibrary.Visible = false;
            _viewNetwork.Visible = false;
            _viewRemote.Visible = false;

            _labelSettingsPath.Text = _pendingFolder ?? AppSettings.MediaFolder ?? "Aucun dossier sélectionné";

            _viewSettings.Visible = true;
            _viewSettings.BringToFront();

            SetActiveNav(btnNavSettings);
        }

        private void SetActiveNav(Button? active)
        {
            bool libraryActive = active == null;

            panelNavActive.BackColor = libraryActive ? Color.FromArgb(47, 47, 51) : Color.FromArgb(32, 32, 35);
            panelNavAccent.Visible = libraryActive;
            labelNavMusic.ForeColor = libraryActive ? Color.White : SoftColor;
            labelNavMusic.Font = libraryActive ? _navFontActive : _navFontIdle;

            foreach (Button button in new[] { btnNavNetwork, btnNavSettings })
            {
                bool isActive = ReferenceEquals(button, active);
                button.BackColor = isActive ? Color.FromArgb(47, 47, 51) : Color.FromArgb(32, 32, 35);
                button.ForeColor = isActive ? Color.White : SoftColor;
                button.Font = isActive ? _navFontActive : _navFontIdle;
            }
        }

        // ------------------------------------------------------------------
        // Réseau
        // ------------------------------------------------------------------

        private void SavePeerIdentity()
        {
            string name = _txtPeerName.Text.Trim();

            if (name.Length == 0)
            {
                _labelPeerStatus.Text = "Le nom du pair ne peut pas être vide.";
                return;
            }

            AppSettings.SavePeer(name);

            // Aucun socket n'est encore en place (US 14 à 17, maquettes) : l'identité
            // enregistrée est celle que publiera le pair, sans redémarrage de l'application.
            _labelPeerStatus.Text = $"Identité active : {name}.";
        }

        private void SearchPeers()
        {
            ShowDemoPeers();

            _labelPeerStatus.Text = DemoPeers.Count == 0
                ? "Maquette : recherche terminée, aucun pair de démonstration."
                : $"Maquette : recherche terminée — {DemoPeers.Count} pair(s) de démonstration affiché(s).";
        }

        // ------------------------------------------------------------------
        // Paramètres
        // ------------------------------------------------------------------

        private void BrowseMediaFolder()
        {
            using FolderBrowserDialog dialog = new FolderBrowserDialog
            {
                Description = "Choisis le dossier qui contient tes médias",
                UseDescriptionForTitle = true,
                ShowNewFolderButton = false
            };

            string current = _pendingFolder ?? AppSettings.MediaFolder ?? string.Empty;

            if (Directory.Exists(current))
            {
                dialog.InitialDirectory = current;
            }

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            _pendingFolder = dialog.SelectedPath;
            _labelSettingsPath.Text = _pendingFolder;
            _labelSettingsNote.Text = "Clique sur « Enregistrer » pour appliquer ce dossier.";
            _labelSettingsNote.ForeColor = SoftColor;

            _btnSettingsSave.Enabled = true;
            _btnSettingsSave.BackColor = AccentColor;
            _btnSettingsSave.ForeColor = Color.White;
        }

        private void SaveMediaFolder()
        {
            string? folder = _pendingFolder;

            if (string.IsNullOrWhiteSpace(folder))
            {
                return;
            }

            if (!Directory.Exists(folder))
            {
                _labelSettingsNote.Text = $"Dossier introuvable : {folder}";
                _labelSettingsNote.ForeColor = Color.FromArgb(240, 138, 138);
                return;
            }

            if (!CanReadFolder(folder))
            {
                _labelSettingsNote.Text = $"Dossier non lisible (droits d'accès) : {folder}";
                _labelSettingsNote.ForeColor = Color.FromArgb(240, 138, 138);
                return;
            }

            AppSettings.SaveMediaFolder(folder);

            _pendingFolder = null;
            _labelSettingsPath.Text = folder;
            _labelSettingsNote.Text = "Dossier enregistré : la bibliothèque a été actualisée.";
            _labelSettingsNote.ForeColor = MutedColor;

            _btnSettingsSave.Enabled = false;
            _btnSettingsSave.BackColor = DisabledColor;
            _btnSettingsSave.ForeColor = Color.FromArgb(120, 120, 128);

            LoadLibrary();
        }

        private static bool CanReadFolder(string folder)
        {
            try
            {
                using System.Collections.Generic.IEnumerator<string> entries =
                    Directory.EnumerateFileSystemEntries(folder).GetEnumerator();

                entries.MoveNext();
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                return false;
            }
        }

        // ------------------------------------------------------------------
        // Petits composants communs
        // ------------------------------------------------------------------

        private static Button CreateButton(string text, Point location, Size size, Color backColor, Color foreColor)
        {
            Button button = new Button
            {
                Location = location,
                Size = size,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                BackColor = backColor,
                ForeColor = foreColor,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Text = text,
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false
            };

            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(54, 54, 60);
            button.FlatAppearance.MouseDownBackColor = Color.FromArgb(64, 64, 72);
            return button;
        }

        private static Label CreateHeading(string text, Point location) => new Label
        {
            AutoSize = true,
            Location = location,
            Font = new Font("Segoe UI", 18F, FontStyle.Bold),
            ForeColor = TextColor,
            Text = text
        };

        private static Label CreateHeadingSmall(string text, Point location) => new Label
        {
            AutoSize = true,
            Location = location,
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            ForeColor = TextColor,
            Text = text
        };

        private static Label CreateCaption(string text, Point location) => new Label
        {
            AutoSize = true,
            Location = location,
            Font = new Font("Segoe UI", 7.5F, FontStyle.Bold),
            ForeColor = MutedColor,
            Text = text
        };

        private static Label CreateFieldLabel(string text, Point location) => new Label
        {
            AutoSize = true,
            Location = location,
            Font = new Font("Segoe UI", 8.5F),
            ForeColor = SoftColor,
            Text = text
        };

        private static DataGridView CreateGrid()
        {
            DataGridView grid = new DataGridView
            {
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AllowUserToOrderColumns = false,
                ReadOnly = true,
                RowHeadersVisible = false,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                BorderStyle = BorderStyle.None,
                BackgroundColor = PageBackColor,
                GridColor = CardBackColor,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
                EnableHeadersVisualStyles = false,
                ColumnHeadersHeight = 40,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ScrollBars = ScrollBars.Vertical,
                RowTemplate = { Height = 40 }
            };

            grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = PageBackColor,
                ForeColor = MutedColor,
                SelectionBackColor = PageBackColor,
                SelectionForeColor = MutedColor,
                Font = new Font("Segoe UI", 7.5F, FontStyle.Bold),
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 0, 0),
                WrapMode = DataGridViewTriState.False
            };

            grid.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.FromArgb(33, 33, 37),
                ForeColor = Color.FromArgb(207, 207, 214),
                SelectionBackColor = Color.FromArgb(44, 45, 52),
                SelectionForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5F),
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 0, 0),
                WrapMode = DataGridViewTriState.False
            };

            grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = PageBackColor,
                ForeColor = Color.FromArgb(207, 207, 214),
                SelectionBackColor = Color.FromArgb(44, 45, 52),
                SelectionForeColor = Color.White
            };

            return grid;
        }

        private static DataGridViewTextBoxColumn CreateColumn(string header, int width) =>
            new DataGridViewTextBoxColumn
            {
                HeaderText = header,
                Width = width,
                AutoSizeMode = width <= 0
                    ? DataGridViewAutoSizeColumnMode.Fill
                    : DataGridViewAutoSizeColumnMode.None,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
    }
}
