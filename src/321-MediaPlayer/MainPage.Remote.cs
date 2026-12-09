using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace _321_MediaPlayer
{
    /// <summary>
    /// Maquettes des US 14 à 17 : pairs du réseau, médiathèque distante et import d'un média.
    /// Aucun échange réseau n'a lieu : les pairs, leurs catalogues et le transfert sont des
    /// données de démonstration, signalées « MAQUETTE » dans l'interface.
    /// </summary>
    public partial class MainPage
    {
        private sealed class MockPeer
        {
            public string Name = string.Empty;
            public string Status = "En ligne";
            public List<string[]> Media = new List<string[]>();
        }

        private static readonly List<MockPeer> DemoPeers = BuildDemoPeers();

        private Panel _viewRemote = null!;
        private Panel _panelRemoteHeader = null!;
        private Panel _panelRemoteBody = null!;
        private Panel _panelRemoteFooter = null!;
        private Label _labelRemoteTitle = null!;
        private Label _labelRemoteSummary = null!;
        private Label _labelRemoteSelection = null!;
        private Label _labelRemoteEmpty = null!;
        private Label _labelRemoteLoading = null!;
        private Label _labelShareStatus = null!;
        private DataGridView _dgvRemote = null!;
        private Button _btnRemoteImport = null!;

        private readonly System.Windows.Forms.Timer _remoteLoadTimer = new System.Windows.Forms.Timer();
        private MockPeer? _openPeer;

        // ------------------------------------------------------------------
        // Construction de la maquette
        // ------------------------------------------------------------------

        private void BuildRemoteView()
        {
            _remoteLoadTimer.Interval = 650;
            _remoteLoadTimer.Tick += OnRemoteLoadTick;

            _viewRemote = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = PageBackColor,
                Visible = false
            };

            BuildRemoteHeader();
            BuildRemoteFooter();
            BuildRemoteBody();

            // Ordre d'ajout : le corps (Fill) d'abord, pour que les bandeaux
            // supérieur et inférieur gardent leur place.
            _viewRemote.Controls.Add(_panelRemoteBody);
            _viewRemote.Controls.Add(_panelRemoteFooter);
            _viewRemote.Controls.Add(_panelRemoteHeader);
        }

        private void BuildRemoteHeader()
        {
            _panelRemoteHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 136,
                BackColor = PageBackColor
            };

            Button back = CreateRemoteButton("← Réseau", new Size(104, 30), CardBackColor, StrongColor);
            back.Location = new Point(24, 20);
            back.Click += (_, _) => ShowNetwork();
            _panelRemoteHeader.Controls.Add(back);

            Label badge = CreateBadge("MAQUETTE");
            badge.Location = new Point(872, 24);
            badge.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _panelRemoteHeader.Controls.Add(badge);

            _labelRemoteTitle = new Label
            {
                AutoSize = true,
                Location = new Point(22, 58),
                Font = new Font("Segoe UI", 18F, FontStyle.Bold),
                ForeColor = TextColor,
                Text = "Médiathèque distante"
            };
            _panelRemoteHeader.Controls.Add(_labelRemoteTitle);

            _panelRemoteHeader.Controls.Add(
                CreateCaption("MÉDIATHÈQUE DISTANTE · DONNÉES DE DÉMONSTRATION", new Point(24, 100)));

            _labelRemoteSummary = new Label
            {
                AutoSize = false,
                Location = new Point(576, 96),
                Size = new Size(380, 20),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = SoftColor,
                Text = string.Empty
            };
            _panelRemoteHeader.Controls.Add(_labelRemoteSummary);

            _panelRemoteHeader.Controls.Add(new Panel
            {
                Location = new Point(24, 135),
                Size = new Size(920, 1),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = BorderColor
            });
        }

        private void BuildRemoteBody()
        {
            _panelRemoteBody = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(26, 12, 26, 0),
                BackColor = PageBackColor
            };

            _dgvRemote = CreateGrid();
            _dgvRemote.Dock = DockStyle.Fill;
            _dgvRemote.Columns.Add(CreateColumn("TITRE", 0));
            _dgvRemote.Columns.Add(CreateColumn("ARTISTE", 220));
            _dgvRemote.Columns.Add(CreateColumn("ANNÉE", 80));
            _dgvRemote.Columns.Add(CreateColumn("DURÉE", 90));
            _dgvRemote.Columns.Add(CreateColumn("TAILLE", 100));
            _dgvRemote.Visible = false;
            _dgvRemote.SelectionChanged += (_, _) => UpdateRemoteSelection();

            _labelRemoteEmpty = CreateCenteredMessage("Cette médiathèque ne partage aucun média.");
            _labelRemoteLoading = CreateCenteredMessage("Chargement du catalogue…");

            _panelRemoteBody.Controls.Add(_dgvRemote);
            _panelRemoteBody.Controls.Add(_labelRemoteEmpty);
            _panelRemoteBody.Controls.Add(_labelRemoteLoading);
        }

        private void BuildRemoteFooter()
        {
            _panelRemoteFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 80,
                BackColor = PageBackColor
            };

            _panelRemoteFooter.Controls.Add(new Panel
            {
                Dock = DockStyle.Top,
                Height = 1,
                BackColor = BorderColor
            });

            _btnRemoteImport = CreateRemoteButton(
                "Importer dans ma médiathèque",
                new Size(268, 36),
                DisabledColor,
                Color.FromArgb(120, 120, 128));
            _btnRemoteImport.Location = new Point(26, 20);
            _btnRemoteImport.Enabled = false;
            _btnRemoteImport.Click += (_, _) => ImportRemoteMedia();
            _panelRemoteFooter.Controls.Add(_btnRemoteImport);

            _labelRemoteSelection = new Label
            {
                AutoSize = true,
                Location = new Point(310, 30),
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = MutedColor,
                Text = "Sélectionne une piste pour l'importer."
            };
            _panelRemoteFooter.Controls.Add(_labelRemoteSelection);
        }

        // ------------------------------------------------------------------
        // Navigation vers la médiathèque distante (US 16)
        // ------------------------------------------------------------------

        private void ShowRemote(MockPeer peer)
        {
            _openPeer = peer;

            panelActionBar.Visible = false;
            panelLibrary.Visible = false;
            _viewNetwork.Visible = false;
            _viewSettings.Visible = false;

            _viewRemote.Visible = true;
            _viewRemote.BringToFront();

            SetActiveNav(btnNavNetwork);

            _labelRemoteTitle.Text = peer.Name;
            _labelRemoteSummary.Text = $"{peer.Media.Count} média(s) partagé(s) · {peer.Status}";

            _dgvRemote.Rows.Clear();
            _dgvRemote.Visible = false;

            _labelRemoteEmpty.Visible = false;
            _labelRemoteLoading.Text = $"Chargement du catalogue de {peer.Name}…";
            _labelRemoteLoading.Visible = true;
            _labelRemoteLoading.BringToFront();

            _labelRemoteSelection.Text = "Sélectionne une piste pour l'importer.";
            SetImportEnabled(false);

            _remoteLoadTimer.Start();
        }

        private void OnRemoteLoadTick(object? sender, EventArgs e)
        {
            _remoteLoadTimer.Stop();
            _labelRemoteLoading.Visible = false;

            if (_openPeer == null)
            {
                return;
            }

            _dgvRemote.Rows.Clear();

            foreach (string[] row in _openPeer.Media)
            {
                _dgvRemote.Rows.Add(row);
            }

            _dgvRemote.ClearSelection();

            bool empty = _openPeer.Media.Count == 0;

            _labelRemoteEmpty.Text = $"« {_openPeer.Name} » ne partage aucun média.";
            _labelRemoteEmpty.Visible = empty;
            _dgvRemote.Visible = !empty;

            if (empty)
            {
                _labelRemoteEmpty.BringToFront();
            }
            else
            {
                _dgvRemote.BringToFront();
            }

            UpdateRemoteSelection();
        }

        private void UpdateRemoteSelection()
        {
            bool hasSelection =
                _dgvRemote.Visible &&
                _dgvRemote.CurrentRow != null &&
                _openPeer != null &&
                _dgvRemote.CurrentRow.Index >= 0 &&
                _dgvRemote.CurrentRow.Index < _openPeer.Media.Count;

            SetImportEnabled(hasSelection);
        }

        private void SetImportEnabled(bool enabled)
        {
            _btnRemoteImport.Enabled = enabled;
            _btnRemoteImport.BackColor = enabled ? AccentColor : DisabledColor;
            _btnRemoteImport.ForeColor = enabled
                ? Color.White
                : Color.FromArgb(120, 120, 128);
        }

        // ------------------------------------------------------------------
        // Import d'un média distant (US 17, simulé)
        // ------------------------------------------------------------------

        private void ImportRemoteMedia()
        {
            if (_openPeer == null || _dgvRemote.CurrentRow == null)
            {
                return;
            }

            int index = _dgvRemote.CurrentRow.Index;

            if (index < 0 || index >= _openPeer.Media.Count)
            {
                return;
            }

            string[] row = _openPeer.Media[index];

            using RemoteImportMockupDialog dialog = new RemoteImportMockupDialog(row[0], row[1], row[4]);
            dialog.ShowDialog(this);

            _labelRemoteSelection.Text = "Maquette : aucun fichier n'a été copié dans le dossier média.";
        }

        // ------------------------------------------------------------------
        // Pairs de démonstration (US 14, simulée)
        // ------------------------------------------------------------------

        private void ShowDemoPeers()
        {
            _dgvPeers.Rows.Clear();

            foreach (MockPeer peer in DemoPeers)
            {
                _dgvPeers.Rows.Add(peer.Name, peer.Media.Count.ToString(), peer.Status);
            }

            _dgvPeers.ClearSelection();

            bool empty = DemoPeers.Count == 0;

            _dgvPeers.Visible = !empty;
            _labelNoPeers.Visible = empty;

            if (!empty)
            {
                _dgvPeers.BringToFront();
            }

            _labelPeerStatus.Text = empty
                ? "Maquette : aucun pair de démonstration."
                : $"Maquette : {DemoPeers.Count} pair(s) de démonstration — double-clique sur un pair pour ouvrir sa médiathèque.";
        }

        private void OnPeerDoubleClicked(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= DemoPeers.Count)
            {
                return;
            }

            ShowRemote(DemoPeers[e.RowIndex]);
        }

        private static List<MockPeer> BuildDemoPeers()
        {
            return new List<MockPeer>
            {
                new MockPeer
                {
                    Name = "Atelier-14",
                    Media = new List<string[]>
                    {
                        new[] { "Bohemian Rhapsody", "Queen", "1975", "5:55", "5,4 Mo" },
                        new[] { "Clair de lune", "Claude Debussy", "1905", "5:02", "8,1 Mo" },
                        new[] { "Get Lucky", "Daft Punk", "2013", "6:09", "9,7 Mo" },
                        new[] { "Take Five", "Dave Brubeck", "1959", "5:24", "7,8 Mo" }
                    }
                },
                new MockPeer
                {
                    Name = "NAS-du-salon",
                    Media = new List<string[]>
                    {
                        new[] { "So What", "Miles Davis", "1959", "9:22", "12,4 Mo" },
                        new[] { "Pyramid Song", "Radiohead", "2001", "4:49", "8,9 Mo" }
                    }
                },
                new MockPeer
                {
                    Name = "Tablette-Annexe"
                },
                new MockPeer
                {
                    Name = "Portable-Bureau",
                    Media = new List<string[]>
                    {
                        new[] { "La Femme d'Argent", "Air", "1998", "7:10", "11,2 Mo" }
                    }
                }
            };
        }

        /// <summary>
        /// Construit le bloc « mon partage » de la page Réseau : maquette de l'US 15.
        /// </summary>
        private void BuildShareMockup(Panel host)
        {
            host.Controls.Add(CreateCaption("MON PARTAGE — SERVEUR (US 15)", new Point(430, 98)));

            _labelShareStatus = new Label
            {
                AutoSize = false,
                Location = new Point(430, 120),
                Size = new Size(514, 44),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = MutedColor,
                Text = "Maquette : le serveur de partage n'existe pas encore — aucun média n'est annoncé aux autres pairs."
            };
            host.Controls.Add(_labelShareStatus);
        }

        // ------------------------------------------------------------------
        // Petits composants de la maquette
        // ------------------------------------------------------------------

        private static Button CreateRemoteButton(string text, Size size, Color backColor, Color foreColor)
        {
            Button button = new Button
            {
                Size = size,
                Anchor = AnchorStyles.Top | AnchorStyles.Left,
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

        private static Label CreateBadge(string text) => new Label
        {
            AutoSize = false,
            Size = new Size(84, 24),
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 7.5F, FontStyle.Bold),
            BackColor = Color.FromArgb(58, 45, 90),
            ForeColor = Color.FromArgb(198, 176, 255),
            Text = text
        };

        private static Label CreateCenteredMessage(string text) => new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 10.5F),
            ForeColor = MutedColor,
            BackColor = PageBackColor,
            Text = text,
            Visible = false
        };
    }

    /// <summary>
    /// Maquette de l'import d'un média distant (US 17) : le transfert est simulé,
    /// aucun fichier n'est lu ni écrit.
    /// </summary>
    internal sealed class RemoteImportMockupDialog : Form
    {
        private const int BarWidth = 420;

        private readonly Panel _barBg;
        private readonly Panel _barFill;
        private readonly Label _labelPercent;
        private readonly Label _labelStatus;
        private readonly Button _btnAction;
        private readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer();

        private int _percent;

        public RemoteImportMockupDialog(string title, string artist, string size)
        {
            Text = "Importer un média distant — maquette";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(468, 240);
            BackColor = Color.FromArgb(28, 28, 31);
            ForeColor = Color.FromArgb(232, 232, 236);
            Font = new Font("Segoe UI", 9F);

            Controls.Add(new Label
            {
                AutoEllipsis = true,
                Location = new Point(24, 22),
                Size = new Size(BarWidth, 22),
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                ForeColor = Color.FromArgb(232, 232, 236),
                Text = $"{title} — {artist}"
            });

            Controls.Add(new Label
            {
                AutoSize = true,
                Location = new Point(24, 48),
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Color.FromArgb(138, 138, 144),
                Text = $"Taille annoncée : {size} · destination : dossier média › {artist}/Importés"
            });

            Controls.Add(new Label
            {
                AutoSize = true,
                Location = new Point(24, 72),
                Font = new Font("Segoe UI", 7.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(198, 176, 255),
                Text = "MAQUETTE — AUCUN FICHIER N'EST COPIÉ"
            });

            _labelStatus = new Label
            {
                AutoEllipsis = true,
                Location = new Point(24, 100),
                Size = new Size(BarWidth, 20),
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Color.FromArgb(154, 154, 160),
                Text = "Connexion au pair…"
            };

            _barBg = new Panel
            {
                Location = new Point(24, 132),
                Size = new Size(BarWidth, 8),
                BackColor = Color.FromArgb(61, 61, 68)
            };

            _barFill = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(0, 8),
                BackColor = Color.FromArgb(139, 92, 246)
            };

            _barBg.Controls.Add(_barFill);

            _labelPercent = new Label
            {
                AutoSize = false,
                Location = new Point(24, 148),
                Size = new Size(BarWidth, 18),
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Color.FromArgb(154, 154, 160),
                Text = "0 %"
            };

            _btnAction = new Button
            {
                Location = new Point(24, 186),
                Size = new Size(150, 34),
                BackColor = Color.FromArgb(42, 42, 46),
                ForeColor = Color.FromArgb(216, 216, 222),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Text = "Annuler",
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false
            };

            _btnAction.FlatAppearance.BorderSize = 0;
            _btnAction.FlatAppearance.MouseOverBackColor = Color.FromArgb(54, 54, 60);
            _btnAction.FlatAppearance.MouseDownBackColor = Color.FromArgb(64, 64, 72);
            _btnAction.Click += OnActionClicked;

            Controls.Add(_labelStatus);
            Controls.Add(_labelPercent);
            Controls.Add(_barBg);
            Controls.Add(_btnAction);

            _timer.Interval = 80;
            _timer.Tick += OnTick;
            Shown += (_, _) => _timer.Start();
            FormClosing += (_, _) => _timer.Stop();
        }

        private void OnTick(object? sender, EventArgs e)
        {
            _percent = Math.Min(100, _percent + 4);

            _barFill.Width = BarWidth * _percent / 100;
            _labelPercent.Text = _percent + " %";

            _labelStatus.Text = _percent < 100
                ? "Réception dans le dossier média (fichier temporaire)…"
                : "Maquette : vérification et renommage non exécutés, aucun fichier copié.";

            if (_percent < 100)
            {
                return;
            }

            _timer.Stop();
            _btnAction.Text = "Fermer";
        }

        private void OnActionClicked(object? sender, EventArgs e)
        {
            if (_timer.Enabled)
            {
                _timer.Stop();
                _labelStatus.Text = "Import annulé (maquette) — rien n'a été écrit.";
                _btnAction.Text = "Fermer";
                return;
            }

            Close();
        }
    }
}
